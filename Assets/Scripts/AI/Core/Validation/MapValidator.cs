using System;
using System.Collections.Generic;
using System.Linq;

namespace TeachAI.Core
{
    /// <summary>
    /// 오브젝트 배치가 끝난 테스트 맵 검사. 하나라도 걸리면 친구 쪽 생성기·배치기가 다시 만든다.
    /// ⓪ 엔진 조건 → ① 풀 수 있는가 → ② 빠뜨리면 실패하는가. 앞 단계가 실패하면 뒤 단계(비싼 검사)는 하지 않는다.
    /// 배치 정책(조각 위치, 스테이지별 종류 등)은 검사하지 않는다.
    /// 명세: docs/ai/06-map-validation.md
    /// </summary>
    public static class MapValidator
    {
        public const int RequiredFragments = 3;
        public const int MaxLevers = 3;
        public const int MaxPair = 2;

        public static ValidationResult Validate(GridMap testMap)
        {
            if (testMap == null) throw new ArgumentNullException(nameof(testMap));

            var errors = CheckEngine(testMap);
            if (errors.Count > 0) return new ValidationResult(errors, -1);

            int solveTurns = SolveTurns(testMap);
            if (solveTurns < 0)
            {
                errors.Add(new ValidationError(ValidationCode.Unsolvable, "정답 규칙으로 조각을 모두 모아 출구에 갈 수 없습니다."));
                return new ValidationResult(errors, -1);
            }

            errors.AddRange(CheckReturnable(testMap));
            if (errors.Count > 0) return new ValidationResult(errors, solveTurns);

            errors.AddRange(CheckLuckyPass(testMap));
            return new ValidationResult(errors, solveTurns);
        }

        // ── ⓪ ──

        private static List<ValidationError> CheckEngine(GridMap map)
        {
            var errors = new List<ValidationError>();
            if (map.Fragments.Count != RequiredFragments)
                errors.Add(new ValidationError(ValidationCode.FragmentCount, "조각이 " + map.Fragments.Count + "개입니다 (" + RequiredFragments + "개여야 함)."));

            var levers = Cells(map, CellType.Lever);
            if (levers.Count > MaxLevers)
                errors.Add(new ValidationError(ValidationCode.LeverLimit, "레버가 " + levers.Count + "개입니다 (최대 " + MaxLevers + "개)."));

            var leverPairs = new HashSet<int>(levers.Select(p => map[p].Param));
            foreach (var p in levers.Concat(Cells(map, CellType.Door)))
                if (map[p].Param < 0 || map[p].Param > MaxPair)
                    errors.Add(new ValidationError(ValidationCode.PairRange, CellTypes.Name(map[p].Type) + " 짝 번호 " + map[p].Param + "는 0~" + MaxPair + "이어야 합니다 " + p, p));
            foreach (var p in Cells(map, CellType.Door))
                if (!leverPairs.Contains(map[p].Param))
                    errors.Add(new ValidationError(ValidationCode.DoorWithoutLever, "짝 레버가 없는 문 " + p, p));

            if (map[map.Start].Type != CellType.Floor)
                errors.Add(new ValidationError(ValidationCode.NoObjectSpot, "시작 칸에 " + CellTypes.Name(map[map.Start].Type) + "이(가) 있습니다.", map.Start));
            if (map[map.Exit].Type != CellType.Exit)
                errors.Add(new ValidationError(ValidationCode.NoObjectSpot, "출구 칸이 출구가 아닙니다.", map.Exit));
            return errors;
        }

        private static List<Pos> Cells(GridMap map, CellType t)
        {
            return map.AllPositions().Where(p => map[p].Type == t).ToList();
        }

        // ── ① ──

        private static int SolveTurns(GridMap map)
        {
            var plan = Planner.Find(GameState.Initial(map), (GameState s, Dir d, out GameState n) => TrueRules.Step(map, s, d, out n),
                s => TrueRules.Finished(map, s));
            return plan == null ? -1 : plan.Count;
        }

        private static IEnumerable<ValidationError> CheckReturnable(GridMap map)
        {
            var trap = TrapFinder.Find(map);
            if (trap.HasValue)
                yield return new ValidationError(ValidationCode.TrapState,
                    "여기에 들어가면 출구로 갈 수 없게 됩니다: " + trap.Value, trap.Value.Pos);

            var truthRun = Agent.Run(map, KnowledgeBook.Truth());
            if (!truthRun.Success)
                yield return new ValidationError(ValidationCode.TruthAgentFails,
                    "정답 사전을 가진 AI가 실패했습니다: " + truthRun.Message, truthRun.FailPos);
        }

        // ── ② ──

        private static IEnumerable<ValidationError> CheckLuckyPass(GridMap map)
        {
            var truth = KnowledgeBook.Truth();
            foreach (var t in CellTypes.Learnable)
            {
                if (Cells(map, t).Count == 0) continue;
                if (Agent.Run(map, truth.WithUnknown(t)).Success)
                    yield return new ValidationError(ValidationCode.LuckyPass,
                        CellTypes.Name(t) + "을(를) 몰라도 통과합니다 (운 좋게 통과).", null, t);
            }
        }
    }
}
