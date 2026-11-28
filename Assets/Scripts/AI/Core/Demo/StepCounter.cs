using System;
using System.Collections.Generic;

namespace TeachAI.Core
{
    /// <summary>
    /// 걸음 수 계산. 명세: docs/ai/01-map-input-and-steps.md §4
    /// 기준 턴 = 벽만 있다고 보고(오브젝트는 모두 바닥, 출구는 열림) 시작 → 출구 최단 이동 횟수.
    /// 시범 최대 턴 = 기준 턴 + 오브젝트 종류 수 × 8 + 10.
    /// </summary>
    public static class StepCounter
    {
        public const int TurnsPerKind = 8;
        public const int SlackTurns = 10;

        /// <returns>최단 이동 횟수. 갈 수 없으면 -1.</returns>
        public static int BaseTurns(GridMap map)
        {
            if (map == null) throw new ArgumentNullException(nameof(map));
            var wallsOnly = WallsOnly(map);
            var plan = Planner.Find(wallsOnly, GameState.Initial(wallsOnly),
                (GameState s, Dir d, out GameState n) => TrueRules.Step(wallsOnly, s, d, out n),
                s => s.Pos == wallsOnly.Exit);
            return plan == null ? -1 : plan.Count;
        }

        /// <summary>사용자 맵의 시범 최대 턴. 풀 수 없는 맵이면 InvalidOperationException.</summary>
        public static int MaxDemoTurns(GridMap userMap)
        {
            int baseTurns = BaseTurns(userMap);
            if (baseTurns < 0) throw new InvalidOperationException("시작에서 출구로 갈 수 없는 맵입니다 (기준 턴을 셀 수 없음).");
            return baseTurns + ObjectKinds(userMap) * TurnsPerKind + SlackTurns;
        }

        /// <summary>맵에 놓인 학습 대상 오브젝트의 종류 수 (조각 제외).</summary>
        public static int ObjectKinds(GridMap map)
        {
            if (map == null) throw new ArgumentNullException(nameof(map));
            var kinds = new HashSet<CellType>();
            foreach (var p in map.AllPositions())
                if (CellTypes.IsLearnable(map[p].Type)) kinds.Add(map[p].Type);
            return kinds.Count;
        }

        private static GridMap WallsOnly(GridMap map)
        {
            var m = new GridMap(map.Width, map.Height) { Start = map.Start, Exit = map.Exit };
            foreach (var p in map.AllPositions())
                m[p] = new Tile(map[p].Type == CellType.Wall ? CellType.Wall : CellType.Floor);
            m[m.Exit] = new Tile(CellType.Exit);
            return m;
        }
    }
}
