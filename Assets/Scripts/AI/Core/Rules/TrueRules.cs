namespace TeachAI.Core
{
    public enum Outcome
    {
        /// <summary>움직임 (1턴 지남)</summary>
        Moved,
        /// <summary>막힘 (제자리, 턴도 지나지 않음)</summary>
        Blocked,
        /// <summary>가시나 레이저에 맞음</summary>
        Died
    }

    /// <summary>
    /// 진짜 게임 규칙. 플레이어 조작, 인공지능 실행, 검사가 모두 이것을 쓴다.
    /// 순서: 들어갈 수 있는지 판단 → 이동과 효과(조각, 레버) → 1턴 경과 → 도착한 칸의 위험 판정
    /// 명세: docs/ai/02-game-rules.md
    /// </summary>
    public static class TrueRules
    {
        public static Outcome Step(GridMap map, GameState s, Dir d, out GameState next)
        {
            next = s;
            var c = s.Pos.Step(d);
            var tile = map[c];
            if (IsBlocked(map, s, d, tile)) return Outcome.Blocked;

            int frags = s.Fragments, levers = s.Levers;
            if (tile.Type == CellType.Fragment) { int i = map.FragmentIndex(c); if (i >= 0) frags |= 1 << i; }
            if (tile.Type == CellType.Lever) levers ^= 1 << tile.Param; // 밟을 때마다 켜고 끄기

            int t = (s.T + 1) % GameState.Cycle;
            next = new GameState(c, t, frags, levers);

            if (tile.Type == CellType.Spike && Motion.SpikeUp(t)) return Outcome.Died;
            if (Motion.InAnyBeam(p => map[p], map.Lasers, c, t)) return Outcome.Died;
            return Outcome.Moved;
        }

        private static bool IsBlocked(GridMap map, GameState s, Dir d, Tile tile)
        {
            switch (tile.Type)
            {
                case CellType.Wall:
                case CellType.Laser:
                    return true;
                case CellType.Exit:
                    return s.Fragments != map.AllFragmentsMask;  // 조각을 다 모아야 열림
                case CellType.Door:
                    return !s.LeverOn(tile.Param);               // 짝 레버가 켜져야 열림
                case CellType.OneWay:
                    return d == Dirs.Opposite((Dir)tile.Param);  // 화살표 반대로만 막힘
                default:
                    return false;
            }
        }

        public static bool Finished(GridMap map, GameState s) { return s.Pos == map.Exit; }
    }
}
