using System;

namespace TeachAI.Core
{
    /// <summary>
    /// 오브젝트 한 종류에 대해 인공지능이 아는 것 (불변 값).
    /// Known=false 면 "모름" → 평범한 바닥으로 다룬다 (원칙 ②).
    /// 명세: docs/ai/03-learning.md §2
    /// </summary>
    public sealed class Knowledge : IEquatable<Knowledge>
    {
        public readonly bool Known;
        /// <summary>피한다고 배움 → 벽처럼 다룸</summary>
        public readonly bool Avoid;
        /// <summary>들어가 본 적 있음</summary>
        public readonly bool Use;
        /// <summary>매번 켜져 있던 조건</summary>
        public readonly Condition Condition;
        /// <summary>레버: 밟으면 짝 문이 바뀐다</summary>
        public readonly bool Toggles;
        /// <summary>레이저: 빛줄기는 위험하다</summary>
        public readonly bool Deadly;
        /// <summary>일방통행: 들어가 본 방향 (Relative 비트)</summary>
        public readonly int Allowed;

        private Knowledge(bool known, bool avoid, bool use, Condition condition, bool toggles, bool deadly, int allowed)
        {
            Known = known; Avoid = avoid; Use = use; Condition = condition;
            Toggles = toggles; Deadly = deadly; Allowed = allowed;
        }

        public static readonly Knowledge Unknown = new Knowledge(false, false, false, Condition.None, false, false, 0);
        public static readonly Knowledge Avoided = new Knowledge(true, true, false, Condition.None, false, false, 0);
        public static readonly Knowledge DeadlyLaser = new Knowledge(true, false, false, Condition.None, false, true, 0);

        public static Knowledge Used(Condition condition, bool toggles = false, int allowed = 0)
        {
            return new Knowledge(true, false, true, condition, toggles, false, allowed);
        }

        public bool Equals(Knowledge o)
        {
            return o != null && Known == o.Known && Avoid == o.Avoid && Use == o.Use && Condition == o.Condition
                && Toggles == o.Toggles && Deadly == o.Deadly && Allowed == o.Allowed;
        }

        public override bool Equals(object obj) { return Equals(obj as Knowledge); }

        public override int GetHashCode()
        {
            int h = (Known ? 1 : 0) | (Avoid ? 2 : 0) | (Use ? 4 : 0) | (Toggles ? 8 : 0) | (Deadly ? 16 : 0);
            return h ^ ((int)Condition << 5) ^ (Allowed << 8);
        }

        public override string ToString()
        {
            if (!Known) return "Unknown";
            if (Avoid) return "Avoided";
            if (Deadly) return "DeadlyLaser";
            return "Used(" + Condition + (Toggles ? ", toggles" : "") + (Allowed != 0 ? ", allowed=" + Allowed : "") + ")";
        }
    }
}
