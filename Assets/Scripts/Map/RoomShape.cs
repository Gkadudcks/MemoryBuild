using System;
using System.Collections.Generic;
using UnityEngine;

namespace MemoryLabyrinth.Map
{
    /// <summary>
    /// 방 템플릿의 모양 데이터 (Unity 의존 최소화).
    /// 레이아웃 문자열 규칙 (첫 줄이 방의 맨 위):
    ///   '.' 바닥
    ///   'D' 바닥 + 출입구 후보 (테두리 쪽으로 통로가 붙을 수 있음)
    ///   'S' 바닥 + 시작 칸 (시작 방 템플릿용, 없으면 가운데 칸)
    ///   '#' 또는 ' ' 방이 아님 (ㄱ자, ㄷ자 같은 모양용)
    ///   방 바깥과 이어지지 않고 바닥에 둘러싸인 '#'은 장애물 칸 (소품 더미 등으로 그림, 지나갈 수 없음)
    /// 'D'가 하나도 없으면 테두리 바닥 칸 전부를 출입구 후보로 본다.
    /// </summary>
    public class RoomShape
    {
        public readonly string Name;
        public readonly int Width;
        public readonly int Height;
        readonly bool[,] floor;
        readonly bool[,] door;
        readonly bool[,] obstacle;
        /// <summary>'S'로 표시한 시작 칸 (방 기준 좌표). 없으면 null.</summary>
        public Vector2Int? StartCell { get; private set; }

        RoomShape(string name, int width, int height)
        {
            Name = name;
            Width = width;
            Height = height;
            floor = new bool[width, height];
            door = new bool[width, height];
            obstacle = new bool[width, height];
        }

        public bool IsFloor(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height && floor[x, y];

        public bool IsObstacle(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height && obstacle[x, y];

        public IEnumerable<Vector2Int> ObstacleCells()
        {
            for (int x = 0; x < Width; x++)
                for (int y = 0; y < Height; y++)
                    if (obstacle[x, y]) yield return new Vector2Int(x, y);
        }

        public IEnumerable<Vector2Int> FloorCells()
        {
            for (int x = 0; x < Width; x++)
                for (int y = 0; y < Height; y++)
                    if (floor[x, y]) yield return new Vector2Int(x, y);
        }

        /// <summary>출입구 후보 (방 기준 좌표). 바깥쪽이 방이 아닌 방향만.</summary>
        public IEnumerable<DoorSlot> DoorSlots()
        {
            for (int x = 0; x < Width; x++)
                for (int y = 0; y < Height; y++)
                {
                    if (!floor[x, y] || !door[x, y]) continue;
                    var c = new Vector2Int(x, y);
                    foreach (var d in DirUtil.All)
                    {
                        var n = c + d.Offset();
                        if (!IsFloor(n.x, n.y) && !IsObstacle(n.x, n.y)) yield return new DoorSlot(c, d);
                    }
                }
        }

        /// <summary>좌우 반전본. (3/4 시점이라 회전·상하 반전은 쓰지 않는다)</summary>
        public RoomShape FlipX()
        {
            var r = new RoomShape(Name + " (flip)", Width, Height);
            for (int x = 0; x < Width; x++)
                for (int y = 0; y < Height; y++)
                {
                    r.floor[Width - 1 - x, y] = floor[x, y];
                    r.door[Width - 1 - x, y] = door[x, y];
                    r.obstacle[Width - 1 - x, y] = obstacle[x, y];
                }
            if (StartCell.HasValue)
                r.StartCell = new Vector2Int(Width - 1 - StartCell.Value.x, StartCell.Value.y);
            return r;
        }

        /// <summary>단순 직사각형 방. 테두리 전부가 출입구 후보.</summary>
        public static RoomShape Rect(int width, int height)
        {
            var r = new RoomShape($"Rect {width}x{height}", width, height);
            for (int x = 0; x < width; x++)
                for (int y = 0; y < height; y++)
                    r.floor[x, y] = true;
            r.MarkBorderAsDoors();
            return r;
        }

        /// <summary>레이아웃 문자열을 읽는다. 잘못된 형식이면 null.</summary>
        public static RoomShape Parse(string name, string layout)
        {
            if (string.IsNullOrWhiteSpace(layout)) return null;
            var lines = new List<string>();
            foreach (var raw in layout.Replace("\r", "").Split('\n'))
            {
                var line = raw.TrimEnd();
                if (line.Length > 0) lines.Add(line);
            }
            if (lines.Count == 0) return null;

            int width = 0;
            foreach (var l in lines) width = Math.Max(width, l.Length);
            int height = lines.Count;

            var r = new RoomShape(name, width, height);
            bool anyDoor = false;
            bool anyFloor = false;
            for (int row = 0; row < height; row++)
            {
                int y = height - 1 - row; // 첫 줄이 맨 위
                var line = lines[row];
                for (int x = 0; x < line.Length; x++)
                {
                    char ch = line[x];
                    if (ch == '.' || ch == 'D' || ch == 'd' || ch == 'S' || ch == 's')
                    {
                        r.floor[x, y] = true;
                        anyFloor = true;
                        if (ch == 'D' || ch == 'd') { r.door[x, y] = true; anyDoor = true; }
                        if (ch == 'S' || ch == 's') r.StartCell = new Vector2Int(x, y);
                    }
                }
            }
            if (!anyFloor) return null;
            r.MarkEnclosedHolesAsObstacles();
            if (!anyDoor) r.MarkBorderAsDoors();
            return r;
        }

        /// <summary>테두리에서 바닥이 아닌 칸으로 이어지지 않는 '#'(바닥에 둘러싸인 구멍)을 장애물로 바꾼다.</summary>
        void MarkEnclosedHolesAsObstacles()
        {
            var outside = new bool[Width, Height];
            var stack = new Stack<Vector2Int>();
            for (int x = 0; x < Width; x++)
                for (int y = 0; y < Height; y++)
                    if ((x == 0 || y == 0 || x == Width - 1 || y == Height - 1) && !floor[x, y])
                    {
                        outside[x, y] = true;
                        stack.Push(new Vector2Int(x, y));
                    }
            while (stack.Count > 0)
            {
                var c = stack.Pop();
                foreach (var d in DirUtil.All)
                {
                    var n = c + d.Offset();
                    if (n.x < 0 || n.y < 0 || n.x >= Width || n.y >= Height) continue;
                    if (floor[n.x, n.y] || outside[n.x, n.y]) continue;
                    outside[n.x, n.y] = true;
                    stack.Push(n);
                }
            }
            for (int x = 0; x < Width; x++)
                for (int y = 0; y < Height; y++)
                    if (!floor[x, y] && !outside[x, y]) obstacle[x, y] = true;
        }

        void MarkBorderAsDoors()
        {
            for (int x = 0; x < Width; x++)
                for (int y = 0; y < Height; y++)
                {
                    if (!floor[x, y]) continue;
                    foreach (var d in DirUtil.All)
                    {
                        var n = new Vector2Int(x, y) + d.Offset();
                        if (!IsFloor(n.x, n.y) && !IsObstacle(n.x, n.y)) { door[x, y] = true; break; }
                    }
                }
        }
    }
}
