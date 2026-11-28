using NUnit.Framework;

namespace TeachAI.Core.Tests.Run
{
    /// <summary>명세 docs/ai/04-test-run-and-diagnosis.md §2 — AI가 믿는 규칙.</summary>
    public class BeliefRulesTests
    {
        static Outcome Step(GridMap map, KnowledgeBook book, GameState s, Dir d, out GameState next, bool allSeen = true)
        {
            return new BeliefRules(book).Step(new MapView(map, allSeen), s, d, out next);
        }

        static GameState At(GridMap map, int t = 0, int levers = 0)
        {
            return new GameState(map.Start, t, 0, levers);
        }

        static KnowledgeBook Only(CellType t, Knowledge k) { return new KnowledgeBook().With(t, k); }

        [Test, Property("Spec", "BEL-01")]
        public void UnknownSpike_RaisedSpikeTreatedAsFloor()
        {
            var map = GridMap.Parse("SxE");

            Assert.That(Step(map, new KnowledgeBook(), At(map, t: 0), Dir.Right, out _), Is.EqualTo(Outcome.Moved));
        }

        [Test, Property("Spec", "BEL-01")]
        public void UnknownDoor_ClosedDoorTreatedAsFloor()
        {
            var map = GridMap.Parse("SAE");

            Assert.That(Step(map, new KnowledgeBook(), At(map), Dir.Right, out _), Is.EqualTo(Outcome.Moved));
        }

        [Test, Property("Spec", "BEL-02")]
        public void AvoidedSpike_Blocked()
        {
            var map = GridMap.Parse("SxE");

            Assert.That(Step(map, Only(CellType.Spike, Knowledge.Avoided), At(map, t: 1), Dir.Right, out _),
                Is.EqualTo(Outcome.Blocked));
        }

        [Test, Property("Spec", "BEL-03")]
        public void SpikeWithLeverCondition_BlockedWhenLeversOff_ElseByTiming()
        {
            var map = GridMap.Parse("SxE");
            var book = Only(CellType.Spike, Knowledge.Used(Condition.AnyLeverOn));

            Assert.That(Step(map, book, At(map, t: 1, levers: 0), Dir.Right, out _), Is.EqualTo(Outcome.Blocked));
            Assert.That(Step(map, book, At(map, t: 1, levers: 1), Dir.Right, out _), Is.EqualTo(Outcome.Moved));
            Assert.That(Step(map, book, At(map, t: 0, levers: 1), Dir.Right, out _), Is.EqualTo(Outcome.Died));
        }

        [Test, Property("Spec", "BEL-04")]
        public void UnknownLever_DoesNotToggle()
        {
            var map = GridMap.Parse("SaAE");

            Step(map, new KnowledgeBook(), At(map), Dir.Right, out var next);

            Assert.That(next.Levers, Is.EqualTo(0));
        }

        [Test, Property("Spec", "BEL-04")]
        public void KnownLever_TogglesOnlyIfLearnedToggles()
        {
            var map = GridMap.Parse("SaAE");

            Step(map, Only(CellType.Lever, Knowledge.Used(Condition.None, toggles: true)), At(map), Dir.Right, out var toggled);
            Step(map, Only(CellType.Lever, Knowledge.Used(Condition.None, toggles: false)), At(map), Dir.Right, out var plain);

            Assert.That(toggled.Levers, Is.EqualTo(1));
            Assert.That(plain.Levers, Is.EqualTo(0));
        }

        [Test, Property("Spec", "BEL-04")]
        public void KnownDoor_PassableOnlyWhenPairLeverOn()
        {
            var map = GridMap.Parse("SAE");
            var book = Only(CellType.Door, Knowledge.Used(Condition.None));

            Assert.That(Step(map, book, At(map, levers: 0), Dir.Right, out _), Is.EqualTo(Outcome.Blocked));
            Assert.That(Step(map, book, At(map, levers: 1), Dir.Right, out _), Is.EqualTo(Outcome.Moved));
        }

        [Test, Property("Spec", "BEL-05")]
        public void OneWayLearnedForwardOnly_SideEntryBlocked()
        {
            var map = GridMap.Parse(
                "#>E",
                "S.#");
            var book = Only(CellType.OneWay, Knowledge.Used(Condition.None, allowed: Relative.Forward));
            var below = new GameState(new Pos(1, 1), 0, 0, 0);

            Assert.That(Step(map, book, below, Dir.Up, out _), Is.EqualTo(Outcome.Blocked));
        }

        [Test, Property("Spec", "BEL-05")]
        public void OneWayLearnedForward_ForwardEntryMoves()
        {
            var map = GridMap.Parse("S>E");
            var book = Only(CellType.OneWay, Knowledge.Used(Condition.None, allowed: Relative.Forward));

            Assert.That(Step(map, book, At(map), Dir.Right, out _), Is.EqualTo(Outcome.Moved));
        }

        [Test, Property("Spec", "BEL-06")]
        public void DeadlyLaserNotYetSeen_BeamIgnored()
        {
            // 레이저 K(1,1) 처음 위쪽 → T1 에 (1,0) 빛. 아직 아무것도 안 봄.
            var map = GridMap.Parse(
                "S.E",
                "#K#");
            var book = Only(CellType.Laser, Knowledge.DeadlyLaser);

            Assert.That(Step(map, book, At(map), Dir.Right, out _, allSeen: false), Is.EqualTo(Outcome.Moved));
            Assert.That(Step(map, book, At(map), Dir.Right, out _, allSeen: true), Is.EqualTo(Outcome.Died));
        }

        [Test, Property("Spec", "BEL-06")]
        public void UnknownLaser_BeamIgnoredEvenIfSeen()
        {
            var map = GridMap.Parse(
                "S.E",
                "#K#");

            Assert.That(Step(map, new KnowledgeBook(), At(map), Dir.Right, out _), Is.EqualTo(Outcome.Moved));
        }

        [Test, Property("Spec", "BEL-07")]
        public void TruthBookWithFullView_MatchesTrueRulesEverywhere()
        {
            var map = GridMap.Parse(
                "S.a.A.*.b",
                ".#.x.>.B.",
                ".<.^.v.K.",
                "*.L.x.*.E");
            var view = new MapView(map, allSeen: true);
            var belief = new BeliefRules(KnowledgeBook.Truth());
            int compared = 0;

            foreach (var p in map.AllPositions())
            {
                if (map[p].Type == CellType.Wall || map[p].Type == CellType.Laser) continue;
                for (int t = 0; t < GameState.Cycle; t++)
                    for (int frags = 0; frags <= map.AllFragmentsMask; frags++)
                        for (int levers = 0; levers < 4; levers++)
                            foreach (var d in Dirs.All)
                            {
                                var s = new GameState(p, t, frags, levers);
                                var expected = TrueRules.Step(map, s, d, out var expectedNext);
                                var actual = belief.Step(view, s, d, out var actualNext);
                                Assert.That(actual, Is.EqualTo(expected), s + " " + d);
                                Assert.That(actualNext, Is.EqualTo(expectedNext), s + " " + d);
                                compared++;
                            }
            }
            Assert.That(compared, Is.GreaterThan(10000));
        }
    }
}
