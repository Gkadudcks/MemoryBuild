using NUnit.Framework;

namespace TeachAI.Core.Tests.Diagnostics
{
    /// <summary>진단·규칙 화면에 보여 줄 "배운 것" 문구.</summary>
    public class KnowledgeTextTests
    {
        [TestCase(CellType.Lever, "밟으면 짝 문이 바뀜")]
        [TestCase(CellType.Door, "열린 문은 지나감")]
        [TestCase(CellType.Laser, "빛줄기는 위험함")]
        [TestCase(CellType.Spike, "내려간 가시만 밟음")]
        [TestCase(CellType.OneWay, "화살표 방향·옆으로만 지나감")]
        public void Describe_Truth(CellType t, string expected)
        {
            Assert.That(KnowledgeText.Describe(t, KnowledgeBook.Truth().Get(t)), Is.EqualTo(expected));
        }

        [Test]
        public void Describe_UnknownAndAvoided()
        {
            Assert.That(KnowledgeText.Describe(CellType.Spike, Knowledge.Unknown), Is.EqualTo("모름 (바닥처럼 다룸)"));
            Assert.That(KnowledgeText.Describe(CellType.Door, Knowledge.Avoided), Is.EqualTo("피함 (벽처럼 다룸)"));
        }

        [Test]
        public void Describe_LeverWithoutToggle()
        {
            Assert.That(KnowledgeText.Describe(CellType.Lever, Knowledge.Used(Condition.None)), Is.EqualTo("밟아도 아무 일 없음"));
        }

        [Test]
        public void Describe_ConditionAndForwardOnly()
        {
            var k = Knowledge.Used(Condition.AnyLeverOn, allowed: Relative.Forward);

            Assert.That(KnowledgeText.Describe(CellType.OneWay, k), Is.EqualTo("화살표 방향으로만 지나감 (레버가 켜져 있을 때만)"));
        }
    }
}
