using NUnit.Framework;

namespace TeachAI.Core.Tests.Diagnostics
{
    /// <summary>명세 docs/ai/04-test-run-and-diagnosis.md §5 — 실패 진단.</summary>
    public class DiagnoserTests
    {
        // 가시를 지나야 하는 맵. 위 칸으로 왕복해 시간을 맞출 수 있어서 정답 사전이면 성공.
        static readonly string[] SpikeMap =
        {
            ".###",
            "Sx.E",
        };

        // 문을 지나야 하는 맵. 레버는 곧장 가는 길에서 벗어나 있음.
        static readonly string[] DoorMap =
        {
            "S.A.E",
            "#a###",
        };

        static KnowledgeBook Truth() { return KnowledgeBook.Truth(); }

        [Test, Property("Spec", "DIAG-01")]
        public void Diagnose_UnknownSpike_CulpritSpikeWithLearnedVsActual()
        {
            var map = GridMap.Parse(SpikeMap);
            var learned = Truth().WithUnknown(CellType.Spike);
            Assert.That(Agent.Run(map, learned).Kind, Is.EqualTo(RunKind.Died), "전제: 실패");
            Assert.That(Agent.Run(map, Truth()).Success, Is.True, "전제: 정답이면 성공");

            var d = Diagnoser.Diagnose(map, learned);

            Assert.That(d.Culprits, Is.EqualTo(new[] { CellType.Spike }));
            Assert.That(d.MultipleWrong, Is.False);
            Assert.That(d.Lines, Has.Count.EqualTo(1));
            Assert.That(d.Lines[0], Is.EqualTo("가시 ─ 배운 것: 모름 (바닥처럼 다룸)  |  실제: 내려간 가시만 밟음"));
        }

        [Test, Property("Spec", "DIAG-02")]
        public void Diagnose_SpikeLearnedWithLeverCondition_ShowsCondition()
        {
            var map = GridMap.Parse(SpikeMap);
            var learned = Truth().With(CellType.Spike, Knowledge.Used(Condition.AnyLeverOn));

            var d = Diagnoser.Diagnose(map, learned);

            Assert.That(d.Culprits, Is.EqualTo(new[] { CellType.Spike }));
            Assert.That(d.Lines[0], Does.Contain("배운 것: 내려간 가시만 밟음 (레버가 켜져 있을 때만)"));
        }

        [Test, Property("Spec", "DIAG-03")]
        public void Diagnose_DoorAndLeverBothWrong_OneFixIsNotEnough_ReportsMultiple()
        {
            var map = GridMap.Parse(DoorMap);
            var learned = Truth().WithUnknown(CellType.Door).WithUnknown(CellType.Lever);
            Assert.That(Agent.Run(map, learned.With(CellType.Door, Truth().Get(CellType.Door))).Success, Is.False, "전제: 문만 고쳐선 실패");
            Assert.That(Agent.Run(map, learned.With(CellType.Lever, Truth().Get(CellType.Lever))).Success, Is.False, "전제: 레버만 고쳐선 실패");

            var d = Diagnoser.Diagnose(map, learned);

            Assert.That(d.MultipleWrong, Is.True);
            Assert.That(d.Culprits, Is.EquivalentTo(new[] { CellType.Door, CellType.Lever }));
            Assert.That(d.Lines[0], Is.EqualTo("여러 오브젝트를 함께 잘못 배워서 실패했어요."));
            Assert.That(d.Lines, Has.Count.EqualTo(3));
        }

        [Test, Property("Spec", "DIAG-04")]
        public void Diagnose_WrongKindNotOnMap_Ignored()
        {
            var map = GridMap.Parse(SpikeMap);
            var learned = Truth().WithUnknown(CellType.Spike).WithUnknown(CellType.Laser).WithUnknown(CellType.Door);

            var d = Diagnoser.Diagnose(map, learned);

            Assert.That(d.Wrong, Is.EqualTo(new[] { CellType.Spike }));
            Assert.That(d.Culprits, Is.EqualTo(new[] { CellType.Spike }));
        }

        [Test, Property("Spec", "DIAG-05")]
        public void Diagnose_DoorTaughtByDemo_NotCountedAsWrong()
        {
            // 시범: 레버를 밟고 문을 지남 → 문은 조건 없이 배움 (레버가 켜져 있었어도)
            var r = new Recorder(GridMap.Parse("Sa.A.E"));
            for (int i = 0; i < 5; i++) r.Apply(Dir.Right);
            var learned = Learner.LearnKnowledge(r.Finish());
            // 테스트 맵: 레버·문·가시. 가시는 안 가르침.
            var map = GridMap.Parse(
                "Sa.Ax.E",
                "###.###");
            Assert.That(Agent.Run(map, learned).Success, Is.False, "전제: 가시 때문에 실패");

            var d = Diagnoser.Diagnose(map, learned);

            Assert.That(d.Wrong, Is.EqualTo(new[] { CellType.Spike }));
            Assert.That(d.Culprits, Is.EqualTo(new[] { CellType.Spike }));
        }

        [Test, Property("Spec", "DIAG-01")]
        public void Diagnose_WithHabits_KeepsHabitsAndFindsSameCulprit()
        {
            var map = GridMap.Parse(SpikeMap);
            var book = Truth().WithUnknown(CellType.Spike);
            var habits = HabitProfile.Empty.With(HabitItem.WallFollow, true).With(HabitItem.WallFollow, true);

            var plain = Diagnoser.Diagnose(map, book);
            var withHabits = Diagnoser.Diagnose(map, new LearnedModel(book, habits));
            var empty = Diagnoser.Diagnose(map, new LearnedModel(book, HabitProfile.Empty));

            Assert.That(withHabits.Culprits, Is.EqualTo(new[] { CellType.Spike }));
            Assert.That(empty.Lines, Is.EqualTo(plain.Lines));
        }

        [Test]
        public void Diagnose_NoFixHelps_ReportsNotFound()
        {
            // 출구로 갈 수 없는 맵: 무엇을 고쳐도 실패
            var map = GridMap.Parse("Sx#E");
            var learned = Truth().WithUnknown(CellType.Spike);

            var d = Diagnoser.Diagnose(map, learned);

            Assert.That(d.Culprits, Is.Empty);
            Assert.That(d.Lines, Is.EqualTo(new[] { "원인을 찾지 못했어요 (맵을 풀 수 없거나 검사 오류)." }));
        }
    }
}
