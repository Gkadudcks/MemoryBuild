using System;

namespace TeachAI.Core
{
    /// <summary>
    /// 인공지능이 "믿는" 규칙. 오브젝트 사전과 자기가 본 맵(MapView)만으로 판단한다. 진짜 규칙과 처리 순서는 같다.
    /// 원칙 ② 모르면 바닥 / ③ 알면 본 것만 / ④ 움직임(가시·레이저 주기)은 기본 지식
    /// 명세: docs/ai/04-test-run-and-diagnosis.md §2
    /// </summary>
    public sealed class BeliefRules
    {
        private readonly KnowledgeBook book;
        // 한 걸음마다 사전을 찾지 않도록 미리 읽어 둔다 (계획기가 계획 한 번에 수만 번 부른다)
        private readonly bool leverToggles;
        private readonly bool spikeKnown;
        private readonly bool laserDeadly;

        public BeliefRules(KnowledgeBook book)
        {
            this.book = book ?? throw new ArgumentNullException(nameof(book));
            leverToggles = book.Get(CellType.Lever).Toggles;
            spikeKnown = book.Get(CellType.Spike).Known;
            var laser = book.Get(CellType.Laser);
            laserDeadly = laser.Known && laser.Deadly;
        }

        public Outcome Step(MapView view, GameState s, Dir d, out GameState next)
        {
            next = s;
            var c = s.Pos.Step(d);
            var tile = view[c];
            if (IsBlocked(view, s, d, tile)) return Outcome.Blocked;

            int frags = s.Fragments, levers = s.Levers;
            if (tile.Type == CellType.Fragment)
            {
                int i = view.Map.FragmentIndex(c); // 기본 지식
                if (i >= 0) frags |= 1 << i;
            }
            if (tile.Type == CellType.Lever && leverToggles) levers ^= 1 << tile.Param;

            int t = (s.T + 1) % GameState.Cycle;
            next = new GameState(c, t, frags, levers);
            return IsDeadly(view, tile, c, t) ? Outcome.Died : Outcome.Moved;
        }

        private bool IsBlocked(MapView view, GameState s, Dir d, Tile tile)
        {
            switch (tile.Type)
            {
                case CellType.Wall:
                case CellType.Laser:
                    return true;                                          // 기본 지식
                case CellType.Exit:
                    return s.Fragments != view.Map.AllFragmentsMask;      // 기본 지식
                case CellType.Floor:
                case CellType.Fragment:
                    return false;
            }

            var k = book.Get(tile.Type);
            if (!k.Known) return false;                                   // 모르면 바닥처럼
            if (k.Avoid || !k.Use) return true;
            if (!Conditions.Holds(k.Condition, s)) return true;
            if (tile.Type == CellType.Door) return !s.LeverOn(tile.Param);
            if (tile.Type == CellType.OneWay) return (k.Allowed & Relative.Of(d, (Dir)tile.Param)) == 0;
            return false;
        }

        /// <summary>아는 위험만 피한다.</summary>
        private bool IsDeadly(MapView view, Tile tile, Pos c, int t)
        {
            if (tile.Type == CellType.Spike && spikeKnown && Motion.SpikeUp(t)) return true;
            return laserDeadly && view.IsLit(c, t);
        }
    }
}
