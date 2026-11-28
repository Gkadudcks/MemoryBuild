using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace TeachAI.Core.Tests.Run
{
    /// <summary>
    /// 명세 docs/ai/04-test-run-and-diagnosis.md §6 — 리플레이: 결과(지나간 칸)에서 턴별 화면 정보를 다시 만든다.
    /// 게임이 결정적이라 지나간 칸만으로 상태·시야를 정확히 되살릴 수 있다.
    /// </summary>
    public class ReplayTests
    {
        static readonly string[] Maze =
        {
            "S.......*",
            ".#####.#.",
            "*.....#..",
            ".###.#.#.",
            "...*....E",
        };

        [Test, Property("Spec", "REPLAY-01")]
        public void OfRun_Success_FramesFollowTrailAndEndFinished()
        {
            var map = GridMap.Parse(Maze);
            var r = Agent.Run(map, KnowledgeBook.Truth());

            var frames = Replay.OfRun(map, r);

            Assert.That(frames.Count, Is.EqualTo(r.Turns + 1));
            Assert.That(frames.Select(f => f.State.Pos), Is.EqualTo(r.Trail));
            Assert.That(frames[0].State, Is.EqualTo(GameState.Initial(map)));
            Assert.That(TrueRules.Finished(map, frames[frames.Count - 1].State), Is.True);
            Assert.That(frames[frames.Count - 1].State.Fragments, Is.EqualTo(map.AllFragmentsMask));
            Assert.That(frames.Any(f => f.Dead), Is.False);
        }

        [Test, Property("Spec", "REPLAY-01")]
        public void OfRun_StatesFollowTrueRules()
        {
            var map = GridMap.Parse(".a.A.E", "S.x...", ".*.*.*");
            var r = Agent.Run(map, KnowledgeBook.Truth());

            var frames = Replay.OfRun(map, r);

            for (int i = 1; i < frames.Count; i++)
            {
                var d = frames[i - 1].NextMove.Value;
                Assert.That(TrueRules.Step(map, frames[i - 1].State, d, out var next), Is.Not.EqualTo(Outcome.Blocked));
                Assert.That(next, Is.EqualTo(frames[i].State), "턴 " + i);
            }
            Assert.That(frames[frames.Count - 1].NextMove, Is.Null);
        }

        [Test, Property("Spec", "REPLAY-02")]
        public void OfRun_SeenCellsMatchAgentView()
        {
            var map = GridMap.Parse(Maze);
            var r = Agent.Run(map, KnowledgeBook.Truth());

            var frames = Replay.OfRun(map, r);

            // 같은 순서로 직접 본 칸과 비교: 프레임 k 까지 새로 본 칸의 합 = k 번 둘러본 시야
            var view = new MapView(map, allSeen: false);
            var union = new HashSet<Pos> { map.Exit };
            for (int k = 0; k < frames.Count - 1; k++)
            {
                view.LookAround(frames[k].State.Pos);
                union.UnionWith(frames[k].NewlySeen);
                Assert.That(union.Count, Is.EqualTo(view.SeenCount), "프레임 " + k);
                Assert.That(union.All(view.Seen), Is.True);
            }
            Assert.That(frames.SelectMany(f => f.NewlySeen).Count(), Is.EqualTo(frames.SelectMany(f => f.NewlySeen).Distinct().Count()), "같은 칸을 두 번 새로 보지 않음");
        }

        [Test, Property("Spec", "REPLAY-02")]
        public void OfRun_FirstFrameIncludesExitAndStartSight()
        {
            var map = GridMap.Parse(Maze);

            var frames = Replay.OfRun(map, Agent.Run(map, KnowledgeBook.Truth()));

            Assert.That(frames[0].NewlySeen, Does.Contain(map.Exit), "출구는 처음부터 앎");
            Assert.That(frames[0].NewlySeen, Does.Contain(new Pos(2, 2)));
        }

        [Test, Property("Spec", "REPLAY-03")]
        public void OfRun_Died_LastFrameDead()
        {
            var map = GridMap.Parse("Sx.E");
            var r = Agent.Run(map, KnowledgeBook.Truth().WithUnknown(CellType.Spike));

            var frames = Replay.OfRun(map, r);

            Assert.That(r.Kind, Is.EqualTo(RunKind.Died));
            Assert.That(frames[frames.Count - 1].Dead, Is.True);
            Assert.That(frames[frames.Count - 1].State.Pos, Is.EqualTo(new Pos(1, 0)));
            Assert.That(frames.Take(frames.Count - 1).Any(f => f.Dead), Is.False);
        }

        [Test, Property("Spec", "REPLAY-03")]
        public void OfRun_BlockedAtStart_SingleFrame()
        {
            var map = GridMap.Parse("SA.E");
            var r = Agent.Run(map, KnowledgeBook.Truth().WithUnknown(CellType.Door));

            var frames = Replay.OfRun(map, r);

            Assert.That(frames.Count, Is.EqualTo(1));
            Assert.That(frames[0].NextMove, Is.Null);
            Assert.That(frames[0].NewlySeen, Does.Contain(new Pos(1, 0)));
        }

        [Test, Property("Spec", "REPLAY-04")]
        public void OfDemo_FramesFromRecordedSteps()
        {
            var rec = new Recorder(GridMap.Parse(".##", "SxE"));
            foreach (var d in new[] { Dir.Up, Dir.Down, Dir.Up, Dir.Down, Dir.Right, Dir.Right }) rec.Apply(d);
            var demo = rec.Finish();

            var frames = Replay.OfDemo(demo);

            Assert.That(frames.Count, Is.EqualTo(7));
            Assert.That(frames[0].State, Is.EqualTo(GameState.Initial(demo.Map)));
            Assert.That(frames[6].State.Pos, Is.EqualTo(demo.Map.Exit));
            Assert.That(frames.Take(6).Select(f => f.NextMove.Value), Is.EqualTo(new[] { Dir.Up, Dir.Down, Dir.Up, Dir.Down, Dir.Right, Dir.Right }));
            Assert.That(frames.All(f => f.NewlySeen.Count == 0), Is.True, "사용자는 맵 전체를 봄");
        }
    }
}
