using System;

namespace TeachAI.Core
{
    /// <summary>
    /// 행동의 조건으로 배울 수 있는 상황. 기준 문서: 조건으로 쓰는 상황은 "레버가 하나라도 켜져 있음" 하나뿐.
    /// 행동할 때마다 매번 켜져 있던 것이 그 행동의 조건이 된다.
    /// </summary>
    [Flags]
    public enum Condition
    {
        None = 0,
        AnyLeverOn = 1,
    }

    public static class Conditions
    {
        /// <summary>교집합을 시작할 때 쓰는 "모든 조건이 켜짐".</summary>
        public const Condition All = Condition.AnyLeverOn;

        public static Condition Of(GameState s) { return s.Levers != 0 ? Condition.AnyLeverOn : Condition.None; }

        /// <summary>상태 s가 조건 c를 만족하는지.</summary>
        public static bool Holds(Condition c, GameState s) { return (Of(s) & c) == c; }
    }
}
