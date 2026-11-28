using System.Collections.Generic;

namespace TeachAI.Core
{
    public enum ValidationCode
    {
        // ⓪ 엔진 조건
        /// <summary>조각이 정확히 3개가 아님</summary>
        FragmentCount,
        /// <summary>레버가 3개보다 많음</summary>
        LeverLimit,
        /// <summary>레버·문 짝 번호가 0~2가 아님</summary>
        PairRange,
        /// <summary>같은 짝 번호의 레버가 없는 문</summary>
        DoorWithoutLever,
        /// <summary>시작·출구 칸에 오브젝트가 있음</summary>
        NoObjectSpot,

        // ① 풀 수 있는가
        /// <summary>정답 규칙으로 조각을 모아 출구에 갈 수 없음</summary>
        Unsolvable,
        /// <summary>시작에서 갈 수 있지만 거기서는 출구에 갈 수 없는 상태가 있음 (돌아올 길이 막힘)</summary>
        TrapState,
        /// <summary>정답 사전을 가진 AI가 실패함</summary>
        TruthAgentFails,

        // ② 빠뜨리면 실패하는가
        /// <summary>그 종류를 모르는 AI도 성공함 (운 좋게 통과)</summary>
        LuckyPass,
    }

    public sealed class ValidationError
    {
        public readonly ValidationCode Code;
        public readonly string Message;
        public readonly Pos? Pos;
        /// <summary>LuckyPass: 모르게 했는데도 성공한 종류.</summary>
        public readonly CellType? Kind;

        public ValidationError(ValidationCode code, string message, Pos? pos = null, CellType? kind = null)
        {
            Code = code; Message = message; Pos = pos; Kind = kind;
        }

        public override string ToString() { return Code + ": " + Message; }
    }

    public sealed class ValidationResult
    {
        public readonly IReadOnlyList<ValidationError> Errors;
        /// <summary>정답 규칙 + 맵 전체를 알 때 최단 턴 (난이도 참고용). 계산하지 못했으면 -1.</summary>
        public readonly int SolveTurns;

        public ValidationResult(IReadOnlyList<ValidationError> errors, int solveTurns)
        {
            Errors = errors; SolveTurns = solveTurns;
        }

        public bool IsValid { get { return Errors.Count == 0; } }
    }
}
