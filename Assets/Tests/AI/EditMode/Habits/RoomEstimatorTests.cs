using System.Linq;
using NUnit.Framework;

namespace TeachAI.Core.Tests.Habits
{
    /// <summary>명세 docs/ai/05-habits.md §1 — 본 칸만으로 방·통로 추정.</summary>
    public class RoomEstimatorTests
    {
        // 방 A (1..4, 1..3) — 통로 (5..8, 2) — 방 B (9..12, 1..3)
        static readonly string[] TwoRooms =
        {
            "##############",
            "#....####....#",
            "#S...........#",
            "#....####...E#",
            "##############",
        };

        [Test, Property("Spec", "ROOM-01")]
        public void FromMap_TwoRoomsAndCorridor_EachRoomDeadEndWithOneExit()
        {
            var rooms = RoomEstimator.FromMap(GridMap.Parse(TwoRooms));

            Assert.That(rooms.Rooms, Has.Count.EqualTo(2));
            var a = rooms.Rooms[0];
            var b = rooms.Rooms[1];
            Assert.That(a.Cells, Has.Count.EqualTo(12));
            Assert.That(a.Kind, Is.EqualTo(RoomKind.DeadEnd));
            Assert.That(a.Exits, Has.Count.EqualTo(1));
            Assert.That(a.Exits[0].From, Is.EqualTo(new Pos(4, 2)));
            Assert.That(a.Exits[0].Corridor, Is.EqualTo(new Pos(5, 2)));
            Assert.That(a.Exits[0].Dir, Is.EqualTo(Dir.Right));
            Assert.That(a.Exits[0].LeadsTo, Is.EqualTo(b.Id));
            Assert.That(b.Exits[0].Dir, Is.EqualTo(Dir.Left));
            Assert.That(b.Exits[0].LeadsTo, Is.EqualTo(a.Id));
        }

        [Test, Property("Spec", "ROOM-01")]
        public void FromMap_CorridorCellsAreNotRoom()
        {
            var rooms = RoomEstimator.FromMap(GridMap.Parse(TwoRooms));

            for (int x = 5; x <= 8; x++)
            {
                Assert.That(rooms.RoomIdAt(new Pos(x, 2)), Is.EqualTo(-1));
                Assert.That(rooms.IsCorridor(new Pos(x, 2)), Is.True);
            }
            Assert.That(rooms.RoomIdAt(new Pos(1, 1)), Is.EqualTo(rooms.Rooms[0].Id));
            Assert.That(rooms.IsCorridor(new Pos(0, 0)), Is.False, "벽");
        }

        [Test, Property("Spec", "ROOM-01")]
        public void FromMap_OneCellCorridorBetweenTwoRooms_StaysCorridor()
        {
            // 시뮬레이터 시나리오 모양: 통로 칸 하나가 두 방에 바로 붙어 있음
            var rooms = RoomEstimator.FromMap(GridMap.Parse(
                "###########",
                "#S..#.....#",
                "#.........#",
                "#...#....E#",
                "###########"));

            Assert.That(rooms.Rooms, Has.Count.EqualTo(2));
            Assert.That(rooms.IsCorridor(new Pos(4, 2)), Is.True);
            Assert.That(rooms.Rooms.All(r => r.Kind == RoomKind.DeadEnd), Is.True);
        }

        [Test, Property("Spec", "ROOM-01")]
        public void FromMap_SingleRoom_Isolated()
        {
            var rooms = RoomEstimator.FromMap(GridMap.Parse("#####", "#S..#", "#..E#", "#####"));

            Assert.That(rooms.Rooms.Single().Kind, Is.EqualTo(RoomKind.Isolated));
        }

        [Test, Property("Spec", "ROOM-02")]
        public void FromMap_RoomWithThreeCorridors_Junction()
        {
            // 가운데 방 M (6..9, 4..6) 에서 위(U)·왼쪽(L)·오른쪽(R) 방으로 통로
            var rooms = RoomEstimator.FromMap(GridMap.Parse(
                "#################",
                "######....#######",
                "######....#######",
                "#######.#########",
                "#...##....##...##",
                "#S...........E.##",
                "#...##....##...##",
                "#################"));

            Assert.That(rooms.Rooms, Has.Count.EqualTo(4));
            var middle = rooms.Rooms.Single(r => r.Cells.Contains(new Pos(7, 5)));
            Assert.That(middle.Kind, Is.EqualTo(RoomKind.Junction));
            Assert.That(middle.Exits.Select(e => e.Dir), Is.EquivalentTo(new[] { Dir.Up, Dir.Left, Dir.Right }));
            Assert.That(rooms.Rooms.Count(r => r.Kind == RoomKind.DeadEnd), Is.EqualTo(3));
        }

        [Test, Property("Spec", "ROOM-03")]
        public void FromMap_RoomWithPillars_OneRoom()
        {
            // 친구 템플릿 Room_4x4_Pillars 모양 (1..4, 1..4), 기둥 (2,2)·(3,3)
            var rooms = RoomEstimator.FromMap(GridMap.Parse(
                "###############",
                "#S...######...#",
                "#.#...........#",
                "#..#.######..E#",
                "#....##########",
                "###############"));

            var room = rooms.Rooms.Single(r => r.Cells.Contains(new Pos(1, 1)));
            Assert.That(room.Cells, Does.Contain(new Pos(2, 2)), "기둥 칸도 방");
            Assert.That(room.Cells, Does.Contain(new Pos(3, 3)), "기둥 칸도 방");
            Assert.That(room.Cells, Does.Contain(new Pos(4, 4)));
            Assert.That(room.Exits, Has.Count.EqualTo(1));
            Assert.That(room.Exits[0].Corridor, Is.EqualTo(new Pos(5, 2)));
        }

        [Test, Property("Spec", "ROOM-03")]
        public void FromMap_TShapedTemplate_TopCornersBelongToRoom()
        {
            // 친구 템플릿 Room_T4 (.... / #..# / #..#) — 윗줄 양 끝은 2×2 에 안 들지만 방에 붙는다
            var rooms = RoomEstimator.FromMap(GridMap.Parse(
                "############",
                "#....###...#",
                "##..#####..#",
                "##S......E.#",
                "############"));

            var room = rooms.Rooms.Single(r => r.Cells.Contains(new Pos(2, 2)));
            Assert.That(room.Cells, Does.Contain(new Pos(1, 1)));
            Assert.That(room.Cells, Does.Contain(new Pos(4, 1)));
            Assert.That(room.Exits, Has.Count.EqualTo(1));
            Assert.That(room.Exits[0].Corridor, Is.EqualTo(new Pos(4, 3)));
        }

        [Test, Property("Spec", "ROOM-04")]
        public void FromMap_BentCorridor_StaysCorridor()
        {
            var rooms = RoomEstimator.FromMap(GridMap.Parse(
                "##########",
                "#...######",
                "#S.....###",
                "#...##.###",
                "######.###",
                "####.....#",
                "####...E.#",
                "####.....#",
                "##########"));

            Assert.That(rooms.Rooms, Has.Count.EqualTo(2));
            foreach (var p in new[] { new Pos(4, 2), new Pos(5, 2), new Pos(6, 2), new Pos(6, 3), new Pos(6, 4) })
                Assert.That(rooms.IsCorridor(p), Is.True, p.ToString());
            Assert.That(rooms.Rooms[0].Exits[0].LeadsTo, Is.EqualTo(rooms.Rooms[1].Id));
        }

        [Test, Property("Spec", "ROOM-05")]
        public void FromMap_SideBranchOffCorridor_NotARoomExit()
        {
            // 통로 (5..8,2) 의 (7,2) 에서 아래로 막다른 곁가지 (7,3)(7,4)
            var rooms = RoomEstimator.FromMap(GridMap.Parse(
                "##############",
                "#....####....#",
                "#S...........#",
                "#....##.#...E#",
                "#######.######",
                "##############"));

            Assert.That(rooms.Rooms, Has.Count.EqualTo(2));
            Assert.That(rooms.Rooms.All(r => r.Exits.Count == 1), Is.True);
            Assert.That(rooms.IsCorridor(new Pos(7, 4)), Is.True);
        }

        [Test, Property("Spec", "ROOM-05")]
        public void FromMap_DeadEndCorridorFromRoom_NotCountedAsExit()
        {
            // 방 A 아래로 막다른 통로 (2,4)(2,5)
            var rooms = RoomEstimator.FromMap(GridMap.Parse(
                "##############",
                "#....####....#",
                "#S...........#",
                "#....####...E#",
                "##.###########",
                "##.###########",
                "##############"));

            var a = rooms.Rooms.Single(r => r.Cells.Contains(new Pos(1, 1)));
            Assert.That(a.Exits, Has.Count.EqualTo(1), "다 보이는 막다른 통로는 출구로 안 셈");
            Assert.That(a.Kind, Is.EqualTo(RoomKind.DeadEnd));
        }

        [Test, Property("Spec", "ROOM-06")]
        public void FromView_UsesSeenCellsOnly()
        {
            var map = GridMap.Parse(TwoRooms);
            var view = new MapView(map, allSeen: false);
            view.LookAround(new Pos(3, 2)); // 방 A 와 통로 (5,2) 까지만 보임

            var rooms = RoomEstimator.FromView(view);

            var a = rooms.Rooms.Single(r => r.Cells.Contains(new Pos(1, 1)));
            Assert.That(a.Exits, Has.Count.EqualTo(1), "통로 끝을 몰라도 출구");
            Assert.That(a.Exits[0].LeadsTo, Is.EqualTo(-1), "어디로 가는지는 모름");
            Assert.That(rooms.RoomIdAt(new Pos(10, 2)), Is.EqualTo(-1), "안 본 칸은 방 아님");
        }

        [Test, Property("Spec", "ROOM-06")]
        public void FromView_PartlySeenRoomEdge_NotARoomYet()
        {
            var map = GridMap.Parse(TwoRooms);
            var view = new MapView(map, allSeen: false);
            view.LookAround(new Pos(7, 2)); // 방 B 는 9열만 보임 (1칸 폭)

            var rooms = RoomEstimator.FromView(view);

            Assert.That(rooms.RoomIdAt(new Pos(9, 2)), Is.EqualTo(-1), "2×2 가 안 되는 조각은 아직 방이 아님");
        }
    }
}
