using NUnit.Framework;

namespace TeachAI.Core.Tests.Learning
{
    /// <summary>명세 docs/ai/03-learning.md §2 — 오브젝트 사전과 정답 사전.</summary>
    public class KnowledgeTests
    {
        [Test, Property("Spec", "LEARN-16")]
        public void Truth_MatchesSpecTable()
        {
            var truth = KnowledgeBook.Truth();

            Assert.That(truth.Get(CellType.Lever), Is.EqualTo(Knowledge.Used(Condition.None, toggles: true)));
            Assert.That(truth.Get(CellType.Door), Is.EqualTo(Knowledge.Used(Condition.None)));
            Assert.That(truth.Get(CellType.Laser), Is.EqualTo(Knowledge.DeadlyLaser));
            Assert.That(truth.Get(CellType.Spike), Is.EqualTo(Knowledge.Used(Condition.None)));
            Assert.That(truth.Get(CellType.OneWay),
                Is.EqualTo(Knowledge.Used(Condition.None, allowed: Relative.Forward | Relative.Side)));
        }

        [Test]
        public void Get_MissingKind_Unknown()
        {
            Assert.That(new KnowledgeBook().Get(CellType.Spike), Is.EqualTo(Knowledge.Unknown));
            Assert.That(Knowledge.Unknown.Known, Is.False);
        }

        [Test]
        public void With_ReturnsNewBookAndLeavesOriginal()
        {
            var truth = KnowledgeBook.Truth();

            var changed = truth.WithUnknown(CellType.Spike);

            Assert.That(changed.Get(CellType.Spike), Is.EqualTo(Knowledge.Unknown));
            Assert.That(truth.Get(CellType.Spike), Is.EqualTo(Knowledge.Used(Condition.None)));
            Assert.That(changed.Get(CellType.Lever), Is.EqualTo(truth.Get(CellType.Lever)));
        }

        [Test]
        public void Knowledge_EqualityIsByValue()
        {
            Assert.That(Knowledge.Used(Condition.AnyLeverOn), Is.EqualTo(Knowledge.Used(Condition.AnyLeverOn)));
            Assert.That(Knowledge.Used(Condition.AnyLeverOn), Is.Not.EqualTo(Knowledge.Used(Condition.None)));
            Assert.That(Knowledge.Avoided, Is.Not.EqualTo(Knowledge.Unknown));
        }

        [Test]
        public void Relative_OfMoveAgainstArrow()
        {
            Assert.That(Relative.Of(Dir.Right, Dir.Right), Is.EqualTo(Relative.Forward));
            Assert.That(Relative.Of(Dir.Up, Dir.Right), Is.EqualTo(Relative.Side));
            Assert.That(Relative.Of(Dir.Down, Dir.Right), Is.EqualTo(Relative.Side));
            Assert.That(Relative.Of(Dir.Left, Dir.Right), Is.EqualTo(Relative.Backward));
        }

        [Test]
        public void Conditions_OfState_OnlyAnyLeverOn()
        {
            var p = new Pos(0, 0);

            Assert.That(Conditions.Of(new GameState(p, 0, 0, 0)), Is.EqualTo(Condition.None));
            Assert.That(Conditions.Of(new GameState(p, 0, 0, 4)), Is.EqualTo(Condition.AnyLeverOn));
            Assert.That(Conditions.Of(new GameState(p, 0, 7, 0)), Is.EqualTo(Condition.None), "조각은 조건이 아님");
        }
    }
}
