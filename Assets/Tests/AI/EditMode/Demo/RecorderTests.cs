using System;
using NUnit.Framework;

namespace TeachAI.Core.Tests.Demo
{
    /// <summary>명세 docs/ai/03-learning.md §1 — 가르치는 단계 시범 기록.</summary>
    public class RecorderTests
    {
        static void Repeat(Recorder r, int times, params Dir[] moves)
        {
            for (int i = 0; i < times; i++)
                foreach (var d in moves) r.Apply(d);
        }

        [Test, Property("Spec", "DEMO-01")]
        public void Apply_IntoWall_BlockedAndNothingRecorded()
        {
            var r = new Recorder(GridMap.Parse("S.E"));

            var o = r.Apply(Dir.Up);

            Assert.That(o, Is.EqualTo(Outcome.Blocked));
            Assert.That(r.Steps, Is.Empty);
            Assert.That(r.TurnsUsed, Is.EqualTo(0));
            Assert.That(r.State, Is.EqualTo(GameState.Initial(r.Map)));
        }

        [Test, Property("Spec", "DEMO-01")]
        public void Apply_Move_RecordsBeforeMoveAfterOutcome()
        {
            var r = new Recorder(GridMap.Parse("S.E"));
            var before = r.State;

            r.Apply(Dir.Right);

            Assert.That(r.Steps.Count, Is.EqualTo(1));
            var step = r.Steps[0];
            Assert.That(step.Before, Is.EqualTo(before));
            Assert.That(step.Move, Is.EqualTo(Dir.Right));
            Assert.That(step.After, Is.EqualTo(r.State));
            Assert.That(step.Outcome, Is.EqualTo(Outcome.Moved));
            Assert.That(r.TurnsUsed, Is.EqualTo(1));
        }

        [Test, Property("Spec", "DEMO-02")]
        public void Apply_OntoRaisedSpike_FailsWithHazard()
        {
            var r = new Recorder(GridMap.Parse("SxE"));

            var o = r.Apply(Dir.Right);

            Assert.That(o, Is.EqualTo(Outcome.Died));
            Assert.That(r.Failed, Is.True);
            Assert.That(r.FailReason, Is.EqualTo(DemoFailReason.Hazard));
            Assert.That(r.IsOver, Is.True);
            Assert.That(r.Steps.Count, Is.EqualTo(1));
        }

        [Test, Property("Spec", "DEMO-03")]
        public void Apply_UsesAllTurnsWithoutExit_FailsOutOfTurns()
        {
            var r = new Recorder(GridMap.Parse("S.E")); // 최대 턴 = 2 + 0 + 10 = 12
            Assert.That(r.MaxTurns, Is.EqualTo(12));

            Repeat(r, 5, Dir.Right, Dir.Left);
            r.Apply(Dir.Right);
            Assert.That(r.Failed, Is.False, "11턴째까지는 계속");

            r.Apply(Dir.Left);

            Assert.That(r.TurnsUsed, Is.EqualTo(12));
            Assert.That(r.Failed, Is.True);
            Assert.That(r.FailReason, Is.EqualTo(DemoFailReason.OutOfTurns));
        }

        [Test, Property("Spec", "DEMO-04")]
        public void Apply_ReachExitOnLastTurn_Succeeds()
        {
            var r = new Recorder(GridMap.Parse("S.E"));

            Repeat(r, 5, Dir.Right, Dir.Left);
            r.Apply(Dir.Right);
            r.Apply(Dir.Right);

            Assert.That(r.TurnsUsed, Is.EqualTo(12));
            Assert.That(r.ReachedExit, Is.True);
            Assert.That(r.Failed, Is.False);
            Assert.That(r.FailReason, Is.EqualTo(DemoFailReason.None));
        }

        [Test, Property("Spec", "DEMO-05")]
        public void Finish_BeforeExitOrAfterFailure_Throws()
        {
            var notDone = new Recorder(GridMap.Parse("S.E"));
            notDone.Apply(Dir.Right);
            var failed = new Recorder(GridMap.Parse("SxE"));
            failed.Apply(Dir.Right);

            Assert.Throws<InvalidOperationException>(() => notDone.Finish());
            Assert.Throws<InvalidOperationException>(() => failed.Finish());
        }

        [Test, Property("Spec", "DEMO-05")]
        public void Finish_AfterExit_ReturnsDemonstration()
        {
            var r = new Recorder(GridMap.Parse("S.E"));
            r.Apply(Dir.Right);
            r.Apply(Dir.Right);

            var demo = r.Finish();

            Assert.That(demo.Map, Is.SameAs(r.Map));
            Assert.That(demo.TurnsUsed, Is.EqualTo(2));
            Assert.That(demo.Steps.Count, Is.EqualTo(2));
            Assert.That(demo.Steps[1].After.Pos, Is.EqualTo(r.Map.Exit));
        }

        [Test, Property("Spec", "DEMO-06")]
        public void Reset_AfterFailure_StartsOverAndKeepsOnlyNewRecord()
        {
            // 바로 밟으면 죽고, 위아래 왕복으로 시간을 맞추면 지나갈 수 있는 맵 (PlannerTests PLAN-06 과 같음)
            var r = new Recorder(GridMap.Parse(
                ".##",
                "SxE"));
            r.Apply(Dir.Right);
            Assert.That(r.Failed, Is.True);

            r.Reset();

            Assert.That(r.State, Is.EqualTo(GameState.Initial(r.Map)));
            Assert.That(r.Steps, Is.Empty);
            Assert.That(r.TurnsUsed, Is.EqualTo(0));
            Assert.That(r.IsOver, Is.False);
            Assert.That(r.FailReason, Is.EqualTo(DemoFailReason.None));

            Repeat(r, 2, Dir.Up, Dir.Down);
            Repeat(r, 2, Dir.Right);
            var demo = r.Finish();
            Assert.That(demo.Steps.Count, Is.EqualTo(6));
            Assert.That(demo.Steps[0].Before, Is.EqualTo(GameState.Initial(r.Map)));
        }

        [Test, Property("Spec", "DEMO-06")]
        public void Finish_ThenReset_DemonstrationUnchanged()
        {
            var r = new Recorder(GridMap.Parse("S.E"));
            r.Apply(Dir.Right);
            r.Apply(Dir.Right);
            var demo = r.Finish();

            r.Reset();
            r.Apply(Dir.Right);

            Assert.That(demo.Steps.Count, Is.EqualTo(2));
            Assert.That(demo.TurnsUsed, Is.EqualTo(2));
        }

        [Test, Property("Spec", "DEMO-07")]
        public void Apply_AfterOver_BlockedAndRecordUnchanged()
        {
            var r = new Recorder(GridMap.Parse("SE."));
            r.Apply(Dir.Right);

            var o = r.Apply(Dir.Right);

            Assert.That(r.ReachedExit, Is.True);
            Assert.That(o, Is.EqualTo(Outcome.Blocked));
            Assert.That(r.Steps.Count, Is.EqualTo(1));
            Assert.That(r.TurnsUsed, Is.EqualTo(1));
        }

        [Test, Property("Spec", "DEMO-01")]
        public void Constructor_UnsolvableMap_Throws()
        {
            Assert.Throws<InvalidOperationException>(() => new Recorder(GridMap.Parse("S#E")));
        }
    }
}
