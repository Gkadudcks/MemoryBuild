using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using MemoryLabyrinth.Map;
using TeachAI.Core;
using V = UnityEngine.Vector2Int;

namespace TeachAI.Bridge
{
    /// <summary>맵 하나의 통합 검사 결과.</summary>
    public sealed class IntegrationResult
    {
        public string Stage;
        public int Seed;
        /// <summary>변환 오류 (있으면 나머지 값은 비어 있음).</summary>
        public string ConvertError;
        public int BaseTurns, ShortestPath;
        public bool StepOk => ConvertError == null && BaseTurns == ShortestPath;
        /// <summary>ROOM-07 불일치 이유 (일치하면 null).</summary>
        public string RoomMismatch;
        /// <summary>추정에서 통로로 본 친구 방 칸 수 (T4 1칸 폭 돌기 한계 표시).</summary>
        public int RoomCellsSeenAsCorridor;
        /// <summary>임시 배치 오류 (있으면 PERF 값 없음).</summary>
        public string PlaceError;
        public double ValidateMs, TruthRunMs;
        public bool Valid;
        public string ValidationCodes;
        public bool HitSafetyLimit;
        public RunKind TruthRunKind;
    }

    /// <summary>
    /// Unity 안 통합 검사 (STEP-07, ROOM-07, PERF-01~03). UnityEditor를 쓰지 않는 순수 코드라 Unity 밖에서도 같은 코드를 돌릴 수 있다.
    /// 명세: docs/ai/07-test-plan.md "15단계"
    /// </summary>
    public static class IntegrationCheck
    {
        public const double ValidateLimitMs = 2000, RunLimitMs = 300;
        const string FinalStage = "Stage 7"; // 마지막 스테이지 (12/29 스테이지 표)

        public static IntegrationResult Check(MapData md, string stage, bool parallel = true)
        {
            var r = new IntegrationResult { Stage = stage, Seed = md.Seed, ShortestPath = md.ShortestPath };
            GridMap bare;
            try { bare = MapDataBridge.ToGridMap(md); }
            catch (ArgumentException e) { r.ConvertError = e.Message; return r; }

            r.BaseTurns = StepCounter.BaseTurns(bare);
            CheckRooms(md, bare, r);

            GridMap map;
            try { map = MapDataBridge.ToGridMap(md, TempPlacer.Place(md, md.Seed)); }
            catch (ArgumentException e) { r.PlaceError = e.Message; return r; }

            var sw = Stopwatch.StartNew();
            var validation = MapValidator.Validate(map, parallel);
            r.ValidateMs = sw.Elapsed.TotalMilliseconds;
            r.Valid = validation.IsValid;
            r.ValidationCodes = r.Valid ? "" : string.Join(",", validation.Errors.Select(e => e.Code + (e.Kind.HasValue ? "(" + e.Kind + ")" : "")).Distinct());

            sw.Restart();
            var run = Agent.Run(map, KnowledgeBook.Truth());
            r.TruthRunMs = sw.Elapsed.TotalMilliseconds;
            r.TruthRunKind = run.Kind;
            r.HitSafetyLimit = run.Kind == RunKind.Stuck && run.StuckReason == StuckReason.SafetyLimit;
            return r;
        }

        static void CheckRooms(MapData md, GridMap bare, IntegrationResult r)
        {
            var est = RoomEstimator.FromMap(bare);
            foreach (var room in md.Rooms)
                r.RoomCellsSeenAsCorridor += room.Cells.Count(c => est.RoomIdAt(MapDataBridge.ToGridPos(md, c)) < 0);
            if (est.Rooms.Count != md.Rooms.Count) { r.RoomMismatch = "방 수 " + est.Rooms.Count + " ≠ " + md.Rooms.Count; return; }
            foreach (var room in md.Rooms)
            {
                var ids = room.Cells.Select(c => est.RoomIdAt(MapDataBridge.ToGridPos(md, c))).Where(i => i >= 0).Distinct().ToList();
                if (ids.Count != 1) { r.RoomMismatch = "방 " + room.Id + " (" + room.TemplateName + ") 대응 추정 방 " + ids.Count + "개"; return; }
                int exits = est.Rooms[ids[0]].Exits.Count;
                if (exits != room.Doors.Count) { r.RoomMismatch = "방 " + room.Id + " (" + room.TemplateName + ") 출구 " + exits + " ≠ " + room.Doors.Count; return; }
            }
        }

        /// <summary>여러 맵 결과 요약 (콘솔 출력용).</summary>
        public static string Summarize(IList<IntegrationResult> results)
        {
            var sb = new StringBuilder();
            int n = results.Count;
            var convertErr = results.Where(r => r.ConvertError != null).ToList();
            var stepBad = results.Where(r => r.ConvertError == null && !r.StepOk).ToList();
            var roomBad = results.Where(r => r.RoomMismatch != null).ToList();
            var roomBadNoNub = roomBad.Where(r => r.RoomCellsSeenAsCorridor == 0).ToList();
            var placeErr = results.Where(r => r.ConvertError == null && r.PlaceError != null).ToList();
            var measured = results.Where(r => r.ConvertError == null && r.PlaceError == null).ToList();

            sb.AppendLine("[TeachAI 통합 검사] 맵 " + n + "개");
            if (n == 0) { sb.AppendLine("[실패] 검사한 맵이 없음"); return sb.ToString(); }
            sb.AppendLine(Mark(convertErr.Count == 0 && stepBad.Count == 0) + " STEP-07: 변환 오류 " + convertErr.Count + ", BaseTurns ≠ ShortestPath " + stepBad.Count);
            sb.AppendLine(Mark(roomBadNoNub.Count == 0) + " ROOM-07: 불일치 " + roomBad.Count + " (그중 T4 1칸 폭 돌기 없는 것 " + roomBadNoNub.Count + " — 0이어야 함)");
            foreach (var stage in measured.Select(r => r.Stage).Distinct())
            {
                var s = measured.Where(r => r.Stage == stage).ToList();
                sb.AppendLine("  " + stage + " (" + s.Count + "개): Validate " + Stats(s.Select(r => r.ValidateMs)) + " / 정답 주행 " + Stats(s.Select(r => r.TruthRunMs))
                    + " / 검사 통과 " + s.Count(r => r.Valid));
            }
            var final = measured.Where(r => r.Stage == FinalStage).ToList();
            if (final.Count > 0)
            {
                double maxVal = final.Max(r => r.ValidateMs);
                sb.AppendLine(Mark(maxVal <= ValidateLimitMs) + " PERF-01: Final Validate 최대 " + maxVal.ToString("F0") + "ms (기준 " + ValidateLimitMs + "ms)");
            }
            // 게임에서 AI는 검사를 통과한 맵에서만 달린다 → PERF-02는 검사 통과 맵 기준. 전체 맵 최대는 참고로만.
            var valid = measured.Where(r => r.Valid).ToList();
            string allMax = measured.Count > 0 ? measured.Max(r => r.TruthRunMs).ToString("F0") : "-";
            if (valid.Count == 0) sb.AppendLine("[보류] PERF-02: 검사 통과 맵 없음 (전체 맵 정답 주행 최대 " + allMax + "ms)");
            else
            {
                double maxRun = valid.Max(r => r.TruthRunMs);
                sb.AppendLine(Mark(maxRun <= RunLimitMs) + " PERF-02: 검사 통과 맵 " + valid.Count + "개 정답 주행 최대 " + maxRun.ToString("F0")
                    + "ms (기준 " + RunLimitMs + "ms, 참고: 떨어진 맵 포함 최대 " + allMax + "ms)");
            }
            int limits = measured.Count(r => r.HitSafetyLimit);
            sb.AppendLine(Mark(limits == 0) + " PERF-03: 주행 SafetyLimit " + limits + "회");
            if (placeErr.Count > 0) sb.AppendLine("  (임시 배치 실패로 PERF 제외 " + placeErr.Count + "개)");

            foreach (var r in convertErr.Take(10)) sb.AppendLine("  변환 오류 " + r.Stage + " seed " + r.Seed + ": " + r.ConvertError);
            foreach (var r in stepBad.Take(10)) sb.AppendLine("  STEP-07 " + r.Stage + " seed " + r.Seed + ": " + r.BaseTurns + " ≠ " + r.ShortestPath);
            foreach (var r in roomBad.Take(10)) sb.AppendLine("  ROOM-07 " + r.Stage + " seed " + r.Seed + ": " + r.RoomMismatch + (r.RoomCellsSeenAsCorridor > 0 ? " (T4 돌기 " + r.RoomCellsSeenAsCorridor + "칸)" : " (T4 아님!)"));
            return sb.ToString();
        }

        static string Mark(bool ok) { return ok ? "[통과]" : "[실패]"; }

        static string Stats(IEnumerable<double> values)
        {
            var s = values.OrderBy(x => x).ToList();
            return "중앙값 " + s[s.Count / 2].ToString("F0") + "ms, 최대 " + s[s.Count - 1].ToString("F0") + "ms";
        }

        /// <summary>
        /// 측정용 임시 배치기 (친구 배치기가 아님). 상태 공간이 크게: 조각 3, 레버 3(문 2 + 문 없는 레버 1), 가시 2, 일방통행 1, 레이저 1.
        /// 친구 배치 형식이 정해지면 그 결과로 바꾼다.
        /// </summary>
        static class TempPlacer
        {
            public static List<ObjectPlacement> Place(MapData md, int seed)
            {
                var rng = new Random(seed * 7919);
                var used = new HashSet<V> { md.Start, md.Goal };
                var list = new List<ObjectPlacement>();
                void Put(V c, ObjectKind k, int p) { used.Add(c); list.Add(new ObjectPlacement(c.x, c.y, k, p)); }
                V Pick(IEnumerable<V> cells)
                {
                    var free = cells.Where(c => !used.Contains(c)).ToList();
                    if (free.Count == 0) throw new ArgumentException("임시 배치: 빈 칸이 없음");
                    return free[rng.Next(free.Count)];
                }

                if (md.StartRoomId < 0 || md.StartRoomId >= md.Rooms.Count) throw new ArgumentException("임시 배치: 시작 방 없음");
                var startRoom = md.Rooms[md.StartRoomId];
                var others = md.Rooms.Where(r => r.Id != md.StartRoomId).OrderBy(_ => rng.Next()).ToList();

                // 맵 생성기 개편(12/2): 곁가지 끝(BranchEnds) 대신 막다른 방 가운데 자리
                var spots = md.ObjectSlots.Where(s => s.Type == SlotType.DeadEndRoom).Select(s => s.Cell).OrderBy(_ => rng.Next()).Take(3).ToList();
                foreach (var r in others) { if (spots.Count >= 3) break; spots.Add(Pick(r.Cells.Where(c => !spots.Contains(c)))); }
                foreach (var c in spots.Take(3)) Put(c, ObjectKind.Fragment, 0);

                var doorways = md.ObjectSlots.Where(s => s.Type == SlotType.Doorway && !used.Contains(s.Cell)).OrderBy(_ => rng.Next()).Take(2).ToList();
                for (int i = 0; i < doorways.Count; i++)
                {
                    Put(doorways[i].Cell, ObjectKind.Door, i);
                    Put(Pick(startRoom.Cells), ObjectKind.Lever, i);
                }
                Put(Pick((others.Count > 0 ? others[0] : startRoom).Cells), ObjectKind.Lever, 2);

                // 맵 생성기 개편(12/2): 오브젝트는 방 안에만 → 복도 곧은 구간(CorridorStraight) 대신 방 바닥 자리
                var floors = md.ObjectSlots.Where(s => s.Type == SlotType.RoomFloor && !used.Contains(s.Cell)).OrderBy(_ => rng.Next()).ToList();
                foreach (var s in floors.Take(2)) Put(s.Cell, ObjectKind.Spike, 0);
                if (floors.Count > 2) Put(floors[2].Cell, ObjectKind.OneWay, rng.Next(4));
                if (others.Count > 1) Put(Pick(others[1].Cells), ObjectKind.Laser, rng.Next(4));
                return list;
            }
        }
    }
}
