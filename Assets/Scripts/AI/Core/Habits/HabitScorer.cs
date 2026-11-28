using System;
using System.Collections.Generic;
using System.Linq;

namespace TeachAI.Core
{
    /// <summary>
    /// 시험에서 습관 쓰기. 습관은 어디로 갈지 고를 때만 쓰고, 지나갈 수 있는지·위험한지는 배운 규칙만으로 정한다 (원칙 ⑤).
    /// 명세: docs/ai/05-habits.md §4
    /// </summary>
    internal static class HabitScorer
    {
        public const int RarePenalty = 3;

        /// <summary>방 단위 벌점을 줄 드문 선택이 하나라도 있는가 (없으면 습관 없는 탐색과 같다).</summary>
        public static bool HasRoomPenalties(HabitProfile h)
        {
            var items = new[] { HabitItem.Turn, HabitItem.TowardGoal, HabitItem.ToDeadEnd, HabitItem.Backtrack };
            return items.Any(i => Enumerable.Range(0, HabitProfile.ValueCount(i)).Any(v => h.IsRare(i, v)))
                || h.IsRare(HabitItem.DeadEndEntry, true);
        }

        /// <summary>방 안 습관(지그재그·가로 먼저·벽 따라가기)으로 같은 거리 길을 고를 선호가 있는가.</summary>
        public static bool HasInRoomPreferences(HabitProfile h)
        {
            return Lean(h, HabitItem.Zigzag) != 0 || Lean(h, HabitItem.HorizontalFirst) != 0 || Lean(h, HabitItem.WallFollow) != 0;
        }

        /// <summary>참(1) 쪽으로 기울면 +1, 거짓 쪽이면 -1, 반반이면 0.</summary>
        private static int Lean(HabitProfile h, HabitItem item)
        {
            double share = h.Share(item, 1);
            return share > 0.5 ? 1 : share < 0.5 ? -1 : 0;
        }

        /// <summary>
        /// 후보로 가는 길(path, 현재 칸 다음부터)의 방 단위 벌점. 지금 방(cur)의 출구로 나가는 선택의 각 항목이 드물면 +3.
        /// 오브젝트 칸을 지나는 길은 0. 레버 있는 방으로 가는 출구(아이템 선택)는 벌점 없음.
        /// 아는 막다른 방(시작·출구 방 제외)에 들어가는 길은, 막다른 방 들어가기가 드물면 +3.
        /// </summary>
        public static int RoomPenalty(HabitProfile h, RoomMap rooms, MapView view, Pos cur, Dir? entryDir, Pos? entryCorridor, IList<Pos> path)
        {
            if (path.Any(p => CellTypes.IsLearnable(view[p].Type))) return 0;
            var map = view.Map;
            int startRoom = rooms.RoomIdAt(map.Start), goalRoom = rooms.RoomIdAt(map.Exit);
            bool Sightseeing(int r) => r >= 0 && r != startRoom && r != goalRoom && rooms.Rooms[r].Kind == RoomKind.DeadEnd;

            int room = rooms.RoomIdAt(cur);
            int penalty = 0;
            if (h.IsRare(HabitItem.DeadEndEntry, true) && path.Any(p => { int r = rooms.RoomIdAt(p); return r != room && Sightseeing(r); }))
                penalty += RarePenalty;
            if (room < 0) return penalty;

            var prev = cur;
            int leave = -1;
            for (int i = 0; i < path.Count; i++)
            {
                if (rooms.RoomIdAt(path[i]) != room) { leave = i; break; }
                prev = path[i];
            }
            if (leave < 0) return penalty;

            var next = path[leave];
            var dir = DirBetween(prev, next);
            var exit = rooms.Rooms[room].Exits.FirstOrDefault(e => e.Corridor == next);
            if (exit != null && exit.LeadsTo >= 0 && rooms.Rooms[exit.LeadsTo].Cells.Any(c => view[c].Type == CellType.Lever)) return penalty;

            if (entryDir.HasValue && h.IsRare(HabitItem.Turn, (int)HabitRecorder.TurnOf(entryDir.Value, dir))) penalty += RarePenalty;
            if (h.IsRare(HabitItem.TowardGoal, HabitRecorder.Toward(dir, prev, map.Exit))) penalty += RarePenalty;
            if (exit != null && exit.LeadsTo >= 0 && h.IsRare(HabitItem.ToDeadEnd, Sightseeing(exit.LeadsTo))) penalty += RarePenalty;
            var kind = rooms.Rooms[room].Kind;
            if (entryCorridor.HasValue && kind != RoomKind.DeadEnd && kind != RoomKind.Isolated
                && h.IsRare(HabitItem.Backtrack, next == entryCorridor.Value)) penalty += RarePenalty;
            return penalty;
        }

        /// <summary>
        /// 같은 거리의 길이 여럿이면 방 안 습관으로 첫 걸음을 고른다:
        /// ① 방 안 직전 걸음이 있으면 지그재그 습관(같은 방향 / 꺾기), 없으면 가로 먼저 습관 ② 벽 따라가기 ③ 원래 계획 순서.
        /// 원래 첫 걸음이 오브젝트 칸이면 그대로 둔다.
        /// </summary>
        public static List<Dir> PreferFirstMove(HabitProfile h, MapView view, Planner.StepFn step, GameState cur, List<Dir> plan,
            Dir? lastMoveInRoom)
        {
            if (plan == null || plan.Count < 2 || CellTypes.IsLearnable(view[cur.Pos.Step(plan[0])].Type)) return plan;
            var map = view.Map;
            var end = cur;
            foreach (var d in plan) step(end, d, out end);
            var target = end.Pos;

            var options = new List<Dir> { plan[0] };
            foreach (var d in Dirs.All)
            {
                if (d == plan[0] || step(cur, d, out var n) != Outcome.Moved) continue;
                if (CellTypes.IsLearnable(view[n.Pos].Type)) continue;
                var rest = Planner.Find(map, n, step, s => s.Pos == target);
                if (rest != null && rest.Count == plan.Count - 1) options.Add(d);
            }
            if (options.Count == 1) return plan;

            int First(Dir d)
            {
                if (lastMoveInRoom.HasValue)
                {
                    int lean = Lean(h, HabitItem.Zigzag);
                    return lean == 0 ? 0 : ((d != lastMoveInRoom.Value) == (lean > 0) ? 0 : 1);
                }
                int axis = Lean(h, HabitItem.HorizontalFirst);
                bool horizontal = d == Dir.Left || d == Dir.Right;
                return axis == 0 ? 0 : (horizontal == (axis > 0) ? 0 : 1);
            }
            int Wall(Dir d)
            {
                int lean = Lean(h, HabitItem.WallFollow);
                if (lean == 0) return 0;
                var p = cur.Pos.Step(d);
                bool touches = Dirs.All.Any(x => { var t = view[p.Step(x)].Type; return t == CellType.Wall || t == CellType.Laser; });
                return touches == (lean > 0) ? 0 : 1;
            }

            var best = options.Select((d, i) => (d, key: (First(d), Wall(d), i))).OrderBy(o => o.key).First().d;
            return best == plan[0] ? plan : new List<Dir> { best };
        }

        public static List<Pos> Positions(Pos from, List<Dir> dirs)
        {
            var list = new List<Pos>(dirs.Count);
            var p = from;
            foreach (var d in dirs) { p = p.Step(d); list.Add(p); }
            return list;
        }

        private static Dir DirBetween(Pos a, Pos b)
        {
            foreach (var d in Dirs.All) if (a.Step(d) == b) return d;
            throw new ArgumentException("이웃한 칸이 아닙니다: " + a + " → " + b);
        }
    }
}
