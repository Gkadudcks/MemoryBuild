using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace TeachAI.Core.Tests.Habits
{
    /// <summary>명세 docs/ai/05-habits.md §4 — 시험에서 습관 쓰기.</summary>
    public class HabitUseTests
    {
        // 갈림 방 J (6..8, 5..7). 위 통로 (6,3..4) → N 방(조각), 오른쪽 통로 (9..10,6) → E 방(출구). 시작 W 방.
        static readonly string[] Junction =
        {
            "###############",
            "#####...#######",
            "#####.*.#######",
            "######.########",
            "######.########",
            "#...##...##...#",
            "#S...........E#",
            "#...##...##...#",
            "###############",
        };

        static HabitProfile Repeat(HabitItem item, int value, int times = 5)
        {
            var p = HabitProfile.Empty;
            for (int i = 0; i < times; i++) p = p.With(item, value);
            return p;
        }

        static RunResult Run(string[] rows, HabitProfile habits)
        {
            return Agent.Run(GridMap.Parse(rows), new LearnedModel(KnowledgeBook.Truth(), habits));
        }

        /// <summary>trail 에서 처음 칸 at 에 온 다음 칸.</summary>
        static Pos After(RunResult r, Pos at)
        {
            int i = r.Trail.ToList().IndexOf(at);
            Assert.That(i, Is.GreaterThanOrEqualTo(0), "전제: " + at + " 을 지남");
            return r.Trail[i + 1];
        }

        [Test, Property("Spec", "HAB-01")]
        public void EmptyHabits_SameRunAsKnowledgeOnly()
        {
            foreach (var rows in new[] { Junction, new[] { "S.......*", ".#####.#.", "*.....#..", ".###.#.#.", "...*....E" } })
            {
                var map = GridMap.Parse(rows);
                var plain = Agent.Run(map, KnowledgeBook.Truth());
                var withEmpty = Agent.Run(map, new LearnedModel(KnowledgeBook.Truth(), HabitProfile.Empty));

                Assert.That(withEmpty.Trail, Is.EqualTo(plain.Trail));
            }
        }

        [Test, Property("Spec", "HAB-07")]
        public void StraightOnlyHabit_PrefersStraightExitOverEqualLeftTurn()
        {
            var plain = Run(Junction, HabitProfile.Empty);
            var straight = Run(Junction, Repeat(HabitItem.Turn, (int)TurnChoice.Straight));

            Assert.That(After(plain, new Pos(6, 6)), Is.EqualTo(new Pos(6, 5)), "전제: 습관 없으면 위(왼쪽 꺾기)부터");
            Assert.That(After(straight, new Pos(6, 6)), Is.EqualTo(new Pos(7, 6)), "직진만 했으면 오른쪽(직진)");
            Assert.That(straight.Success, Is.True);
        }

        [Test, Property("Spec", "HAB-08")]
        public void FindBest_DistanceWinsOverSmallPenalty()
        {
            // 왼쪽 목표 3칸, 오른쪽 목표 7칸
            var map = GridMap.Parse("....S.......E");
            Planner.StepFn step = (GameState s, Dir d, out GameState n) => TrueRules.Step(map, s, d, out n);
            System.Func<GameState, bool> goal = s => s.Pos.X == 1 || s.Pos.X == 11;
            var start = GameState.Initial(map);

            // 벌점은 도착하는 목표로 매긴다 (왼쪽 목표에 k)
            int EndX(List<Dir> path) => 4 + path.Count(d => d == Dir.Right) - path.Count(d => d == Dir.Left);
            var penalty3 = Planner.FindBest(map, start, step, goal, path => EndX(path) == 1 ? 3 : 0);
            var penalty5 = Planner.FindBest(map, start, step, goal, path => EndX(path) == 1 ? 5 : 0);

            Assert.That(penalty3.Count, Is.EqualTo(3), "3 + 3 = 6 < 7");
            Assert.That(penalty5.Count, Is.EqualTo(7), "3 + 5 = 8 > 7");
        }

        [Test, Property("Spec", "HAB-08")]
        public void FindBest_ZeroPenalty_SameAsFind()
        {
            var map = GridMap.Parse("S.......*", ".#####.#.", "*.....#..", ".###.#.#.", "...*....E");
            Planner.StepFn step = (GameState s, Dir d, out GameState n) => TrueRules.Step(map, s, d, out n);
            foreach (var p in map.AllPositions().Where(p => map[p].Type != CellType.Wall))
            {
                var start = new GameState(p, 0, 0, 0);
                System.Func<GameState, bool> goal = s => s.Pos.X == 8 || s.Pos.Y == 4;
                Assert.That(Planner.FindBest(map, start, step, goal, _ => 0), Is.EqualTo(Planner.Find(map, start, step, goal)), p.ToString());
            }
        }

        [Test, Property("Spec", "HAB-09")]
        public void StraightLover_TurnsLessThanZigzagLover()
        {
            var room = OpenRoom();
            int Turns(RunResult r) => Enumerable.Range(2, r.Trail.Count - 2).Count(i =>
                !(r.Trail[i].X - r.Trail[i - 1].X == r.Trail[i - 1].X - r.Trail[i - 2].X && r.Trail[i].Y - r.Trail[i - 1].Y == r.Trail[i - 1].Y - r.Trail[i - 2].Y));

            var straight = Run(room, Repeat(HabitItem.Zigzag, 0));
            var zigzag = Run(room, Repeat(HabitItem.Zigzag, 1));

            Assert.That(straight.Success && zigzag.Success, Is.True);
            Assert.That(Turns(straight), Is.LessThan(Turns(zigzag)));
        }

        [Test, Property("Spec", "HAB-10")]
        public void WallLover_HugsWallsMoreThanWallAvoider()
        {
            var room = OpenRoom();
            var map = GridMap.Parse(room);
            double Hug(RunResult r) => r.Trail.Count(p => Dirs.All.Any(d => map[p.Step(d)].Type == CellType.Wall)) / (double)r.Trail.Count;

            var lover = Run(room, Repeat(HabitItem.WallFollow, 1));
            var avoider = Run(room, Repeat(HabitItem.WallFollow, 0));

            Assert.That(lover.Success && avoider.Success, Is.True);
            Assert.That(Hug(lover), Is.GreaterThan(Hug(avoider)));
        }

        [Test, Property("Spec", "HAB-11")]
        public void AnyHabits_TruthStillSucceedsOnValidatedMaps()
        {
            var maps = new[]
            {
                new[] { ".###########", "S*.x...A*.*E", "#####a######" },
                new[] { "S.......*", ".#####.#.", "*.....#..", ".###.#.#.", "...*....E" },
                new[] { "###########", "#S..#*...*#", "#...A.....#", "#.a.#..*.E#", "###########" },
                new[] { "###########", "#S..#*...*#", "#.L.......#", "#...#..*.E#", "###########" },
                Junction3(),
            };
            var profiles = new[]
            {
                HabitProfile.Empty,
                Repeat(HabitItem.Turn, (int)TurnChoice.Straight), Repeat(HabitItem.Turn, (int)TurnChoice.Left),
                Repeat(HabitItem.Turn, (int)TurnChoice.Back), Repeat(HabitItem.TowardGoal, 0), Repeat(HabitItem.TowardGoal, 1),
                Repeat(HabitItem.ToDeadEnd, 1), Repeat(HabitItem.DeadEndEntry, 0), Repeat(HabitItem.DeadEndEntry, 1),
                Repeat(HabitItem.Backtrack, 1), Repeat(HabitItem.Zigzag, 1), Repeat(HabitItem.HorizontalFirst, 0),
                Repeat(HabitItem.WallFollow, 0), Repeat(HabitItem.WallFollow, 1),
            };

            foreach (var rows in maps)
            {
                var map = GridMap.Parse(rows);
                Assert.That(MapValidator.Validate(map).IsValid, Is.True, "전제: 검사 통과 맵 " + string.Join("/", rows));
                for (int i = 0; i < profiles.Length; i++)
                {
                    var r = Agent.Run(map, new LearnedModel(KnowledgeBook.Truth(), profiles[i]));
                    Assert.That(r.Success, Is.True, "습관 " + i + " / " + string.Join("/", rows) + " : " + r);
                }
            }
        }

        [Test, Property("Spec", "HAB-12")]
        public void Penalty_PathOverObjectCell_IsZero()
        {
            var clean = GridMap.Parse(Junction);
            var spiky = GridMap.Parse(Junction.Select((row, y) => y == 4 ? "######x########" : row).ToArray());
            var habits = Repeat(HabitItem.Turn, (int)TurnChoice.Straight);
            // J 에 오른쪽으로 들어와 (6,6) 에 섬. 위로 나가는 길 (6,5)→(6,4)→(6,3) = 왼쪽 꺾기
            var path = new List<Pos> { new Pos(6, 5), new Pos(6, 4), new Pos(6, 3) };

            int Penalty(GridMap map)
            {
                var view = new MapView(map, allSeen: true);
                return HabitScorer.RoomPenalty(habits, RoomEstimator.FromView(view), view, new Pos(6, 6), Dir.Right, new Pos(5, 6), path);
            }

            Assert.That(Penalty(clean), Is.EqualTo(HabitScorer.RarePenalty));
            Assert.That(Penalty(spiky), Is.EqualTo(0), "오브젝트 칸을 지나는 길에는 습관 벌점 없음");
        }

        static string[] OpenRoom()
        {
            var rows = new List<string> { "#############" };
            for (int y = 1; y <= 11; y++) rows.Add("#" + new string('.', 11) + "#");
            rows.Add("#############");
            rows[1] = "#S..........#";
            rows[11] = "#*........*E#";
            rows[6] = "#.....*.....#";
            return rows.ToArray();
        }

        // 습관이 길을 바꾸는 갈림 방 맵 (조각 3개, 오브젝트 없음)
        static string[] Junction3()
        {
            return new[]
            {
                "###############",
                "#####...#######",
                "#####.*.#######",
                "######.########",
                "######.########",
                "#...##...##...#",
                "#S*.........E.#",
                "#...##...##*..#",
                "###############",
            };
        }
    }
}
