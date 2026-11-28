using System;
using System.Collections.Generic;
using System.Linq;

namespace TeachAI.Core
{
    /// <summary>
    /// 본 칸만으로 방과 통로를 추정한다. 명세: docs/ai/05-habits.md §1
    /// 1. 기둥 칸: 벽 칸 중 상하좌우 4칸이 모두 지나갈 수 있는 칸 → 방 추정에서만 지나갈 수 있다고 본다
    /// 2. 방 칸: 지나갈 수 있는 칸(기둥 포함) 2×2 덩어리에 속한 칸
    /// 3. 방 가장자리: 덩어리에 못 든 칸이라도, 지나갈 수 있는 이웃이 모두 같은 한 방의 칸이고 모르는 이웃이 없으면 그 방
    /// 4. 방 = 방 칸을 상하좌우로 이은 덩어리, 통로 칸 = 방이 아닌 지나갈 수 있는 칸
    /// 5. 출구 = 방 칸과 맞닿은 통로 칸. 다 보이고 방 하나에만 닿는 통로(막다른 길)로 가는 출구는 세지 않는다
    /// </summary>
    public static class RoomEstimator
    {
        private enum Cell : byte { Unknown, Wall, Open }

        /// <summary>맵 전체를 보고 추정 (사용자 시범용 — 플레이어는 전체를 본다).</summary>
        public static RoomMap FromMap(GridMap map)
        {
            if (map == null) throw new ArgumentNullException(nameof(map));
            return Estimate(map.Width, map.Height, p => Classify(map[p]));
        }

        /// <summary>AI가 본 칸만으로 추정 (안 본 칸 = 모름).</summary>
        public static RoomMap FromView(MapView view)
        {
            if (view == null) throw new ArgumentNullException(nameof(view));
            return Estimate(view.Map.Width, view.Map.Height, p => view.Seen(p) ? Classify(view.Map[p]) : Cell.Unknown);
        }

        private static Cell Classify(Tile t)
        {
            return t.Type == CellType.Wall || t.Type == CellType.Laser ? Cell.Wall : Cell.Open;
        }

        private static RoomMap Estimate(int w, int h, Func<Pos, Cell> look)
        {
            var cells = new Cell[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    cells[y * w + x] = look(new Pos(x, y));
            Cell At(Pos p) => p.X < 0 || p.Y < 0 || p.X >= w || p.Y >= h ? Cell.Wall : cells[p.Y * w + p.X];
            bool Open(Pos p) => At(p) == Cell.Open;
            bool Pillar(Pos p) => At(p) == Cell.Wall && p.X > 0 && p.Y > 0 && p.X < w - 1 && p.Y < h - 1 && Dirs.All.All(d => Open(p.Step(d)));
            bool Roomy(Pos p) => Open(p) || Pillar(p);

            var isRoom = new bool[w * h];
            for (int y = 0; y < h - 1; y++)
                for (int x = 0; x < w - 1; x++)
                {
                    var block = new[] { new Pos(x, y), new Pos(x + 1, y), new Pos(x, y + 1), new Pos(x + 1, y + 1) };
                    if (block.All(Roomy)) foreach (var p in block) isRoom[p.Y * w + p.X] = true;
                }

            var roomId = Label(w, h, isRoom);
            AbsorbFringe(w, h, roomId, Open, At);

            var corridor = new bool[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    corridor[y * w + x] = Open(new Pos(x, y)) && roomId[y * w + x] < 0;

            var rooms = BuildRooms(w, h, roomId, corridor, At);
            return new RoomMap(w, h, rooms, roomId, corridor);
        }

        /// <summary>방 칸을 상하좌우로 이어 번호를 매긴다 (행 우선으로 처음 만난 칸 순서).</summary>
        private static int[] Label(int w, int h, bool[] isRoom)
        {
            var id = Enumerable.Repeat(-1, w * h).ToArray();
            int next = 0;
            for (int i = 0; i < w * h; i++)
            {
                if (!isRoom[i] || id[i] >= 0) continue;
                var stack = new Stack<int>();
                id[i] = next;
                stack.Push(i);
                while (stack.Count > 0)
                {
                    int c = stack.Pop();
                    var p = new Pos(c % w, c / w);
                    foreach (var d in Dirs.All)
                    {
                        var n = p.Step(d);
                        if (n.X < 0 || n.Y < 0 || n.X >= w || n.Y >= h) continue;
                        int ni = n.Y * w + n.X;
                        if (!isRoom[ni] || id[ni] >= 0) continue;
                        id[ni] = next;
                        stack.Push(ni);
                    }
                }
                next++;
            }
            return id;
        }

        /// <summary>지나갈 수 있는 이웃이 모두 같은 한 방이고 모르는 이웃이 없는 칸은 그 방의 가장자리.</summary>
        private static void AbsorbFringe(int w, int h, int[] roomId, Func<Pos, bool> open, Func<Pos, Cell> at)
        {
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    var p = new Pos(x, y);
                    if (!open(p) || roomId[y * w + x] >= 0) continue;
                    int only = -1;
                    bool ok = true;
                    foreach (var d in Dirs.All)
                    {
                        var n = p.Step(d);
                        var c = at(n);
                        if (c == Cell.Unknown) { ok = false; break; }
                        if (c != Cell.Open) continue;
                        int rid = roomId[n.Y * w + n.X];
                        if (rid < 0 || (only >= 0 && rid != only)) { ok = false; break; }
                        only = rid;
                    }
                    if (ok && only >= 0) roomId[y * w + x] = only;
                }
        }

        private static List<EstimatedRoom> BuildRooms(int w, int h, int[] roomId, bool[] corridor, Func<Pos, Cell> at)
        {
            var (component, touches, unknownEdge) = CorridorComponents(w, h, roomId, corridor, at);
            int roomCount = roomId.Length == 0 ? 0 : roomId.Max() + 1;
            var cells = Enumerable.Range(0, roomCount).Select(_ => new List<Pos>()).ToList();
            var exits = Enumerable.Range(0, roomCount).Select(_ => new List<RoomExit>()).ToList();
            var seenExit = new HashSet<(int, int)>();

            for (int i = 0; i < w * h; i++)
            {
                int rid = roomId[i];
                if (rid < 0) continue;
                var p = new Pos(i % w, i / w);
                cells[rid].Add(p);
                foreach (var d in Dirs.All)
                {
                    var n = p.Step(d);
                    if (n.X < 0 || n.Y < 0 || n.X >= w || n.Y >= h || !corridor[n.Y * w + n.X]) continue;
                    int comp = component[n.Y * w + n.X];
                    var others = touches[comp].Where(r => r != rid).ToList();
                    if (others.Count == 0 && !unknownEdge[comp]) continue; // 다 보이는 막다른 통로
                    if (!seenExit.Add((rid, n.Y * w + n.X))) continue;
                    exits[rid].Add(new RoomExit(p, n, d, others.Count == 1 ? others[0] : -1));
                }
            }
            return Enumerable.Range(0, roomCount).Select(r => new EstimatedRoom(r, cells[r], exits[r])).ToList();
        }

        /// <summary>통로 칸 덩어리마다: 닿는 방들, 모르는 칸과 맞닿았는지.</summary>
        private static (int[] component, List<HashSet<int>> touches, List<bool> unknownEdge) CorridorComponents(
            int w, int h, int[] roomId, bool[] corridor, Func<Pos, Cell> at)
        {
            var component = Enumerable.Repeat(-1, w * h).ToArray();
            var touches = new List<HashSet<int>>();
            var unknownEdge = new List<bool>();
            for (int i = 0; i < w * h; i++)
            {
                if (!corridor[i] || component[i] >= 0) continue;
                int c = touches.Count;
                var rooms = new HashSet<int>();
                bool unknown = false;
                var stack = new Stack<int>();
                component[i] = c;
                stack.Push(i);
                while (stack.Count > 0)
                {
                    int k = stack.Pop();
                    var p = new Pos(k % w, k / w);
                    foreach (var d in Dirs.All)
                    {
                        var n = p.Step(d);
                        if (at(n) == Cell.Unknown) { unknown = true; continue; }
                        if (n.X < 0 || n.Y < 0 || n.X >= w || n.Y >= h) continue;
                        int ni = n.Y * w + n.X;
                        if (roomId[ni] >= 0) rooms.Add(roomId[ni]);
                        if (!corridor[ni] || component[ni] >= 0) continue;
                        component[ni] = c;
                        stack.Push(ni);
                    }
                }
                touches.Add(rooms);
                unknownEdge.Add(unknown);
            }
            return (component, touches, unknownEdge);
        }
    }
}
