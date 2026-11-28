using System.Collections.Generic;

namespace TeachAI.Core
{
    /// <summary>
    /// 시범의 한 턴 기록. 게임이 결정적이라 들어간 칸의 상태·주변 위험 등은 Before + Move + 맵으로 다시 계산한다.
    /// </summary>
    public sealed class StepRecord
    {
        public readonly GameState Before;
        public readonly Dir Move;
        public readonly GameState After;
        public readonly Outcome Outcome;

        public StepRecord(GameState before, Dir move, GameState after, Outcome outcome)
        {
            Before = before; Move = move; After = after; Outcome = outcome;
        }

        /// <summary>이번 턴에 들어간 칸.</summary>
        public Pos Entered { get { return Before.Pos.Step(Move); } }
    }

    /// <summary>제출된 시범 (출구에 도착한 기록만). 학습 자료.</summary>
    public sealed class Demonstration
    {
        public readonly GridMap Map;
        public readonly IReadOnlyList<StepRecord> Steps;
        public readonly int TurnsUsed;

        public Demonstration(GridMap map, IReadOnlyList<StepRecord> steps, int turnsUsed)
        {
            Map = map; Steps = steps; TurnsUsed = turnsUsed;
        }
    }
}
