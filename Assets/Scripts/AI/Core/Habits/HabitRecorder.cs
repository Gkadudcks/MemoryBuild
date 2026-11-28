using System;
using System.Collections.Generic;
using System.Linq;

namespace TeachAI.Core
{
    /// <summary>
    /// 시범에서 이동 습관을 기록한다. 사용자는 맵 전체를 보므로 방 추정도 맵 전체로 한다.
    /// 명세: docs/ai/05-habits.md §2
    /// - 방 방문 = 통로에서 방 칸으로 들어간 때부터 방에서 통로로 나간 때까지 (시작 방은 들어온 방향 없음)
    /// - 갈림 방은 처음 나갈 때만 센다. 레버 있는 방으로 가는 출구 선택은 아이템 항목에만
    /// - 시작 방·출구 방은 막다른 방 구경에서 뺀다. 막다른 방은 되돌아감에서 뺀다 (선택이 아님)
    /// - 위험을 피해 물러난 걸음(빛줄기·올라올 가시 바로 앞에서 꺾음)은 방 안 항목에서 뺀다
    /// </summary>
    public static class HabitRecorder
    {
        private sealed class Context
        {
            public GridMap Map;
            public RoomMap Rooms;
            public int StartRoom, GoalRoom;
            public HashSet<int> LeverRooms;
            public HabitProfile Profile = HabitProfile.Empty;
        }

        public static HabitProfile Record(Demonstration demo)
        {
            if (demo == null) throw new ArgumentNullException(nameof(demo));
            var map = demo.Map;
            var rooms = RoomEstimator.FromMap(map);
            var ctx = new Context
            {
                Map = map, Rooms = rooms,
                StartRoom = rooms.RoomIdAt(map.Start), GoalRoom = rooms.RoomIdAt(map.Exit),
                LeverRooms = new HashSet<int>(map.AllPositions().Where(p => map[p].Type == CellType.Lever).Select(rooms.RoomIdAt).Where(r => r >= 0)),
            };

            var visited = new HashSet<int>();
            RecordMoves(demo, ctx, visited);
            RecordDeadEndEntries(ctx, visited);
            return ctx.Profile.WithExploreRatio(ExploreRatio(demo, rooms));
        }

        private static void RecordMoves(Demonstration demo, Context ctx, HashSet<int> visited)
        {
            var retreat = RetreatSteps(demo);
            var junctionsDone = new HashSet<int>();
            Dir? entryDir = null;
            Pos? entryCorridor = null;
            int lastInRoom = -1;         // 이번 방문에서 마지막으로 센 방 안 걸음 번호
            Dir? firstInRoomMove = null; // 이번 방문 첫 방 안 걸음
            bool axisRecorded = false;
            if (ctx.StartRoom >= 0) visited.Add(ctx.StartRoom);

            for (int i = 0; i < demo.Steps.Count; i++)
            {
                var st = demo.Steps[i];
                if (st.Outcome != Outcome.Moved) continue;
                int from = ctx.Rooms.RoomIdAt(st.Before.Pos), to = ctx.Rooms.RoomIdAt(st.After.Pos);

                if (from >= 0 && to == from)
                {
                    if (retreat[i]) continue;
                    ctx.Profile = ctx.Profile.With(HabitItem.WallFollow, TouchesWall(ctx.Map, st.After.Pos));
                    if (lastInRoom == i - 1 && lastInRoom >= 0)
                        ctx.Profile = ctx.Profile.With(HabitItem.Zigzag, demo.Steps[i - 1].Move != st.Move);
                    if (firstInRoomMove == null) firstInRoomMove = st.Move;
                    else if (!axisRecorded)
                    {
                        ctx.Profile = ctx.Profile.With(HabitItem.HorizontalFirst, firstInRoomMove == Dir.Left || firstInRoomMove == Dir.Right);
                        axisRecorded = true;
                    }
                    lastInRoom = i;
                    continue;
                }

                if (from >= 0) // 방에서 나감
                {
                    var exit = ctx.Rooms.Rooms[from].Exits.FirstOrDefault(e => e.Corridor == st.After.Pos);
                    if (exit != null) OnLeave(ctx, from, exit, entryDir, entryCorridor, junctionsDone);
                }
                if (to >= 0) // 방에 들어감
                {
                    visited.Add(to);
                    entryDir = st.Move;
                    entryCorridor = st.Before.Pos;
                }
                else { entryDir = null; entryCorridor = null; }
                lastInRoom = -1; firstInRoomMove = null; axisRecorded = false;
            }
        }

        private static void OnLeave(Context ctx, int room, RoomExit exit, Dir? entryDir, Pos? entryCorridor, HashSet<int> junctionsDone)
        {
            var kind = ctx.Rooms.Rooms[room].Kind;
            bool item = exit.LeadsTo >= 0 && ctx.LeverRooms.Contains(exit.LeadsTo);
            if (kind == RoomKind.Junction && junctionsDone.Add(room))
            {
                ctx.Profile = ctx.Profile.With(HabitItem.Item, item);
                if (!item)
                {
                    if (entryDir.HasValue) ctx.Profile = ctx.Profile.With(HabitItem.Turn, (int)TurnOf(entryDir.Value, exit.Dir));
                    ctx.Profile = ctx.Profile.With(HabitItem.TowardGoal, Toward(exit.Dir, exit.From, ctx.Map.Exit));
                    ctx.Profile = ctx.Profile.With(HabitItem.ToDeadEnd, IsSightseeingDeadEnd(ctx, exit.LeadsTo));
                }
            }
            if (!item && entryCorridor.HasValue && kind != RoomKind.DeadEnd && kind != RoomKind.Isolated)
                ctx.Profile = ctx.Profile.With(HabitItem.Backtrack, exit.Corridor == entryCorridor.Value);
        }

        /// <summary>지나간 방과 이웃한 막다른 방(시작·출구·레버 방 제외)마다: 들어갔는가.</summary>
        private static void RecordDeadEndEntries(Context ctx, HashSet<int> visited)
        {
            var nearVisited = new HashSet<int>();
            foreach (var r in visited)
                foreach (var e in ctx.Rooms.Rooms[r].Exits)
                    if (e.LeadsTo >= 0) nearVisited.Add(e.LeadsTo);
            foreach (var d in nearVisited.OrderBy(x => x))
                if (IsSightseeingDeadEnd(ctx, d) && !ctx.LeverRooms.Contains(d))
                    ctx.Profile = ctx.Profile.With(HabitItem.DeadEndEntry, visited.Contains(d));
        }

        private static bool IsSightseeingDeadEnd(Context ctx, int room)
        {
            return room >= 0 && room != ctx.StartRoom && room != ctx.GoalRoom && ctx.Rooms.Rooms[room].Kind == RoomKind.DeadEnd;
        }

        public static TurnChoice TurnOf(Dir entry, Dir exit)
        {
            if (exit == entry) return TurnChoice.Straight;
            if (exit == Dirs.Opposite(entry)) return TurnChoice.Back;
            return exit == Dirs.Rotate(entry, 1) ? TurnChoice.Right : TurnChoice.Left;
        }

        /// <summary>d 방향이 goal 쪽으로 가로 또는 세로 차이를 줄이는가 (AI는 5×5만 보므로 직선 방향으로만 판단).</summary>
        public static bool Toward(Dir d, Pos from, Pos goal)
        {
            switch (d)
            {
                case Dir.Right: return goal.X > from.X;
                case Dir.Left: return goal.X < from.X;
                case Dir.Down: return goal.Y > from.Y;
                default: return goal.Y < from.Y;
            }
        }

        private static bool TouchesWall(GridMap map, Pos p)
        {
            return Dirs.All.Any(d => { var t = map[p.Step(d)].Type; return t == CellType.Wall || t == CellType.Laser; });
        }

        /// <summary>물러난 걸음: 직전 방향 바로 앞 칸이 다음 턴에 빛줄기이거나 올라올 가시인데 다른 방향으로 감.</summary>
        private static bool[] RetreatSteps(Demonstration demo)
        {
            var map = demo.Map;
            var retreat = new bool[demo.Steps.Count];
            for (int i = 1; i < demo.Steps.Count; i++)
            {
                var prev = demo.Steps[i - 1];
                var st = demo.Steps[i];
                if (st.Move == prev.Move) continue;
                var ahead = st.Before.Pos.Step(prev.Move);
                int nextT = (st.Before.T + 1) % GameState.Cycle;
                retreat[i] = map.IsLit(ahead, nextT) || (map[ahead].Type == CellType.Spike && Motion.SpikeUp(nextT));
            }
            return retreat;
        }

        /// <summary>방문한 방마다 밟은 칸 / 걸을 수 있는 칸의 평균.</summary>
        private static double ExploreRatio(Demonstration demo, RoomMap rooms)
        {
            var stepped = new Dictionary<int, HashSet<Pos>>();
            void Mark(Pos p)
            {
                int r = rooms.RoomIdAt(p);
                if (r < 0) return;
                if (!stepped.TryGetValue(r, out var set)) stepped[r] = set = new HashSet<Pos>();
                set.Add(p);
            }
            Mark(demo.Map.Start);
            foreach (var st in demo.Steps) Mark(st.After.Pos);
            if (stepped.Count == 0) return 0;
            return stepped.Average(kv =>
            {
                int walkable = rooms.Rooms[kv.Key].Cells.Count(p => demo.Map[p].Type != CellType.Wall);
                return walkable == 0 ? 0 : (double)kv.Value.Count / walkable;
            });
        }
    }
}
