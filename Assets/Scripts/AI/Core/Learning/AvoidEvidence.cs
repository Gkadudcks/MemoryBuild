using System.Collections.Generic;

namespace TeachAI.Core
{
    /// <summary>
    /// 피함 판정 (레이저 제외). 종류 X 를 한 번도 밟지 않았고, 아래 순간이 하나라도 있으면 "피한다"로 배운다.
    /// - X 칸 o 의 상하좌우 이웃에 서 있었다 (시작 칸 포함, k = 그 상태가 된 기록 번호)
    /// - 그때 o 로 들어가는 길이 실제로 간 길보다 짧았다: 1 + D(o 로 들어간 다음 상태) &lt; TurnsUsed − k
    ///   D = X 를 바닥으로 바꾼 맵에서 진짜 규칙으로 출구까지의 최단 턴. 들어갈 수 없거나 그 길로 죽으면 짧지 않음.
    /// 명세: docs/ai/03-learning.md §3 "피함"
    /// </summary>
    internal static class AvoidEvidence
    {
        public static bool Found(Demonstration demo, CellType kind)
        {
            var map = demo.Map;
            var asFloor = map.CopyReplacing(kind, new Tile(CellType.Floor));
            var distanceCache = new Dictionary<ulong, int>();

            var stood = States(demo);
            for (int k = 0; k < stood.Count; k++)
            {
                var s = stood[k];
                int remaining = demo.TurnsUsed - k;
                foreach (var d in Dirs.All)
                {
                    if (map[s.Pos.Step(d)].Type != kind) continue;
                    if (TrueRules.Step(asFloor, s, d, out var entered) != Outcome.Moved) continue;
                    int rest = DistanceToExit(asFloor, entered, distanceCache);
                    if (rest >= 0 && 1 + rest < remaining) return true;
                }
            }
            return false;
        }

        /// <summary>서 있던 상태들: 처음 상태, 그리고 매 이동 뒤 상태.</summary>
        private static List<GameState> States(Demonstration demo)
        {
            var list = new List<GameState> { GameState.Initial(demo.Map) };
            foreach (var st in demo.Steps) list.Add(st.After);
            return list;
        }

        private static int DistanceToExit(GridMap map, GameState from, Dictionary<ulong, int> cache)
        {
            if (cache.TryGetValue(from.Key, out var known)) return known;
            var plan = Planner.Find(map, from, (GameState s, Dir d, out GameState n) => TrueRules.Step(map, s, d, out n),
                s => TrueRules.Finished(map, s));
            int result = plan == null ? -1 : plan.Count;
            cache[from.Key] = result;
            return result;
        }
    }
}
