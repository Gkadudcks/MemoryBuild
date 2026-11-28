using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace TeachAI.Core.Tests.Run
{
    /// <summary>명세 docs/ai/04-test-run-and-diagnosis.md §4 — 시험 주행 (습관 없음).</summary>
    public class AgentTests
    {
        // 시야 5×5 로는 한 번에 다 안 보이는 맵. 조각 3개.
        static readonly string[] Maze =
        {
            "S.......*",
            ".#####.#.",
            "*.....#..",
            ".###.#.#.",
            "...*....E",
        };

        static KnowledgeBook Truth() { return KnowledgeBook.Truth(); }

        [Test, Property("Spec", "RUN-01")]
        public void Run_NoObjectsThreeFragments_Succeeds()
        {
            var map = GridMap.Parse(Maze);

            var r = Agent.Run(map, Truth());

            Assert.That(r.Kind, Is.EqualTo(RunKind.Success), r.Message);
            Assert.That(r.Success, Is.True);
            Assert.That(r.Trail[r.Trail.Count - 1], Is.EqualTo(map.Exit));
            Assert.That(r.Turns, Is.EqualTo(r.Trail.Count - 1));
        }

        [Test, Property("Spec", "RUN-01")]
        public void Run_TrailIsConnectedMoves()
        {
            var map = GridMap.Parse(Maze);

            var r = Agent.Run(map, Truth());

            for (int i = 1; i < r.Trail.Count; i++)
            {
                var a = r.Trail[i - 1];
                var b = r.Trail[i];
                Assert.That(System.Math.Abs(a.X - b.X) + System.Math.Abs(a.Y - b.Y), Is.EqualTo(1), "칸 " + i);
            }
        }

        [Test, Property("Spec", "RUN-02")]
        public void Run_UnknownSpikeOnPath_DiesOnSpike()
        {
            var map = GridMap.Parse("Sx.E");

            var r = Agent.Run(map, Truth().WithUnknown(CellType.Spike));

            Assert.That(r.Kind, Is.EqualTo(RunKind.Died));
            Assert.That(r.FailCell, Is.EqualTo(CellType.Spike));
            Assert.That(r.FailPos, Is.EqualTo(new Pos(1, 0)));
        }

        [Test, Property("Spec", "RUN-02")]
        public void Run_KnownSpike_WaitsByMovingAndSucceeds()
        {
            var map = GridMap.Parse(
                ".##",
                "SxE");

            var r = Agent.Run(map, Truth());

            Assert.That(r.Kind, Is.EqualTo(RunKind.Success), r.Message);
        }

        [Test, Property("Spec", "RUN-03")]
        public void Run_UnknownClosedDoor_BlockedImmediately()
        {
            var map = GridMap.Parse("SA.E");

            var r = Agent.Run(map, Truth().WithUnknown(CellType.Door));

            Assert.That(r.Kind, Is.EqualTo(RunKind.Blocked));
            Assert.That(r.FailCell, Is.EqualTo(CellType.Door));
            Assert.That(r.FailPos, Is.EqualTo(new Pos(1, 0)));
            Assert.That(r.Turns, Is.EqualTo(0), "막히면 턴이 지나지 않음");
        }

        [Test, Property("Spec", "RUN-04")]
        public void Run_OneWayLearnedForwardOnly_NeedsSideEntry_StuckNoPlan()
        {
            var map = GridMap.Parse(
                "S.#",
                "#>E");
            var book = Truth().With(CellType.OneWay, Knowledge.Used(Condition.None, allowed: Relative.Forward));

            var r = Agent.Run(map, book);

            Assert.That(r.Kind, Is.EqualTo(RunKind.Stuck));
            Assert.That(r.StuckReason, Is.EqualTo(StuckReason.NoPlan));
        }

        [Test, Property("Spec", "RUN-05")]
        public void Run_UnknownLaserBeamOnPath_DiesOnLaser()
        {
            // K(1,1) 처음 위쪽 → T1 에 (1,0) 빛
            var map = GridMap.Parse(
                "S.E",
                "#K#");

            var r = Agent.Run(map, Truth().WithUnknown(CellType.Laser));

            Assert.That(r.Kind, Is.EqualTo(RunKind.Died));
            Assert.That(r.FailCell, Is.EqualTo(CellType.Laser));
        }

        [Test, Property("Spec", "RUN-05")]
        public void Run_DownSpikeHitByBeam_FailCellIsLaser()
        {
            // (1,0) 가시는 T2 에 내려가 있지만 그때 레이저 빛이 닿음
            var map = GridMap.Parse(
                ".x.E",
                "SK##");

            var r = Agent.Run(map, Truth().WithUnknown(CellType.Laser).WithUnknown(CellType.Spike));

            Assert.That(r.Kind, Is.EqualTo(RunKind.Died));
            Assert.That(r.FailPos, Is.EqualTo(new Pos(1, 0)));
            Assert.That(r.FailCell, Is.EqualTo(CellType.Laser), "가시는 내려가 있었으므로 원인은 레이저");
        }

        [Test, Property("Spec", "RUN-06")]
        public void Run_SameSituationRepeats_StuckRepeated()
        {
            // 안전장치 확인: 일부러 왕복만 하는 계획 → 12턴 뒤 (위치, 시간, 본 칸 수)가 반복
            var map = GridMap.Parse("S..E");
            int calls = 0;
            Agent.PlanChooser shuttle = (m, v, step, cur, book) =>
                new List<Dir> { calls++ % 2 == 0 ? Dir.Right : Dir.Left };

            var r = Agent.Run(map, Truth(), shuttle, Agent.DefaultSafetyLimit);

            Assert.That(r.Kind, Is.EqualTo(RunKind.Stuck));
            Assert.That(r.StuckReason, Is.EqualTo(StuckReason.Repeated));
            Assert.That(r.Turns, Is.EqualTo(GameState.Cycle));
        }

        [Test, Property("Spec", "RUN-06")]
        public void Run_SafetyLimitReached_StuckSafetyLimit()
        {
            var map = GridMap.Parse(Maze);

            var r = Agent.Run(map, Truth(), null, safetyLimit: 3);

            Assert.That(r.Kind, Is.EqualTo(RunKind.Stuck));
            Assert.That(r.StuckReason, Is.EqualTo(StuckReason.SafetyLimit));
            Assert.That(r.Turns, Is.EqualTo(3));
        }

        [Test, Property("Spec", "RUN-07")]
        public void Run_SameInputTwice_SameResult()
        {
            var map = GridMap.Parse(Maze);

            var a = Agent.Run(map, Truth());
            var b = Agent.Run(map, Truth());

            Assert.That(b.Kind, Is.EqualTo(a.Kind));
            Assert.That(b.Turns, Is.EqualTo(a.Turns));
            Assert.That(b.Trail, Is.EqualTo(a.Trail));
        }

        [Test, Property("Spec", "RUN-08")]
        public void Run_ExitNearStart_CollectsAllFragmentsFirst()
        {
            var map = GridMap.Parse(
                "SE.......",
                "........*",
                "*........",
                "....*....");

            var r = Agent.Run(map, Truth());

            Assert.That(r.Kind, Is.EqualTo(RunKind.Success), r.Message);
            Assert.That(r.Trail.Take(r.Trail.Count - 1), Has.No.Member(map.Exit), "출구는 마지막에만");
            foreach (var f in map.Fragments) Assert.That(r.Trail, Does.Contain(f));
        }

        [Test, Property("Spec", "RUN-08")]
        public void Run_LeverOpensDoorToFragment_Succeeds()
        {
            var map = GridMap.Parse(
                "S.a....",
                "######A",
                "E*.*.*.");

            var r = Agent.Run(map, Truth());

            Assert.That(r.Kind, Is.EqualTo(RunKind.Success), r.Message);
        }
    }
}
