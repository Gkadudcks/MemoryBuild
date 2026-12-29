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
        /// <summary>일방통행 미로 방: 나오는 길(B)이 들어가는 길(A)보다 마디 몇 개 이상 길어야 하는지 (1마디 = 2칸).</summary>
        const int MazeDetourNodes = 2;
        /// <summary>통로 일방통행: 새 복도가 붙는 곳이 원래 입구에서 복도로 이만큼 이상 떨어져야 함.</summary>
        const int OneWayMinDetour = 4;
        /// <summary>통로 일방통행: 새 복도 길이 범위.</summary>
        static readonly Vector2Int OneWayLoopLength = new Vector2Int(3, 24);
        /// <summary>통로 일방통행: 돌아 나오는 길이 원래 입구 쪽보다 이만큼 이상 길어야 함.</summary>
        const int OneWayDetourMargin = 3;
        /// <summary>고리 복도가 한 번 꺾일 때 더하는 비용 (클수록 곧게).</summary>
        const int LoopTurnCost = 4;
        /// <summary>장애물을 합친 방은 보통 장애물 방보다 이만큼 더 크게 (가로·세로).</summary>
        const int ComboRoomExtra = 2;

        readonly HashSet<Vector2Int> junctionCells = new HashSet<Vector2Int>();

        System.Random rng;
        MapData map;
        StageMapSettings s;
        int targetRooms;
        /// <summary>아직 만들어야 하는 지나가는 방(출입구 2개) 수 — 장애물 방 자리</summary>
        int passNeeded;
        /// <summary>이번 맵에 넣을 지나가는 장애물 방 / 일방통행 미로 방 (StageMapSettings.Roll 결과).</summary>
        readonly List<StageMapSettings.PlannedRoom> passPlan = new List<StageMapSettings.PlannedRoom>();
        readonly List<StageMapSettings.PlannedRoom> mazePlan = new List<StageMapSettings.PlannedRoom>();
        int SmallPassCount => passPlan.FindAll(r => r.Features == RoomFeature.Lever).Count;
        int ComboPassCount => passPlan.FindAll(r => FeatureCount(r.Features) >= 2).Count;
        /// <summary>일방통행 미로 방이 될 큰 막다른 방을 몇 개 더 만들어야 하는지.</summary>
        int bigLeafNeeded;
        /// <summary>막다른 방으로 남겨둘 큰 방 (여기서 갈래를 더 뻗지 않음).</summary>
        readonly HashSet<int> keepLeaf = new HashSet<int>();
        int leverPairs;

        /// <summary>
        /// 완성된 맵 검사 (null이면 검사 안 함). 문제가 없으면 null, 있으면 이유를 돌려준다.
        /// Unity에서는 AI 쪽 MapValidator(Bridge)를 연결해서 풀 수 있는 맵인지 확인한다.
        /// </summary>
        public Func<MapData, string> Validator;
        /// <summary>아직 끝나지 않은 갈래 수 (갈래마다 방이 최소 하나 필요)</summary>
        int pending;
        readonly Stack<Action> undo = new Stack<Action>();

        /// <summary>마지막으로 생성에 실패한 원인 (디버그 표시용).</summary>
        public string LastFailReason { get; private set; } = "";

        /// <summary>마지막 Generate 호출에서 실패 후 다시 시도한 횟수.</summary>
        public int LastAttempts { get; private set; }

        /// <summary>마지막 Generate 호출에서 실패 이유별 횟수 (디버그용).</summary>
        public readonly Dictionary<string, int> FailCounts = new Dictionary<string, int>();

        /// <summary>마지막 맵에서 실제로 만든 고리 수.</summary>
        public int LastLoops { get; private set; }

        /// <summary>방은 모두 직사각형 (꾸밈은 나중에 가구·오브젝트 배치로).</summary>
        public MapData Generate(StageMapSettings settings, int seed, int maxAttempts = 300)
        {
            rng = new System.Random(seed);
            FailCounts.Clear();
            for (int attempt = 1; attempt <= maxAttempts; attempt++)
            {
                var result = TryGenerate(settings);
                if (result == null)
                {
                    string key = LastFailReason.Length > 70 ? LastFailReason.Substring(0, 70) : LastFailReason;
                    FailCounts[key] = FailCounts.TryGetValue(key, out int n) ? n + 1 : 1;
                }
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
            // 방 배치는 오브젝트와 상관없이 먼저 만든다. 오브젝트는 다 만든 뒤 AssignRooms 에서 방 크기·출입구에 맞춰 넣는다
            passPlan.Clear(); mazePlan.Clear();
            passNeeded = 0;
            bigLeafNeeded = 0;
            keepLeaf.Clear();
            leverPairs = 0;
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

            // 장애물 방·조각 방 정하고 안쪽 구조와 오브젝트 배치
            if (!AssignRooms(map)) return null;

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

            if (Validator != null)
            {
                var why = Validator(map);
                if (why != null) { LastFailReason = "validator: " + why; return null; }
            }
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
                if (TryRoomAt(end, endDir, depth)) return true;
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

        /// <summary>
        /// 복도 끝(end, 방향 dir)에 출입구가 맞닿도록 새 방을 붙인다.
        /// 장애물 방 자리가 더 필요하면 큰 방으로 만들고, 반대편 출입구로 복도를 이어 "지나가는 방"으로 만든다.
        /// </summary>
        bool TryRoomAt(Vector2Int end, Dir dir, int depth)
        {
            var doorCell = end + dir.Offset();
            var area = new Vector2Int(s.roomWidth.y, s.roomHeight.y);
            // 지나가는 방(출입구 2개)은 배치 규칙(확률)으로만 만든다. 오브젝트가 무엇이 들어갈지는 보지 않음
            bool wantPass = depth < MaxDepth && map.Rooms.Count + pending + 1 <= targetRooms && rng.NextDouble() < s.passRoomChance;
            bool wantBigLeaf = false;
            for (int tries = 0; tries < 8; tries++)
            {
                var shape = PickShape(s, area); // 모든 방은 같은 규격 (스테이지 방 크기 범위)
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
                    if (wantPass) ContinueThrough(room, dir, depth);
                    else if (wantBigLeaf)
                    {
                        bigLeafNeeded--;
                        keepLeaf.Add(room.Id);
                        int id = room.Id;
                        undo.Push(() => { bigLeafNeeded++; keepLeaf.Remove(id); });
                    }
                    return true;
                }
            }
            return false;
        }

        /// <summary>방 반대편(없으면 옆) 출입구로 복도를 한 갈래 더 뻗어 방을 "지나가는 방"으로 만든다. 실패하면 그대로 막다른 방.</summary>
        void ContinueThrough(PlacedRoom room, Dir forward, int depth)
        {
            var sides = new List<Dir> { forward };
            var lr = new List<Dir> { forward.Left(), forward.Right() };
            Shuffle(lr);
            sides.AddRange(lr);
            foreach (var side in sides)
            {
                var slots = room.DoorSlots.FindAll(d => d.Dir == side && !IsCornerDoor(room.Bounds, d));
                Shuffle(slots);
                foreach (var slot in slots.GetRange(0, Math.Min(4, slots.Count)))
                {
                    int mark = undo.Count;
                    pending++;
                    undo.Push(() => { pending--; });
                    if (Branch(slot.Cell, slot.Dir, depth + 1, room, slot)) return;
                    Rollback(mark);
                }
            }
        }

        static bool IsVertical(Dir d) => d == Dir.North || d == Dir.South;

        RoomShape PickBigShape(bool combo = false)
        {
            int extra = combo ? ComboRoomExtra : 0; // 장애물을 합친 방은 조금 더 크게
            // 방 최대 크기(roomWidth/Height 최대)를 넘지 않게 자른다 (스테이지 방 규격)
            int w = Math.Min(rng.Next(s.bigRoomWidth.x, s.bigRoomWidth.y + 1) + extra, Math.Max(s.roomWidth.y, s.bigRoomWidth.x));
            int h = Math.Min(rng.Next(s.bigRoomHeight.x, s.bigRoomHeight.y + 1) + extra, Math.Max(s.roomHeight.y, s.bigRoomHeight.x));
            return RoomShape.Rect(w, h);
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
                if (keepLeaf.Contains(room.Id)) return;            // 미로 방으로 쓸 큰 막다른 방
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
                        bool roomOk = room != null && map.GetKind(q) == CellKind.Room && !keepLeaf.Contains(room.Id)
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

        // ───────────── 장애물 방 · 조각 방 ─────────────

        /// <summary>
        /// 방 종류를 정하고 안쪽 구조·오브젝트를 놓는다.
        /// - 장애물 방(가시·포탑·일방통행·레버): 출입구 2개인 "지나가는 방" 중에서, 뒤쪽(시작에서 멀어지는 쪽)에 도착 방이나 조각 방이 있는 곳
        /// - 조각 방: 막다른 방. 조각은 가운데, 흔적은 갈림길부터 조각까지
        /// 못 맞추면 false (맵을 다시 만든다).
        /// </summary>
        bool AssignRooms(MapData map)
        {
            // 방이 다 만들어진 뒤에 오브젝트 구성을 굴린다 (맵을 다시 만들 때마다 새로)
            s.Roll(rng, passPlan, mazePlan);
            var mazeRecipes = mazePlan;
            if (passPlan.Count == 0 && s.fragmentRooms == 0 && mazeRecipes.Count == 0) return true;
            var dist = map.Distances(map.Start);

            // 각 방 뒤쪽(그 방을 지나야만 갈 수 있는) 방들
            var behind = new Dictionary<int, HashSet<int>>();
            foreach (var room in map.Rooms)
                if (room.Doors.Count >= 2) behind[room.Id] = RoomsBehind(map, room);

            var used = new HashSet<int> { map.StartRoomId, map.GoalRoomId };
            // 지나가는 장애물 방: 많이 합친 방부터 (맞는 방 찾기가 어려우니)
            // 꼭 놓을 방 먼저, 그중 많이 합친 방부터 (맞는 방 찾기가 어려우니)
            var plans = new List<StageMapSettings.PlannedRoom>(passPlan);
            plans.Sort((a, b) => a.Required != b.Required ? b.Required.CompareTo(a.Required) : FeatureCount(b.Features).CompareTo(FeatureCount(a.Features)));

            // 방 크기에 맞춰 넣기: 포탑·합친 방은 큰 방부터, 레버 방은 작은 방부터. 놓는 함수가 방이 맞는지 확인한다
            bool TryPlace(RoomFeature recipe)
            {
                bool leverOnly = recipe == RoomFeature.Lever;
                bool wantsBig = (recipe & RoomFeature.Turret) != 0 || FeatureCount(recipe) >= 2;
                var candidates = map.Rooms.FindAll(r => r.Doors.Count == 2 && !used.Contains(r.Id));
                Shuffle(candidates);
                candidates.Sort((a, b) =>
                {
                    // 도착 방이 뒤에 있는 방(꼭 지나가야 하는 방) 먼저
                    int g = behind[b.Id].Contains(map.GoalRoomId).CompareTo(behind[a.Id].Contains(map.GoalRoomId));
                    if (g != 0) return g;
                    int areaA = a.Bounds.width * a.Bounds.height, areaB = b.Bounds.width * b.Bounds.height;
                    if (leverOnly) return areaA.CompareTo(areaB);
                    if (wantsBig) return areaB.CompareTo(areaA);
                    return 0;
                });
                foreach (var room in candidates)
                {
                    var doors = new List<DoorSlot>(room.Doors);
                    doors.Sort((a, b) => dist[a.Cell.x, a.Cell.y].CompareTo(dist[b.Cell.x, b.Cell.y]));
                    DoorSlot entry = doors[0], exit = doors[1];
                    int mark = map.Objects.Count, obsMark = room.Obstacles.Count, decorMark = map.Decors.Count;
                    // 겹쳐 쌓는 순서: 포탑 → 가시(포탑 줄·열은 비움) → 철창·레버(빈 칸)
                    bool ok = true;
                    if (ok && (recipe & RoomFeature.Turret) != 0) ok = BuildTurretRoom(map, room, entry, exit);
                    if (ok && (recipe & RoomFeature.Spike) != 0) ok = BuildSpikeRoom(map, room, entry, exit);
                    if (ok && (recipe & RoomFeature.Lever) != 0) ok = BuildLeverRoom(map, room, entry, exit);
                    if (!ok)
                    {
                        map.Objects.RemoveRange(mark, map.Objects.Count - mark);
                        UndoObstacles(map, room, obsMark, decorMark);
                        continue;
                    }
                    room.Features = recipe;
                    room.Type = (recipe & RoomFeature.Turret) != 0 ? RoomType.Turret
                              : (recipe & RoomFeature.Spike) != 0 ? RoomType.Spike : RoomType.Lever;
                    used.Add(room.Id);
                    return true;
                }
                return false;
            }

            foreach (var plan in plans)
            {
                if (TryPlace(plan.Features)) continue;
                // 합친 방이 들어갈 방이 없으면 하나씩 따로 넣어 본다
                bool allPlaced = FeatureCount(plan.Features) >= 2;
                if (allPlaced)
                    foreach (RoomFeature f in new[] { RoomFeature.Turret, RoomFeature.Spike, RoomFeature.Lever })
                        if ((plan.Features & f) != 0 && !TryPlace(f)) allPlaced = false;
                if (!allPlaced && plan.Required) { LastFailReason = $"no room fits a {plan.Features} room"; return false; }
                // 최소 개수를 넘는 몫(확률로 생긴 것)은 맞는 방이 없으면 그냥 뺀다
            }

            if (s.fragmentRooms > 0)
            {
                var leaves = map.Rooms.FindAll(r => r.Doors.Count == 1 && !used.Contains(r.Id));
                // 방이 적은 스테이지: 막다른 방이 모자라면 도착 방 구석에도 조각을 둔다 (문은 조각을 다 모아야 열림)
                bool goalHolds = s.fragmentInGoalRoom && leaves.Count < s.fragmentRooms && map.GoalRoomId != map.StartRoomId;
                if (leaves.Count + (goalHolds ? 1 : 0) < s.fragmentRooms) { LastFailReason = $"only {leaves.Count} dead-end rooms for {s.fragmentRooms} fragments"; return false; }
                // 장애물 방 뒤쪽에 있는 막다른 방을 먼저 (장애물이 의미가 있게)
                var obstacleRooms = map.Rooms.FindAll(r => r.Type != RoomType.Normal);
                Shuffle(leaves);
                leaves.Sort((a, b) => CountBehind(obstacleRooms, behind, b.Id).CompareTo(CountBehind(obstacleRooms, behind, a.Id)));
                // 일방통행 미로가 필요하면 큰 막다른 방을 조각 방에 꼭 넣는다
                if (mazeRecipes.Count > 0)
                {
                    var big = leaves.FindAll(r => r.Bounds.width >= 7 && r.Bounds.height >= 7);
                    for (int i = 0; i < Math.Min(mazeRecipes.Count, big.Count); i++)
                        if (leaves.IndexOf(big[i]) >= s.fragmentRooms) { leaves.Remove(big[i]); leaves.Insert(0, big[i]); }
                }
                if (goalHolds) leaves.Insert(Math.Min(leaves.Count, s.fragmentRooms - 1), map.Rooms[map.GoalRoomId]);
                var chosen = leaves.GetRange(0, s.fragmentRooms);
                foreach (var room in chosen) BuildFragmentRoom(map, room);

                // 장애물 방마다 뒤쪽에 도착 방이나 조각 방이 있어야 함 (없으면 피해 가도 되는 장애물)
                foreach (var ob in obstacleRooms)
                {
                    bool matters = behind[ob.Id].Contains(map.GoalRoomId) || chosen.Exists(r => behind[ob.Id].Contains(r.Id));
                    if (!matters) { LastFailReason = $"{ob.Type} room guards nothing"; return false; }
                }

                // 일방통행 미로 방: 조각 방 안을 미로로 만들고, 들어가는 길과 나오는 길을 일방통행으로 나눈다
                int mazes = 0;
                var mazeCandidates = chosen.FindAll(r => r.Bounds.width >= 7 && r.Bounds.height >= 7);
                Shuffle(mazeCandidates);
                foreach (var room in mazeCandidates)
                {
                    if (mazes >= mazeRecipes.Count) break;
                    if (BuildOneWayMaze(map, room, mazeRecipes[mazes].Features)) mazes++;
                }
                int mazesRequired = mazeRecipes.FindAll(r => r.Required).Count;
                if (mazes < mazesRequired) { LastFailReason = "no fragment room fits a one-way maze"; return false; }

                // 통로 일방통행: 조각 방 입구 앞 복도는 "들어가기만", 방에서 다른 복도로 돌아 나오게
                int loopsWanted = s.oneWayCorridors.Count(rng, out int loopsRequired), loops = 0;
                var loopCandidates = chosen.FindAll(r => r.Type == RoomType.Fragment && r.Doors.Count == 1);
                Shuffle(loopCandidates);
                foreach (var room in loopCandidates)
                {
                    if (loops >= loopsWanted) break;
                    if (BuildOneWayLoop(map, room)) loops++;
                }
                if (loops < loopsRequired) { LastFailReason = "no fragment room fits a one-way corridor"; return false; }
            }

            // 통로 가시
            int spikesWanted = s.corridorSpikes.Count(rng, out int spikesRequired);
            int corridorSpikes = PlaceCorridorSpikes(map, spikesWanted);
            if (corridorSpikes < spikesRequired) { LastFailReason = "no corridor fits a spike"; return false; }
            return true;
        }

        // ───────────── 통로 오브젝트 ─────────────

        /// <summary>
        /// 통로 가시: 곧은 복도 칸에 가시 한 칸. 연달아 두 칸은 대기 없이 못 지나가서(내려가는 턴이 3턴에 한 번) 한 칸씩만,
        /// 같은 복도에 또 놓으면 3칸 이상 띄운다. 꼭 지나가는 길(시작→도착, 시작→조각) 위에만 놓아 의미가 있게.
        /// 갈림길·방 출입구 바로 앞·다른 오브젝트 옆은 피한다.
        /// </summary>
        int PlaceCorridorSpikes(MapData map, int wanted)
        {
            if (wanted <= 0) return 0;
            // 꼭 지나가는 길
            var needed = new HashSet<Vector2Int>();
            var targets = new List<Vector2Int> { map.Goal };
            foreach (var o in map.Objects) if (o.Kind == MapObjectKind.Fragment) targets.Add(o.Cell);
            foreach (var t in targets) foreach (var c in PathCells(map, map.Start, t)) needed.Add(c);

            var doorFront = new HashSet<Vector2Int>();
            foreach (var r in map.Rooms) foreach (var d in r.Doors) { doorFront.Add(d.Outside); doorFront.Add(d.Outside + d.Dir.Offset()); }

            var cands = new List<Vector2Int>();
            foreach (var c in needed)
            {
                if (map.GetKind(c) != CellKind.Corridor || doorFront.Contains(c)) continue;
                // 곧은 칸: 열린 쪽이 정확히 마주보는 두 방향 (옆으로 밟고 들어올 수 없음)
                bool ns = map.CanMove(c, Dir.North) && map.CanMove(c, Dir.South) && !map.CanMove(c, Dir.East) && !map.CanMove(c, Dir.West);
                bool ew = map.CanMove(c, Dir.East) && map.CanMove(c, Dir.West) && !map.CanMove(c, Dir.North) && !map.CanMove(c, Dir.South);
                if (!ns && !ew) continue;
                bool bad = false;
                for (int dx = -1; dx <= 1 && !bad; dx++)
                    for (int dy = -1; dy <= 1 && !bad; dy++)
                    {
                        var n = new Vector2Int(c.x + dx, c.y + dy);
                        if (!map.InBounds(n)) continue;
                        if (map.ObjectAt(n).HasValue) bad = true;
                        if (map.GetKind(n) == CellKind.Corridor && map.OpenSides(n) >= 3) bad = true;
                    }
                if (!bad) cands.Add(c);
            }
            Shuffle(cands);
            int placed = 0;
            foreach (var c in cands)
            {
                if (placed >= wanted) break;
                bool near = false;
                foreach (var o in map.Objects)
                    if (o.Kind == MapObjectKind.Spike && Math.Abs(o.Cell.x - c.x) + Math.Abs(o.Cell.y - c.y) < 3) near = true;
                if (near || map.ObjectAt(c).HasValue) continue;
                AddObject(map, c, MapObjectKind.Spike, 0);
                placed++;
            }
            return placed;
        }

        /// <summary>a → b 최단 경로 칸들 (벽만 보고).</summary>
        static List<Vector2Int> PathCells(MapData map, Vector2Int a, Vector2Int b)
        {
            var dist = map.Distances(b);
            var path = new List<Vector2Int>();
            if (dist[a.x, a.y] < 0) return path;
            var c = a;
            path.Add(c);
            while (c != b)
            {
                foreach (var d in DirUtil.All)
                {
                    if (!map.CanMove(c, d)) continue;
                    var n = c + d.Offset();
                    if (dist[n.x, n.y] == dist[c.x, c.y] - 1) { c = n; break; }
                }
                path.Add(c);
            }
            return path;
        }

        /// <summary>
        /// 통로 일방통행 (입구·출구가 정해진 통로). 조각 방 입구 바로 앞 복도 칸에 "방 쪽으로만" 일방통행을 놓고,
        /// 방의 다른 벽에 출구를 새로 뚫어 복도로 잇는다. 들어간 길로는 못 나오고 새 복도로 돌아 나와야 한다.
        /// 새 복도는 원래 입구와 같은 복도 묶음(방을 거치지 않고 닿는 복도들)에 붙어서 다른 장애물 방을 건너뛰지 않고,
        /// 돌아 나오는 길이 원래 입구로 나가는 길보다 OneWayDetourMargin 이상 길다.
        /// </summary>
        bool BuildOneWayLoop(MapData map, PlacedRoom room)
        {
            var entry = room.Doors[0];
            var outside = entry.Outside;
            if (map.GetKind(outside) != CellKind.Corridor || map.OpenSides(outside) != 2 || map.ObjectAt(outside).HasValue) return false;

            var corDist = new Dictionary<Vector2Int, int> { [outside] = 0 };
            var q = new Queue<Vector2Int>();
            q.Enqueue(outside);
            while (q.Count > 0)
            {
                var c = q.Dequeue();
                foreach (var d in DirUtil.All)
                {
                    if (!map.CanMove(c, d)) continue;
                    var n = c + d.Offset();
                    if (map.GetKind(n) != CellKind.Corridor || corDist.ContainsKey(n)) continue;
                    corDist[n] = corDist[c] + 1;
                    q.Enqueue(n);
                }
            }
            bool Attachable(Vector2Int t)
            {
                if (!corDist.TryGetValue(t, out int dd) || dd < OneWayMinDetour) return false;
                if (map.OpenSides(t) != 2 || map.ObjectAt(t).HasValue) return false;
                for (int dx = -2; dx <= 2; dx++)
                    for (int dy = -2; dy <= 2; dy++)
                    {
                        var n = new Vector2Int(t.x + dx, t.y + dy);
                        if (map.InBounds(n) && map.GetKind(n) == CellKind.Corridor && map.OpenSides(n) >= 3) return false;
                    }
                return true;
            }

            var frag = map.Objects.Find(o => o.Kind == MapObjectKind.Fragment && map.RoomIdAt(o.Cell) == room.Id);
            if (frag.Kind != MapObjectKind.Fragment || map.RoomIdAt(frag.Cell) != room.Id) return false;
            var fromFrag = map.Distances(frag.Cell);
            int viaEntry0 = fromFrag[entry.Cell.x, entry.Cell.y] + 1;

            var slots = room.DoorSlots.FindAll(d => d.Dir != entry.Dir && !IsCornerDoor(room.Bounds, d)
                && map.GetKind(d.Cell) == CellKind.Room && !map.IsGround(d.Outside));
            Shuffle(slots);
            foreach (var slot in slots)
            {
                int inRoom = fromFrag[slot.Cell.x, slot.Cell.y];
                if (inRoom < 0) continue;
                bool LongEnough(Vector2Int t, int len) => inRoom + len + 1 >= viaEntry0 + corDist[t] + OneWayDetourMargin;
                var path = LoopPath(map, slot, Attachable, LongEnough, out var target);
                if (path == null) continue;
                foreach (var c in path) map.SetKind(c, CellKind.Corridor);
                map.Open(slot.Cell, path[0]);
                for (int i = 1; i < path.Count; i++) map.Open(path[i - 1], path[i]);
                map.Open(path[path.Count - 1], target);
                room.Doors.Add(slot);
                AddObject(map, outside, MapObjectKind.OneWay, (int)entry.Dir.Opposite()); // 입구: 방 쪽으로만
                // 출구: 돌아 나오는 복도 끝(본 길에 붙는 칸)을 본 길 쪽으로만 → 본 길에서는 출구 복도로 아예 못 들어감
                var last = path[path.Count - 1];
                AddObject(map, last, MapObjectKind.OneWay, (int)DirFromOffset(target - last));
                return true;
            }
            return false;
        }

        /// <summary>
        /// 새 출입구 바로 바깥에서 붙일 수 있는 복도 칸 옆까지 빈 칸으로만 가는 복도. 꺾을 때마다 비용을 더해
        /// 일자·ㄱ자·ㄹ자로 나오고(꺾은 뒤 최소 2칸 곧게), 다른 바닥에 옆으로 붙거나 벽 한 칸 사이로 나란히 달리지 않는다.
        /// </summary>
        List<Vector2Int> LoopPath(MapData map, DoorSlot slot, Func<Vector2Int, bool> attachable, Func<Vector2Int, int, bool> longEnough, out Vector2Int target)
        {
            target = default;
            var first = slot.Outside;
            if (!LoopCellOk(map, first, slot.Cell, slot.Dir, null)) return null;
            var startKey = (first, slot.Dir, 1);
            var cost = new Dictionary<(Vector2Int, Dir, int), int> { [startKey] = 0 };
            var len = new Dictionary<(Vector2Int, Dir, int), int> { [startKey] = 1 };
            var back = new Dictionary<(Vector2Int, Dir, int), (Vector2Int, Dir, int)>();
            var open = new SortedSet<(int, int)>();
            var states = new List<(Vector2Int, Dir, int)>();
            open.Add((0, states.Count)); states.Add(startKey);
            var done = new HashSet<(Vector2Int, Dir, int)>();
            int budget = 20000;
            while (open.Count > 0 && budget-- > 0)
            {
                var top = open.Min;
                open.Remove(top);
                var key = states[top.Item2];
                if (!done.Add(key)) continue;
                var (c, dir, run) = key;
                int l = len[key];
                var from = back.TryGetValue(key, out var bk) ? bk.Item1 : slot.Cell;
                bool touches = false;
                foreach (var d in DirUtil.All) { var n = c + d.Offset(); if (n != from && map.IsGround(n)) touches = true; }

                if (l >= OneWayLoopLength.x && run >= 2)
                {
                    var t = c + dir.Offset();
                    if (attachable(t) && longEnough(t, l))
                    {
                        bool clean = true;
                        foreach (var d2 in DirUtil.All) { var n = c + d2.Offset(); if (n != t && n != from && map.IsGround(n)) clean = false; }
                        var path = new List<Vector2Int>();
                        for (var k = key; ; k = back[k]) { path.Add(k.Item1); if (!back.ContainsKey(k)) break; }
                        path.Reverse();
                        if (clean && SelfClear(path)) { target = t; return path; }
                    }
                }
                if (touches || l >= OneWayLoopLength.y) continue;
                foreach (var d in DirUtil.All)
                {
                    if (d == dir.Opposite()) continue;
                    bool turn = d != dir;
                    if (turn && run < 2) continue;
                    var n = c + d.Offset();
                    if (!LoopCellOk(map, n, c, d, attachable)) continue;
                    var nk = (n, d, turn ? 1 : Math.Min(2, run + 1));
                    int nc = cost[key] + 1 + (turn ? LoopTurnCost : 0);
                    if (cost.TryGetValue(nk, out int old) && old <= nc) continue;
                    cost[nk] = nc; len[nk] = l + 1; back[nk] = key;
                    open.Add((nc, states.Count)); states.Add(nk);
                }
            }
            return null;
        }

        static bool SelfClear(List<Vector2Int> path)
        {
            var index = new Dictionary<Vector2Int, int>();
            for (int i = 0; i < path.Count; i++) { if (index.ContainsKey(path[i])) return false; index[path[i]] = i; }
            for (int i = 0; i < path.Count; i++)
                foreach (var d in DirUtil.All)
                    if (index.TryGetValue(path[i] + d.Offset(), out int j) && Math.Abs(i - j) > 1) return false;
            return true;
        }

        bool LoopCellOk(MapData map, Vector2Int c, Vector2Int from, Dir move, Func<Vector2Int, bool> attachable)
        {
            if (c.x < 1 || c.y < 1 || c.x > map.Width - 2 || c.y > map.Height - 2) return false;
            if (map.IsGround(c)) return false;
            foreach (var d in DirUtil.All)
            {
                var n = c + d.Offset();
                if (n == from || !map.IsGround(n)) continue;
                if (attachable != null && attachable(n)) continue;
                return false;
            }
            var perp = move.Left().Offset();
            if (map.IsGround(c + perp + perp) || map.IsGround(c - perp - perp)) return false;
            return true;
        }

        static int FeatureCount(RoomFeature f)
        {
            int n = 0;
            for (int v = (int)f; v != 0; v &= v - 1) n++;
            return n;
        }

        /// <summary>실패한 장애물 방 만들기를 되돌린다: obsMark 뒤에 생긴 구조물 칸을 다시 방 바닥으로.</summary>
        static void UndoObstacles(MapData map, PlacedRoom room, int obsMark, int decorMark)
        {
            for (int i = room.Obstacles.Count - 1; i >= obsMark; i--)
            {
                var c = room.Obstacles[i];
                room.Obstacles.RemoveAt(i);
                map.SetKind(c, CellKind.Room);
                room.Cells.Add(c);
                foreach (var d in DirUtil.All)
                {
                    var n = c + d.Offset();
                    if (map.InBounds(n) && map.RoomIdAt(n) == room.Id && map.IsFloor(n)) map.Open(c, n);
                }
            }
            if (map.Decors.Count > decorMark) map.Decors.RemoveRange(decorMark, map.Decors.Count - decorMark);
        }

        static int CountBehind(List<PlacedRoom> obstacleRooms, Dictionary<int, HashSet<int>> behind, int id)
        {
            int n = 0;
            foreach (var ob in obstacleRooms) if (behind[ob.Id].Contains(id)) n++;
            return n;
        }

        /// <summary>시작에서 room을 지나지 않고는 갈 수 없는 방들.</summary>
        static HashSet<int> RoomsBehind(MapData map, PlacedRoom room)
        {
            var seen = new bool[map.Width, map.Height];
            var queue = new Queue<Vector2Int>();
            queue.Enqueue(map.Start);
            seen[map.Start.x, map.Start.y] = true;
            var reached = new HashSet<int>();
            while (queue.Count > 0)
            {
                var c = queue.Dequeue();
                int id = map.RoomIdAt(c);
                if (id >= 0) reached.Add(id);
                foreach (var d in DirUtil.All)
                {
                    if (!map.CanMove(c, d)) continue;
                    var n = c + d.Offset();
                    if (seen[n.x, n.y] || map.RoomIdAt(n) == room.Id) continue;
                    seen[n.x, n.y] = true;
                    queue.Enqueue(n);
                }
            }
            var result = new HashSet<int>();
            foreach (var r in map.Rooms) if (r.Id != room.Id && !reached.Contains(r.Id)) result.Add(r.Id);
            return result;
        }

        /// <summary>가시 방 배치 모양 (방마다 랜덤).</summary>
        public enum SpikePattern { Lines, BrokenLines, Zigzag, Scattered }

        /// <summary>
        /// 가시 방: 들어오는 문과 나가는 문 사이에 가시를 까는데, 모양을 방마다 랜덤으로 고른다.
        ///  - Lines: 길을 가로지르는 줄 1~3개, 줄 간격 2~4칸
        ///  - BrokenLines: 같은 줄인데 줄마다 빈칸 1~2개 (돌아가거나 타이밍 맞춰 지나가거나)
        ///  - Zigzag: 왼쪽 벽·오른쪽 벽에서 번갈아 뻗는 반쪽 줄 (지그재그로 돌거나 가로질러 타이밍)
        ///  - Scattered: 방 안에 흩어진 가시 (서로 붙지 않게)
        /// 안전 규칙(모든 모양 공통): 가시끼리 길 방향으로 붙지 않는다 → 가시 칸에서는 늘 바로 비켜설 빈칸이 있다.
        /// 문 칸·문 바로 앞 칸에는 깔지 않는다. 포탑과 합친 방이면 포탑 줄·열은 비운다.
        /// </summary>
        bool BuildSpikeRoom(MapData map, PlacedRoom room, DoorSlot entry, DoorSlot exit)
        {
            var laserObj = map.Objects.Find(o => o.Kind == MapObjectKind.Laser && map.RoomIdAt(o.Cell) == room.Id);
            bool hasLaser = laserObj.Kind == MapObjectKind.Laser && map.RoomIdAt(laserObj.Cell) == room.Id;
            var b = room.Bounds;
            int nRows = Math.Abs(entry.Cell.y - exit.Cell.y) - 1;
            int nCols = Math.Abs(entry.Cell.x - exit.Cell.x) - 1;
            bool rows = nRows > nCols || (nRows == nCols && rng.Next(2) == 0);
            int n = rows ? nRows : nCols;
            if (n < 1) return false;
            int lo = rows ? Math.Min(entry.Cell.y, exit.Cell.y) : Math.Min(entry.Cell.x, exit.Cell.x);
            int laserLine = hasLaser ? (rows ? laserObj.Cell.y : laserObj.Cell.x) : int.MinValue;
            int laserCross = hasLaser ? (rows ? laserObj.Cell.x : laserObj.Cell.y) : int.MinValue;
            int from = rows ? b.xMin : b.yMin, to = rows ? b.xMax : b.yMax; // 줄을 따라가는 축 범위

            bool Free(Vector2Int c)
            {
                if (map.GetKind(c) != CellKind.Room || map.ObjectAt(c).HasValue) return false;
                if (c == entry.Cell || c == exit.Cell) return false;
                if (hasLaser && (c.x == laserObj.Cell.x || c.y == laserObj.Cell.y)) return false; // 포탑 줄·열은 비움
                return true;
            }
            Vector2Int At(int line, int t) => rows ? new Vector2Int(t, line) : new Vector2Int(line, t);

            var pats = new List<SpikePattern> { SpikePattern.Lines, SpikePattern.BrokenLines, SpikePattern.Zigzag, SpikePattern.Scattered };
            Shuffle(pats);
            foreach (var pat in pats)
            {
                var cells = new List<(Vector2Int c, int line)>();
                if (pat == SpikePattern.Scattered)
                {
                    // 흩어진 가시: 방 칸의 약 20%, 서로 상하좌우로 붙지 않게, 문 앞 2칸 안쪽 제외
                    var pool = new List<Vector2Int>(room.Cells);
                    Shuffle(pool);
                    var taken = new HashSet<Vector2Int>();
                    int want = Math.Max(3, room.Cells.Count / 5);
                    foreach (var c in pool)
                    {
                        if (taken.Count >= want) break;
                        if (!Free(c)) continue;
                        if (Manhattan(c, entry.Cell) < 2 || Manhattan(c, exit.Cell) < 2) continue;
                        bool touch = false;
                        foreach (var d in DirUtil.All) if (taken.Contains(c + d.Offset())) touch = true;
                        if (touch) continue;
                        taken.Add(c);
                        cells.Add((c, cells.Count % 3));
                    }
                    if (cells.Count < 3) continue;
                }
                else
                {
                    // 줄 모양: 간격 gap(2~4), 줄 수 k(1~3) 중 들어가는 만큼
                    int gap = 2 + rng.Next(3);
                    int maxK = (n - 1) / gap + 1;
                    if (pat == SpikePattern.Zigzag && maxK < 2) continue;
                    int k = Math.Min(maxK, (pat == SpikePattern.Zigzag ? 2 : 1) + rng.Next(3));
                    k = Math.Min(k, 3);
                    int span = (k - 1) * gap + 1;
                    int slack = n - span;
                    int first = lo + 1 + rng.Next(slack + 1);
                    // 포탑 줄과 겹치면 다른 시작 위치를 찾아본다
                    bool Hits(int f) { for (int i = 0; i < k; i++) if (f + i * gap == laserLine) return true; return false; }
                    if (hasLaser && Hits(first))
                    {
                        int found = -1;
                        for (int f = lo + 1; f <= lo + 1 + slack; f++) if (!Hits(f)) { found = f; break; }
                        if (found < 0) continue;
                        first = found;
                    }
                    int len = to - from;
                    bool leftFirst = rng.Next(2) == 0;
                    for (int i = 0; i < k; i++)
                    {
                        int line = first + i * gap;
                        int a0 = from, a1 = to;
                        if (pat == SpikePattern.Zigzag)
                        {
                            // 벽 한쪽에서 방 폭의 60~75%만 뻗는다, 줄마다 반대쪽
                            int part = Math.Max(2, len * (60 + rng.Next(16)) / 100);
                            if ((i % 2 == 0) == leftFirst) a1 = from + part; else a0 = to - part;
                        }
                        var lineCells = new List<Vector2Int>();
                        for (int t = a0; t < a1; t++) { var c = At(line, t); if (Free(c)) lineCells.Add(c); }
                        if (pat == SpikePattern.BrokenLines && lineCells.Count >= 4)
                        {
                            int holes = 1 + rng.Next(2);
                            for (int h = 0; h < holes && lineCells.Count > 3; h++) lineCells.RemoveAt(rng.Next(lineCells.Count));
                        }
                        foreach (var c in lineCells) cells.Add((c, i));
                    }
                    if (cells.Count < 2) continue;
                }
                foreach (var (c, line) in cells) AddObject(map, c, MapObjectKind.Spike, line); // Param = 줄 번호 (그림용, AI 엔진은 무시)
                return true;
            }
            return false;
        }

        static int Manhattan(Vector2Int a, Vector2Int c) => Math.Abs(a.x - c.x) + Math.Abs(a.y - c.y);

        /// <summary>
        /// 포탑 방: 가운데 근처에 포탑(지나갈 수 없음, 일정 시간마다 90° 회전). 엄폐 벽 없음.
        /// 빛줄기가 출입구로 새어 나가지 않게 포탑은 출입구와 같은 줄·칸을 피한다.
        /// </summary>
        bool BuildTurretRoom(MapData map, PlacedRoom room, DoorSlot entry, DoorSlot exit)
        {
            var b = room.Bounds;
            if (b.width < 7 || b.height < 7) return false;
            var doors = new[] { entry, exit };
            // 포탑 자리: 벽에서 2칸 이상 떨어진 아무 칸 (방마다 랜덤). 벽에 붙으면 한쪽 사격이 의미 없어짐
            var spots = new List<Vector2Int>();
            for (int x = b.xMin + 2; x < b.xMax - 2; x++)
                for (int y = b.yMin + 2; y < b.yMax - 2; y++)
                {
                    var p = new Vector2Int(x, y);
                    if (map.GetKind(p) == CellKind.Room && map.RoomIdAt(p) == room.Id) spots.Add(p);
                }
            Shuffle(spots);
            foreach (var laser in spots)
            {
                bool bad = false;
                foreach (var d in doors)
                {
                    bool vertical = d.Dir == Dir.North || d.Dir == Dir.South;
                    if (vertical ? laser.x == d.Cell.x : laser.y == d.Cell.y) bad = true;
                    if (Math.Abs(laser.x - d.Cell.x) + Math.Abs(laser.y - d.Cell.y) < 3) bad = true;
                }
                if (bad || map.ObjectAt(laser).HasValue) continue; // 가시 칸 위에는 안 놓음

                var blocked = new HashSet<Vector2Int> { laser };
                var pillars = new List<Vector2Int>();
                // (엄폐 벽은 없앰: 포탑 사격선을 끊어서 포탑이 쉬워지고 방이 어수선해짐)
                if (!InRoomPath(map, room, entry.Cell, exit.Cell, blocked)) continue;
                foreach (var p in pillars) MakeObstacle(map, room, p, DecorKind.Pillar);
                AddObject(map, laser, MapObjectKind.Laser, rng.Next(4));
                return true;
            }
            return false;
        }


        /// <summary>
        /// 일방통행 미로 방 (조각 방). 방 안을 2칸 간격 격자 미로로 만들고(벽 = 돌 블록), 조각은 가운데 근처.
        /// 입구에서 조각까지 길이 두 갈래(짧은 길 A, 먼 길 B)인 고리를 만들고, 입구 바로 앞에
        /// A = "들어가는 쪽으로만", B = "나오는 쪽으로만" 일방통행을 둔다. 입구에 서면 화살표 두 개가 보인다:
        /// 하나는 안으로, 하나는 밖으로. 들어간 길로는 못 돌아오고 미로를 돌아 나와야 한다.
        /// 나머지 길은 막다른 가지(양방향)라 갇히는 곳은 없다. 일방통행은 양옆이 막힌 1칸 통로에만 놓여 옆으로 밟고 빠져나갈 수 없다.
        /// </summary>
        bool BuildOneWayMaze(MapData map, PlacedRoom room, RoomFeature recipe)
        {
            if (room.Doors.Count != 1) return false;
            var entry = room.Doors[0];
            var b = room.Bounds;
            // 미로 마디 = 입구 칸과 같은 홀짝인 칸
            int px = (entry.Cell.x - b.xMin) & 1, py = (entry.Cell.y - b.yMin) & 1;
            int nx = (b.width - px + 1) / 2, ny = (b.height - py + 1) / 2;
            if (nx < 3 || ny < 3) return false;
            Vector2Int NodeCell(int i, int j) => new Vector2Int(b.xMin + px + i * 2, b.yMin + py + j * 2);
            var doorNode = new Vector2Int((entry.Cell.x - b.xMin - px) / 2, (entry.Cell.y - b.yMin - py) / 2);
            var center = CenterCell(room);
            var fragNode = new Vector2Int(Mathf.Clamp(Mathf.RoundToInt((center.x - b.xMin - px) / 2f), 0, nx - 1),
                                          Mathf.Clamp(Mathf.RoundToInt((center.y - b.yMin - py) / 2f), 0, ny - 1));
            if (fragNode == doorNode) return false;

            for (int attempt = 0; attempt < 40; attempt++)
            {
                // 1) 마디 격자 위 무작위 신장 트리 (DFS 미로)
                var parent = new Dictionary<Vector2Int, Vector2Int>();
                var tree = new HashSet<(Vector2Int, Vector2Int)>();
                var stack = new Stack<Vector2Int>();
                parent[doorNode] = doorNode;
                stack.Push(doorNode);
                while (stack.Count > 0)
                {
                    var c = stack.Peek();
                    var opts = new List<Vector2Int>();
                    foreach (var d in DirUtil.All)
                    {
                        var n = c + d.Offset();
                        if (n.x >= 0 && n.y >= 0 && n.x < nx && n.y < ny && !parent.ContainsKey(n)) opts.Add(n);
                    }
                    if (opts.Count == 0) { stack.Pop(); continue; }
                    var pick = opts[rng.Next(opts.Count)];
                    parent[pick] = c;
                    tree.Add(Edge(c, pick));
                    stack.Push(pick);
                }

                // 2) 트리에 없는 간선 하나를 더해 고리를 만든다: 고리가 입구·조각을 둘 다 지나고, 먼 쪽 길이 충분히 멀게
                List<Vector2Int> PathToRoot(Vector2Int n) { var l = new List<Vector2Int> { n }; while (parent[n] != n) { n = parent[n]; l.Add(n); } return l; }
                List<Vector2Int> TreePath(Vector2Int a, Vector2Int c2)
                {
                    var pa = PathToRoot(a); var pc = PathToRoot(c2);
                    var setC = new HashSet<Vector2Int>(pc);
                    int ia = pa.FindIndex(setC.Contains);
                    var meet = pa[ia];
                    var res = pa.GetRange(0, ia + 1);
                    var tail = pc.GetRange(0, pc.IndexOf(meet));
                    tail.Reverse();
                    res.AddRange(tail);
                    return res;
                }
                var extras = new List<(Vector2Int, Vector2Int)>();
                for (int i = 0; i < nx; i++)
                    for (int j = 0; j < ny; j++)
                    {
                        var c = new Vector2Int(i, j);
                        if (i + 1 < nx && !tree.Contains(Edge(c, c + Vector2Int.right))) extras.Add((c, c + Vector2Int.right));
                        if (j + 1 < ny && !tree.Contains(Edge(c, c + Vector2Int.up))) extras.Add((c, c + Vector2Int.up));
                    }
                Shuffle(extras);
                List<Vector2Int> arcA = null, arcB = null;
                (Vector2Int, Vector2Int) extra = default;
                foreach (var e in extras)
                {
                    var cyc = TreePath(e.Item1, e.Item2); // 고리 = 이 길 + 간선 e
                    int di = cyc.IndexOf(doorNode), fi = cyc.IndexOf(fragNode);
                    if (di < 0 || fi < 0) continue;
                    // 고리를 입구에서 시작하게 돌린 뒤 두 방향으로 조각까지
                    int n = cyc.Count;
                    var ring = new List<Vector2Int>();
                    for (int k2 = 0; k2 < n; k2++) ring.Add(cyc[(di + k2) % n]);
                    int f = ring.IndexOf(fragNode);
                    var one = ring.GetRange(0, f + 1);
                    var two = new List<Vector2Int> { ring[0] };
                    for (int k2 = n - 1; k2 >= f; k2--) two.Add(ring[k2]);
                    var shortArc = one.Count <= two.Count ? one : two;
                    var longArc = one.Count <= two.Count ? two : one;
                    if (shortArc.Count < 2 || longArc.Count < shortArc.Count + MazeDetourNodes) continue;
                    arcA = shortArc; arcB = longArc; extra = e;
                    break;
                }
                if (arcA == null) continue;

                // 3-0) 함께 넣는 장애물 자리 (어려운 난이도) — 칸을 바꾸기 전에 되는지 먼저 본다
                var gateA = Mid(NodeCell(arcA[0].x, arcA[0].y), NodeCell(arcA[1].x, arcA[1].y));
                var gateB = Mid(NodeCell(arcB[0].x, arcB[0].y), NodeCell(arcB[1].x, arcB[1].y));
                var spikeCells = new List<Vector2Int>();
                Vector2Int? laserCell = null;
                if ((recipe & RoomFeature.Spike) != 0)
                {
                    // 나오는 길 B 위(입구·조각 바로 옆 제외)에 가시 칸 2개, 서로 3칸 이상 떨어지게
                    var arcCells = new List<Vector2Int>();
                    for (int k2 = 1; k2 < arcB.Count - 1; k2++)
                    {
                        var nc = NodeCell(arcB[k2].x, arcB[k2].y);
                        arcCells.Add(Mid(NodeCell(arcB[k2 - 1].x, arcB[k2 - 1].y), nc));
                        arcCells.Add(nc);
                    }
                    arcCells.RemoveAll(c => c == gateA || c == gateB);
                    if (arcCells.Count < 4) continue;
                    int first = rng.Next(arcCells.Count / 2);
                    int second = Math.Min(arcCells.Count - 1, first + 3 + rng.Next(Math.Max(1, arcCells.Count / 2 - 2)));
                    spikeCells.Add(arcCells[first]);
                    spikeCells.Add(arcCells[second]);
                }
                if ((recipe & RoomFeature.Turret) != 0)
                {
                    // 길(A·B)에서 벗어난 마디에 포탑: 미로 벽이 빛줄기를 막아 벽 뒤로 숨어 다니게
                    var onArcs = new HashSet<Vector2Int>(arcA); onArcs.UnionWith(arcB);
                    var spots = new List<Vector2Int>();
                    for (int i2 = 0; i2 < nx; i2++)
                        for (int j2 = 0; j2 < ny; j2++)
                        {
                            var nd = new Vector2Int(i2, j2);
                            if (onArcs.Contains(nd) || Math.Abs(nd.x - doorNode.x) + Math.Abs(nd.y - doorNode.y) < 2) continue;
                            spots.Add(NodeCell(i2, j2));
                        }
                    if (spots.Count == 0) continue;
                    laserCell = spots[rng.Next(spots.Count)];
                }

                // 3) 칸에 옮기기: 마디·열린 간선 = 바닥, 나머지 방 칸 = 돌 블록
                var open = new HashSet<Vector2Int>();
                for (int i = 0; i < nx; i++) for (int j = 0; j < ny; j++) open.Add(NodeCell(i, j));
                void OpenEdgeCell(Vector2Int a, Vector2Int c2) => open.Add(Mid(NodeCell(a.x, a.y), NodeCell(c2.x, c2.y)));
                foreach (var e in tree) OpenEdgeCell(e.Item1, e.Item2);
                OpenEdgeCell(extra.Item1, extra.Item2);
                foreach (var c in new List<Vector2Int>(room.Cells))
                    if (!open.Contains(c) && !map.ObjectAt(c).HasValue) MakeObstacle(map, room, c, DecorKind.LowWall);
                // 조각을 미로 마디로 옮긴다
                int fragIdx = map.Objects.FindIndex(o => o.Kind == MapObjectKind.Fragment && map.RoomIdAt(o.Cell) == room.Id);
                var fragCell = NodeCell(fragNode.x, fragNode.y);
                if (fragIdx >= 0) map.Objects[fragIdx] = new MapObject(fragCell, MapObjectKind.Fragment, 0);
                // 미로 안 흔적은 지운다 (길을 알려주면 미로가 아님). 흔적은 방 입구까지만.
                map.Trail.RemoveAll(c => map.RoomIdAt(c) == room.Id);

                // 4) 입구 바로 다음 통로 칸에 일방통행 두 개
                var aCell = Mid(NodeCell(arcA[0].x, arcA[0].y), NodeCell(arcA[1].x, arcA[1].y));
                var bCell = Mid(NodeCell(arcB[0].x, arcB[0].y), NodeCell(arcB[1].x, arcB[1].y));
                var aDir = DirFromOffset(arcA[1] - arcA[0]);           // 안으로
                var bDir = DirFromOffset(arcB[0] - arcB[1]);           // 밖으로 (입구 쪽)
                AddObject(map, aCell, MapObjectKind.OneWay, (int)aDir);
                AddObject(map, bCell, MapObjectKind.OneWay, (int)bDir);

                for (int si = 0; si < spikeCells.Count; si++) AddObject(map, spikeCells[si], MapObjectKind.Spike, si);
                if (laserCell.HasValue) AddObject(map, laserCell.Value, MapObjectKind.Laser, rng.Next(4));
                room.Type = RoomType.OneWay;
                room.Features = recipe;
                return true;
            }
            return false;
        }

        static Vector2Int Mid(Vector2Int a, Vector2Int b2) => new Vector2Int((a.x + b2.x) / 2, (a.y + b2.y) / 2);

        static (Vector2Int, Vector2Int) Edge(Vector2Int a, Vector2Int b2)
            => a.x < b2.x || (a.x == b2.x && a.y < b2.y) ? (a, b2) : (b2, a);

        static Dir DirFromOffset(Vector2Int o)
        {
            if (o.y > 0) return Dir.North;
            if (o.x > 0) return Dir.East;
            if (o.y < 0) return Dir.South;
            return Dir.West;
        }


        /// <summary>레버 방: 나가는 출입구 자리(방 바로 바깥 복도 첫 칸)에 철창, 출구 안쪽 칸에서 2~3칸 떨어진 곳에 짝 레버. 들어오는 길에서 살짝 벗어난 곳을 고른다.</summary>
        bool BuildLeverRoom(MapData map, PlacedRoom room, DoorSlot entry, DoorSlot exit)
        {
            if (leverPairs >= 3) return false;
            // 철창은 출구 문 자리(방 바로 바깥 복도 첫 칸)에 들어간다: 그 칸이 곧은 복도여야 함.
            // 출구는 위·아래 벽만 (정면에서 보이는 닫힌 철창 그림만 있어서. 들어오는 문은 어느 쪽이든 괜찮음)
            if (exit.Dir != Dir.North && exit.Dir != Dir.South) return false;
            var gate = exit.Outside;
            if (map.GetKind(gate) != CellKind.Corridor || map.OpenSides(gate) != 2 || map.ObjectAt(gate).HasValue) return false;
            var path = InRoomPathCells(map, room, entry.Cell, exit.Cell, new HashSet<Vector2Int>());
            if (path == null) return false;
            var onPath = new HashSet<Vector2Int>(path);
            var candidates = room.Cells.FindAll(c =>
            {
                int d = Math.Abs(c.x - exit.Cell.x) + Math.Abs(c.y - exit.Cell.y);
                return d >= 2 && d <= 3 && !onPath.Contains(c) && !NearDoor(room, c) && c != entry.Cell && !map.ObjectAt(c).HasValue;
            });
            if (candidates.Count == 0) return false;
            var lever = candidates[rng.Next(candidates.Count)];
            int pair = leverPairs++;
            AddObject(map, gate, MapObjectKind.Door, pair);
            AddObject(map, lever, MapObjectKind.Lever, pair);
            return true;
        }

        /// <summary>조각 방: 가운데 칸에 조각, 흔적은 조각에서 시작 쪽으로 거슬러 첫 갈림길까지.</summary>
        void BuildFragmentRoom(MapData map, PlacedRoom room)
        {
            var fc = CenterCell(room);
            if (room.Id == map.GoalRoomId)
            {
                // 도착 방: 문(도착 칸)과 출입구에서 가장 먼 칸에 조각
                int best = -1;
                foreach (var c in room.Cells)
                {
                    if (NearDoor(room, c) || c == map.Goal) continue;
                    int d = Math.Abs(c.x - map.Goal.x) + Math.Abs(c.y - map.Goal.y);
                    if (d > best) { best = d; fc = c; }
                }
            }
            else
            {
                room.Type = RoomType.Fragment;
                if (NearDoor(room, fc) && room.Cells.Count > 4)
                    foreach (var c in room.Cells) if (!NearDoor(room, c)) { fc = c; break; }
            }
            AddObject(map, fc, MapObjectKind.Fragment, 0);

            // 시작에서 조각까지 최단 경로를 거슬러 가며 흔적을 깐다
            var prev = new Dictionary<Vector2Int, Vector2Int>();
            var queue = new Queue<Vector2Int>();
            queue.Enqueue(map.Start);
            prev[map.Start] = map.Start;
            while (queue.Count > 0)
            {
                var c = queue.Dequeue();
                if (c == fc) break;
                foreach (var d in DirUtil.All)
                {
                    if (!map.CanMove(c, d)) continue;
                    var n = c + d.Offset();
                    if (prev.ContainsKey(n)) continue;
                    prev[n] = c;
                    queue.Enqueue(n);
                }
            }
            if (!prev.ContainsKey(fc)) return;
            for (var c = prev[fc]; c != map.Start; c = prev[c])
            {
                int id = map.RoomIdAt(c);
                if (id >= 0 && id != room.Id) break;          // 다른 방에 닿으면 끝
                if (!map.Trail.Contains(c)) map.Trail.Add(c);
                if (map.GetKind(c) == CellKind.Corridor && map.OpenSides(c) >= 3) break; // 갈림길에서 시작
            }
        }

        void AddObject(MapData map, Vector2Int c, MapObjectKind kind, int param)
        {
            map.Objects.Add(new MapObject(c, kind, param));
        }

        /// <summary>방 칸을 장애물로 바꾼다 (지나갈 수 없음, 그림은 kind).</summary>
        static void MakeObstacle(MapData map, PlacedRoom room, Vector2Int c, DecorKind kind)
        {
            map.SetKind(c, CellKind.Obstacle);
            foreach (var d in DirUtil.All) map.SetWall(c, d, true);
            room.Cells.Remove(c);
            room.Obstacles.Add(c);
            map.Decors.Add(new Decor { Cell = c, RoomId = room.Id, Kind = kind });
        }

        static bool NearDoor(PlacedRoom room, Vector2Int c)
        {
            foreach (var d in room.Doors)
                if (Math.Abs(d.Cell.x - c.x) + Math.Abs(d.Cell.y - c.y) <= 1) return true;
            return false;
        }

        static bool InRoomPath(MapData map, PlacedRoom room, Vector2Int from, Vector2Int to, HashSet<Vector2Int> blocked)
        {
            return InRoomPathCells(map, room, from, to, blocked) != null;
        }

        /// <summary>방 안에서 blocked 칸을 피해 from → to 최단 경로 (없으면 null).</summary>
        static List<Vector2Int> InRoomPathCells(MapData map, PlacedRoom room, Vector2Int from, Vector2Int to, HashSet<Vector2Int> blocked)
        {
            if (blocked.Contains(from) || blocked.Contains(to)) return null;
            var prev = new Dictionary<Vector2Int, Vector2Int> { [from] = from };
            var queue = new Queue<Vector2Int>();
            queue.Enqueue(from);
            while (queue.Count > 0)
            {
                var c = queue.Dequeue();
                if (c == to)
                {
                    var path = new List<Vector2Int>();
                    for (var p = to; p != from; p = prev[p]) path.Add(p);
                    path.Add(from);
                    path.Reverse();
                    return path;
                }
                foreach (var d in DirUtil.All)
                {
                    var n = c + d.Offset();
                    if (prev.ContainsKey(n) || blocked.Contains(n)) continue;
                    if (map.RoomIdAt(n) != room.Id || map.GetKind(n) != CellKind.Room || map.HasWall(c, d)) continue;
                    prev[n] = c;
                    queue.Enqueue(n);
                }
            }
            return null;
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
        /// <summary>방 꾸미기 주제 (보통 방). 가구는 모두 벽가에만 놓고 방 가운데는 비운다.</summary>
        enum RoomTheme { Library, Storage, Armory, Crystal }

        /// <summary>
        /// 방 꾸미기. 방마다 주제를 정해 벽가에 가구를 "정리된 모양"으로 놓는다 (아무 데나 흩뿌리지 않음).
        ///  - 서재: 북쪽 벽을 책장으로 채움 + 구석 장식장
        ///  - 창고: 네 구석에 술통·항아리, 옆벽에 상자 하나
        ///  - 무기고: 북쪽 벽에 무기 거치대 + 양 끝 횃불 기둥, 남쪽 구석 술통
        ///  - 결정: 구석과 옆벽에 굳은 기억 결정
        ///  - 조각 방: 구석에 결정 + 북쪽 벽 가운데 장식장 (조각이 주인공이라 소박하게)
        ///  - 시작 방·도착 방: 북쪽 구석에 횃불 기둥 한 쌍
        /// 장애물 방은 구조물만 (오브젝트가 잘 보이게).
        /// </summary>
        void PlaceFurniture(MapData map)
        {
            RoomTheme? last = null;
            foreach (var room in map.Rooms)
            {
                if (room.Type != RoomType.Normal && room.Type != RoomType.Fragment) continue;
                var b = room.Bounds;

                var keep = new HashSet<Vector2Int> { map.Start, map.Goal };
                foreach (var o in map.Objects) keep.Add(o.Cell);
                foreach (var t in map.Trail) keep.Add(t);
                foreach (var door in room.Doors)
                {
                    keep.Add(door.Cell);
                    foreach (var d in DirUtil.All) keep.Add(door.Cell + d.Offset());
                }
                bool start = room.Id == map.StartRoomId, goal = room.Id == map.GoalRoomId;
                if (room.IsDeadEnd && !start && !goal) keep.Add(CenterCell(room));

                bool Free(Vector2Int c) => room.Cells.Contains(c) && !keep.Contains(c);
                var nw = new Vector2Int(b.xMin, b.yMax - 1); var ne = new Vector2Int(b.xMax - 1, b.yMax - 1);
                var sw = new Vector2Int(b.xMin, b.yMin); var se = new Vector2Int(b.xMax - 1, b.yMin);
                var north = new List<Vector2Int>();
                for (int x = b.xMin; x < b.xMax; x++) north.Add(new Vector2Int(x, b.yMax - 1));
                var sides = new List<Vector2Int>();
                for (int y = b.yMin + 1; y < b.yMax - 1; y++) { sides.Add(new Vector2Int(b.xMin, y)); sides.Add(new Vector2Int(b.xMax - 1, y)); }

                var plan = new List<(Vector2Int cell, DecorKind kind)>();
                void Want(Vector2Int c, DecorKind k) { if (Free(c) && !plan.Exists(p => p.cell == c)) plan.Add((c, k)); }

                if (start || goal)
                {
                    Want(nw, DecorKind.TorchPillar);
                    Want(ne, DecorKind.TorchPillar);
                }
                else if (room.Type == RoomType.Fragment)
                {
                    foreach (var c in new[] { nw, ne, sw, se }) if (rng.Next(3) > 0) Want(c, DecorKind.Crystal);
                    Want(new Vector2Int((b.xMin + b.xMax - 1) / 2, b.yMax - 1), DecorKind.Cabinet);
                }
                else
                {
                    // 바로 앞 방과 같은 주제는 피한다
                    RoomTheme theme;
                    do theme = (RoomTheme)rng.Next(4); while (last.HasValue && theme == last.Value && rng.Next(4) > 0);
                    last = theme;
                    switch (theme)
                    {
                        case RoomTheme.Library:
                            foreach (var c in north) Want(c, DecorKind.Bookshelf);
                            Want(rng.Next(2) == 0 ? sw : se, DecorKind.Cabinet);
                            break;
                        case RoomTheme.Storage:
                            foreach (var c in new[] { nw, ne, sw, se }) Want(c, rng.Next(2) == 0 ? DecorKind.Barrels : DecorKind.Pots);
                            if (sides.Count > 0) Want(sides[rng.Next(sides.Count)], DecorKind.Chest);
                            break;
                        case RoomTheme.Armory:
                            Want(nw, DecorKind.TorchPillar);
                            Want(ne, DecorKind.TorchPillar);
                            for (int i = 1; i < north.Count - 1; i++) if (i % 2 == 1) Want(north[i], DecorKind.WeaponRack);
                            Want(sw, DecorKind.Barrels);
                            Want(se, DecorKind.Barrels);
                            break;
                        default:
                            foreach (var c in new[] { nw, ne, sw, se }) Want(c, DecorKind.Crystal);
                            Shuffle(sides);
                            for (int i = 0; i < Math.Min(2, sides.Count); i++) Want(sides[i], DecorKind.Crystal);
                            break;
                    }
                }

                foreach (var (c, kind) in plan)
                {
                    map.SetKind(c, CellKind.Obstacle);
                    if (!RoomConnected(map, room, c)) { map.SetKind(c, CellKind.Room); continue; }
                    foreach (var d in DirUtil.All) map.SetWall(c, d, true);
                    room.Cells.Remove(c);
                    room.Obstacles.Add(c);
                    map.Decors.Add(new Decor { Cell = c, RoomId = room.Id, Kind = kind });
                }
            }
        }

        static bool IsCorner(RectInt b, Vector2Int c) =>
            (c.x == b.xMin || c.x == b.xMax - 1) && (c.y == b.yMin || c.y == b.yMax - 1);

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
