using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace TeachAI.Core.Tests.Grid
{
    /// <summary>
    /// 명세 docs/ai/01-map-input-and-steps.md §2·§3 — 바닥-위 좌표(MapData 방식) → GridMap 변환.
    /// 바닥-위 좌표: 왼쪽 아래 (0,0), 위쪽 +y. GridMap: 왼쪽 위 (0,0), 아래쪽 +Y.
    /// </summary>
    public class GridMapFactoryTests
    {
        static Func<int, int, bool> FloorAt(params (int x, int y)[] cells)
        {
            var set = new HashSet<(int, int)>(cells);
            return (x, y) => set.Contains((x, y));
        }

        [Test, Property("Spec", "MAP-04")]
        public void FromBottomUp_FlipsY()
        {
            // 바닥-위 3×2, 아랫줄 (0,0)(1,0)만 바닥
            var map = GridMapFactory.FromBottomUp(3, 2, FloorAt((0, 0), (1, 0)), (0, 0), (1, 0));

            Assert.That(map.Width, Is.EqualTo(3));
            Assert.That(map.Height, Is.EqualTo(2));
            Assert.That(map[new Pos(0, 1)].Type, Is.EqualTo(CellType.Floor));
            Assert.That(map[new Pos(1, 1)].Type, Is.EqualTo(CellType.Exit));
            Assert.That(map[new Pos(0, 0)].Type, Is.EqualTo(CellType.Wall));
            Assert.That(map[new Pos(1, 0)].Type, Is.EqualTo(CellType.Wall));
            Assert.That(map[new Pos(2, 1)].Type, Is.EqualTo(CellType.Wall));
        }

        [Test, Property("Spec", "MAP-05")]
        public void FromBottomUp_ConvertsStartAndExit()
        {
            var map = GridMapFactory.FromBottomUp(3, 2, FloorAt((1, 0), (2, 0), (2, 1)), (1, 0), (2, 1));

            Assert.That(map.Start, Is.EqualTo(new Pos(1, 1)));
            Assert.That(map.Exit, Is.EqualTo(new Pos(2, 0)));
            Assert.That(map[map.Exit].Type, Is.EqualTo(CellType.Exit));
        }

        [Test, Property("Spec", "MAP-06")]
        public void FromBottomUp_ClosedEdgeBetweenFloors_ThrowsThinWall()
        {
            // (0,0)과 (1,0) 사이 경계만 닫힘
            Func<int, int, Dir, bool> isOpen = (x, y, d) => !(x == 0 && y == 0 && d == Dir.Right);

            var ex = Assert.Throws<ArgumentException>(() =>
                GridMapFactory.FromBottomUp(2, 1, FloorAt((0, 0), (1, 0)), (0, 0), (1, 0), null, isOpen));
            Assert.That(ex.Message, Does.Contain("얇은 벽"));
            Assert.That(ex.Message, Does.Contain("(0,0)"));
        }

        [Test, Property("Spec", "MAP-06")]
        public void FromBottomUp_ClosedVerticalEdge_UsesBottomUpUp()
        {
            // 바닥-위 기준 (0,0)의 위쪽(+y) 경계가 닫힘
            Func<int, int, Dir, bool> isOpen = (x, y, d) => !(x == 0 && y == 0 && d == Dir.Up);

            Assert.Throws<ArgumentException>(() =>
                GridMapFactory.FromBottomUp(1, 2, FloorAt((0, 0), (0, 1)), (0, 0), (0, 1), null, isOpen));
        }

        [Test, Property("Spec", "MAP-06")]
        public void FromBottomUp_AllEdgesOpen_DoesNotThrow()
        {
            Func<int, int, Dir, bool> isOpen = (x, y, d) => true;

            Assert.DoesNotThrow(() =>
                GridMapFactory.FromBottomUp(2, 2, FloorAt((0, 0), (1, 0), (1, 1)), (0, 0), (1, 1), null, isOpen));
        }

        [Test, Property("Spec", "MAP-07")]
        public void FromBottomUp_Objects_ConvertPositionAndDirection()
        {
            var floor = FloorAt((0, 0), (1, 0), (2, 0), (3, 0), (4, 0), (5, 0), (6, 0));
            var objects = new[]
            {
                new ObjectPlacement(1, 0, ObjectKind.OneWay, 0),   // North
                new ObjectPlacement(2, 0, ObjectKind.Laser, 1),    // East
                new ObjectPlacement(3, 0, ObjectKind.Lever, 2),
                new ObjectPlacement(4, 0, ObjectKind.Door, 2),
                new ObjectPlacement(5, 0, ObjectKind.Spike, 0),
                new ObjectPlacement(6, 0, ObjectKind.Fragment, 0),
            };

            var map = GridMapFactory.FromBottomUp(7, 2, floor, (0, 0), (0, 0), objects);

            // 높이 2 → 바닥-위 y=0 은 GridMap Y=1
            Assert.That(map[new Pos(1, 1)], Is.EqualTo(new Tile(CellType.OneWay, (int)Dir.Up)));
            Assert.That(map[new Pos(2, 1)], Is.EqualTo(new Tile(CellType.Laser, (int)Dir.Right)));
            Assert.That(map[new Pos(3, 1)], Is.EqualTo(new Tile(CellType.Lever, 2)));
            Assert.That(map[new Pos(4, 1)], Is.EqualTo(new Tile(CellType.Door, 2)));
            Assert.That(map[new Pos(5, 1)].Type, Is.EqualTo(CellType.Spike));
            Assert.That(map[new Pos(6, 1)].Type, Is.EqualTo(CellType.Fragment));
            Assert.That(map.Lasers, Is.EqualTo(new[] { new Pos(2, 1) }));
            Assert.That(map.Fragments, Is.EqualTo(new[] { new Pos(6, 1) }));
        }

        [Test, Property("Spec", "MAP-08")]
        public void FromBottomUp_ObjectOnWall_Throws()
        {
            var objects = new[] { new ObjectPlacement(1, 1, ObjectKind.Spike, 0) };

            Assert.Throws<ArgumentException>(() =>
                GridMapFactory.FromBottomUp(2, 2, FloorAt((0, 0), (1, 0)), (0, 0), (1, 0), objects));
        }

        [Test, Property("Spec", "MAP-08")]
        public void FromBottomUp_ObjectOutOfBounds_Throws()
        {
            var objects = new[] { new ObjectPlacement(5, 0, ObjectKind.Spike, 0) };

            Assert.Throws<ArgumentException>(() =>
                GridMapFactory.FromBottomUp(2, 1, FloorAt((0, 0), (1, 0)), (0, 0), (1, 0), objects));
        }

        [Test, Property("Spec", "MAP-08")]
        public void FromBottomUp_ObjectOnStartOrExit_Throws()
        {
            var floor = FloorAt((0, 0), (1, 0), (2, 0));

            Assert.Throws<ArgumentException>(() =>
                GridMapFactory.FromBottomUp(3, 1, floor, (0, 0), (2, 0), new[] { new ObjectPlacement(0, 0, ObjectKind.Spike, 0) }));
            Assert.Throws<ArgumentException>(() =>
                GridMapFactory.FromBottomUp(3, 1, floor, (0, 0), (2, 0), new[] { new ObjectPlacement(2, 0, ObjectKind.Spike, 0) }));
        }

        [Test, Property("Spec", "MAP-08")]
        public void FromBottomUp_TwoObjectsOnSameCell_Throws()
        {
            var objects = new[]
            {
                new ObjectPlacement(1, 0, ObjectKind.Spike, 0),
                new ObjectPlacement(1, 0, ObjectKind.Lever, 0),
            };

            Assert.Throws<ArgumentException>(() =>
                GridMapFactory.FromBottomUp(3, 1, FloorAt((0, 0), (1, 0), (2, 0)), (0, 0), (2, 0), objects));
        }

        [Test, Property("Spec", "MAP-08")]
        public void FromBottomUp_StartOrExitNotFloor_Throws()
        {
            var floor = FloorAt((0, 0), (1, 0));

            Assert.Throws<ArgumentException>(() => GridMapFactory.FromBottomUp(3, 1, floor, (2, 0), (1, 0)));
            Assert.Throws<ArgumentException>(() => GridMapFactory.FromBottomUp(3, 1, floor, (0, 0), (2, 0)));
        }
    }
}
