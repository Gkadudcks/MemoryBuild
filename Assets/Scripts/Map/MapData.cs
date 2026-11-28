using System.Collections.Generic;
using UnityEngine;

namespace MemoryLabyrinth.Map
{
    /// <summary>상하좌우 방향. 좌표는 왼쪽 아래가 (0,0), 위쪽이 +y.</summary>
    public enum Dir { North = 0, East = 1, South = 2, West = 3 }

    public static class DirUtil
    {
        static readonly Vector2Int[] offsets =
        {
            new Vector2Int(0, 1), new Vector2Int(1, 0), new Vector2Int(0, -1), new Vector2Int(-1, 0)
        };

        public static readonly Dir[] All = { Dir.North, Dir.East, Dir.South, Dir.West };

        public static Vector2Int Offset(this Dir d) => offsets[(int)d];
        public static Dir Opposite(this Dir d) => (Dir)(((int)d + 2) % 4);
    }

    /// <summary>
    /// 칸 종류. Empty = 벽(갈 수 없음), Obstacle = 방 안의 장애물(바닥 위 소품 더미, 갈 수 없음).
    /// </summary>
    public enum CellKind { Empty, Room, Corridor, Obstacle }

    /// <summary>방 테두리의 출입구 후보: 방 안의 칸 + 바깥으로 나가는 방향.</summary>
    public struct DoorSlot
    {
        public Vector2Int Cell;
        public Dir Dir;
        public Vector2Int Outside => Cell + Dir.Offset();

        public DoorSlot(Vector2Int cell, Dir dir) { Cell = cell; Dir = dir; }
    }

    /// <summary>오브젝트를 놓을 수 있는 자리 종류.</summary>
    public enum SlotType
    {
        /// <summary>방 출입구 바로 바깥 통로 칸 (철창·문 후보)</summary>
        Doorway,
        /// <summary>통로의 곧은 구간 가운데 (가시·일방통행 턱 후보)</summary>
        CorridorStraight,
        /// <summary>곁가지 막다른 끝 (기억의 조각 후보)</summary>
        DeadEnd,
    }

    /// <summary>오브젝트 후보 자리.</summary>
    public struct ObjectSlot
    {
        public SlotType Type;
        public Vector2Int Cell;
        /// <summary>Doorway: 방에서 통로로 나가는 방향 / CorridorStraight: 통로가 뻗은 축(North 또는 East)</summary>
        public Dir Dir;
    }

    /// <summary>맵에 배치된 방 하나.</summary>
    public class PlacedRoom
    {
        public int Id;
        public string TemplateName;
        public RectInt Bounds;
        /// <summary>방이 들어 있는 슬롯 좌표.</summary>
        public Vector2Int Slot;
        public readonly List<Vector2Int> Cells = new List<Vector2Int>();
        /// <summary>방 안의 장애물 칸.</summary>
        public readonly List<Vector2Int> Obstacles = new List<Vector2Int>();
        /// <summary>출입구 후보 (테두리 칸 + 바깥 방향).</summary>
        public readonly List<DoorSlot> DoorSlots = new List<DoorSlot>();
        /// <summary>실제로 뚫린 출입구.</summary>
        public readonly List<DoorSlot> Doors = new List<DoorSlot>();
        /// <summary>템플릿에 'S'로 표시된 시작 칸 (맵 좌표). 없으면 null.</summary>
        public Vector2Int? MarkedStart;

        public int Degree => Doors.Count;
        public bool IsDeadEnd => Doors.Count == 1;
    }

    /// <summary>
    /// 격자 맵 데이터. 벽은 칸 사이의 경계에 있다.
    /// - hWalls[x, y] : 칸 (x, y)의 아래쪽(남쪽) 경계. 크기 W x (H+1)
    /// - vWalls[x, y] : 칸 (x, y)의 왼쪽(서쪽) 경계. 크기 (W+1) x H
    /// 처음에는 모든 경계가 벽이고, 생성기가 필요한 곳만 연다.
    /// </summary>
    public class MapData
    {
        public readonly int Width;
        public readonly int Height;

        readonly CellKind[,] kinds;
        readonly int[,] roomIds;
        readonly bool[,] hWalls;
        readonly bool[,] vWalls;

        public readonly List<PlacedRoom> Rooms = new List<PlacedRoom>();

        /// <summary>곁가지 막다른 끝 칸들.</summary>
        public readonly List<Vector2Int> BranchEnds = new List<Vector2Int>();
        /// <summary>곁가지에 속한 통로 칸들.</summary>
        public readonly HashSet<Vector2Int> BranchCells = new HashSet<Vector2Int>();
        /// <summary>오브젝트 후보 자리 (생성 마지막에 계산).</summary>
        public readonly List<ObjectSlot> ObjectSlots = new List<ObjectSlot>();

        /// <summary>슬롯 격자 정보 (그리기용).</summary>
        public int SlotCols, SlotRows;
        public Vector2Int SlotSize;

        /// <summary>고정 시작 방의 Id. 시작 방 템플릿을 안 쓰면 -1.</summary>
        public int StartRoomId = -1;
        public Vector2Int Start;
        /// <summary>도착 지점 = 문 (다음 스테이지로 넘어가는 곳). 도착 방 가운데.</summary>
        public Vector2Int Goal;
        /// <summary>문이 있는 방의 Id.</summary>
        public int GoalRoomId = -1;
        /// <summary>시작 → 도착 최단 걸음 수 (BFS). 계산 전이면 -1.</summary>
        public int ShortestPath = -1;
        public int Seed;

        public MapData(int width, int height)
        {
            Width = width;
            Height = height;
            kinds = new CellKind[width, height];
            roomIds = new int[width, height];
            hWalls = new bool[width, height + 1];
            vWalls = new bool[width + 1, height];

            for (int x = 0; x < width; x++)
                for (int y = 0; y < height; y++)
                    roomIds[x, y] = -1;
            for (int x = 0; x < width; x++)
                for (int y = 0; y <= height; y++)
                    hWalls[x, y] = true;
            for (int x = 0; x <= width; x++)
                for (int y = 0; y < height; y++)
                    vWalls[x, y] = true;
        }

        public bool InBounds(Vector2Int c) => c.x >= 0 && c.y >= 0 && c.x < Width && c.y < Height;

        public CellKind GetKind(Vector2Int c) => InBounds(c) ? kinds[c.x, c.y] : CellKind.Empty;
        public void SetKind(Vector2Int c, CellKind k) => kinds[c.x, c.y] = k;
        /// <summary>걸어 다닐 수 있는 칸 (방·통로).</summary>
        public bool IsFloor(Vector2Int c)
        {
            var k = GetKind(c);
            return k == CellKind.Room || k == CellKind.Corridor;
        }

        /// <summary>바닥 타일이 깔리는 칸 (방·통로·장애물). 그리기와 얇은 벽 검사용.</summary>
        public bool IsGround(Vector2Int c) => GetKind(c) != CellKind.Empty;

        public int RoomIdAt(Vector2Int c) => InBounds(c) ? roomIds[c.x, c.y] : -1;
        public void SetRoomId(Vector2Int c, int id) => roomIds[c.x, c.y] = id;

        /// <summary>칸 c의 d쪽 경계에 벽이 있는지. 맵 바깥 경계는 항상 벽.</summary>
        public bool HasWall(Vector2Int c, Dir d)
        {
            switch (d)
            {
                case Dir.North: return hWalls[c.x, c.y + 1];
                case Dir.South: return hWalls[c.x, c.y];
                case Dir.East: return vWalls[c.x + 1, c.y];
                default: return vWalls[c.x, c.y];
            }
        }

        public void SetWall(Vector2Int c, Dir d, bool wall)
        {
            var n = c + d.Offset();
            if (!InBounds(c) || !InBounds(n)) return; // 맵 테두리는 열지 않는다
            switch (d)
            {
                case Dir.North: hWalls[c.x, c.y + 1] = wall; break;
                case Dir.South: hWalls[c.x, c.y] = wall; break;
                case Dir.East: vWalls[c.x + 1, c.y] = wall; break;
                default: vWalls[c.x, c.y] = wall; break;
            }
        }

        /// <summary>두 인접 칸 사이 경계를 연다.</summary>
        public void Open(Vector2Int a, Vector2Int b)
        {
            foreach (var d in DirUtil.All)
            {
                if (a + d.Offset() == b) { SetWall(a, d, false); return; }
            }
        }

        /// <summary>c에서 d로 한 칸 이동 가능한지 (게임 이동 규칙과 같다).</summary>
        public bool CanMove(Vector2Int c, Dir d)
        {
            var n = c + d.Offset();
            return InBounds(n) && !HasWall(c, d) && IsFloor(n);
        }

        /// <summary>열린 경계 수 (갈림길 판정용).</summary>
        public int OpenSides(Vector2Int c)
        {
            int count = 0;
            foreach (var d in DirUtil.All)
                if (CanMove(c, d)) count++;
            return count;
        }

        /// <summary>from에서 각 칸까지 걸음 수. 갈 수 없으면 -1.</summary>
        public int[,] Distances(Vector2Int from)
        {
            var dist = new int[Width, Height];
            for (int x = 0; x < Width; x++)
                for (int y = 0; y < Height; y++)
                    dist[x, y] = -1;
            if (!IsFloor(from)) return dist;

            var queue = new Queue<Vector2Int>();
            dist[from.x, from.y] = 0;
            queue.Enqueue(from);
            while (queue.Count > 0)
            {
                var c = queue.Dequeue();
                foreach (var d in DirUtil.All)
                {
                    if (!CanMove(c, d)) continue;
                    var n = c + d.Offset();
                    if (dist[n.x, n.y] >= 0) continue;
                    dist[n.x, n.y] = dist[c.x, c.y] + 1;
                    queue.Enqueue(n);
                }
            }
            return dist;
        }

        /// <summary>통로 칸 중 한 방향만 열린 칸(막다른 길 끝) 목록.</summary>
        public List<Vector2Int> CorridorDeadEnds()
        {
            var list = new List<Vector2Int>();
            for (int x = 0; x < Width; x++)
                for (int y = 0; y < Height; y++)
                {
                    var c = new Vector2Int(x, y);
                    if (GetKind(c) == CellKind.Corridor && OpenSides(c) == 1) list.Add(c);
                }
            return list;
        }

        /// <summary>통로 칸 중 3방향 이상 열린 칸(갈림길) 수.</summary>
        public int CountCorridorJunctions()
        {
            int count = 0;
            for (int x = 0; x < Width; x++)
                for (int y = 0; y < Height; y++)
                {
                    var c = new Vector2Int(x, y);
                    if (GetKind(c) == CellKind.Corridor && OpenSides(c) >= 3) count++;
                }
            return count;
        }
    }
}
