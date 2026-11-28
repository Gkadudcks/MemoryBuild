using NUnit.Framework;

namespace TeachAI.Core.Tests.Habits
{
    /// <summary>명세 docs/ai/05-habits.md §2 — 시범에서 이동 습관 기록.</summary>
    public class HabitRecorderTests
    {
        // 갈림 방 J (6..8, 4..6), 출구 4개: 왼쪽 W(시작) · 오른쪽 E(출구) · 위 N · 아래 S (막다른 방)
        static string[] Cross(char north = '.', int startX = 1)
        {
            var rows = new[]
            {
                "###############",
                "######...######",
                "######.." + north + "######",
                "#######.#######",
                "#...##...##...#",
                "#...........E.#",
                "#...##...##...#",
                "#######.#######",
                "######...######",
                "######...######",
                "###############",
            };
            rows[5] = rows[5].Substring(0, startX) + "S" + rows[5].Substring(startX + 1);
            return rows;
        }

        static HabitProfile Record(string[] rows, string script)
        {
            var map = GridMap.Parse(rows);
            var r = new Recorder(map);
            foreach (var token in script.Split(' '))
            {
                if (token[0] == '@')
                {
                    var xy = token.Substring(1).Split(',');
                    var target = new Pos(int.Parse(xy[0]), int.Parse(xy[1]));
                    var plan = Planner.Find(map, r.State, (GameState s, Dir d, out GameState n) => TrueRules.Step(map, s, d, out n), s => s.Pos == target);
                    foreach (var d in plan) Assert.That(r.Apply(d), Is.EqualTo(Outcome.Moved));
                }
                else
                {
                    var d = token[0] == 'U' ? Dir.Up : token[0] == 'R' ? Dir.Right : token[0] == 'D' ? Dir.Down : Dir.Left;
                    Assert.That(r.Apply(d), Is.EqualTo(Outcome.Moved), token);
                }
            }
            return HabitRecorder.Record(r.Finish());
        }

        [Test, Property("Spec", "HAB-02")]
        public void StraightThroughJunction_RecordsStraightTowardGoalNotDeadEnd()
        {
            var p = Record(Cross(), "@12,5");

            Assert.That(p.Count(HabitItem.Turn, (int)TurnChoice.Straight), Is.EqualTo(1));
            Assert.That(p.Total(HabitItem.Turn), Is.EqualTo(1));
            Assert.That(p.Count(HabitItem.TowardGoal, true), Is.EqualTo(1));
            Assert.That(p.Count(HabitItem.ToDeadEnd, false), Is.EqualTo(1), "출구 방은 막다른 방 구경이 아님");
            Assert.That(p.Count(HabitItem.Backtrack, false), Is.EqualTo(1));
            Assert.That(p.Count(HabitItem.DeadEndEntry, false), Is.EqualTo(2), "N·S 를 지나침");
        }

        [Test, Property("Spec", "HAB-03")]
        public void SameJunctionTwice_ChoiceCountedOnce()
        {
            // 갈림 방에서 위(N)로 → 되돌아와서 다시 갈림 방 → 오른쪽(E)
            var p = Record(Cross(), "@7,1 @12,5");

            Assert.That(p.Total(HabitItem.Turn), Is.EqualTo(1));
            Assert.That(p.Count(HabitItem.Turn, (int)TurnChoice.Left), Is.EqualTo(1), "오른쪽으로 들어와 위로 나감 = 왼쪽");
            Assert.That(p.Count(HabitItem.ToDeadEnd, true), Is.EqualTo(1));
            Assert.That(p.Count(HabitItem.DeadEndEntry, true), Is.EqualTo(1), "N 에 들어감");
            Assert.That(p.Count(HabitItem.DeadEndEntry, false), Is.EqualTo(1), "S 는 지나침");
        }

        [Test, Property("Spec", "HAB-04")]
        public void StartInJunction_NoTurnButTowardGoal()
        {
            var p = Record(Cross(startX: 7), "@12,5");

            Assert.That(p.Total(HabitItem.Turn), Is.EqualTo(0), "들어온 방향이 없음");
            Assert.That(p.Count(HabitItem.TowardGoal, true), Is.EqualTo(1));
        }

        [Test, Property("Spec", "HAB-05")]
        public void ExitTowardLever_RecordedOnlyAsItem()
        {
            // N 방에 레버 → 위로 나간 선택은 아이템 항목에만
            var p = Record(Cross(north: 'a'), "@8,2 @12,5");

            Assert.That(p.Count(HabitItem.Item, true), Is.EqualTo(1));
            Assert.That(p.Total(HabitItem.Turn), Is.EqualTo(0));
            Assert.That(p.Total(HabitItem.TowardGoal), Is.EqualTo(0));
            Assert.That(p.Total(HabitItem.ToDeadEnd), Is.EqualTo(0));
            Assert.That(p.Count(HabitItem.DeadEndEntry, true), Is.EqualTo(0), "아이템 있는 막다른 방은 구경 기록에서 뺌");
        }

        [Test, Property("Spec", "HAB-05")]
        public void ExitNotTowardLever_ItemFalseAndOthersRecorded()
        {
            var p = Record(Cross(north: 'a'), "@12,5");

            Assert.That(p.Count(HabitItem.Item, false), Is.EqualTo(1));
            Assert.That(p.Total(HabitItem.Turn), Is.EqualTo(1));
        }

        [Test, Property("Spec", "HAB-06")]
        public void RetreatFromBeam_ExcludedFromInRoomItems()
        {
            // LEARN-07 시범: 오른쪽 → (앞 칸에 빛줄기) 아래로 꺾음 → 위 → 오른쪽 ×3. 두 번째 걸음이 물러난 걸음.
            var p = Record(new[] { "S...E", "#.K.#", "#...#" }, "R D U R R R");

            Assert.That(p.Total(HabitItem.WallFollow), Is.EqualTo(5), "6걸음 중 물러난 1걸음 뺌");
            Assert.That(p.Total(HabitItem.Zigzag), Is.EqualTo(3), "물러난 걸음이 낀 쌍 2개 뺌");
            Assert.That(p.Count(HabitItem.Zigzag, true), Is.EqualTo(1));
            Assert.That(p.Count(HabitItem.HorizontalFirst, true), Is.EqualTo(1));
        }

        [Test, Property("Spec", "HAB-06")]
        public void InRoomSteps_ZigzagWallFollowAndExploreRecorded()
        {
            // 넓은 방에서 벽을 따라 ㄱ자로: 오른쪽 3 → 아래 2
            var p = Record(new[] { "######", "#S...#", "#....#", "#...E#", "######" }, "R R R D D");

            Assert.That(p.Count(HabitItem.Zigzag, false), Is.EqualTo(3));
            Assert.That(p.Count(HabitItem.Zigzag, true), Is.EqualTo(1));
            Assert.That(p.Count(HabitItem.WallFollow, true), Is.EqualTo(5));
            Assert.That(p.Count(HabitItem.HorizontalFirst, true), Is.EqualTo(1));
            Assert.That(p.ExploreRatio, Is.EqualTo(6.0 / 12).Within(1e-9));
        }

        [Test, Property("Spec", "HAB-01")]
        public void Learn_ReturnsKnowledgeAndHabits()
        {
            var r = new Recorder(GridMap.Parse(Cross()));
            var map = r.Map;
            foreach (var d in Planner.Find(map, r.State, (GameState s, Dir d, out GameState n) => TrueRules.Step(map, s, d, out n), s => s.Pos == map.Exit))
                r.Apply(d);

            var model = Learner.Learn(r.Finish());

            Assert.That(model.Knowledge.Get(CellType.Spike), Is.EqualTo(Knowledge.Unknown));
            Assert.That(model.Habits.Total(HabitItem.Turn), Is.EqualTo(1));
        }
    }
}
