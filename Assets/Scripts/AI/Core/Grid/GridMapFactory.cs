using System;
using System.Collections.Generic;

namespace TeachAI.Core
{
    /// <summary>
    /// 바닥-위 좌표(친구 MapData 방식: 왼쪽 아래 (0,0), 위쪽 +y, 벽은 칸 사이 경계)를 GridMap으로 바꾼다.
    /// 명세: docs/ai/01-map-input-and-steps.md §2·§3
    /// </summary>
    public static class GridMapFactory
    {
        /// <param name="isFloor">바닥-위 (x, y)가 걸을 수 있는 칸(방·통로)인지.</param>
        /// <param name="isOpen">
        /// 선택. 바닥-위 (x, y)에서 dir 쪽 경계가 열려 있는지 (Dir.Up = +y).
        /// 주면 "이웃한 두 바닥 칸 사이는 항상 열려 있다"는 전제를 검사한다.
        /// </param>
        public static GridMap FromBottomUp(int width, int height, Func<int, int, bool> isFloor,
            (int X, int Y) start, (int X, int Y) exit,
            IEnumerable<ObjectPlacement> objects = null, Func<int, int, Dir, bool> isOpen = null)
        {
            if (isFloor == null) throw new ArgumentNullException(nameof(isFloor));
            var map = new GridMap(width, height);
            Pos ToGrid(int x, int y) => new Pos(x, height - 1 - y);
            bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < width && y < height;
            bool Floor(int x, int y) => InBounds(x, y) && isFloor(x, y);

            for (int x = 0; x < width; x++)
                for (int y = 0; y < height; y++)
                    if (isFloor(x, y)) map[ToGrid(x, y)] = new Tile(CellType.Floor);

            if (isOpen != null) CheckNoThinWalls(width, height, Floor, isOpen);

            if (!Floor(start.X, start.Y)) throw new ArgumentException("시작 칸이 바닥이 아닙니다: " + Text(start.X, start.Y));
            if (!Floor(exit.X, exit.Y)) throw new ArgumentException("출구 칸이 바닥이 아닙니다: " + Text(exit.X, exit.Y));
            map.Start = ToGrid(start.X, start.Y);
            map.Exit = ToGrid(exit.X, exit.Y);
            map[map.Exit] = new Tile(CellType.Exit);

            if (objects != null) PlaceObjects(map, objects, Floor, ToGrid, start, exit);
            return map;
        }

        private static void CheckNoThinWalls(int width, int height, Func<int, int, bool> floor, Func<int, int, Dir, bool> isOpen)
        {
            for (int x = 0; x < width; x++)
                for (int y = 0; y < height; y++)
                {
                    if (!floor(x, y)) continue;
                    if (floor(x + 1, y) && !isOpen(x, y, Dir.Right)) throw ThinWall(x, y, x + 1, y);
                    if (floor(x, y + 1) && !isOpen(x, y, Dir.Up)) throw ThinWall(x, y, x, y + 1);
                }
        }

        private static ArgumentException ThinWall(int x, int y, int nx, int ny)
        {
            return new ArgumentException("얇은 벽: " + Text(x, y) + "와 " + Text(nx, ny) + " 사이 경계가 닫혀 있습니다. " +
                                         "이웃한 바닥 칸 사이는 열려 있어야 칸 단위 맵으로 바꿀 수 있습니다.");
        }

        private static void PlaceObjects(GridMap map, IEnumerable<ObjectPlacement> objects, Func<int, int, bool> floor,
            Func<int, int, Pos> toGrid, (int X, int Y) start, (int X, int Y) exit)
        {
            var used = new HashSet<(int, int)>();
            foreach (var o in objects)
            {
                if (!floor(o.X, o.Y)) throw new ArgumentException("오브젝트가 바닥 칸이 아닌 곳에 있습니다: " + o);
                if ((o.X, o.Y) == start || (o.X, o.Y) == exit) throw new ArgumentException("시작·출구 칸에는 오브젝트를 놓을 수 없습니다: " + o);
                if (!used.Add((o.X, o.Y))) throw new ArgumentException("한 칸에 오브젝트가 두 개 있습니다: " + o);
                map.Place(toGrid(o.X, o.Y), TileOf(o));
            }
        }

        private static Tile TileOf(ObjectPlacement o)
        {
            switch (o.Kind)
            {
                case ObjectKind.Lever: return new Tile(CellType.Lever, o.Param);
                case ObjectKind.Door: return new Tile(CellType.Door, o.Param);
                case ObjectKind.Spike: return new Tile(CellType.Spike);
                case ObjectKind.Fragment: return new Tile(CellType.Fragment);
                case ObjectKind.OneWay: return new Tile(CellType.OneWay, (int)DirOf(o));
                case ObjectKind.Laser: return new Tile(CellType.Laser, (int)DirOf(o));
                default: throw new ArgumentException("알 수 없는 오브젝트 종류: " + o);
            }
        }

        /// <summary>바닥-위 방향(North=0, East=1, South=2, West=3) → GridMap 방향. Y를 뒤집어도 "위"는 화면 위라서 순서가 같다.</summary>
        private static Dir DirOf(ObjectPlacement o)
        {
            if (!Dirs.IsValid(o.Param)) throw new ArgumentException("방향 값은 0~3이어야 합니다: " + o);
            return (Dir)o.Param;
        }

        private static string Text(int x, int y) { return "(" + x + "," + y + ")"; }
    }
}
