using System;
using System.Collections.Generic;
using UnityEngine;

namespace MemoryLabyrinth.Map
{
    /// <summary>
    /// 자라나는 미로 방식 맵 생성기 (격자 틀 없음).
    /// 1) 시작 방을 놓고, 출입구에서 복도를 뻗는다. 복도는 길이·꺾임(일직선 / ㄱ자 / ㄹ자)이 제각각이다.
    /// 2) 복도 끝은 둘 중 하나:
    ///    - 방: 끝에 출입구가 맞닿도록 새 방을 붙인다.
    ///    - 갈림길: ㅏ자(직진 + 옆 한 갈래) / T자(양옆) / 다갈래(직진 + 양옆) → 갈래마다 다시 1)부터.
    ///    갈래는 모두 결국 방으로 끝난다 (막다른 복도 없음). 막히면 되돌리고 다른 모양으로 다시 시도.
    /// 3) 방이 모자라면 기존 방의 빈 출입구나 곧은 복도 옆(ㅏ자)에서 더 뻗는다.
    /// 4) 고리: 가까운 복도·방 사이를 일직선 복도로 이어 길이 다시 합쳐지는 곳을 만든다.
    /// 5) 시작 방에서 가장 먼 방이 도착 방(문은 방 가운데). 실제 쓴 영역만 잘라낸다.
    /// 복도는 출입구 말고는 다른 바닥에 붙지 않는다 (얇은 벽 금지 → 두꺼운 벽 에셋으로 그림).
    /// 오브젝트 후보 자리는 방 안에서만 (복도·갈림길에는 놓지 않음).
    /// </summary>
    public class MapGenerator
    {
        const int BranchTries = 10;
        const int MaxDepth = 6;
        /// <summary>방과 방 사이 최소 빈 칸 수 (대각선 포함). 크게 둘수록 복도가 길어짐</summary>
        const int RoomSpacing = 3;
        /// <summary>방 하나의 최대 출입구 수 (많으면 방이 복도 교차로처럼 보임)</summary>
        const int MaxDoorsPerRoom = 2;
        /// <summary>갈림길끼리 최소 거리 (대각선 포함 칸 수). 가까이 몰리면 사다리·격자처럼 보임</summary>
        const int JunctionSpacing = 3;
        /// <summary>고리 복도의 최소 길이 (칸)</summary>
        const int MinLoopLength = 4;
        /// <summary>고리로 잇는 두 곳이 원래 길로 최소 몇 걸음 떨어져 있어야 하는지</summary>
        const int MinLoopDetour = 12;

        readonly HashSet<Vector2Int> junctionCells = new HashSet<Vector2Int>();

        System.Random rng;
        MapData map;
        StageMapSettings s;
        int targetRooms;
        /// <summary>아직 끝나지 않은 갈래 수 (갈래마다 방이 최소 하나 필요)</summary>
        int pending;
        readonly Stack<Action> undo = new Stack<Action>();

        /// <summary>마지막으로 생성에 실패한 원인 (디버그 표시용).</summary>
        public string LastFailReason { get; private set; } = "";

        /// <summary>마지막 Generate 호출에서 실패 후 다시 시도한 횟수.</summary>
        public int LastAttempts { get; private set; }

        /// <summary>마지막 맵에서 실제로 만든 고리 수.</summary>
        public int LastLoops { get; private set; }

        /// <summary>방은 모두 직사각형 (꾸밈은 나중에 가구·오브젝트 배치로).</summary>
        public MapData Generate(StageMapSettings settings, int seed, int maxAttempts = 300)
        {
            rng = new System.Random(seed);
            for (int attempt = 1; attempt <= maxAttempts; attempt++)
            {
                var result = TryGenerate(settings);
                if (result != null)
                {
                    result.Seed = seed;
                    LastAttempts = attempt;
                    return result;
                }
            }
            LastAttempts = maxAttempts;
            return null;
        }

        MapData TryGenerate(StageMapSettings settings)
        {
            s = settings;
            map = new MapData(s.maxWidth, s.maxHeight);
            undo.Clear();
            junctionCells.Clear();
            var area = new Vector2Int(s.roomWidth.y, s.roomHeight.y);
            targetRooms = rng.Next(s.minRooms, s.maxRooms + 1);

            // 1) 시작 방
            var startShape = PickShape(s, area);
            // 시작 방은 범위 가운데 근처: 사방으로 갈래를 뻗을 자리가 있어야 다갈래가 잘 생김 (다 만든 뒤 쓴 영역만 잘라냄)
            int sx = (s.maxWidth - startShape.Width) / 2 + rng.Next(-3, 4);
            int sy = (s.maxHeight - startShape.Height) / 2 + rng.Next(-3, 4);
            if (sx < 1 || sy < 1 || sx + startShape.Width > s.maxWidth - 1 || sy + startShape.Height > s.maxHeight - 1)
            { LastFailReason = "start room does not fit the map"; return null; }
            var start = Place(map, startShape, new Vector2Int(sx, sy));
            map.StartRoomId = 0;

            // 2) 시작 방에서 맵 안쪽을 향하는 출입구로 첫 갈래
            if (targetRooms > 1)
            {
                var center = new Vector2(s.maxWidth * 0.5f, s.maxHeight * 0.5f);
                var doors = start.DoorSlots.FindAll(d => !IsCornerDoor(start.Bounds, d));
                if (doors.Count == 0) doors = new List<DoorSlot>(start.DoorSlots);
                Shuffle(doors);
                doors.Sort((a, b) => Facing(b, center).CompareTo(Facing(a, center)));
                bool ok = false;
                for (int i = 0; i < doors.Count && i < 4 && !ok; i++)
                {
                    pending = 1;
                    ok = Branch(doors[i].Cell, doors[i].Dir, 0, start, doors[i], null, s.multiWeight > 0); // 다갈래 앞은 곧은 복도
                }
                if (!ok) { LastFailReason = "could not grow the first corridor"; return null; }

                // 3) 방이 모자라면 더 뻗기
                for (int tries = 0; tries < 60 && map.Rooms.Count < targetRooms; tries++) GrowMore();
                if (map.Rooms.Count < s.minRooms) { LastFailReason = $"only {map.Rooms.Count} rooms fit (min {s.minRooms})"; return null; }

                // 4) 고리
                LastLoops = 0;
                for (int k = 0; k < s.extraLoops; k++) if (AddLoop()) LastLoops++;

                // 도착 방 = 시작 방에서 걸어서 가장 먼 방
                var dist = map.Distances(CenterCell(start));
                int best = -1;
                foreach (var room in map.Rooms)
                {
                    if (room.Id == 0) continue;
                    var c = CenterCell(room);
                    if (dist[c.x, c.y] > best) { best = dist[c.x, c.y]; map.GoalRoomId = room.Id; }
                }
            }
            else map.GoalRoomId = 0;

            // 5) 쓴 영역만 잘라내기 (테두리 1칸 여유)
            int minX = int.MaxValue, minY = int.MaxValue, maxX = -1, maxY = -1;
            for (int x = 0; x < map.Width; x++)
                for (int y = 0; y < map.Height; y++)
                    if (map.IsGround(new Vector2Int(x, y)))
                    { minX = Math.Min(minX, x); minY = Math.Min(minY, y); maxX = Math.Max(maxX, x); maxY = Math.Max(maxY, y); }
            map = map.Cropped(new RectInt(minX - 1, minY - 1, maxX - minX + 3, maxY - minY + 3));

            PickStartAndGoal(map);
            if (map.ShortestPath <= 0) { LastFailReason = "goal unreachable"; return null; }

            // 방 꾸미기: 벽가에 가구 (장애물). 시작·도착·출입구 앞은 비우고, 방 안이 끊기지 않게
            PlaceFurniture(map);
            var afterDecor = map.Distances(map.Start);
            map.ShortestPath = afterDecor[map.Goal.x, map.Goal.y];
            if (map.ShortestPath <= 0) { LastFailReason = "goal blocked by furniture"; return null; }

            // 갈림길: 세 갈래 이상 열린 복도 칸. 종류는 "시작 쪽에서 들어올 때" 기준
            for (int x = 0; x < map.Width; x++)
                for (int y = 0; y < map.Height; y++)
                {
                    var c = new Vector2Int(x, y);
                    if (map.GetKind(c) == CellKind.Corridor && map.OpenSides(c) >= 3)
                        map.Junctions.Add(new Junction { Cell = c });
                }
            ClassifyJunctions(map);
            int multi = map.Junctions.FindAll(jn => jn.Type == JunctionType.Multi).Count;
            if (multi < s.minMultiJunctions)
            { LastFailReason = $"only {multi} multi junctions (min {s.minMultiJunctions})"; return null; }
            if (map.Junctions.Count < s.minJunctions)
            { LastFailReason = $"only {map.Junctions.Count} corridor junctions (min {s.minJunctions})"; return null; }

            ComputeObjectSlots(map);
            return map;
        }

        static float Facing(DoorSlot d, Vector2 center)
        {
            var o = d.Dir.Offset();
            return (center.x - d.Cell.x) * o.x + (center.y - d.Cell.y) * o.y;
        }

        /// <summary>방 모서리 칸의 출입구인지 (모서리 출입구는 방이 복도처럼 보여서 피한다). 방 변이 2칸 이하면 모서리도 허용.</summary>
        static bool IsCornerDoor(RectInt b, DoorSlot d)
        {
            bool horizontalWall = d.Dir == Dir.North || d.Dir == Dir.South;
            if (horizontalWall) return b.width >= 3 && (d.Cell.x == b.xMin || d.Cell.x == b.xMax - 1);
            return b.height >= 3 && (d.Cell.y == b.yMin || d.Cell.y == b.yMax - 1);
        }

        /// <summary>c 근처(JunctionSpacing칸 미만)에 이미 갈림길이 있는지.</summary>
        bool NearJunction(Vector2Int c)
        {
            foreach (var j in junctionCells)
                if (Math.Max(Math.Abs(j.x - c.x), Math.Abs(j.y - c.y)) < JunctionSpacing) return true;
            return false;
        }

        void MarkJunction(Vector2Int c)
        {
            if (!junctionCells.Add(c)) return;
            undo.Push(() => junctionCells.Remove(c));
        }

        // ───────────── 되돌리기 ─────────────

        void Rollback(int mark)
        {
            while (undo.Count > mark) undo.Pop()();
        }

        void CarveCell(Vector2Int c)
        {
            map.SetKind(c, CellKind.Corridor);
            undo.Push(() =>
            {
                map.SetKind(c, CellKind.Empty);
                foreach (var d in DirUtil.All) map.SetWall(c, d, true);
            });
        }

        void OpenEdge(Vector2Int a, Vector2Int b)
        {
            map.Open(a, b);
            undo.Push(() =>
            {
                foreach (var d in DirUtil.All)
                    if (a + d.Offset() == b) map.SetWall(a, d, true);
            });
        }

        void AddDoor(PlacedRoom room, DoorSlot door)
        {
            room.Doors.Add(door);
            undo.Push(() => room.Doors.RemoveAt(room.Doors.Count - 1));
        }

        PlacedRoom PlaceRoom(RoomShape shape, Vector2Int origin)
        {
            var room = Place(map, shape, origin);
            undo.Push(() =>
            {
                foreach (var c in room.Cells) RemoveCell(c);
                foreach (var c in room.Obstacles) RemoveCell(c);
                map.Rooms.RemoveAt(map.Rooms.Count - 1);
            });
            return room;
        }

        void RemoveCell(Vector2Int c)
        {
            map.SetKind(c, CellKind.Empty);
            map.SetRoomId(c, -1);
            foreach (var d in DirUtil.All) map.SetWall(c, d, true);
        }

        // ───────────── 복도 뻗기 ─────────────

        /// <summary>
        /// from(방 출입구 칸 또는 갈림길 칸)에서 dir로 복도 한 갈래를 뻗고, 끝을 방이나 갈림길로 마무리한다.
        /// 실패하면 이 갈래로 바뀐 것은 모두 되돌린다.
        /// </summary>
        /// <param name="bendTo">값이 있으면 옆으로 몇 칸 간 뒤 이 방향으로 꺾는다 (다갈래 양옆 갈래: 방이 앞쪽 왼·오른쪽으로 퍼지게)</param>
        bool Branch(Vector2Int from, Dir dir, int depth, PlacedRoom fromRoom, DoorSlot fromDoor, Dir? bendTo = null, bool forceStraight = false)
        {
            for (int attempt = 0; attempt < BranchTries; attempt++)
            {
                int mark = undo.Count;
                var path = RandomPath(from, dir, depth > 0 || fromRoom == null, out Dir endDir, bendTo, forceStraight);
                if (path == null) continue;

                if (fromRoom != null) AddDoor(fromRoom, fromDoor);
                foreach (var c in path) CarveCell(c);
                OpenEdge(from, path[0]);
                for (int i = 1; i < path.Count; i++) OpenEdge(path[i - 1], path[i]);
                var end = path[path.Count - 1];

                // 시작 방에서 나온 첫 복도 끝: 자리가 넓을 때 다갈래(한 길 → 세 갈래)를 먼저 시도
                bool firstFromStart = fromRoom != null && fromRoom.Id == 0 && depth == 0 && s.multiWeight > 0;
                bool tryJunctionFirst = firstFromStart || (depth < MaxDepth && rng.NextDouble() < s.junctionChance);
                if (tryJunctionFirst && TryJunction(end, endDir, depth, firstFromStart ? JunctionType.Multi : (JunctionType?)null)) return true;
                if (TryRoomAt(end, endDir)) return true;
                if (!tryJunctionFirst && depth < MaxDepth && map.Rooms.Count + pending < targetRooms
                    && TryJunction(end, endDir, depth)) return true;
                Rollback(mark);
            }
            return false;
        }

        /// <summary>
        /// from에서 dir로 시작하는 복도 칸들. 일직선 / ㄱ자 / ㄹ자, 길이는 corridorLength 범위.
        /// 다른 바닥·이미 고른 칸에 옆으로 붙으면 null.
        /// </summary>
        List<Vector2Int> RandomPath(Vector2Int from, Dir dir, bool fromCorridor, out Dir endDir, Dir? bendTo = null, bool forceStraight = false)
        {
            endDir = dir;
            int len = rng.Next(s.corridorLength.x, s.corridorLength.y + 1);
            var segs = new List<(Dir, int)>();
            double r = rng.NextDouble();
            Dir side = rng.Next(2) == 0 ? dir.Left() : dir.Right();
            if (bendTo.HasValue)
            {
                // 옆으로 넉넉히 벌린 뒤 앞으로 꺾기 (ㄱ자)
                segs.Add((dir, rng.Next(8, 12)));
                segs.Add((bendTo.Value, rng.Next(2, 5)));
                endDir = bendTo.Value;
            }
            else if (forceStraight) segs.Add((dir, len));
            else if (len >= 3 && r < s.turnChance)
            {
                int a = rng.Next(fromCorridor ? 2 : 1, len);
                if (a >= len) a = len - 1;
                segs.Add((dir, a)); segs.Add((side, len - a));
                endDir = side;
            }
            else if (len >= 4 && r < s.turnChance + s.zigzagChance)
            {
                int a = rng.Next(1, len - 2), b = rng.Next(1, len - a);
                segs.Add((dir, a)); segs.Add((side, b)); segs.Add((dir, len - a - b));
            }
            else segs.Add((dir, len));

            var path = new List<Vector2Int>();
            var inPath = new HashSet<Vector2Int>();
            var prev = from;
            foreach (var (d, n) in segs)
                for (int i = 0; i < n; i++)
                {
                    var c = prev + d.Offset();
                    if (!Free(c, prev, inPath)) return null;
                    path.Add(c); inPath.Add(c);
                    prev = c;
                }
            return path;
        }

        /// <summary>c를 복도로 파도 되는지: 맵 안(테두리 1칸 제외), 비어 있고, prev 말고는 옆에 바닥이 없음.</summary>
        bool Free(Vector2Int c, Vector2Int prev, HashSet<Vector2Int> inPath)
        {
            if (c.x < 1 || c.y < 1 || c.x > map.Width - 2 || c.y > map.Height - 2) return false;
            if (map.IsGround(c) || (inPath != null && inPath.Contains(c))) return false;
            foreach (var d in DirUtil.All)
            {
                var n = c + d.Offset();
                if (n == prev) continue;
                if (map.IsGround(n) || (inPath != null && inPath.Contains(n))) return false;
            }
            // 옆으로 2칸 거리에도 바닥이 없어야 함 → 벽 한 칸 사이로 나란히 붙은 복도(빗살 모양) 방지
            var move = new Vector2Int(c.x - prev.x, c.y - prev.y);
            var perp = new Vector2Int(move.y, move.x);
            foreach (var n in new[] { c + perp + perp, c - perp - perp })
                if (map.IsGround(n) || (inPath != null && inPath.Contains(n))) return false;
            return true;
        }

        /// <summary>복도 끝(end, 방향 dir) 바로 앞 칸을 갈림길로 만들고 갈래를 뻗는다.</summary>
        /// <param name="first">이 종류를 먼저 시도 (허용된 종류일 때)</param>
        bool TryJunction(Vector2Int end, Dir dir, int depth, JunctionType? first = null)
        {
            var j = end + dir.Offset();
            if (!Free(j, end, null) || NearJunction(j)) return false;
            // 갈림길 바로 앞 세 칸은 곧게 들어와야 함 (꺾이자마자 갈라지면 갈래가 들어온 복도에 붙음)
            var back = end - dir.Offset();
            if (!map.CanMove(end, dir.Opposite()) || !map.CanMove(back, dir.Opposite())) return false;

            // 종류 고르기 (가중치)
            var types = new List<(JunctionType, float)>
            {
                (JunctionType.Side, s.sideWeight), (JunctionType.T, s.tWeight), (JunctionType.Multi, s.multiWeight),
            };
            var order = new List<JunctionType>();
            while (types.Count > 0)
            {
                float sum = 0; foreach (var t in types) sum += t.Item2;
                if (sum <= 0) break;
                double pick = rng.NextDouble() * sum;
                int idx = 0;
                for (; idx < types.Count - 1; idx++) { pick -= types[idx].Item2; if (pick < 0) break; }
                order.Add(types[idx].Item1);
                types.RemoveAt(idx);
            }

            if (first.HasValue && order.Remove(first.Value)) order.Insert(0, first.Value);
            foreach (var type in order)
            {
                var outs = new List<Dir>();
                Dir side = rng.Next(2) == 0 ? dir.Left() : dir.Right();
                if (type == JunctionType.Side) { outs.Add(dir); outs.Add(side); }
                else if (type == JunctionType.T) { outs.Add(dir.Left()); outs.Add(dir.Right()); }
                else { outs.Add(dir); outs.Add(dir.Left()); outs.Add(dir.Right()); }

                int extra = outs.Count - 1;
                if (map.Rooms.Count + pending + extra > targetRooms) continue;

                int mark = undo.Count;
                CarveCell(j);
                MarkJunction(j);
                OpenEdge(end, j);
                pending += extra;
                Shuffle(outs);
                bool ok = true;
                foreach (var d in outs)
                {
                    // 다갈래: 양옆 갈래는 옆으로 벌렸다가 앞으로 꺾어서, 방 셋이 앞쪽에 부채꼴로 펼쳐지게
                    Dir? bend = type == JunctionType.Multi && d != dir ? dir : (Dir?)null;
                    bool straightOnly = type == JunctionType.Multi && d == dir;
                    if (!Branch(j, d, depth + 1, null, default, bend, straightOnly)) { ok = false; break; }
                }
                if (ok) return true;
                pending -= extra;
                Rollback(mark);
            }
            return false;
        }

        /// <summary>복도 끝(end, 방향 dir)에 출입구가 맞닿도록 새 방을 붙인다.</summary>
        bool TryRoomAt(Vector2Int end, Dir dir)
        {
            var doorCell = end + dir.Offset();
            var area = new Vector2Int(s.roomWidth.y, s.roomHeight.y);
            for (int tries = 0; tries < 8; tries++)
            {
                var shape = PickShape(s, area);
                var slots = new List<DoorSlot>();
                var local = new RectInt(0, 0, shape.Width, shape.Height);
                foreach (var d in shape.DoorSlots())
                    if (d.Dir == dir.Opposite() && !IsCornerDoor(local, d)) slots.Add(d);
                Shuffle(slots);
                foreach (var slot in slots)
                {
                    var origin = doorCell - slot.Cell;
                    if (!RoomFits(shape, origin, end, doorCell)) continue;
                    var room = PlaceRoom(shape, origin);
                    var door = new DoorSlot(doorCell, dir.Opposite());
                    AddDoor(room, door);
                    OpenEdge(doorCell, end);
                    pending--;
                    undo.Push(() => pending++);
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// 방 칸이 모두 비어 있고, 둘레 1칸에 다른 바닥이 없어야 한다 (출입구 앞 복도 끝 칸만 예외).
        /// 다른 방과는 대각선까지 포함해 RoomSpacing칸 이상 띄운다.
        /// </summary>
        bool RoomFits(RoomShape shape, Vector2Int origin, Vector2Int end, Vector2Int doorCell)
        {
            var cells = new HashSet<Vector2Int>();
            foreach (var c in shape.FloorCells()) cells.Add(origin + c);
            foreach (var c in shape.ObstacleCells()) cells.Add(origin + c);
            foreach (var c in cells)
            {
                if (c.x < 1 || c.y < 1 || c.x > map.Width - 2 || c.y > map.Height - 2) return false;
                if (map.IsGround(c)) return false;
                foreach (var d in DirUtil.All)
                {
                    var n = c + d.Offset();
                    if (cells.Contains(n)) continue;
                    if (n == end && c == doorCell) continue;
                    if (map.IsGround(n)) return false;
                }
                // 다른 방과는 대각선 포함 RoomSpacing칸 이상 떨어져야 함
                // (모서리가 맞닿으면 벽 타일이 겹쳐 그릴 타일이 없고, 3x3 시야로 옆 방이 보임)
                for (int dx = -RoomSpacing; dx <= RoomSpacing; dx++)
                    for (int dy = -RoomSpacing; dy <= RoomSpacing; dy++)
                        if (map.RoomIdAt(new Vector2Int(c.x + dx, c.y + dy)) >= 0) return false;
            }
            return true;
        }

        /// <summary>방이 모자랄 때: 기존 방의 빈 출입구 또는 곧은 복도 칸 옆(ㅏ자)에서 한 갈래 더 뻗는다.</summary>
        void GrowMore()
        {
            pending = 1;
            if (rng.NextDouble() < 0.5)
            {
                var room = map.Rooms[rng.Next(map.Rooms.Count)];
                if (room.Id == 0 && rng.NextDouble() < 0.7) return; // 시작 방은 되도록 출입구 하나
                if (room.Doors.Count >= MaxDoorsPerRoom) return;
                var doors = room.DoorSlots.FindAll(d => !IsCornerDoor(room.Bounds, d));
                Shuffle(doors);
                foreach (var door in doors)
                {
                    if (room.Doors.Exists(d => d.Cell == door.Cell)) continue;
                    if (map.IsGround(door.Outside)) continue;
                    if (Branch(door.Cell, door.Dir, 1, room, door)) return;
                    return;
                }
            }
            else
            {
                var straight = StraightCorridorCells();
                if (straight.Count == 0) return;
                var (c, along) = straight[rng.Next(straight.Count)];
                if (NearJunction(c)) return;
                var d = rng.Next(2) == 0 ? along.Left() : along.Right();
                int mark = undo.Count;
                MarkJunction(c);
                if (!Branch(c, d, 1, null, default)) Rollback(mark);
            }
        }

        /// <summary>곧게 지나가는 복도 칸 (양 끝이 열려 있고 옆은 닫힌 칸)과 그 방향.</summary>
        List<(Vector2Int, Dir)> StraightCorridorCells()
        {
            var list = new List<(Vector2Int, Dir)>();
            for (int x = 0; x < map.Width; x++)
                for (int y = 0; y < map.Height; y++)
                {
                    var c = new Vector2Int(x, y);
                    if (map.GetKind(c) != CellKind.Corridor || map.OpenSides(c) != 2) continue;
                    if (map.CanMove(c, Dir.North) && map.CanMove(c, Dir.South)) list.Add((c, Dir.North));
                    else if (map.CanMove(c, Dir.East) && map.CanMove(c, Dir.West)) list.Add((c, Dir.East));
                }
            return list;
        }

        /// <summary>
        /// 고리: 곧은 복도 칸에서 옆으로 복도를 내서(일직선 / ㄱ자 / ㄹ자) 다른 곧은 복도나 방 출입구에 닿으면 잇는다.
        /// 원래 길로는 멀리 돌아가야 하는 곳끼리만 이어서, 작은 네모·사다리 모양 대신 미로 같은 고리를 만든다.
        /// </summary>
        bool AddLoop()
        {
            // 출발: 두 갈래만 열린 복도 칸(곧은 칸·꺾이는 칸)의 막힌 쪽
            var starts = new List<Vector2Int>();
            for (int x = 0; x < map.Width; x++)
                for (int y = 0; y < map.Height; y++)
                {
                    var cc = new Vector2Int(x, y);
                    if (map.GetKind(cc) == CellKind.Corridor && map.OpenSides(cc) == 2) starts.Add(cc);
                }
            for (int tries = 0; tries < 300 && starts.Count > 0; tries++)
            {
                var c = starts[rng.Next(starts.Count)];
                if (NearJunction(c)) continue;
                var closed = new List<Dir>();
                foreach (var cd in DirUtil.All) if (!map.CanMove(c, cd) && !map.IsGround(c + cd.Offset())) closed.Add(cd);
                if (closed.Count == 0) continue;
                var d = closed[rng.Next(closed.Count)];

                // 이동 방향 계획: 앞으로 a칸 → (확률로) 옆으로 b칸 → 다시 앞으로, 그 뒤로는 닿을 때까지 직진
                var plan = new List<Dir>();
                int a1 = rng.Next(1, 5);
                for (int i = 0; i < a1; i++) plan.Add(d);
                if (rng.NextDouble() < 0.7)
                {
                    var side = rng.Next(2) == 0 ? d.Left() : d.Right();
                    int b1 = rng.Next(1, 6);
                    for (int i = 0; i < b1; i++) plan.Add(side);
                    if (rng.NextDouble() < 0.5) d = side; // ㄱ자로 끝 (꺾인 쪽으로 계속)
                }
                for (int i = 0; i < 8; i++) plan.Add(d);

                var cells = new List<Vector2Int>();
                var inPath = new HashSet<Vector2Int>();
                var prev = c;
                for (int i = 0; i < plan.Count; i++)
                {
                    var dir = plan[i];
                    var q = prev + dir.Offset();
                    if (q.x < 1 || q.y < 1 || q.x > map.Width - 2 || q.y > map.Height - 2) break;
                    if (map.IsGround(q))
                    {
                        if (cells.Count + 1 < MinLoopLength) break;
                        // 닿는 곳: 두 갈래만 열린 복도 칸 (곧은 칸이든 꺾이는 칸이든 → 세 갈래가 됨)
                        bool corridorOk = map.GetKind(q) == CellKind.Corridor && map.OpenSides(q) == 2
                            && !NearJunction(q) && Math.Max(Math.Abs(q.x - c.x), Math.Abs(q.y - c.y)) >= JunctionSpacing;
                        var room = map.RoomAt(q);
                        bool roomOk = room != null && map.GetKind(q) == CellKind.Room
                            && room.DoorSlots.Exists(x => x.Cell == q && x.Dir == dir.Opposite() && !IsCornerDoor(room.Bounds, x))
                            && !room.Doors.Exists(x => x.Cell == q) && room.Doors.Count < MaxDoorsPerRoom;
                        if (!corridorOk && !roomOk) break;
                        // 원래 길로 멀리 돌아가야 하는 곳끼리만
                        var dist = map.Distances(c);
                        if (dist[q.x, q.y] >= 0 && dist[q.x, q.y] < MinLoopDetour) break;

                        foreach (var cell in cells) CarveCell(cell);
                        MarkJunction(c);
                        if (corridorOk) MarkJunction(q);
                        var from = c;
                        foreach (var cell in cells) { OpenEdge(from, cell); from = cell; }
                        OpenEdge(from, q);
                        if (roomOk) AddDoor(room, new DoorSlot(q, dir.Opposite()));
                        return true;
                    }

                    // 빈 칸: 들어온 칸과 다음에 갈 칸 말고는 옆에 바닥이 없어야 하고, 옆 2칸 거리도 비어 있어야 함
                    var next = q + (i + 1 < plan.Count ? plan[i + 1] : dir).Offset();
                    bool ok = !inPath.Contains(q);
                    foreach (var nd in DirUtil.All)
                    {
                        var n = q + nd.Offset();
                        if (n == prev || n == next) continue;
                        if (map.IsGround(n) || inPath.Contains(n)) { ok = false; break; }
                    }
                    var perp = dir.Left().Offset();
                    if (ok && (map.IsGround(q + perp + perp) || map.IsGround(q - perp - perp))) ok = false;
                    if (!ok) break;
                    cells.Add(q); inPath.Add(q);
                    prev = q;
                }
            }
            return false;
        }

        // ───────────── 방 ─────────────

        /// <summary>roomWidth × roomHeight 범위의 랜덤 직사각형 방.</summary>
        RoomShape PickShape(StageMapSettings s, Vector2Int area)
        {
            int maxW = Math.Min(s.roomWidth.y, area.x), maxH = Math.Min(s.roomHeight.y, area.y);
            int minW = Math.Min(s.roomWidth.x, maxW), minH = Math.Min(s.roomHeight.x, maxH);
            return RoomShape.Rect(rng.Next(minW, maxW + 1), rng.Next(minH, maxH + 1));
        }

        static PlacedRoom Place(MapData map, RoomShape shape, Vector2Int origin)
        {
            var room = new PlacedRoom
            {
                Id = map.Rooms.Count,
                TemplateName = shape.Name,
                Bounds = new RectInt(origin.x, origin.y, shape.Width, shape.Height),
            };
            foreach (var local in shape.FloorCells())
            {
                var c = origin + local;
                room.Cells.Add(c);
                map.SetKind(c, CellKind.Room);
                map.SetRoomId(c, room.Id);
            }
            foreach (var local in shape.ObstacleCells())
            {
                var c = origin + local;
                room.Obstacles.Add(c);
                map.SetKind(c, CellKind.Obstacle);
                map.SetRoomId(c, room.Id);
            }
            foreach (var c in room.Cells) // 방 안 바닥끼리 경계는 전부 연다 (장애물 쪽은 닫힌 채)
            {
                var east = c + Dir.East.Offset();
                var north = c + Dir.North.Offset();
                if (map.RoomIdAt(east) == room.Id && map.IsFloor(east)) map.Open(c, east);
                if (map.RoomIdAt(north) == room.Id && map.IsFloor(north)) map.Open(c, north);
            }
            foreach (var slot in shape.DoorSlots())
                room.DoorSlots.Add(new DoorSlot(origin + slot.Cell, slot.Dir));
            if (shape.StartCell.HasValue) room.MarkedStart = origin + shape.StartCell.Value;

            map.Rooms.Add(room);
            return room;
        }

        /// <summary>시작 칸에서의 거리로 각 갈림길에 "들어오는 다리"를 찾아 ㅏ자 / T자 / 다갈래를 정한다.</summary>
        static void ClassifyJunctions(MapData map)
        {
            var dist = map.Distances(map.Start);
            for (int i = 0; i < map.Junctions.Count; i++)
            {
                var c = map.Junctions[i].Cell;
                var open = new List<Dir>();
                foreach (var d in DirUtil.All) if (map.CanMove(c, d)) open.Add(d);
                JunctionType type;
                if (open.Count >= 4) type = JunctionType.Multi;
                else
                {
                    Dir missing = Dir.North;
                    foreach (var d in DirUtil.All) if (!open.Contains(d)) missing = d;
                    Dir stem = missing.Opposite();
                    Dir entry = open[0];
                    int best = int.MaxValue;
                    foreach (var d in open)
                    {
                        var n = c + d.Offset();
                        int dd = dist[n.x, n.y];
                        if (dd >= 0 && dd < best) { best = dd; entry = d; }
                    }
                    type = entry == stem ? JunctionType.T : JunctionType.Side;
                }
                map.Junctions[i] = new Junction { Cell = c, Type = type };
            }
        }

        // ───────────── 5) 시작·도착 ─────────────

        /// <summary>
        /// 시작: 시작 방 안에서 도착 방과 가장 먼 칸 ('S' 표시가 있으면 그 칸).
        /// 도착(문): 반대쪽 모서리 슬롯에 있는 도착 방의 가운데 칸.
        /// 방이 하나뿐이면 시작은 한쪽 구석, 문은 걸어서 가장 먼 칸.
        /// </summary>
        void PickStartAndGoal(MapData map)
        {
            var startRoom = map.Rooms[map.StartRoomId];

            if (map.Rooms.Count == 1)
            {
                // 방 영역 네 구석 중 하나에 가장 가까운 칸에서 시작
                var b = startRoom.Bounds;
                float cornerX = rng.Next(2) == 0 ? b.xMin : b.xMax - 1, cornerY = rng.Next(2) == 0 ? b.yMin : b.yMax - 1;
                map.Start = startRoom.MarkedStart ?? Nearest(startRoom.Cells, cornerX, cornerY);
                var d1 = map.Distances(map.Start);
                int best1 = -1;
                foreach (var c in startRoom.Cells)
                    if (d1[c.x, c.y] > best1) { best1 = d1[c.x, c.y]; map.Goal = c; }
                map.GoalRoomId = startRoom.Id;
                map.ShortestPath = best1;
                return;
            }

            var goalRoom = map.Rooms[map.GoalRoomId];
            map.Goal = CenterCell(goalRoom);

            if (startRoom.MarkedStart.HasValue) map.Start = startRoom.MarkedStart.Value;
            else
            {
                // 문에서 가장 먼 시작 방 칸 (직선 거리 기준 → 반대쪽 구석)
                float best = -1;
                foreach (var c in startRoom.Cells)
                {
                    int dx = c.x - map.Goal.x, dy = c.y - map.Goal.y;
                    float d = dx * dx + dy * dy;
                    if (d > best) { best = d; map.Start = c; }
                }
            }
            map.ShortestPath = map.Distances(map.Start)[map.Goal.x, map.Goal.y];
        }

        static Vector2Int Nearest(List<Vector2Int> cells, float px, float py)
        {
            var best = cells[0];
            float bestD = float.MaxValue;
            foreach (var c in cells)
            {
                float d = (c.x - px) * (c.x - px) + (c.y - py) * (c.y - py);
                if (d < bestD) { bestD = d; best = c; }
            }
            return best;
        }

        /// <summary>방 영역 가운데에 가장 가까운 바닥 칸 (가운데가 비어 있는 방도 OK).</summary>
        static Vector2Int CenterCell(PlacedRoom room)
        {
            float cx = room.Bounds.x + (room.Bounds.width - 1) * 0.5f;
            float cy = room.Bounds.y + (room.Bounds.height - 1) * 0.5f;
            var best = room.Cells[0];
            float bestD = float.MaxValue;
            foreach (var c in room.Cells)
            {
                float d = (c.x - cx) * (c.x - cx) + (c.y - cy) * (c.y - cy);
                if (d < bestD) { bestD = d; best = c; }
            }
            return best;
        }

        // ───────────── 오브젝트 후보 자리 ─────────────

        /// <summary>
        /// 오브젝트는 방 안에만 놓는다.
        /// - Doorway: 출입구 칸 (방 안쪽) — 철창 후보
        /// - DeadEndRoom: 출입구 1개인 막다른 방의 가운데 — 기억의 조각 후보 (시작·도착 방 제외)
        /// - RoomFloor: 그 밖의 방 바닥 — 가시·일방통행 턱·레버 후보 (출입구 칸, 시작·도착 칸 제외)
        /// </summary>
        /// <summary>
        /// 방마다 벽가 칸에 가구를 놓는다 (그 칸은 장애물이 되어 지나갈 수 없음).
        /// - 출입구 칸과 그 바로 옆, 시작·도착 칸, 막다른 방 가운데는 비운다
        /// - 가구끼리는 바로 붙이지 않고, 놓은 뒤에도 방 안 바닥이 모두 이어져 있어야 한다
        /// - 북쪽 벽 줄: 책장·무기 거치대·수납장 위주 / 나머지 벽가: 통·항아리·상자
        /// </summary>
        void PlaceFurniture(MapData map)
        {
            map.Decors.Clear();
            foreach (var room in map.Rooms)
            {
                var b = room.Bounds;
                int n = Math.Min(s.maxFurniturePerRoom, (int)Math.Round(room.Cells.Count * s.furnitureDensity));
                if (n <= 0) continue;

                var keep = new HashSet<Vector2Int> { map.Start, map.Goal };
                foreach (var door in room.Doors)
                {
                    keep.Add(door.Cell);
                    foreach (var d in DirUtil.All) keep.Add(door.Cell + d.Offset());
                }
                bool special = room.Id == map.StartRoomId || room.Id == map.GoalRoomId;
                if (room.IsDeadEnd && !special) keep.Add(CenterCell(room));

                var candidates = room.Cells.FindAll(c =>
                    !keep.Contains(c) && (c.x == b.xMin || c.x == b.xMax - 1 || c.y == b.yMin || c.y == b.yMax - 1));
                Shuffle(candidates);
                // 반쯤은 모서리부터 채운다
                if (rng.Next(2) == 0)
                {
                    var corners = candidates.FindAll(c => IsCorner(b, c));
                    candidates.RemoveAll(c => IsCorner(b, c));
                    candidates.InsertRange(0, corners);
                }

                int placed = 0;
                foreach (var c in candidates)
                {
                    if (placed >= n) break;
                    bool touching = false;
                    foreach (var d in DirUtil.All)
                        if (map.GetKind(c + d.Offset()) == CellKind.Obstacle) touching = true;
                    if (touching) continue;

                    map.SetKind(c, CellKind.Obstacle);
                    if (!RoomConnected(map, room, c))
                    {
                        map.SetKind(c, CellKind.Room);
                        continue;
                    }
                    foreach (var d in DirUtil.All) map.SetWall(c, d, true);
                    room.Cells.Remove(c);
                    room.Obstacles.Add(c);
                    map.Decors.Add(new Decor { Cell = c, RoomId = room.Id, Kind = PickDecor(c.y == b.yMax - 1) });
                    placed++;
                }
            }
        }

        static bool IsCorner(RectInt b, Vector2Int c) =>
            (c.x == b.xMin || c.x == b.xMax - 1) && (c.y == b.yMin || c.y == b.yMax - 1);

        DecorKind PickDecor(bool northWall)
        {
            var pool = northWall
                ? new[] { DecorKind.Bookshelf, DecorKind.Bookshelf, DecorKind.WeaponRack, DecorKind.Cabinet, DecorKind.Barrels, DecorKind.Pots }
                : new[] { DecorKind.Barrels, DecorKind.Pots, DecorKind.Crates };
            return pool[rng.Next(pool.Length)];
        }

        /// <summary>removed 칸을 뺀 방 바닥 칸들이 모두 이어져 있는지.</summary>
        static bool RoomConnected(MapData map, PlacedRoom room, Vector2Int removed)
        {
            Vector2Int? first = null;
            int total = 0;
            foreach (var c in room.Cells)
                if (c != removed) { total++; if (!first.HasValue) first = c; }
            if (!first.HasValue) return false;
            var seen = new HashSet<Vector2Int> { first.Value };
            var queue = new Queue<Vector2Int>();
            queue.Enqueue(first.Value);
            while (queue.Count > 0)
            {
                var c = queue.Dequeue();
                foreach (var d in DirUtil.All)
                {
                    var n = c + d.Offset();
                    if (n == removed || seen.Contains(n) || map.RoomIdAt(n) != room.Id || map.GetKind(n) != CellKind.Room) continue;
                    if (map.HasWall(c, d)) continue;
                    seen.Add(n);
                    queue.Enqueue(n);
                }
            }
            return seen.Count == total;
        }

        static void ComputeObjectSlots(MapData map)
        {
            map.ObjectSlots.Clear();
            foreach (var room in map.Rooms)
            {
                var doorCells = new HashSet<Vector2Int>();
                foreach (var door in room.Doors)
                {
                    doorCells.Add(door.Cell);
                    map.ObjectSlots.Add(new ObjectSlot { Type = SlotType.Doorway, Cell = door.Cell, Dir = door.Dir, RoomId = room.Id });
                }

                bool special = room.Id == map.StartRoomId || room.Id == map.GoalRoomId;
                Vector2Int? deadEndCenter = null;
                if (room.IsDeadEnd && !special)
                {
                    deadEndCenter = CenterCell(room);
                    map.ObjectSlots.Add(new ObjectSlot { Type = SlotType.DeadEndRoom, Cell = deadEndCenter.Value, RoomId = room.Id });
                }

                foreach (var c in room.Cells)
                {
                    if (doorCells.Contains(c) || c == map.Start || c == map.Goal) continue;
                    if (deadEndCenter.HasValue && c == deadEndCenter.Value) continue;
                    map.ObjectSlots.Add(new ObjectSlot { Type = SlotType.RoomFloor, Cell = c, RoomId = room.Id });
                }
            }
        }

        // ───────────── 유틸 ─────────────

        void Shuffle<T>(IList<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }
}
