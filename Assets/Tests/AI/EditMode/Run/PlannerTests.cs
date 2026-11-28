using System.Collections.Generic;
using NUnit.Framework;

namespace TeachAI.Core.Tests.Run
{
    /// <summary>명세 docs/ai/04-test-run-and-diagnosis.md §3 — 상태 공간 최단 경로.</summary>
    public class PlannerTests
    {
        static List<Dir> PlanToExit(GridMap map, int maxStates = Planner.DefaultMaxStates)
        {
            return Planner.Find(GameState.Initial(map),
                (GameState s, Dir d, out GameState n) => TrueRules.Step(map, s, d, out n),
                s => s.Pos == map.Exit, maxStates);
        }

        [Test, Property("Spec", "PLAN-01")]
        public void Find_StartIsGoal_ReturnsEmpty()
        {
            var map = GridMap.Parse("S.E");

            var plan = Planner.Find(GameState.Initial(map),
                (GameState s, Dir d, out GameState n) => TrueRules.Step(map, s, d, out n),
                s => s.Pos == map.Start);

            Assert.That(plan, Is.Empty);
        }

        [Test, Property("Spec", "PLAN-02")]
        public void Find_Corridor_ReturnsShortestMoves()
        {
            var map = GridMap.Parse("S..E");

            Assert.That(PlanToExit(map), Is.EqualTo(new[] { Dir.Right, Dir.Right, Dir.Right }));
        }

        [Test, Property("Spec", "PLAN-03")]
        public void Find_Unreachable_ReturnsNull()
        {
            var map = GridMap.Parse("S.#E");

            Assert.That(PlanToExit(map), Is.Null);
        }

        [Test, Property("Spec", "PLAN-04")]
        public void Find_StateLimitExceeded_ReturnsNull()
        {
            var map = GridMap.Parse(
                "S.....",
                "......",
                "......",
                ".....E");

            Assert.That(PlanToExit(map, maxStates: 5), Is.Null);
            Assert.That(PlanToExit(map), Is.Not.Null);
        }

        [Test, Property("Spec", "PLAN-05")]
        public void Find_EqualLengthPaths_PrefersFixedDirectionOrder()
        {
            var map = GridMap.Parse(
                ".E",
                "S.");

            Assert.That(PlanToExit(map), Is.EqualTo(new[] { Dir.Up, Dir.Right }));
        }

        [Test, Property("Spec", "PLAN-06")]
        public void Find_SpikeNeedsTiming_IncludesBackAndForthAndSurvives()
        {
            // 가시는 이동 뒤 T%3==2 일 때만 내려가 있다. 시작(T=0)에서 바로 밟으면 T=1 → 죽음.
            // 위아래 왕복으로 시간을 맞춰 T=4 에 시작 칸에서 밟아야 한다 (T=5 내려감).
            var map = GridMap.Parse(
                ".##",
                "SxE");

            var plan = PlanToExit(map);

            Assert.That(plan, Is.EqualTo(new[] { Dir.Up, Dir.Down, Dir.Up, Dir.Down, Dir.Right, Dir.Right }));
            var s = GameState.Initial(map);
            foreach (var d in plan)
                Assert.That(TrueRules.Step(map, s, d, out s), Is.EqualTo(Outcome.Moved));
            Assert.That(s.Pos, Is.EqualTo(map.Exit));
        }
    }
}
