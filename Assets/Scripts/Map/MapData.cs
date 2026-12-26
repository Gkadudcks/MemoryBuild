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
        /// <summary>왼쪽으로 90도 (북 → 서).</summary>
        public static Dir Left(this Dir d) => (Dir)(((int)d + 3) % 4);
        /// <summary>오른쪽으로 90도 (북 → 동).</summary>
        public static Dir Right(this Dir d) => (Dir)(((int)d + 1) % 4);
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

    /// <summary>
    /// 오브젝트를 놓을 수 있는 자리 종류. 오브젝트는 방 안에만 놓는다 (복도·갈림길에는 놓지 않음).
    /// </summary>
    public enum SlotType
    {
        /// <summary>방 바닥 (가시·일방통행 턱·레버 후보). 출입구 칸과 시작·도착 칸은 제외</summary>
        RoomFloor,
        /// <summary>방 출입구 칸, 방 안쪽 (철창 후보)</summary>
        Doorway,
        /// <summary>출입구가 1개뿐인 막다른 방의 가운데 (기억의 조각 후보)</summary>
        DeadEndRoom,
    }

    /// <summary>오브젝트 후보 자리.</summary>
    public struct ObjectSlot
    {
        public SlotType Type;
        public Vector2Int Cell;
        /// <summary>Doorway: 방에서 복도로 나가는 방향</summary>
        public Dir Dir;
        /// <summary>자리가 속한 방</summary>
        public int RoomId;
    }

    /// <summary>복도 갈림길 종류 (회의 그림 기준).</summary>
    /// <summary>방 가구 종류 (벽가에 놓여 지나갈 수 없는 칸).</summary>
    public enum DecorKind { Crates, Barrels, Pots, Bookshelf, WeaponRack, Cabinet, Pillar, LowWall, Crystal, Chest, TorchPillar }

    /// <summary>
    /// 방 하나에 들어가는 장애물 조합 (여러 개를 합칠 수 있음). 예: Spike | Turret = 가시 줄 + 포탑.
    /// OneWay 가 들어가면 조각 방(막다른 방)을 일방통행 미로로 만들고, 나머지는 함께 넣는 장애물.
    /// 없으면 지나가는 장애물 방.
    /// </summary>
    [System.Flags]
    public enum RoomFeature { None = 0, Spike = 1, Turret = 2, Lever = 4, OneWay = 8 }

    /// <summary>방 종류. 장애물 방은 안쪽 구조와 장애물이 정해져 있다.</summary>
    public enum RoomType { Normal, Spike, Turret, OneWay, Lever, Fragment }

    /// <summary>
    /// 게임 오브젝트 종류. 순서와 Param 뜻은 AI 쪽 TeachAI.Core.ObjectKind와 같다
    /// (레버·문: 짝 번호 0~2 / 일방통행: 지나갈 수 있는 방향 / 레이저: 0턴 빛줄기 방향 / 그 밖: 0).
    /// </summary>
    public enum MapObjectKind { Lever, Door, OneWay, Spike, Laser, Fragment }

    /// <summary>맵 위 오브젝트 하나 (MapData 좌표).</summary>
    public struct MapObject
    {
        public Vector2Int Cell;
        public MapObjectKind Kind;
        public int Param;
        public MapObject(Vector2Int cell, MapObjectKind kind, int param) { Cell = cell; Kind = kind; Param = param; }
    }

    /// <summary>방 안 가구 하나 (이 칸은 장애물이 된다).</summary>
    public class Decor
    {
        public Vector2Int Cell;
        public DecorKind Kind;
        public int RoomId;
    }

    public enum JunctionType
    {
        /// <summary>ㅏ자: 복도가 계속 이어지고 옆으로 한 갈래</summary>
        Side,
        /// <summary>T자: 들어온 복도가 양옆 두 갈래로 나뉨 (직진 없음)</summary>
        T,
        /// <summary>다갈래: 한 지점에서 세 갈래 이상</summary>
        Multi,
    }

    /// <summary>복도 갈림길 하나.</summary>
    public struct Junction
    {
        public Vector2Int Cell;
        public JunctionType Type;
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
        /// <summary>방 종류 (장애물 방이면 안쪽 구조·장애물이 정해짐).</summary>
        public RoomType Type = RoomType.Normal;
        /// <summary>이 방에 들어간 장애물 조합 (Type 은 대표 하나).</summary>
        public RoomFeature Features = RoomFeature.None;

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

        /// <summary>복도 갈림길들. 갈라진 길은 모두 방으로 이어진다.</summary>
        /// <summary>게임 오브젝트 (가시·포탑·일방통행·레버·철창·조각).</summary>
        public readonly List<MapObject> Objects = new List<MapObject>();
        /// <summary>흔적(발자국) 칸: 갈림길에서 조각까지. 바닥 그림이라 길을 막지 않는다.</summary>
        public readonly List<Vector2Int> Trail = new List<Vector2Int>();

        /// <summary>c 칸의 오브젝트 (없으면 null).</summary>
        public MapObject? ObjectAt(Vector2Int c)
        {
            foreach (var o in Objects) if (o.Cell == c) return o;
            return null;
        }

        /// <summary>방 가구 (장애물 칸).</summary>
        public readonly List<Decor> Decors = new List<Decor>();
        public readonly List<Junction> Junctions = new List<Junction>();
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

        /// <summary>
        /// 칸이 속한 방 (방 바닥·장애물 칸이면 방 Id, 복도나 벽이면 -1).
        /// 카메라가 "지금 방 안인지 복도인지" 판단할 때 쓴다.
        /// </summary>
        public PlacedRoom RoomAt(Vector2Int c)
        {
            int id = RoomIdAt(c);
            return id >= 0 ? Rooms[id] : null;
        }

        /// <summary>
        /// 영역 rect만 잘라낸 새 맵 (좌표는 rect 왼쪽 아래가 0,0). 방·시작·도착 정보도 옮긴다.
        /// 갈림길·오브젝트 후보는 옮기지 않는다 (자른 뒤에 계산).
        /// </summary>
        public MapData Cropped(RectInt rect)
        {
            var off = new Vector2Int(rect.x, rect.y);
            var m = new MapData(rect.width, rect.height)
            {
                StartRoomId = StartRoomId, GoalRoomId = GoalRoomId, Seed = Seed,
                SlotCols = SlotCols, SlotRows = SlotRows, SlotSize = SlotSize,
                Start = Start - off, Goal = Goal - off, ShortestPath = ShortestPath,
            };
            for (int x = 0; x < rect.width; x++)
                for (int y = 0; y < rect.height; y++)
                {
                    var src = new Vector2Int(x, y) + off;
                    if (!InBounds(src)) continue;
                    m.kinds[x, y] = kinds[src.x, src.y];
                    m.roomIds[x, y] = roomIds[src.x, src.y];
                }
            for (int x = 0; x < rect.width; x++)
                for (int y = 0; y < rect.height; y++)
                {
                    var c = new Vector2Int(x, y);
                    var src = c + off;
                    if (!InBounds(src)) continue;
                    if (!HasWall(src, Dir.North)) m.SetWall(c, Dir.North, false);
                    if (!HasWall(src, Dir.East)) m.SetWall(c, Dir.East, false);
                }
            foreach (var r in Rooms)
            {
                var n = new PlacedRoom
                {
                    Id = r.Id, TemplateName = r.TemplateName, Slot = r.Slot,
                    Bounds = new RectInt(r.Bounds.x - off.x, r.Bounds.y - off.y, r.Bounds.width, r.Bounds.height),
                    MarkedStart = r.MarkedStart.HasValue ? r.MarkedStart.Value - off : (Vector2Int?)null,
                };
                foreach (var c in r.Cells) n.Cells.Add(c - off);
                foreach (var c in r.Obstacles) n.Obstacles.Add(c - off);
                foreach (var d in r.DoorSlots) n.DoorSlots.Add(new DoorSlot(d.Cell - off, d.Dir));
                foreach (var d in r.Doors) n.Doors.Add(new DoorSlot(d.Cell - off, d.Dir));
                m.Rooms.Add(n);
            }
            return m;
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
