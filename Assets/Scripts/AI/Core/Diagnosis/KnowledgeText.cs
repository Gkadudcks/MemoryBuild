using System.Collections.Generic;

namespace TeachAI.Core
{
    /// <summary>진단·규칙 화면에 보여 줄 "배운 것 / 실제" 문구.</summary>
    public static class KnowledgeText
    {
        public static string Describe(CellType t, Knowledge k)
        {
            if (!k.Known) return "모름 (바닥처럼 다룸)";
            if (k.Avoid) return "피함 (벽처럼 다룸)";
            return Action(t, k) + ConditionText(k.Condition);
        }

        private static string Action(CellType t, Knowledge k)
        {
            switch (t)
            {
                case CellType.Lever: return k.Toggles ? "밟으면 짝 문이 바뀜" : "밟아도 아무 일 없음";
                case CellType.Door: return "열린 문은 지나감";
                case CellType.Laser: return k.Deadly ? "빛줄기는 위험함" : "모름 (바닥처럼 다룸)";
                case CellType.Spike: return "내려간 가시만 밟음";
                case CellType.OneWay: return Directions(k.Allowed) + "으로만 지나감";
                default: return CellTypes.Name(t);
            }
        }

        private static string Directions(int allowed)
        {
            var parts = new List<string>();
            if ((allowed & Relative.Forward) != 0) parts.Add("화살표 방향");
            if ((allowed & Relative.Side) != 0) parts.Add("옆");
            if ((allowed & Relative.Backward) != 0) parts.Add("화살표 반대");
            return string.Join("·", parts);
        }

        private static string ConditionText(Condition c)
        {
            return (c & Condition.AnyLeverOn) != 0 ? " (레버가 켜져 있을 때만)" : "";
        }
    }
}
