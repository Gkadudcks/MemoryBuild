using NUnit.Framework;

namespace TeachAI.Core.Tests.Run
{
    /// <summary>명세 docs/ai/04-test-run-and-diagnosis.md §1 — AI가 아는 맵 (시야 5×5, 기억, 레이저 빛).</summary>
    public class MapViewTests
    {
        static GridMap OpenMap(int size)
        {
            var rows = new string[size];
            for (int y = 0; y < size; y++) rows[y] = new string('.', size);
            rows[0] = "S" + rows[0].Substring(1);
            rows[size - 1] = rows[size - 1].Substring(0, size - 1) + "E";
            return GridMap.Parse(rows);
        }

        [Test, Property("Spec", "VIEW-01")]
        public void LookAround_SeesFiveByFiveOnly()
        {
            var view = new MapView(OpenMap(11), allSeen: false);

            view.LookAround(new Pos(5, 5));

            for (int x = 0; x < 11; x++)
                for (int y = 0; y < 11; y++)
                {
                    bool inside = x >= 3 && x <= 7 && y >= 3 && y <= 7;
                    bool exit = x == 10 && y == 10;
                    Assert.That(view.Seen(new Pos(x, y)), Is.EqualTo(inside || exit), "(" + x + "," + y + ")");
                }
            Assert.That(view.SeenCount, Is.EqualTo(25 + 1));
        }

        [Test, Property("Spec", "VIEW-01")]
        public void LookAround_RemembersPreviouslySeen()
        {
            var view = new MapView(OpenMap(11), allSeen: false);

            view.LookAround(new Pos(2, 2));
            view.LookAround(new Pos(8, 8));

            Assert.That(view.Seen(new Pos(0, 0)), Is.True);
            Assert.That(view.Seen(new Pos(10, 10)), Is.True);
            Assert.That(view.Seen(new Pos(5, 5)), Is.False);
        }

        [Test, Property("Spec", "VIEW-02")]
        public void Indexer_UnseenIsFloor_OutsideIsWall()
        {
            var map = GridMap.Parse(
                "S.....",
                ".....#",
                ".....E");
            var view = new MapView(map, allSeen: false);

            Assert.That(view[new Pos(5, 1)].Type, Is.EqualTo(CellType.Floor), "안 본 벽은 바닥으로 가정");
            Assert.That(view[new Pos(-1, 0)].Type, Is.EqualTo(CellType.Wall));
            view.LookAround(new Pos(4, 1));
            Assert.That(view[new Pos(5, 1)].Type, Is.EqualTo(CellType.Wall), "본 뒤에는 진짜");
        }

        [Test, Property("Spec", "VIEW-03")]
        public void LookAround_NotBlockedByWalls()
        {
            var map = GridMap.Parse(
                ".....",
                ".###.",
                ".#S#.",
                ".###.",
                "....E");
            var view = new MapView(map, allSeen: false);

            view.LookAround(map.Start);

            Assert.That(view.Seen(new Pos(0, 0)), Is.True);
            Assert.That(view[new Pos(0, 0)].Type, Is.EqualTo(CellType.Floor));
        }

        [Test, Property("Spec", "VIEW-04")]
        public void LookAround_LaserRayCrossesView_KnowsLaserAndWholeRays()
        {
            // 레이저 (10,2): 시야 밖. 왼쪽 줄 (9..0,2)이 시야 (0..4, 0..4)에 걸림.
            var map = GridMap.Parse(
                "S..........",
                "...........",
                "..........L",
                "...........",
                "..........E");
            var view = new MapView(map, allSeen: false);

            view.LookAround(new Pos(2, 2));

            Assert.That(view.Seen(new Pos(10, 2)), Is.True, "본체");
            Assert.That(view.KnownLasers, Is.EqualTo(new[] { new Pos(10, 2) }));
            Assert.That(view.Seen(new Pos(7, 2)), Is.True, "왼쪽 줄");
            Assert.That(view.Seen(new Pos(10, 0)), Is.True, "위쪽 줄");
            Assert.That(view.Seen(new Pos(10, 3)), Is.True, "아래쪽 줄");
            Assert.That(view.Seen(new Pos(8, 0)), Is.False, "줄이 아닌 칸");
        }

        [Test, Property("Spec", "VIEW-05")]
        public void LookAround_LaserRaysOutsideView_LaserUnknown()
        {
            // 레이저 (10,9): 줄은 10열과 9행뿐 → 시야 (0..4, 0..4)에 안 걸림
            var map = GridMap.Parse(
                "S..........",
                "...........",
                "...........",
                "...........",
                "...........",
                "...........",
                "...........",
                "...........",
                "...........",
                "..........L",
                "E..........");
            var view = new MapView(map, allSeen: false);

            view.LookAround(new Pos(2, 2));

            Assert.That(view.KnownLasers, Is.Empty);
            Assert.That(view.Seen(new Pos(10, 9)), Is.False);
        }

        [Test, Property("Spec", "VIEW-04")]
        public void LookAround_LaserRayStopsAtWall()
        {
            // 레이저 (6,0) 왼쪽 줄은 (4,0) 벽에서 멈춤 → 시야 (0..2, 0..2)에 안 걸림. 아래 줄 (6,1..)도 안 걸림.
            var map = GridMap.Parse(
                "S...#.L",
                ".......",
                "......E");
            var view = new MapView(map, allSeen: false);

            view.LookAround(new Pos(0, 0));

            Assert.That(view.KnownLasers, Is.Empty);
        }

        [Test, Property("Spec", "VIEW-06")]
        public void NewView_ExitAlreadySeen()
        {
            var map = OpenMap(9);

            var view = new MapView(map, allSeen: false);

            Assert.That(view.Seen(map.Exit), Is.True);
            Assert.That(view[map.Exit].Type, Is.EqualTo(CellType.Exit));
            Assert.That(view.SeenCount, Is.EqualTo(1));
        }

        [Test]
        public void AllSeen_SeesEverythingAndAllLasers()
        {
            var map = GridMap.Parse("SL.K", "...E");

            var view = new MapView(map, allSeen: true);

            Assert.That(view.SeenCount, Is.EqualTo(8));
            Assert.That(view.KnownLasers, Is.EquivalentTo(map.Lasers));
        }
    }
}
