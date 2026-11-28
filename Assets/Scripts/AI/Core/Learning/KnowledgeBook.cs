using System.Collections.Generic;

namespace TeachAI.Core
{
    /// <summary>오브젝트 사전 (불변). 학습기가 만들고, 인공지능은 이것만 보고 판단한다. 없는 종류는 모름.</summary>
    public sealed class KnowledgeBook
    {
        private readonly Dictionary<CellType, Knowledge> table;

        public KnowledgeBook() { table = new Dictionary<CellType, Knowledge>(); }

        private KnowledgeBook(Dictionary<CellType, Knowledge> table) { this.table = table; }

        public Knowledge Get(CellType t) { return table.TryGetValue(t, out var k) ? k : Knowledge.Unknown; }

        /// <summary>t 만 k 로 바꾼 새 사전.</summary>
        public KnowledgeBook With(CellType t, Knowledge k)
        {
            var copy = new Dictionary<CellType, Knowledge>(table) { [t] = k };
            return new KnowledgeBook(copy);
        }

        public KnowledgeBook WithUnknown(CellType t) { return With(t, Knowledge.Unknown); }

        /// <summary>정답 사전 = 진짜 규칙과 같은 내용. 진단과 맵 검사에서 쓴다.</summary>
        public static KnowledgeBook Truth()
        {
            return new KnowledgeBook()
                .With(CellType.Lever, Knowledge.Used(Condition.None, toggles: true))
                .With(CellType.Door, Knowledge.Used(Condition.None))
                .With(CellType.Laser, Knowledge.DeadlyLaser)
                .With(CellType.Spike, Knowledge.Used(Condition.None))
                .With(CellType.OneWay, Knowledge.Used(Condition.None, allowed: Relative.Forward | Relative.Side));
        }
    }
}
