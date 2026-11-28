using NUnit.Framework;

namespace TeachAI.Core.Tests.Learning
{
    /// <summary>명세 docs/ai/03-learning.md §2·§3 — 시범 → 오브젝트 사전 (레버·문·가시·일방통행·조건).</summary>
    public class LearnerTests
    {
        static Demonstration Demo(string[] rows, params Dir[] moves)
        {
            var r = new Recorder(GridMap.Parse(rows));
            foreach (var d in moves)
                Assert.That(r.Apply(d), Is.EqualTo(Outcome.Moved), "시범 이동이 막히거나 죽으면 안 됨: " + d);
            return r.Finish();
        }

        static Dir[] Rights(int n)
        {
            var a = new Dir[n];
            for (int i = 0; i < n; i++) a[i] = Dir.Right;
            return a;
        }

        [Test, Property("Spec", "LEARN-01")]
        public void Learn_LeverOpensDoor_LeverTogglesAndDoorUsedWithoutCondition()
        {
            var book = Learner.LearnKnowledge(Demo(new[] { "Sa.A.E" }, Rights(5)));

            Assert.That(book.Get(CellType.Lever), Is.EqualTo(Knowledge.Used(Condition.None, toggles: true)));
            Assert.That(book.Get(CellType.Door), Is.EqualTo(Knowledge.Used(Condition.None)),
                "문을 지날 땐 레버가 켜져 있었지만 문은 조건을 배우지 않는다");
        }

        [Test, Property("Spec", "LEARN-02")]
        public void Learn_LeverWithoutPairDoor_UsedButNotToggles()
        {
            var book = Learner.LearnKnowledge(Demo(new[] { "Sa.E" }, Rights(3)));

            Assert.That(book.Get(CellType.Lever), Is.EqualTo(Knowledge.Used(Condition.None, toggles: false)));
        }

        [Test, Property("Spec", "LEARN-03")]
        public void Learn_SpikeOnlyWhileLeverOn_LearnsLeverCondition()
        {
            // 레버를 켠 뒤 가시를 두 번 (둘 다 내려간 때) 밟는다
            var book = Learner.LearnKnowledge(Demo(new[] { "Sax..xE" }, Rights(6)));

            Assert.That(book.Get(CellType.Spike), Is.EqualTo(Knowledge.Used(Condition.AnyLeverOn)));
            Assert.That(book.Get(CellType.Lever).Condition, Is.EqualTo(Condition.None));
        }

        [Test, Property("Spec", "LEARN-03")]
        public void Learn_OneWayOnlyWhileLeverOn_LearnsLeverCondition()
        {
            var book = Learner.LearnKnowledge(Demo(new[] { "Sa>E" }, Rights(3)));

            Assert.That(book.Get(CellType.OneWay), Is.EqualTo(Knowledge.Used(Condition.AnyLeverOn, allowed: Relative.Forward)));
        }

        [Test, Property("Spec", "LEARN-04")]
        public void Learn_SpikeWithLeverOnAndOff_NoCondition()
        {
            // 가시(켜짐) → 레버 다시 밟아 끔 → 가시(꺼짐)
            var book = Learner.LearnKnowledge(Demo(new[] { "Saxa.xE" }, Rights(6)));

            Assert.That(book.Get(CellType.Spike), Is.EqualTo(Knowledge.Used(Condition.None)));
            Assert.That(book.Get(CellType.Lever).Condition, Is.EqualTo(Condition.None), "한 번은 꺼진 채, 한 번은 켜진 채 밟음");
        }

        [Test, Property("Spec", "LEARN-05")]
        public void Learn_OneWayPassedForward_AllowsForwardOnly()
        {
            var book = Learner.LearnKnowledge(Demo(new[] { "S>E" }, Rights(2)));

            Assert.That(book.Get(CellType.OneWay), Is.EqualTo(Knowledge.Used(Condition.None, allowed: Relative.Forward)));
        }

        [Test, Property("Spec", "LEARN-06")]
        public void Learn_OneWayPassedForwardAndSide_AllowsBoth()
        {
            var book = Learner.LearnKnowledge(Demo(new[]
            {
                "S>.E",
                "#..#",
            }, Dir.Right, Dir.Down, Dir.Up, Dir.Right, Dir.Right));

            Assert.That(book.Get(CellType.OneWay).Allowed, Is.EqualTo(Relative.Forward | Relative.Side));
        }

        [Test, Property("Spec", "LEARN-14")]
        public void Learn_NoObjectTouched_AllUnknown()
        {
            var book = Learner.LearnKnowledge(Demo(new[]
            {
                "S.E",
                "x##",
            }, Rights(2)));

            foreach (var t in CellTypes.Learnable)
                Assert.That(book.Get(t), Is.EqualTo(Knowledge.Unknown), CellTypes.Name(t));
        }

        [Test, Property("Spec", "LEARN-16")]
        public void Learn_TaughtLikeTruth_MatchesTruthForNonLaserKinds()
        {
            // 원칙 ①: 모든 행동을 레버가 꺼진 때·켜진 때 둘 다 보여 줘야 우연한 조건이 빠진다.
            // 일방통행 앞(꺼짐) → 아래로 나갔다 옆으로 들어가기 ×3 (꺼짐, 가시 시간 맞추기 겸)
            // → 가시(꺼짐, T8) → 레버 켬 → 가시(켜짐, T11) → 문 → 출구
            var demo = Demo(new[]
            {
                "S>xa.xA.E",
                "#.#######",
            }, Dir.Right, Dir.Down, Dir.Up, Dir.Down, Dir.Up, Dir.Down, Dir.Up,
               Dir.Right, Dir.Right, Dir.Right, Dir.Right, Dir.Right, Dir.Right, Dir.Right);

            var book = Learner.LearnKnowledge(demo);
            var truth = KnowledgeBook.Truth();

            foreach (var t in new[] { CellType.Lever, CellType.Door, CellType.Spike, CellType.OneWay })
                Assert.That(book.Get(t), Is.EqualTo(truth.Get(t)), CellTypes.Name(t));
        }
    }
}
