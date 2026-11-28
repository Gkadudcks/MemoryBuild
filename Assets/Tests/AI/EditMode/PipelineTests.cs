using NUnit.Framework;

namespace TeachAI.Core.Tests
{
    /// <summary>
    /// 종단 흐름: 사용자 맵에서 시범 → 학습 → 테스트 맵 검사 → 시험 → (실패 시) 진단.
    /// 사용자 맵과 테스트 맵은 벽이 같고 오브젝트만 다르다 (사용자 맵엔 조각 없음).
    /// </summary>
    public class PipelineTests
    {
        static readonly string[] TestMap =
        {
            ".###########",
            "S*.x...A*.*E",
            "#####a######",
        };

        static Demonstration Teach(string[] userMap, params Dir[] moves)
        {
            var r = new Recorder(GridMap.Parse(userMap));
            foreach (var d in moves)
                Assert.That(r.Apply(d), Is.EqualTo(Outcome.Moved), "시범 이동: " + d);
            return r.Finish();
        }

        [Test]
        public void Pipeline_TaughtEveryObject_PassesTest()
        {
            // 가시(시간 맞춰 밟기) → 레버 켜기 → 문 지나기 → 출구
            var demo = Teach(new[]
            {
                ".###########",
                "S..x...A...E",
                "#####a######",
            }, Dir.Up, Dir.Down, Dir.Right, Dir.Right, Dir.Right, Dir.Right, Dir.Right,
               Dir.Down, Dir.Up, Dir.Right, Dir.Right, Dir.Right, Dir.Right, Dir.Right, Dir.Right);
            var learned = Learner.LearnKnowledge(demo);
            var test = GridMap.Parse(TestMap);

            Assert.That(MapValidator.Validate(test).IsValid, Is.True);
            var run = Agent.Run(test, learned);

            Assert.That(run.Kind, Is.EqualTo(RunKind.Success), run.Message);
        }

        [Test]
        public void Pipeline_SpikeNotTaught_FailsAndDiagnosesSpike()
        {
            // 사용자가 가시를 놓지 않고 레버·문만 가르침
            var demo = Teach(new[]
            {
                ".###########",
                "S......A...E",
                "#####a######",
            }, Dir.Right, Dir.Right, Dir.Right, Dir.Right, Dir.Right,
               Dir.Down, Dir.Up, Dir.Right, Dir.Right, Dir.Right, Dir.Right, Dir.Right, Dir.Right);
            var learned = Learner.LearnKnowledge(demo);
            var test = GridMap.Parse(TestMap);

            var run = Agent.Run(test, learned);
            var diagnosis = Diagnoser.Diagnose(test, learned);

            Assert.That(run.Kind, Is.EqualTo(RunKind.Died));
            Assert.That(run.FailCell, Is.EqualTo(CellType.Spike));
            Assert.That(diagnosis.Culprits, Is.EqualTo(new[] { CellType.Spike }));
        }
    }
}
