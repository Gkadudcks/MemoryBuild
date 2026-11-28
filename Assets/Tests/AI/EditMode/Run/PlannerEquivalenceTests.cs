using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace TeachAI.Core.Tests.Run
{
    /// <summary>
    /// 명세 docs/ai/04-test-run-and-diagnosis.md §3 PLAN-07·08 — 빠른 계획기(배열 방문 기록)가
    /// 기준 계획기(사전 방문 기록)와 같은 경로를 낸다 (같은 거리일 때 고르는 길까지).
    /// </summary>
    public class PlannerEquivalenceTests
    {
        static readonly string[][] Maps =
        {
            new[] { "S.......*", ".#####.#.", "*.....#..", ".###.#.#.", "...*....E" },
            new[] { ".###########", "S*.x...A*.*E", "#####a######" },
            new[] { "S.a.A.*.b", ".#.x.>.B.", ".<.^.v.K.", "*.L.x.*.E" },
            new[] { "S.>.#", "a##A#", "**.*E" },
            new[] { "S.....*.*.*.E", "####K########" },
        };

        static Planner.StepFn TrueStep(GridMap map)
        {
            return (GameState s, Dir d, out GameState n) => TrueRules.Step(map, s, d, out n);
        }

        static IEnumerable<GameState> Starts(GridMap map)
        {
            foreach (var p in map.AllPositions())
            {
                var t = map[p].Type;
                if (t == CellType.Wall || t == CellType.Laser) continue;
                foreach (var time in new[] { 0, 5, 11 })
                    foreach (var levers in new[] { 0, 1, 3 })
                        yield return new GameState(p, time, 0, levers);
            }
        }

        [Test, Property("Spec", "PLAN-07")]
        public void FastFind_SamePlansAsReference_ToExitAndToEveryCell()
        {
            int compared = 0;
            foreach (var rows in Maps)
            {
                var map = GridMap.Parse(rows);
                var step = TrueStep(map);
                var targets = map.AllPositions().Where(p => map[p].Type != CellType.Wall).Take(6).ToList();
                foreach (var s in Starts(map))
                {
                    System.Func<GameState, bool> toExit = g => TrueRules.Finished(map, g);
                    Assert.That(Planner.Find(map, s, step, toExit), Is.EqualTo(Planner.Find(s, step, toExit)), s.ToString());
                    foreach (var target in targets)
                    {
                        System.Func<GameState, bool> toTarget = g => g.Pos == target;
                        Assert.That(Planner.Find(map, s, step, toTarget), Is.EqualTo(Planner.Find(s, step, toTarget)), s + " → " + target);
                        compared++;
                    }
                }
            }
            Assert.That(compared, Is.GreaterThan(1000));
        }

        [Test, Property("Spec", "PLAN-07")]
        public void FastFind_UnreachableAndStartIsGoal_SameAsReference()
        {
            var map = GridMap.Parse("S.#E");
            var step = TrueStep(map);
            var s = GameState.Initial(map);

            Assert.That(Planner.Find(map, s, step, g => g.Pos == map.Exit), Is.Null);
            Assert.That(Planner.Find(map, s, step, g => g.Pos == map.Start), Is.Empty);
        }

        [Test, Property("Spec", "PLAN-07")]
        public void FastFind_StateLimit_SameAsReference()
        {
            var map = GridMap.Parse(Maps[0]);
            var step = TrueStep(map);
            var s = GameState.Initial(map);
            System.Func<GameState, bool> goal = g => TrueRules.Finished(map, g);

            foreach (var limit in new[] { 1, 5, 50, 500 })
                Assert.That(Planner.Find(map, s, step, goal, limit), Is.EqualTo(Planner.Find(s, step, goal, limit)), "한도 " + limit);
        }

        [Test, Property("Spec", "PLAN-07")]
        public void FastFind_RepeatedCalls_DoNotLeakVisitedState()
        {
            // 방문 기록을 재사용하므로, 앞선 호출의 기록이 다음 호출에 섞이지 않아야 한다
            var a = GridMap.Parse(Maps[0]);
            var b = GridMap.Parse(Maps[1]);
            var first = Planner.Find(a, GameState.Initial(a), TrueStep(a), g => TrueRules.Finished(a, g));

            for (int i = 0; i < 3; i++)
            {
                Planner.Find(b, GameState.Initial(b), TrueStep(b), g => TrueRules.Finished(b, g));
                Assert.That(Planner.Find(a, GameState.Initial(a), TrueStep(a), g => TrueRules.Finished(a, g)), Is.EqualTo(first));
            }
        }

        [Test, Property("Spec", "PLAN-08")]
        public void FastFind_LeverPairOutOfDenseRange_FallsBackAndMatches()
        {
            // 짝 번호 5 레버 → 레버 비트가 배열 범위를 넘으므로 기준 계획기로 돌아가야 한다
            var map = GridMap.Parse("S...E");
            map[new Pos(1, 0)] = new Tile(CellType.Lever, 5);
            var step = TrueStep(map);
            var s = GameState.Initial(map);

            Assert.That(Planner.Find(map, s, step, g => g.Pos == map.Exit), Is.EqualTo(new[] { Dir.Right, Dir.Right, Dir.Right, Dir.Right }));
        }
    }
}
