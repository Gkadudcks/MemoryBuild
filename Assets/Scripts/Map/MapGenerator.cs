using System;
using System.Collections.Generic;
using UnityEngine;

namespace MemoryLabyrinth.Map
{
    /// <summary>
    /// 슬롯 격자 방식 맵 생성기.
    /// 1) 슬롯 고르기: 시작 슬롯에서 출발해 이웃 슬롯으로 뻗어 나가며 방을 둘 슬롯을 고른다 (나머지는 빈 칸).
    ///    뻗어 나간 연결이 그대로 방끼리의 통로가 된다 (트리) + 이웃 방끼리 고리 연결 extraLoops개.
    /// 2) 방 배치: 슬롯 안에 랜덤 크기·위치로 방을 놓는다. 시작 방은 고정 템플릿.
    ///    슬롯의 오른쪽 1열·위쪽 1행은 통로 자리로 비워 두므로 이웃 방 사이에 항상 1칸 이상 틈이 있다.
    /// 3) 통로: 이웃 슬롯 방끼리 폭 1칸 통로로 잇는다. 두 슬롯 영역 안에서 구불구불하게 (corridorWinding).
    ///    통로는 출입구 말고는 다른 바닥에 붙지 않는다 (얇은 벽 금지 → 두꺼운 벽 에셋으로 그림).
    /// 4) 곁가지: 통로 중간에서 갈라져 막다른 곳으로 끝나는 짧은 길 sideBranches개 (통로 갈림길).
    /// 5) 시작·도착: 시작 방은 한쪽 모서리 슬롯, 도착 방은 정반대 모서리 슬롯. 문은 도착 방 가운데.
    /// </summary>
    public class MapGenerator
    {
        const int CorridorTries = 40;

        System.Random rng;

        /// <summary>마지막으로 생성에 실패한 원인 (디버그 표시용).</summary>
        public string LastFailReason { get; private set; } = "";

        /// <summary>마지막 Generate 호출에서 실패 후 다시 시도한 횟수.</summary>
        public int LastAttempts { get; private set; }

        /// <param name="startRoom">고정 시작 방 모양. null이면 일반 방처럼 만든다.</param>
        public MapData Generate(StageMapSettings s, IList<RoomShape> templates, int seed,
            RoomShape startRoom = null, int maxAttempts = 300)
        {
            rng = new System.Random(seed);
            for (int attempt = 1; attempt <= maxAttempts; attempt++)
            {
                var map = TryGenerate(s, templates, startRoom);
                if (map != null)
                {
                    map.Seed = seed;
                    LastAttempts = attempt;
                    return map;
                }
            }
            LastAttempts = maxAttempts;
            return null;
        }

        MapData TryGenerate(StageMapSettings s, IList<RoomShape> templates, RoomShape startRoom)
        {
            var map = new MapData(s.MapWidth, s.MapHeight)
            {
                SlotCols = s.slotCols,
                SlotRows = s.slotRows,
                SlotSize = s.slotSize,
            };

            // 1) 슬롯 고르기 + 연결 그래프
            var slots = PickSlots(s, out var links, out int goalIndex);
            if (slots == null) { LastFailReason = "no free slot to grow rooms"; return null; }

            // 2) 방 배치 (슬롯 순서 = 방 Id, 0번이 시작 방)
            // 슬롯 오른쪽·위쪽 roomGap칸은 비워 둔다 → 이웃 슬롯 방과 최소 roomGap칸 떨어짐
            var roomArea = new Vector2Int(s.slotSize.x - s.roomGap, s.slotSize.y - s.roomGap);
            var shapes = FilterTemplates(s, templates, roomArea);
            for (int i = 0; i < slots.Count; i++)
            {
                RoomShape shape = i == 0 && startRoom != null ? startRoom : PickShape(s, shapes, roomArea);
                if (shape.Width > roomArea.x || shape.Height > roomArea.y)
                {
                    LastFailReason = $"room {shape.Width}x{shape.Height} does not fit slot area {roomArea.x}x{roomArea.y} (slotSize - roomGap)";
                    return null;
                }
                if (rng.Next(2) == 0) shape = shape.FlipX();

                var slotOrigin = new Vector2Int(slots[i].x * s.slotSize.x, slots[i].y * s.slotSize.y);
                var origin = slotOrigin + new Vector2Int(rng.Next(0, roomArea.x - shape.Width + 1),
                                                         rng.Next(0, roomArea.y - shape.Height + 1));
                var room = Place(map, shape, origin);
                room.Slot = slots[i];
            }
            map.StartRoomId = 0;
            map.GoalRoomId = goalIndex;

            // 3) 통로
            foreach (var (a, b) in links)
                if (!Connect(map, map.Rooms[a], map.Rooms[b], s)) { LastFailReason = "could not connect rooms with a corridor"; return null; }

            // 4) 곁가지
            AddSideBranches(map, s.sideBranches, s.sideBranchLength, s.corridorClearance);

            // 5) 시작·도착
            PickStartAndGoal(map);
            if (map.ShortestPath <= 0) { LastFailReason = "goal unreachable"; return null; }
            ComputeObjectSlots(map);
            return map;
        }

        // ───────────── 1) 슬롯 ─────────────

        static readonly Vector2Int[] SlotDirs =
            { new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1) };

        /// <summary>
        /// 방을 둘 슬롯 목록(0번 = 시작)과 슬롯 사이 연결(방 인덱스 쌍)을 만든다.
        /// chainBias 확률로 마지막에 추가한 슬롯에서 이어 뻗어 길쭉한 구조를 만든다.
        /// </summary>
        /// <summary>
        /// 시작 슬롯은 네 모서리 중 하나, 도착 슬롯은 그 정반대 모서리.
        /// 먼저 두 모서리를 잇는 길(슬롯 단위 최단 경로, 꺾는 순서 랜덤)을 깔고, 남은 방은 거기서 뻗어 나간다.
        /// </summary>
        List<Vector2Int> PickSlots(StageMapSettings s, out List<(int, int)> links, out int goalIndex)
        {
            links = new List<(int, int)>();
            int total = s.slotCols * s.slotRows;
            int target = Math.Min(rng.Next(s.minRooms, s.maxRooms + 1), total);

            var start = new Vector2Int(rng.Next(2) == 0 ? 0 : s.slotCols - 1, rng.Next(2) == 0 ? 0 : s.slotRows - 1);
            var goalSlot = new Vector2Int(s.slotCols - 1 - start.x, s.slotRows - 1 - start.y);

            var slots = new List<Vector2Int> { start };
            var index = new Dictionary<Vector2Int, int> { [start] = 0 };

            // 시작 → 도착 모서리 길
            var steps = new List<Vector2Int>();
            for (int i = 0; i < Math.Abs(goalSlot.x - start.x); i++) steps.Add(new Vector2Int(Math.Sign(goalSlot.x - start.x), 0));
            for (int i = 0; i < Math.Abs(goalSlot.y - start.y); i++) steps.Add(new Vector2Int(0, Math.Sign(goalSlot.y - start.y)));
            Shuffle(steps);
            var cur = start;
            foreach (var step in steps)
            {
                cur += step;
                index[cur] = slots.Count;
                slots.Add(cur);
                links.Add((slots.Count - 2, slots.Count - 1));
            }
            goalIndex = index[goalSlot];
            target = Math.Max(target, slots.Count);

            bool InGrid(Vector2Int p) => p.x >= 0 && p.y >= 0 && p.x < s.slotCols && p.y < s.slotRows;
            List<Vector2Int> FreeNeighbors(Vector2Int p)
            {
                var list = new List<Vector2Int>();
                foreach (var d in SlotDirs)
                {
                    var n = p + d;
                    if (InGrid(n) && !index.ContainsKey(n)) list.Add(n);
                }
                return list;
            }

            while (slots.Count < target)
            {
                int from = -1;
                var last = slots[slots.Count - 1];
                if (rng.NextDouble() < s.chainBias && FreeNeighbors(last).Count > 0) from = slots.Count - 1;
                else
                {
                    var growable = new List<int>();
                    for (int i = 0; i < slots.Count; i++)
                        if (FreeNeighbors(slots[i]).Count > 0) growable.Add(i);
                    if (growable.Count == 0) return null;
                    from = growable[rng.Next(growable.Count)];
                }
                var options = FreeNeighbors(slots[from]);
                var next = options[rng.Next(options.Count)];
                index[next] = slots.Count;
                slots.Add(next);
                links.Add((from, slots.Count - 1));
            }

            // 고리: 이웃해 있지만 아직 안 이어진 방 쌍
            var extra = new List<(int, int)>();
            for (int i = 0; i < slots.Count; i++)
                foreach (var d in SlotDirs)
                {
                    if (!index.TryGetValue(slots[i] + d, out int j) || j <= i) continue;
                    if (links.Contains((i, j)) || links.Contains((j, i))) continue;
                    extra.Add((i, j));
                }
            Shuffle(extra);
            for (int k = 0; k < s.extraLoops && k < extra.Count; k++) links.Add(extra[k]);
            return slots;
        }

        // ───────────── 2) 방 ─────────────

        List<RoomShape> FilterTemplates(StageMapSettings s, IList<RoomShape> templates, Vector2Int area)
        {
            var list = new List<RoomShape>();
            if (templates == null) return list;
            foreach (var t in templates)
            {
                if (t == null) continue;
                if (t.Width < s.roomWidth.x || t.Width > Math.Min(s.roomWidth.y, area.x)) continue;
                if (t.Height < s.roomHeight.x || t.Height > Math.Min(s.roomHeight.y, area.y)) continue;
                list.Add(t);
            }
            return list;
        }

        RoomShape PickShape(StageMapSettings s, List<RoomShape> shapes, Vector2Int area)
        {
            if (shapes.Count > 0 && rng.NextDouble() < s.templateChance)
                return shapes[rng.Next(shapes.Count)];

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

        // ───────────── 3) 통로 ─────────────

        /// <summary>
        /// 이웃 슬롯의 두 방을 잇는다. 먼저 (확률적으로) 일직선/한 번 꺾인 길을 시도하고,
        /// 아니면 두 슬롯 영역 안에서 칸마다 랜덤 비용을 준 최단 경로로 구불구불한 길을 낸다.
        /// </summary>
        bool Connect(MapData map, PlacedRoom a, PlacedRoom b, StageMapSettings s)
        {
            bool horizontal = a.Slot.y == b.Slot.y;
            // from = 왼쪽(또는 아래) 방, to = 오른쪽(또는 위) 방
            var from = horizontal ? (a.Slot.x < b.Slot.x ? a : b) : (a.Slot.y < b.Slot.y ? a : b);
            var to = from == a ? b : a;
            Dir outDir = horizontal ? Dir.East : Dir.North;
            Dir inDir = outDir.Opposite();

            var fromSlots = from.DoorSlots.FindAll(d => d.Dir == outDir && map.GetKind(d.Outside) == CellKind.Empty);
            var toSlots = to.DoorSlots.FindAll(d => d.Dir == inDir && map.GetKind(d.Outside) == CellKind.Empty);
            if (fromSlots.Count == 0 || toSlots.Count == 0) return false;

            // 단순한 길 (일직선 또는 한 번 꺾기)
            if (rng.NextDouble() < s.straightCorridorChance)
            {
                for (int attempt = 0; attempt < CorridorTries / 2; attempt++)
                {
                    var f = fromSlots[rng.Next(fromSlots.Count)];
                    var t = toSlots[rng.Next(toSlots.Count)];
                    var path = Route(f.Outside, t.Outside, horizontal);
                    if (path == null || !IsIsolated(map, path, f.Cell, t.Cell)) continue;
                    if (!PathHasClearance(map, path, from.Id, f.Outside, to.Id, t.Outside, s.corridorClearance)) continue;
                    Carve(map, from, to, f, t, path);
                    return true;
                }
            }

            // 구불구불한 길: 두 슬롯을 합친 영역 안에서만
            var region = SlotRegion(map, from.Slot, to.Slot);
            for (int attempt = 0; attempt < CorridorTries; attempt++)
            {
                var f = fromSlots[rng.Next(fromSlots.Count)];
                var found = WindingPath(map, region, f, toSlots, s.corridorWinding, out var t,
                    from.Id, to.Id, s.corridorClearance, s.corridorTurnPenalty);
                if (found == null || !IsIsolated(map, found, f.Cell, t.Cell)) continue;
                if (!PathHasClearance(map, found, from.Id, f.Outside, to.Id, t.Outside, s.corridorClearance)) continue;
                Carve(map, from, to, f, t, found);
                return true;
            }

            // 마지막 수단: 영역 제한 없이, 거리 조건은 "붙지만 않으면" 으로 완화
            Shuffle(fromSlots);
            foreach (var f in fromSlots)
            {
                var found = WindingPath(map, new RectInt(0, 0, map.Width, map.Height), f, toSlots, 0f, out var t,
                    from.Id, to.Id, 1);
                if (found == null || !IsIsolated(map, found, f.Cell, t.Cell)) continue;
                Carve(map, from, to, f, t, found);
                return true;
            }
            return false;
        }

        static RectInt SlotRegion(MapData map, Vector2Int a, Vector2Int b)
        {
            int x0 = Math.Min(a.x, b.x) * map.SlotSize.x, y0 = Math.Min(a.y, b.y) * map.SlotSize.y;
            int x1 = (Math.Max(a.x, b.x) + 1) * map.SlotSize.x, y1 = (Math.Max(a.y, b.y) + 1) * map.SlotSize.y;
            return new RectInt(x0, y0, Math.Min(x1, map.Width) - x0, Math.Min(y1, map.Height) - y0);
        }

        /// <summary>
        /// 다익스트라 경로: 한 칸 비용 1 + 랜덤(0 ~ winding×3), 꺾을 때마다 turnPenalty 추가.
        /// 꺾임이 적고 직선 구간이 긴 통로가 나와서 가시 같은 오브젝트를 놓을 자리가 생긴다.
        /// 다른 바닥에 붙거나 clearance 안에 들어가는 칸은 지나지 않는다.
        /// </summary>
        List<Vector2Int> WindingPath(MapData map, RectInt region, DoorSlot f, List<DoorSlot> targets, float winding, out DoorSlot hit,
            int fromRoom, int toRoom, int clearance, float turnPenalty = 4f)
        {
            hit = default;
            var goal = new Dictionary<Vector2Int, DoorSlot>();
            foreach (var t in targets) goal[t.Outside] = t;

            bool Valid(Vector2Int c)
            {
                if (!region.Contains(c) || !map.InBounds(c) || map.GetKind(c) != CellKind.Empty) return false;
                Vector2Int? allowed = c == f.Outside ? f.Cell : goal.TryGetValue(c, out var g) ? g.Cell : (Vector2Int?)null;
                if (TouchesGround(map, c, allowed)) return false;
                return CellHasClearance(map, c, fromRoom, f.Outside, toRoom, goal.Keys, clearance);
            }
            if (!Valid(f.Outside)) return null;

            // 칸마다 약간의 랜덤 비용 + 꺾을 때마다 turnPenalty → 직선 구간이 길고 꺾임이 적은 길
            var noise = new Dictionary<Vector2Int, double>();
            double StepCost(Vector2Int c)
            {
                if (!noise.TryGetValue(c, out var v)) { v = rng.NextDouble() * winding * 3; noise[c] = v; }
                return 1 + v;
            }

            // 상태 = (칸, 들어온 방향)
            var start = (f.Outside, (int)f.Dir);
            var dist = new Dictionary<(Vector2Int, int), double> { [start] = 0 };
            var prev = new Dictionary<(Vector2Int, int), (Vector2Int, int)>();
            var done = new HashSet<(Vector2Int, int)>();
            var open = new List<(Vector2Int, int)> { start };
            while (open.Count > 0)
            {
                int bi = 0;
                for (int i = 1; i < open.Count; i++) if (dist[open[i]] < dist[open[bi]]) bi = i;
                var st = open[bi];
                open.RemoveAt(bi);
                if (!done.Add(st)) continue;

                var c = st.Item1;
                if (goal.TryGetValue(c, out hit))
                {
                    var path = new List<Vector2Int> { c };
                    var cur = st;
                    while (prev.TryGetValue(cur, out var p)) { cur = p; path.Add(cur.Item1); }
                    path.Reverse();
                    return path;
                }
                foreach (var d in DirUtil.All)
                {
                    var n = c + d.Offset();
                    var ns = (n, (int)d);
                    if (done.Contains(ns) || !Valid(n)) continue;
                    double nd = dist[st] + StepCost(n) + ((int)d != st.Item2 ? turnPenalty : 0);
                    if (dist.TryGetValue(ns, out var old) && old <= nd) continue;
                    dist[ns] = nd;
                    prev[ns] = st;
                    open.Add(ns);
                }
            }
            return null;
        }

        static void Carve(MapData map, PlacedRoom from, PlacedRoom to, DoorSlot f, DoorSlot t, List<Vector2Int> path)
        {
            foreach (var c in path) map.SetKind(c, CellKind.Corridor);
            map.Open(f.Cell, path[0]);
            for (int i = 1; i < path.Count; i++) map.Open(path[i - 1], path[i]);
            map.Open(path[path.Count - 1], t.Cell);
            from.Doors.Add(f);
            to.Doors.Add(t);
        }

        /// <summary>start에서 진행 방향으로 가다가 꺾는 줄(bend)에서 옆으로 옮긴 뒤 end까지 간다.</summary>
        List<Vector2Int> Route(Vector2Int start, Vector2Int end, bool horizontal)
        {
            int s = horizontal ? start.x : start.y;
            int e = horizontal ? end.x : end.y;
            if (e < s) return null;
            int bend = rng.Next(s, e + 1);

            var path = new List<Vector2Int>();
            void Add(Vector2Int c)
            {
                if (path.Count == 0 || path[path.Count - 1] != c) path.Add(c);
            }
            Vector2Int P(int along, int side) => horizontal ? new Vector2Int(along, side) : new Vector2Int(side, along);

            int sideStart = horizontal ? start.y : start.x;
            int sideEnd = horizontal ? end.y : end.x;

            for (int i = s; i <= bend; i++) Add(P(i, sideStart));
            int step = sideEnd >= sideStart ? 1 : -1;
            for (int j = sideStart; j != sideEnd + step; j += step) Add(P(bend, j));
            for (int i = bend; i <= e; i++) Add(P(i, sideEnd));
            return path;
        }

        /// <summary>
        /// 통로가 출입구 말고는 다른 바닥(방·통로)이나 자기 자신의 다른 칸과 붙지 않는지.
        /// 이 규칙 덕분에 바닥과 바닥 사이 얇은 벽이 생기지 않아 두꺼운 벽 에셋으로 그릴 수 있다.
        /// </summary>
        static bool IsIsolated(MapData map, List<Vector2Int> path, Vector2Int fromDoor, Vector2Int toDoor)
        {
            var onPath = new HashSet<Vector2Int>(path);
            for (int i = 0; i < path.Count; i++)
            {
                var c = path[i];
                if (!map.InBounds(c) || map.GetKind(c) != CellKind.Empty) return false;
                foreach (var d in DirUtil.All)
                {
                    var n = c + d.Offset();
                    if (i > 0 && n == path[i - 1]) continue;
                    if (i < path.Count - 1 && n == path[i + 1]) continue;
                    if (i == 0 && n == fromDoor) continue;
                    if (i == path.Count - 1 && n == toDoor) continue;
                    if (map.IsGround(n) || onPath.Contains(n)) return false;
                }
            }
            return true;
        }

        /// <summary>
        /// 통로 칸 c 주변 clearance칸(가로·세로·대각선) 안에 다른 바닥이 없는지.
        /// 예외: 자기가 잇는 두 방은 그 방 출입구 근처(맨해튼 거리 clearance 이내)에서만 허용.
        /// 이 규칙으로 통로가 다른 방·통로에 바짝 붙어 지나가지 않아 방이 방처럼 보인다.
        /// </summary>
        static bool CellHasClearance(MapData map, Vector2Int c, int fromRoom, Vector2Int fromOut,
            int toRoom, IEnumerable<Vector2Int> toOuts, int clearance)
        {
            if (clearance <= 1) return true; // 1이면 "붙지 않기"만 (TouchesGround가 담당)
            for (int dx = -clearance; dx <= clearance; dx++)
                for (int dy = -clearance; dy <= clearance; dy++)
                {
                    var n = new Vector2Int(c.x + dx, c.y + dy);
                    if (!map.IsGround(n)) continue;
                    int rid = map.RoomIdAt(n);
                    if (rid >= 0 && rid == fromRoom && Manhattan(c, fromOut) <= clearance) continue;
                    if (rid >= 0 && rid == toRoom)
                    {
                        bool near = false;
                        foreach (var o in toOuts) if (Manhattan(c, o) <= clearance) { near = true; break; }
                        if (near) continue;
                    }
                    return false;
                }
            return true;
        }

        static bool PathHasClearance(MapData map, List<Vector2Int> path, int fromRoom, Vector2Int fromOut,
            int toRoom, Vector2Int toOut, int clearance)
        {
            var outs = new[] { toOut };
            foreach (var c in path)
                if (!CellHasClearance(map, c, fromRoom, fromOut, toRoom, outs, clearance)) return false;
            return true;
        }

        static int Manhattan(Vector2Int a, Vector2Int b) => Math.Abs(a.x - b.x) + Math.Abs(a.y - b.y);

        /// <summary>c의 상하좌우에 바닥(장애물 포함)이 있는지 (allowed 칸은 제외).</summary>
        static bool TouchesGround(MapData map, Vector2Int c, Vector2Int? allowed)
        {
            foreach (var d in DirUtil.All)
            {
                var n = c + d.Offset();
                if (allowed.HasValue && n == allowed.Value) continue;
                if (map.IsGround(n)) return true;
            }
            return false;
        }

        // ───────────── 곁가지 ─────────────

        /// <summary>
        /// 통로 칸에서 옆으로 갈라져 막다른 곳으로 끝나는 짧은 길을 count개 만든다.
        /// 새 칸은 바로 앞 칸 말고는 어떤 바닥에도 붙지 않아야 한다.
        /// </summary>
        void AddSideBranches(MapData map, int count, Vector2Int length, int clearance)
        {
            if (count <= 0) return;
            var corridor = new List<Vector2Int>();
            for (int x = 0; x < map.Width; x++)
                for (int y = 0; y < map.Height; y++)
                    if (map.GetKind(new Vector2Int(x, y)) == CellKind.Corridor) corridor.Add(new Vector2Int(x, y));
            if (corridor.Count == 0) return;

            int made = 0;
            for (int attempt = 0; attempt < count * 30 && made < count; attempt++)
            {
                var root = corridor[rng.Next(corridor.Count)];
                if (map.OpenSides(root) >= 3) continue; // 이미 갈림길인 칸은 피함
                int want = rng.Next(Math.Max(1, length.x), Math.Max(length.x, length.y) + 1);

                var branch = new List<Vector2Int>();
                var cur = root;
                Dir? lastDir = null;
                for (int step = 0; step < want; step++)
                {
                    var dirs = new List<Dir>(DirUtil.All);
                    Shuffle(dirs);
                    if (lastDir.HasValue && rng.NextDouble() < 0.5) { dirs.Remove(lastDir.Value); dirs.Insert(0, lastDir.Value); }
                    bool moved = false;
                    foreach (var d in dirs)
                    {
                        var n = cur + d.Offset();
                        if (!map.InBounds(n) || map.GetKind(n) != CellKind.Empty || branch.Contains(n)) continue;
                        if (TouchesGround(map, n, cur) || TouchesAny(branch, n, cur)) continue;
                        if (!BranchHasClearance(map, n, root, branch, clearance)) continue;
                        branch.Add(n);
                        map.SetKind(n, CellKind.Corridor); // 다음 칸 검사에 반영되도록 바로 표시
                        map.Open(cur, n);
                        cur = n;
                        lastDir = d;
                        moved = true;
                        break;
                    }
                    if (!moved) break;
                }

                if (branch.Count < Math.Max(1, length.x))
                {
                    // 너무 짧으면 되돌린다
                    var prevCell = root;
                    foreach (var c in branch)
                    {
                        map.SetWall(prevCell, DirTo(prevCell, c), true);
                        prevCell = c;
                    }
                    foreach (var c in branch) map.SetKind(c, CellKind.Empty);
                    continue;
                }
                corridor.AddRange(branch);
                map.BranchEnds.Add(branch[branch.Count - 1]);
                foreach (var c in branch) map.BranchCells.Add(c);
                made++;
            }
            SideBranchesMade = made;
        }

        /// <summary>마지막 생성에서 실제로 만든 곁가지 수.</summary>
        public int SideBranchesMade { get; private set; }

        /// <summary>곁가지 칸 주변 clearance칸 안의 바닥은 곁가지 자신이거나 뿌리 근처 통로여야 한다.</summary>
        static bool BranchHasClearance(MapData map, Vector2Int c, Vector2Int root, List<Vector2Int> branch, int clearance)
        {
            if (clearance <= 1) return true;
            for (int dx = -clearance; dx <= clearance; dx++)
                for (int dy = -clearance; dy <= clearance; dy++)
                {
                    var n = new Vector2Int(c.x + dx, c.y + dy);
                    if (!map.IsGround(n) || branch.Contains(n)) continue;
                    if (map.GetKind(n) == CellKind.Corridor && Manhattan(n, root) <= clearance) continue;
                    return false;
                }
            return true;
        }

        static bool TouchesAny(List<Vector2Int> cells, Vector2Int c, Vector2Int except)
        {
            foreach (var d in DirUtil.All)
            {
                var n = c + d.Offset();
                if (n != except && cells.Contains(n)) return true;
            }
            return false;
        }

        static Dir DirTo(Vector2Int a, Vector2Int b)
        {
            foreach (var d in DirUtil.All) if (a + d.Offset() == b) return d;
            return Dir.North;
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
        /// 문(출입구 바로 바깥), 통로 곧은 구간(앞뒤로 통로가 이어진 칸, 출입구에서 2칸 이상), 곁가지 끝.
        /// 실제 오브젝트 배치는 나중에 이 자리들 중에서 고른다.
        /// </summary>
        static void ComputeObjectSlots(MapData map)
        {
            map.ObjectSlots.Clear();
            var doorOutside = new HashSet<Vector2Int>();
            foreach (var room in map.Rooms)
                foreach (var door in room.Doors)
                {
                    doorOutside.Add(door.Outside);
                    map.ObjectSlots.Add(new ObjectSlot { Type = SlotType.Doorway, Cell = door.Outside, Dir = door.Dir });
                }

            for (int x = 0; x < map.Width; x++)
                for (int y = 0; y < map.Height; y++)
                {
                    var c = new Vector2Int(x, y);
                    if (map.GetKind(c) != CellKind.Corridor || map.BranchCells.Contains(c)) continue;
                    if (map.OpenSides(c) != 2) continue;
                    bool nearDoor = false;
                    foreach (var o in doorOutside) if (Math.Abs(o.x - c.x) + Math.Abs(o.y - c.y) <= 1) nearDoor = true;
                    if (nearDoor) continue;

                    foreach (var axis in new[] { Dir.North, Dir.East })
                    {
                        if (!map.CanMove(c, axis) || !map.CanMove(c, axis.Opposite())) continue;
                        var a = c + axis.Offset();
                        var b = c + axis.Opposite().Offset();
                        // 앞뒤 칸도 통로여야 "곧은 구간"
                        if (map.GetKind(a) == CellKind.Corridor && map.GetKind(b) == CellKind.Corridor)
                            map.ObjectSlots.Add(new ObjectSlot { Type = SlotType.CorridorStraight, Cell = c, Dir = axis });
                    }
                }

            foreach (var e in map.BranchEnds)
                map.ObjectSlots.Add(new ObjectSlot { Type = SlotType.DeadEnd, Cell = e });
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
