using System.Collections.Generic;
using System.Linq;
using MemoryLabyrinth.Map;
using TeachAI.Core;

namespace TeachAI.Bridge
{
    /// <summary>
    /// 맵 생성기가 놓은 오브젝트(MapData.Objects)를 AI 쪽 형식으로 바꾸고, MapValidator로 검사한다.
    /// MapGenerator.Validator 에 Validate 를 연결하면 풀 수 없는 맵·갇히는 맵·장애물이 의미 없는 맵은 다시 만든다.
    /// </summary>
    public static class StageMapCheck
    {
        /// <summary>MapData 오브젝트 → ObjectPlacement (종류 순서·Param 뜻이 같음).</summary>
        public static List<ObjectPlacement> Placements(MapData map)
        {
            return map.Objects.Select(o => new ObjectPlacement(o.Cell.x, o.Cell.y, (ObjectKind)(int)o.Kind, o.Param)).ToList();
        }

        /// <summary>오브젝트까지 넣은 AI용 맵.</summary>
        public static GridMap ToGridMap(MapData map)
        {
            return MapDataBridge.ToGridMap(map, Placements(map));
        }

        /// <summary>검사 통과면 null, 아니면 이유. 오브젝트가 없는 맵(스테이지 1)은 검사하지 않는다.</summary>
        public static string Validate(MapData map) { return Validate(map, true); }

        public static string Validate(MapData map, bool parallel)
        {
            if (map.Objects.Count == 0) return null;
            GridMap grid;
            try { grid = ToGridMap(map); }
            catch (System.ArgumentException e) { return "변환 오류: " + e.Message; }
            var result = MapValidator.Validate(grid, parallel);
            if (result.IsValid) return null;
            var errors = result.Errors.ToList();
            // 갇힌 상태가 "잘못된 타이밍에 들어가면 피할 수 없이 죽는 칸"뿐이면 통과시킨다 (아래 OnlyDeadlyTraps).
            if (errors.Exists(e => e.Code == ValidationCode.TrapState) && OnlyDeadlyTraps(grid))
                errors.RemoveAll(e => e.Code == ValidationCode.TrapState);
            if (errors.Count == 0) return null;
            return string.Join(", ", errors.Select(e => e.Code + (e.Kind.HasValue ? "(" + e.Kind + ")" : "")).Distinct());
        }

        /// <summary>
        /// 엔진 검사기(TrapFinder)는 출구로 갈 수 없는 상태를 모두 "갇힘"으로 본다. 여기에는 두 가지가 섞여 있다.
        ///  - 살아서 갇힘: 일방통행·철창 때문에 계속 움직일 수는 있지만 출구로 못 감 → 맵 잘못, 다시 만든다.
        ///  - 죽음 확정: 가시 줄 위 포탑 사격선처럼, 잘못된 타이밍에 들어서면 몇 턴 안에 반드시 죽는 칸 →
        ///    실시간 게임에서는 타이밍 실수로 죽고 다시 하는 것이라 장애물을 합친 방에서는 자연스럽다.
        /// 갇힌 상태들끼리 이어진 그래프에 고리가 없으면(= 갇힌 상태에서는 어떤 길로 가도 결국 죽음) 죽음 확정뿐이다.
        /// (hwanhee: 엔진 검사기 규칙은 그대로 두고, 맵 생성기 쪽에서만 이렇게 본다)
        /// </summary>
        public static bool OnlyDeadlyTraps(GridMap map)
        {
            var states = new List<GameState>();
            var index = new Dictionary<ulong, int>();
            var next = new List<List<int>>();
            int Add(GameState st)
            {
                if (index.TryGetValue(st.Key, out var i)) return i;
                index[st.Key] = states.Count;
                states.Add(st);
                next.Add(new List<int>());
                return states.Count - 1;
            }
            Add(GameState.Initial(map));
            var goals = new List<int>();
            for (int i = 0; i < states.Count; i++)
            {
                if (TrueRules.Finished(map, states[i])) { goals.Add(i); continue; }
                foreach (var d in Dirs.All)
                    if (TrueRules.Step(map, states[i], d, out var n) == Outcome.Moved) next[i].Add(Add(n));
            }

            // 출구에 갈 수 있는 상태 (거꾸로)
            var prev = new List<int>[states.Count];
            for (int i = 0; i < states.Count; i++) prev[i] = new List<int>();
            for (int i = 0; i < states.Count; i++) foreach (var j in next[i]) prev[j].Add(i);
            var good = new bool[states.Count];
            var queue = new Queue<int>(goals);
            foreach (var g in goals) good[g] = true;
            while (queue.Count > 0)
            {
                int t = queue.Dequeue();
                foreach (var f in prev[t]) if (!good[f]) { good[f] = true; queue.Enqueue(f); }
            }

            // 갇힌 상태들만의 그래프에 고리가 있는지 (위상 정렬: 나가는 간선 수를 줄여 가며 지움)
            var outCount = new int[states.Count];
            var removeQueue = new Queue<int>();
            int trapped = 0, removed = 0;
            for (int i = 0; i < states.Count; i++)
            {
                if (good[i]) continue;
                trapped++;
                foreach (var j in next[i]) if (!good[j]) outCount[i]++;
                if (outCount[i] == 0) removeQueue.Enqueue(i);
            }
            while (removeQueue.Count > 0)
            {
                int t = removeQueue.Dequeue();
                removed++;
                foreach (var f in prev[t])
                    if (!good[f] && --outCount[f] == 0) removeQueue.Enqueue(f);
            }
            return removed == trapped; // 다 지워짐 = 고리 없음 = 갇힌 길은 전부 죽음으로 끝남
        }
    }
}
