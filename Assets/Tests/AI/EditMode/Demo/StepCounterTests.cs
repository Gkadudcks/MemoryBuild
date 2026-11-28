using System;
using NUnit.Framework;

namespace TeachAI.Core.Tests.Demo
{
    /// <summary>명세 docs/ai/01-map-input-and-steps.md §4 — 기준 턴과 시범 최대 턴.</summary>
    public class StepCounterTests
    {
        [Test, Property("Spec", "STEP-01")]
        public void BaseTurns_Corridor_CountsMoves()
        {
            var map = GridMap.Parse("#####", "#S.E#", "#####");

            Assert.That(StepCounter.BaseTurns(map), Is.EqualTo(2));
        }

        [Test, Property("Spec", "STEP-02")]
        public void BaseTurns_ClosedDoorWithoutLever_TreatedAsFloor()
        {
            var map = GridMap.Parse("#S.A.E#");

            Assert.That(StepCounter.BaseTurns(map), Is.EqualTo(4));
        }

        [Test, Property("Spec", "STEP-02")]
        public void BaseTurns_HazardsOneWayAndLaserBody_TreatedAsFloor()
        {
            // 올라온 가시, 반대 방향 일방통행, 레이저 본체·빛줄기 모두 무시
            var map = GridMap.Parse("SxK<E");

            Assert.That(StepCounter.BaseTurns(map), Is.EqualTo(4));
        }

        [Test, Property("Spec", "STEP-02")]
        public void BaseTurns_FragmentsIgnored_ExitOpen()
        {
            var map = GridMap.Parse("*SE");

            Assert.That(StepCounter.BaseTurns(map), Is.EqualTo(1));
        }

        [Test, Property("Spec", "STEP-03")]
        public void BaseTurns_Unreachable_MinusOne()
        {
            var map = GridMap.Parse("S#E");

            Assert.That(StepCounter.BaseTurns(map), Is.EqualTo(-1));
        }

        [Test, Property("Spec", "STEP-03")]
        public void MaxDemoTurns_Unreachable_Throws()
        {
            var map = GridMap.Parse("S#E");

            Assert.Throws<InvalidOperationException>(() => StepCounter.MaxDemoTurns(map));
        }

        [Test, Property("Spec", "STEP-04")]
        public void MaxDemoTurns_ThreeKinds_AddsEightPerKindPlusTen()
        {
            var map = GridMap.Parse("S.a.A.x...E"); // 기준 턴 10, 레버·문·가시

            Assert.That(StepCounter.MaxDemoTurns(map), Is.EqualTo(10 + 3 * 8 + 10));
        }

        [Test, Property("Spec", "STEP-05")]
        public void MaxDemoTurns_NoObjects_BasePlusTen()
        {
            var map = GridMap.Parse("S.....E");

            Assert.That(StepCounter.MaxDemoTurns(map), Is.EqualTo(16));
        }

        [Test, Property("Spec", "STEP-06")]
        public void MaxDemoTurns_SameKindRepeated_CountsOnce()
        {
            var map = GridMap.Parse("SxxxE");

            Assert.That(StepCounter.MaxDemoTurns(map), Is.EqualTo(4 + 8 + 10));
        }

        [Test, Property("Spec", "STEP-06")]
        public void ObjectKinds_IgnoresFragmentsAndCountsAllFiveKinds()
        {
            var map = GridMap.Parse("S*a.A.x.>.L.E");

            Assert.That(StepCounter.ObjectKinds(map), Is.EqualTo(5));
        }
    }
}
