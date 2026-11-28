using System;
using System.Collections.Generic;

namespace TeachAI.Core
{
    public enum DemoFailReason
    {
        None,
        /// <summary>가시나 레이저에 맞음</summary>
        Hazard,
        /// <summary>출구에 닿기 전에 최대 턴을 다 씀</summary>
        OutOfTurns,
    }

    /// <summary>
    /// 가르치는 단계 기록기. 유니티 입력 처리에서 이동마다(또는 끝난 뒤 순서대로) Apply 를 부른다.
    /// 플레이어는 맵 전체를 본다. 위험에 맞거나 턴을 다 쓰면 시범 무효 → Reset 으로 처음부터.
    /// 명세: docs/ai/03-learning.md §1
    /// </summary>
    public sealed class Recorder
    {
        public readonly GridMap Map;
        public readonly int MaxTurns;
        private readonly List<StepRecord> steps = new List<StepRecord>();

        public GameState State { get; private set; }
        public int TurnsUsed { get; private set; }
        public bool ReachedExit { get; private set; }
        public DemoFailReason FailReason { get; private set; }
        public bool Failed { get { return FailReason != DemoFailReason.None; } }
        public bool IsOver { get { return ReachedExit || Failed; } }
        public IReadOnlyList<StepRecord> Steps { get { return steps; } }

        /// <summary>최대 턴은 StepCounter.MaxDemoTurns. 풀 수 없는 맵이면 InvalidOperationException.</summary>
        public Recorder(GridMap userMap)
        {
            Map = userMap ?? throw new ArgumentNullException(nameof(userMap));
            MaxTurns = StepCounter.MaxDemoTurns(userMap);
            Reset();
        }

        /// <summary>처음부터 다시 (제출 전까지 몇 번이든).</summary>
        public void Reset()
        {
            steps.Clear();
            State = GameState.Initial(Map);
            TurnsUsed = 0;
            ReachedExit = false;
            FailReason = DemoFailReason.None;
        }

        /// <summary>한 턴 진행. 막히면 기록도 턴도 없다. 끝난 뒤에는 아무것도 하지 않고 Blocked.</summary>
        public Outcome Apply(Dir d)
        {
            if (IsOver) return Outcome.Blocked;
            var o = TrueRules.Step(Map, State, d, out var next);
            if (o == Outcome.Blocked) return o;

            steps.Add(new StepRecord(State, d, next, o));
            State = next;
            TurnsUsed++;
            if (o == Outcome.Died) FailReason = DemoFailReason.Hazard;
            else if (TrueRules.Finished(Map, State)) ReachedExit = true;
            else if (TurnsUsed >= MaxTurns) FailReason = DemoFailReason.OutOfTurns;
            return o;
        }

        /// <summary>출구에 도착한 시범만 제출할 수 있다. 기록은 복사되므로 이후 Reset 해도 바뀌지 않는다.</summary>
        public Demonstration Finish()
        {
            if (!ReachedExit) throw new InvalidOperationException("출구에 도착한 시범만 제출할 수 있습니다.");
            return new Demonstration(Map, steps.ToArray(), TurnsUsed);
        }
    }
}
