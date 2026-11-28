using System.Collections.Generic;

namespace TeachAI.Core
{
    /// <summary>시험 주행 결과 종류. 기준 문서의 실패 종류: 위험에 맞음 / 막힘 / 갇힘.</summary>
    public enum RunKind { Success, Died, Blocked, Stuck }

    /// <summary>갇힘의 세부 사유.</summary>
    public enum StuckReason
    {
        None,
        /// <summary>같은 상황(위치, 상태, 턴 주기)이 본 칸 수도 그대로인 채 다시 나옴</summary>
        Repeated,
        /// <summary>배운 규칙으로는 더 갈 곳이 없음</summary>
        NoPlan,
        /// <summary>무한 반복을 막는 안전 한도에 걸림</summary>
        SafetyLimit,
    }

    public sealed class RunResult
    {
        public readonly RunKind Kind;
        public readonly StuckReason StuckReason;
        /// <summary>지나간 칸 (시작 칸 포함).</summary>
        public readonly IReadOnlyList<Pos> Trail;
        public readonly int Turns;
        /// <summary>실패한 칸 (막힘: 들어가려던 칸, 위험: 맞은 칸, 갇힘: 서 있던 칸). 성공이면 출구.</summary>
        public readonly Pos FailPos;
        public readonly CellType FailCell;
        public readonly string Message;

        public RunResult(RunKind kind, StuckReason stuckReason, IReadOnlyList<Pos> trail, int turns,
            Pos failPos, CellType failCell, string message)
        {
            Kind = kind; StuckReason = stuckReason; Trail = trail; Turns = turns;
            FailPos = failPos; FailCell = failCell; Message = message;
        }

        public bool Success { get { return Kind == RunKind.Success; } }

        public override string ToString() { return Kind + (StuckReason != StuckReason.None ? "/" + StuckReason : "") + " " + Message; }
    }
}
