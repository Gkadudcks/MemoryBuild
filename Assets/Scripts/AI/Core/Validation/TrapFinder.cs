using System.Collections.Generic;

namespace TeachAI.Core
{
    /// <summary>
    /// "돌아올 길이 막히는 상태"를 상태 공간에서 정확히 찾는다.
    /// 시작에서 앞으로 BFS → 도달 가능한 상태 R / 목표(출구 도착) 상태에서 거꾸로 BFS → 목표에 갈 수 있는 상태 G.
    /// R 중 G 에 없는 상태가 갇힌 상태. 죽는 이동은 간선이 아니다.
    /// 명세: docs/ai/06-map-validation.md ①
    /// </summary>
    internal static class TrapFinder
    {
        /// <returns>갇힌 상태 하나 (앞으로 BFS 순서로 가장 먼저 만난 것). 없으면 null.</returns>
        public static GameState? Find(GridMap map)
        {
            var states = new List<GameState>();
            var index = new Dictionary<ulong, int>();
            var edgeFrom = new List<int>();
            var edgeTo = new List<int>();
            var goals = new List<int>();

            int Add(GameState s)
            {
                if (index.TryGetValue(s.Key, out var i)) return i;
                index[s.Key] = states.Count;
                states.Add(s);
                return states.Count - 1;
            }

            Add(GameState.Initial(map));
            for (int i = 0; i < states.Count; i++)
            {
                var s = states[i];
                if (TrueRules.Finished(map, s)) { goals.Add(i); continue; }
                foreach (var d in Dirs.All)
                {
                    if (TrueRules.Step(map, s, d, out var n) != Outcome.Moved) continue;
                    int j = Add(n);
                    edgeFrom.Add(i);
                    edgeTo.Add(j);
                }
            }

            var canReachGoal = ReverseReach(states.Count, edgeFrom, edgeTo, goals);
            for (int i = 0; i < states.Count; i++)
                if (!canReachGoal[i]) return states[i];
            return null;
        }

        /// <summary>목표들에서 간선을 거꾸로 따라가 닿는 상태 표시.</summary>
        private static bool[] ReverseReach(int count, List<int> edgeFrom, List<int> edgeTo, List<int> goals)
        {
            // 거꾸로 인접 목록 (CSR): to → from 들
            var start = new int[count + 1];
            foreach (var t in edgeTo) start[t + 1]++;
            for (int i = 0; i < count; i++) start[i + 1] += start[i];
            var fill = (int[])start.Clone();
            var from = new int[edgeTo.Count];
            for (int e = 0; e < edgeTo.Count; e++) from[fill[edgeTo[e]]++] = edgeFrom[e];

            var reached = new bool[count];
            var queue = new Queue<int>();
            foreach (var g in goals) { reached[g] = true; queue.Enqueue(g); }
            while (queue.Count > 0)
            {
                int t = queue.Dequeue();
                for (int k = start[t]; k < start[t + 1]; k++)
                {
                    int f = from[k];
                    if (reached[f]) continue;
                    reached[f] = true;
                    queue.Enqueue(f);
                }
            }
            return reached;
        }
    }
}
