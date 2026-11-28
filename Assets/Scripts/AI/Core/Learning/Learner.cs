using System;
using System.Collections.Generic;

namespace TeachAI.Core
{
    /// <summary>
    /// 시범 기록 → 오브젝트 사전. "보여 준 그대로" 배운다 (원칙 ①). 명세: docs/ai/03-learning.md §3
    ///
    /// 레버    들어감 → Use. 맵에 같은 짝의 문이 있으면 "짝 문이 바뀐다"(Toggles)
    /// 문      들어감(열려 있을 때만 가능) → Use. 조건은 배우지 않는다 (문이 열려 있으면 늘 레버가 켜져 있으므로)
    /// 가시    들어감(살았다면 내려가 있었음) → Use
    /// 일방통행 들어감 → Use. 화살표 기준으로 들어간 방향을 Allowed에 더함
    /// 조건    그 종류 칸에 들어간 모든 순간에 매번 성립했던 조건
    /// 레이저  빛줄기 바로 앞에서 방향을 꺾음 → "빛줄기는 위험하다" (LaserEvidence)
    /// 피함    한 번도 안 밟았고, 옆에 섰을 때 밟고 가는 길이 더 짧았음 → 벽처럼 (AvoidEvidence, 레이저 제외)
    /// 그 밖은 모름 (바닥으로 다룸).
    /// </summary>
    public static class Learner
    {
        /// <summary>한 종류의 관찰 누적 (불변).</summary>
        private readonly struct Observation
        {
            public readonly int Count;
            public readonly Condition Condition;
            public readonly int Allowed;

            private Observation(int count, Condition condition, int allowed)
            {
                Count = count; Condition = condition; Allowed = allowed;
            }

            public static readonly Observation Empty = new Observation(0, Conditions.All, 0);

            public Observation Add(Condition seen, int allowed)
            {
                return new Observation(Count + 1, Condition & seen, Allowed | allowed);
            }
        }

        /// <summary>시범에서 오브젝트 사전과 이동 습관을 함께 배운다.</summary>
        public static LearnedModel Learn(Demonstration demo)
        {
            return new LearnedModel(LearnKnowledge(demo), HabitRecorder.Record(demo));
        }

        public static KnowledgeBook LearnKnowledge(Demonstration demo)
        {
            if (demo == null) throw new ArgumentNullException(nameof(demo));
            var observations = Observe(demo);
            var doorPairs = DoorPairs(demo.Map);

            var present = KindsOnMap(demo.Map);
            var book = new KnowledgeBook();
            foreach (var t in CellTypes.Learnable)
            {
                if (t == CellType.Laser)
                {
                    if (LaserEvidence.Found(demo)) book = book.With(t, Knowledge.DeadlyLaser);
                }
                else if (observations.TryGetValue(t, out var o))
                {
                    book = book.With(t, ToKnowledge(t, o, doorPairs, demo));
                }
                else if (present.Contains(t) && AvoidEvidence.Found(demo, t))
                {
                    book = book.With(t, Knowledge.Avoided);
                }
            }
            return book;
        }

        private static HashSet<CellType> KindsOnMap(GridMap map)
        {
            var kinds = new HashSet<CellType>();
            foreach (var p in map.AllPositions()) kinds.Add(map[p].Type);
            return kinds;
        }

        private static Dictionary<CellType, Observation> Observe(Demonstration demo)
        {
            var obs = new Dictionary<CellType, Observation>();
            foreach (var st in demo.Steps)
            {
                if (st.Outcome != Outcome.Moved) continue;
                var tile = demo.Map[st.Entered];
                if (!CellTypes.IsLearnable(tile.Type) || tile.Type == CellType.Laser) continue;

                int allowed = tile.Type == CellType.OneWay ? Relative.Of(st.Move, (Dir)tile.Param) : 0;
                var prev = obs.TryGetValue(tile.Type, out var o) ? o : Observation.Empty;
                obs[tile.Type] = prev.Add(Conditions.Of(st.Before), allowed);
            }
            return obs;
        }

        private static Knowledge ToKnowledge(CellType t, Observation o, HashSet<int> doorPairs, Demonstration demo)
        {
            switch (t)
            {
                case CellType.Door:
                    return Knowledge.Used(Condition.None);
                case CellType.Lever:
                    return Knowledge.Used(o.Condition, toggles: SteppedLeverWithDoor(demo, doorPairs));
                case CellType.OneWay:
                    return Knowledge.Used(o.Condition, allowed: o.Allowed);
                default:
                    return Knowledge.Used(o.Condition);
            }
        }

        /// <summary>밟은 레버 중 맵에 같은 짝의 문이 있는 레버가 있었는지 (그 문이 바뀌는 걸 볼 수 있었음).</summary>
        private static bool SteppedLeverWithDoor(Demonstration demo, HashSet<int> doorPairs)
        {
            foreach (var st in demo.Steps)
            {
                var tile = demo.Map[st.Entered];
                if (st.Outcome == Outcome.Moved && tile.Type == CellType.Lever && doorPairs.Contains(tile.Param)) return true;
            }
            return false;
        }

        private static HashSet<int> DoorPairs(GridMap map)
        {
            var pairs = new HashSet<int>();
            foreach (var p in map.AllPositions())
                if (map[p].Type == CellType.Door) pairs.Add(map[p].Param);
            return pairs;
        }
    }
}
