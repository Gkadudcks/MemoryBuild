using System.Linq;
using NUnit.Framework;

namespace TeachAI.Core.Tests.Rules
{
    /// <summary>명세 docs/ai/02-game-rules.md — 움직임(기본 지식)과 상태.</summary>
    public class MotionTests
    {
        [Test, Property("Spec", "RULE-14")]
        public void SpikeUp_DownOnlyEveryThirdTurn()
        {
            var down = Enumerable.Range(0, GameState.Cycle).Where(t => !Motion.SpikeUp(t)).ToArray();

            Assert.That(down, Is.EqualTo(new[] { 2, 5, 8, 11 }));
        }

        [Test, Property("Spec", "RULE-15")]
        public void LaserDir_RotatesClockwiseEveryThreeTurns()
        {
            var dirs = Enumerable.Range(0, GameState.Cycle).Select(t => Motion.LaserDir((int)Dir.Up, t)).ToArray();

            Assert.That(dirs, Is.EqualTo(new[]
            {
                Dir.Up, Dir.Up, Dir.Up, Dir.Right, Dir.Right, Dir.Right,
                Dir.Down, Dir.Down, Dir.Down, Dir.Left, Dir.Left, Dir.Left,
            }));
        }

        static Pos[] BeamOf(GridMap map, int t = 0)
        {
            var laser = map.Lasers[0];
            return Motion.Beam(p => map[p], laser, map[laser].Param, t).ToArray();
        }

        [Test, Property("Spec", "RULE-16")]
        public void Beam_StopsAtWall()
        {
            var map = GridMap.Parse("SL..#E");

            Assert.That(BeamOf(map), Is.EqualTo(new[] { new Pos(2, 0), new Pos(3, 0) }));
        }

        [Test, Property("Spec", "RULE-17")]
        public void Beam_PassesDoorSpikeOneWay()
        {
            var map = GridMap.Parse("SLAx>#E");

            Assert.That(BeamOf(map), Is.EqualTo(new[] { new Pos(2, 0), new Pos(3, 0), new Pos(4, 0) }));
        }

        [Test, Property("Spec", "RULE-17")]
        public void Beam_PassesLeverFragmentExitAndStopsAtMapEdge()
        {
            var map = GridMap.Parse("SLa*E");

            Assert.That(BeamOf(map), Is.EqualTo(new[] { new Pos(2, 0), new Pos(3, 0), new Pos(4, 0) }));
        }

        [Test, Property("Spec", "RULE-18")]
        public void Beam_StopsAtOtherLaserBody()
        {
            var map = GridMap.Parse("SL.K.#E");

            Assert.That(BeamOf(map), Is.EqualTo(new[] { new Pos(2, 0) }));
        }

        [Test, Property("Spec", "RULE-15")]
        public void Beam_FollowsRotation()
        {
            var map = GridMap.Parse(
                "S.E",
                ".K.",
                "...");

            Assert.That(BeamOf(map, t: 0), Is.EqualTo(new[] { new Pos(1, 0) }));
            Assert.That(BeamOf(map, t: 3), Is.EqualTo(new[] { new Pos(2, 1) }));
            Assert.That(BeamOf(map, t: 6), Is.EqualTo(new[] { new Pos(1, 2) }));
            Assert.That(BeamOf(map, t: 9), Is.EqualTo(new[] { new Pos(0, 1) }));
        }

        [Test, Property("Spec", "RULE-21")]
        public void GameState_TimeIsModuloCycle()
        {
            var p = new Pos(0, 0);

            Assert.That(new GameState(p, 13, 0, 0).T, Is.EqualTo(1));
            Assert.That(new GameState(p, -1, 0, 0).T, Is.EqualTo(11));
            Assert.That(new GameState(p, 12, 0, 0).T, Is.EqualTo(0));
        }

        [Test, Property("Spec", "RULE-22")]
        public void GameState_KeyDistinguishesEveryField()
        {
            var a = new GameState(new Pos(3, 4), 5, 1, 2);

            Assert.That(new GameState(new Pos(3, 4), 5, 1, 2).Key, Is.EqualTo(a.Key));
            Assert.That(new GameState(new Pos(3, 4), 5, 1, 2), Is.EqualTo(a));
            Assert.That(new GameState(new Pos(4, 4), 5, 1, 2).Key, Is.Not.EqualTo(a.Key));
            Assert.That(new GameState(new Pos(3, 5), 5, 1, 2).Key, Is.Not.EqualTo(a.Key));
            Assert.That(new GameState(new Pos(3, 4), 6, 1, 2).Key, Is.Not.EqualTo(a.Key));
            Assert.That(new GameState(new Pos(3, 4), 5, 3, 2).Key, Is.Not.EqualTo(a.Key));
            Assert.That(new GameState(new Pos(3, 4), 5, 1, 3).Key, Is.Not.EqualTo(a.Key));
            Assert.That(new GameState(new Pos(254, 254), 11, 7, 7).Key, Is.Not.EqualTo(new GameState(new Pos(254, 253), 11, 7, 7).Key));
        }

        [Test, Property("Spec", "RULE-22")]
        public void GameState_InitialIsStartTimeZeroNothingCollected()
        {
            var map = GridMap.Parse("S.E");

            var s = GameState.Initial(map);

            Assert.That(s.Pos, Is.EqualTo(map.Start));
            Assert.That(s.T, Is.EqualTo(0));
            Assert.That(s.Fragments, Is.EqualTo(0));
            Assert.That(s.Levers, Is.EqualTo(0));
        }
    }
}
