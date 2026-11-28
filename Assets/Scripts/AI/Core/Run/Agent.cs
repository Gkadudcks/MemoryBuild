using System;
using System.Collections.Generic;

namespace TeachAI.Core
{
    /// <summary>
    /// 시험 단계. 시야 5×5로 비공개 맵을 탐색하며 조각을 모아 출구로 간다. 걸음 제한 없음.
    /// 매 턴: 주변을 봄 → 갇힘 검사 → 목표 고르기(출구 / 본 조각 / 안 본 곳) → 배운 규칙으로 계획 → 첫 걸음을 진짜 규칙으로 실행
    /// 명세: docs/ai/04-test-run-and-diagnosis.md §4
    /// </summary>
    public static class Agent
    {
        /// <summary>무한 반복을 막는 안전 한도 (턴). 기준 문서상 걸음 제한은 없다.</summary>
        public const int DefaultSafetyLimit = 100000;

        /// <summary>이번 턴에 따를 계획을 고른다. 첫 걸음만 실행되고 다음 턴에 다시 고른다.</summary>
        internal delegate List<Dir> PlanChooser(GridMap map, MapView view, Planner.StepFn step, GameState cur, AgentContext ctx);

        /// <summary>배운 사전만으로 (습관 없음). 맵 검사와 진단 기준 주행.</summary>
        public static RunResult Run(GridMap testMap, KnowledgeBook book)
        {
            if (book == null) throw new ArgumentNullException(nameof(book));
            return Run(testMap, new LearnedModel(book, HabitProfile.Empty), null, DefaultSafetyLimit);
        }

        /// <summary>배운 사전 + 이동 습관. 습관은 갈 곳 고르기에만 쓴다.</summary>
        public static RunResult Run(GridMap testMap, LearnedModel model)
        {
            return Run(testMap, model, null, DefaultSafetyLimit);
        }

        internal static RunResult Run(GridMap testMap, KnowledgeBook book, PlanChooser chooser, int safetyLimit)
        {
            if (book == null) throw new ArgumentNullException(nameof(book));
            return Run(testMap, new LearnedModel(book, HabitProfile.Empty), chooser, safetyLimit);
        }

        /// <param name="chooser">테스트용. null 이면 기본 목표 고르기.</param>
        internal static RunResult Run(GridMap testMap, LearnedModel model, PlanChooser chooser, int safetyLimit)
        {
            if (testMap == null) throw new ArgumentNullException(nameof(testMap));
            if (model == null) throw new ArgumentNullException(nameof(model));
            chooser = chooser ?? ChoosePlan;
            var ctx = new AgentContext(model);

            var view = new MapView(testMap, allSeen: false);
            var belief = new BeliefRules(model.Knowledge);
            Planner.StepFn step = (GameState s, Dir d, out GameState n) => belief.Step(view, s, d, out n);
            var trail = new List<Pos>();
            var situations = new HashSet<(ulong, int)>();
            var cur = GameState.Initial(testMap);
            trail.Add(cur.Pos);

            RunResult End(RunKind kind, StuckReason why, Pos at, string message)
            {
                return new RunResult(kind, why, trail, trail.Count - 1, at, testMap[at].Type, message);
            }

            while (trail.Count - 1 < safetyLimit)
            {
                view.LookAround(cur.Pos);
                if (!situations.Add((cur.Key, view.SeenCount)))
                    return End(RunKind.Stuck, StuckReason.Repeated, cur.Pos, "같은 상황이 반복돼서 멈췄어요.");

                if (ctx.UsesHabits) ctx.Rooms = RoomEstimator.FromView(view);
                var plan = chooser(testMap, view, step, cur, ctx);
                if (plan == null || plan.Count == 0)
                    return End(RunKind.Stuck, StuckReason.NoPlan, cur.Pos, "배운 규칙으로는 더 갈 곳을 찾지 못했어요.");

                var d = plan[0];
                var target = cur.Pos.Step(d);
                var outcome = TrueRules.Step(testMap, cur, d, out var next);
                if (outcome == Outcome.Blocked)
                    return End(RunKind.Blocked, StuckReason.None, target, CellTypes.Name(testMap[target].Type) + "에 막혔어요 " + target);

                trail.Add(next.Pos);
                if (outcome == Outcome.Died) return Died(testMap, next, trail);
                ctx.AfterMove(cur.Pos, d, next.Pos);
                cur = next;
                if (TrueRules.Finished(testMap, cur))
                    return End(RunKind.Success, StuckReason.None, cur.Pos, "조각을 모두 모아 출구에 도착했어요!");
            }
            return End(RunKind.Stuck, StuckReason.SafetyLimit, cur.Pos, "안전장치 한도에 걸렸어요.");
        }

        /// <summary>올라온 가시면 가시, 아니면(내려간 가시 칸이라도) 레이저 빛줄기에 맞은 것.</summary>
        private static RunResult Died(GridMap map, GameState at, List<Pos> trail)
        {
            var cell = map[at.Pos].Type == CellType.Spike && Motion.SpikeUp(at.T) ? CellType.Spike : CellType.Laser;
            return new RunResult(RunKind.Died, StuckReason.None, trail, trail.Count - 1, at.Pos, cell,
                CellTypes.Name(cell) + "에 맞았어요 " + at.Pos + " (주기 " + at.T + "턴)");
        }

        /// <summary>
        /// 목표 우선순위: 조각을 다 모았으면 출구 → 본 조각 중 가장 가까운 것 → 안 본 칸(탐색: 거리 + 습관 벌점이 가장 낮은 곳).
        /// 같은 거리의 길이 여럿이면 방 안 습관으로 첫 걸음을 고른다.
        /// </summary>
        private static List<Dir> ChoosePlan(GridMap map, MapView view, Planner.StepFn step, GameState cur, AgentContext ctx)
        {
            var plan = ChooseTarget(map, view, step, cur, ctx);
            if (ctx.UseInRoomPreferences && ctx.Rooms.RoomIdAt(cur.Pos) >= 0)
                plan = HabitScorer.PreferFirstMove(ctx.Habits, view, step, cur, plan, ctx.LastMoveInRoom);
            return plan;
        }

        private static List<Dir> ChooseTarget(GridMap map, MapView view, Planner.StepFn step, GameState cur, AgentContext ctx)
        {
            if (cur.Fragments == map.AllFragmentsMask)
            {
                var toExit = Planner.Find(map, cur, step, s => s.Pos == map.Exit);
                if (toExit != null) return toExit;
            }

            var fragments = new HashSet<Pos>();
            for (int i = 0; i < map.Fragments.Count; i++)
                if (view.Seen(map.Fragments[i]) && (cur.Fragments & (1 << i)) == 0) fragments.Add(map.Fragments[i]);
            if (fragments.Count > 0)
            {
                var toFragment = Planner.Find(map, cur, step, s => fragments.Contains(s.Pos));
                if (toFragment != null) return toFragment;
            }

            if (!ctx.UseRoomPenalties) return Planner.Find(map, cur, step, s => !view.Seen(s.Pos));

            // 습관으로 고른 탐색 목표는 보이거나 도착할 때까지 유지한다. 매 턴 다시 고르면 벌점이 바뀌어
            // 두 목표 사이를 오갈 수 있다 (원칙 ⑤: 습관 때문에 갇히면 안 됨). 유지하면 매 걸음 거리가 줄거나 새 칸이 보인다.
            if (ctx.ExploreTarget.HasValue && !view.Seen(ctx.ExploreTarget.Value))
            {
                var target = ctx.ExploreTarget.Value;
                var keep = Planner.Find(map, cur, step, s => s.Pos == target);
                if (keep != null) return keep;
            }
            var plan = Planner.FindBest(map, cur, step, s => !view.Seen(s.Pos), dirs =>
                HabitScorer.RoomPenalty(ctx.Habits, ctx.Rooms, view, cur.Pos, ctx.EntryDir, ctx.EntryCorridor, HabitScorer.Positions(cur.Pos, dirs)));
            ctx.ExploreTarget = plan == null || plan.Count == 0 ? (Pos?)null : HabitScorer.Positions(cur.Pos, plan)[plan.Count - 1];
            return plan;
        }
    }
}
