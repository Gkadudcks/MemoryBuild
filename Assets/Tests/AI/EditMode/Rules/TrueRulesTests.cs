using NUnit.Framework;

namespace TeachAI.Core.Tests.Rules
{
    /// <summary>명세 docs/ai/02-game-rules.md — 진짜 규칙의 한 턴 처리.</summary>
    public class TrueRulesTests
    {
        static (Outcome outcome, GameState next) Step(GridMap map, GameState s, Dir d)
        {
            var o = TrueRules.Step(map, s, d, out var next);
            return (o, next);
        }

        static GameState At(GridMap map, int t = 0, int fragments = 0, int levers = 0)
        {
            return new GameState(map.Start, t, fragments, levers);
        }

        [Test, Property("Spec", "RULE-01")]
        public void Step_IntoFloor_MovesAndAdvancesTime()
        {
            var map = GridMap.Parse("#####", "#S.E#", "#####");

            var (o, next) = Step(map, GameState.Initial(map), Dir.Right);

            Assert.That(o, Is.EqualTo(Outcome.Moved));
            Assert.That(next.Pos, Is.EqualTo(new Pos(2, 1)));
            Assert.That(next.T, Is.EqualTo(1));
        }

        [Test, Property("Spec", "RULE-02")]
        public void Step_IntoWallOrOutside_BlockedAndStateUnchanged()
        {
            var map = GridMap.Parse("S#E");
            var s = At(map, t: 5);

            var (intoWall, n1) = Step(map, s, Dir.Right);
            var (outside, n2) = Step(map, s, Dir.Left);

            Assert.That(intoWall, Is.EqualTo(Outcome.Blocked));
            Assert.That(n1, Is.EqualTo(s));
            Assert.That(outside, Is.EqualTo(Outcome.Blocked));
            Assert.That(n2, Is.EqualTo(s));
        }

        [Test, Property("Spec", "RULE-03")]
        public void Step_IntoLaserBody_Blocked()
        {
            var map = GridMap.Parse("SL.E");

            Assert.That(Step(map, GameState.Initial(map), Dir.Right).outcome, Is.EqualTo(Outcome.Blocked));
        }

        [Test, Property("Spec", "RULE-04")]
        public void Step_IntoClosedDoor_Blocked()
        {
            var map = GridMap.Parse("SA.aE");

            Assert.That(Step(map, GameState.Initial(map), Dir.Right).outcome, Is.EqualTo(Outcome.Blocked));
        }

        [Test, Property("Spec", "RULE-05")]
        public void Step_IntoDoorWithPairLeverOn_Moves()
        {
            var map = GridMap.Parse("SA.aE");

            Assert.That(Step(map, At(map, levers: 1), Dir.Right).outcome, Is.EqualTo(Outcome.Moved));
        }

        [Test, Property("Spec", "RULE-05")]
        public void Step_IntoDoorWithOtherPairOn_Blocked()
        {
            var map = GridMap.Parse("SA.aE");

            Assert.That(Step(map, At(map, levers: 2), Dir.Right).outcome, Is.EqualTo(Outcome.Blocked));
        }

        [Test, Property("Spec", "RULE-06")]
        public void Step_OntoLever_TogglesEachTime()
        {
            var map = GridMap.Parse("Sa.E");

            var (_, on) = Step(map, GameState.Initial(map), Dir.Right);
            var (_, back) = Step(map, on, Dir.Left);
            var (_, off) = Step(map, back, Dir.Right);

            Assert.That(on.LeverOn(0), Is.True);
            Assert.That(back.LeverOn(0), Is.True, "레버 칸에서 나가도 그대로");
            Assert.That(off.LeverOn(0), Is.False);
        }

        [Test, Property("Spec", "RULE-07")]
        public void Step_IntoOneWayAgainstArrow_Blocked()
        {
            var map = GridMap.Parse("S<E");

            Assert.That(Step(map, GameState.Initial(map), Dir.Right).outcome, Is.EqualTo(Outcome.Blocked));
        }

        [Test, Property("Spec", "RULE-08")]
        public void Step_IntoOneWayAlongArrow_Moves()
        {
            var map = GridMap.Parse("S>E");

            Assert.That(Step(map, GameState.Initial(map), Dir.Right).outcome, Is.EqualTo(Outcome.Moved));
        }

        [Test, Property("Spec", "RULE-09")]
        public void Step_IntoOneWayFromSide_Moves()
        {
            var map = GridMap.Parse(
                "#>E",
                "#S#");

            Assert.That(Step(map, GameState.Initial(map), Dir.Up).outcome, Is.EqualTo(Outcome.Moved));
        }

        [Test, Property("Spec", "RULE-10")]
        public void Step_IntoExitWithoutAllFragments_Blocked()
        {
            var map = GridMap.Parse("*SE");

            Assert.That(Step(map, GameState.Initial(map), Dir.Right).outcome, Is.EqualTo(Outcome.Blocked));
        }

        [Test, Property("Spec", "RULE-11")]
        public void Step_OntoFragment_CollectsAndOpensExit()
        {
            var map = GridMap.Parse("S*E");

            var (o1, withFragment) = Step(map, GameState.Initial(map), Dir.Right);
            var (o2, atExit) = Step(map, withFragment, Dir.Right);

            Assert.That(o1, Is.EqualTo(Outcome.Moved));
            Assert.That(withFragment.Fragments, Is.EqualTo(1));
            Assert.That(o2, Is.EqualTo(Outcome.Moved));
            Assert.That(TrueRules.Finished(map, atExit), Is.True);
        }

        [Test, Property("Spec", "RULE-01")]
        public void Finished_ExitWithNoFragmentsOnMap_OpenFromStart()
        {
            var map = GridMap.Parse("SE");

            var (o, next) = Step(map, GameState.Initial(map), Dir.Right);

            Assert.That(o, Is.EqualTo(Outcome.Moved));
            Assert.That(TrueRules.Finished(map, next), Is.True);
            Assert.That(TrueRules.Finished(map, GameState.Initial(map)), Is.False);
        }

        [Test, Property("Spec", "RULE-12")]
        public void Step_OntoSpikeThatWillBeDown_Moves()
        {
            var map = GridMap.Parse("SxE");

            Assert.That(Step(map, At(map, t: 1), Dir.Right).outcome, Is.EqualTo(Outcome.Moved));
        }

        [Test, Property("Spec", "RULE-13")]
        public void Step_OntoSpikeThatWillBeUp_Dies()
        {
            var map = GridMap.Parse("SxE");

            var (o, next) = Step(map, At(map, t: 0), Dir.Right);

            Assert.That(o, Is.EqualTo(Outcome.Died));
            Assert.That(next.Pos, Is.EqualTo(new Pos(1, 0)));
        }

        // 레이저 K(처음 위쪽)가 (1,1)에 있음. T 0~2 위 → (1,0)에 빛, T 9~11 왼쪽 → (0,1) 벽에 막힘.
        static readonly string[] LaserMap = { "S.E", "#K#" };

        [Test, Property("Spec", "RULE-19")]
        public void Step_IntoCellLitAfterTurnPasses_Dies()
        {
            var map = GridMap.Parse(LaserMap);

            var (o, _) = Step(map, At(map, t: 11), Dir.Right); // 이전 T=11 엔 빛 없음, 새 T=0 엔 빛

            Assert.That(o, Is.EqualTo(Outcome.Died));
        }

        [Test, Property("Spec", "RULE-20")]
        public void Step_IntoCellLitOnlyBeforeTurnPasses_Moves()
        {
            var map = GridMap.Parse(LaserMap);

            var (o, _) = Step(map, At(map, t: 2), Dir.Right); // 이전 T=2 엔 빛, 새 T=3 엔 오른쪽(벽)

            Assert.That(o, Is.EqualTo(Outcome.Moved));
        }
    }
}
