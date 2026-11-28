using System;
using System.Collections.Generic;

namespace TeachAI.Core
{
    /// <summary>
    /// 계획기: 상태(위치·시간·조각·레버) 공간에서 목표 조건을 만족하는 가장 가까운 상태까지의 이동 순서를 찾는다.
    /// 모든 이동 비용이 1이라 너비 우선 탐색이면 충분하다. 같은 거리면 방향 순서(위·오른·아래·왼)로 먼저 찾은 길.
    /// 명세: docs/ai/04-test-run-and-diagnosis.md §3
    /// </summary>
    public static class Planner
    {
        public const int DefaultMaxStates = 2000000;

        public delegate Outcome StepFn(GameState s, Dir d, out GameState next);

        /// <summary>
        /// 맵 크기를 알 때 쓰는 빠른 탐색 (방문 기록을 배열에). 결과는 기준 구현과 같다.
        /// 조각 4개 이상이거나 레버 짝 번호가 0~2 밖이면 기준 구현으로 돌아간다.
        /// </summary>
        public static List<Dir> Find(GridMap map, GameState start, StepFn step, Func<GameState, bool> isGoal, int maxStates = DefaultMaxStates)
        {
            if (map == null) throw new ArgumentNullException(nameof(map));
            if (step == null) throw new ArgumentNullException(nameof(step));
            if (isGoal == null) throw new ArgumentNullException(nameof(isGoal));
            return DensePlanner.Fits(map, start)
                ? DensePlanner.Find(map, start, step, isGoal, maxStates)
                : Find(start, step, isGoal, maxStates);
        }

        /// <summary>
        /// 목표 조건을 만족하는 상태들 중 (거리 + 벌점)이 가장 낮은 곳까지의 이동 순서. 같으면 너비 우선으로 먼저 만난 것.
        /// 벌점이 모두 0이면 Find 와 같다. 빠른 탐색에 안 맞는 맵(조각 4개 이상 등)에서는 벌점 없이 Find 로 돌아간다.
        /// 습관 점수(거리 + 드문 선택 벌점)로 다음에 갈 곳을 고를 때 쓴다 (docs/ai/05-habits.md §4).
        /// </summary>
        public static List<Dir> FindBest(GridMap map, GameState start, StepFn step, Func<GameState, bool> isGoal,
            Func<List<Dir>, int> penalty, int maxStates = DefaultMaxStates)
        {
            if (map == null) throw new ArgumentNullException(nameof(map));
            if (step == null) throw new ArgumentNullException(nameof(step));
            if (isGoal == null) throw new ArgumentNullException(nameof(isGoal));
            if (penalty == null) throw new ArgumentNullException(nameof(penalty));
            return DensePlanner.Fits(map, start)
                ? DensePlanner.FindBest(map, start, step, isGoal, penalty, maxStates)
                : Find(start, step, isGoal, maxStates);
        }

        /// <summary>기준 구현 (방문 기록을 사전에). 맵 크기를 모를 때나 빠른 탐색에 안 맞는 맵에 쓴다.</summary>
        /// <returns>이동 순서. 시작이 목표면 빈 목록, 길이 없거나 상태 수 한도를 넘으면 null.</returns>
        public static List<Dir> Find(GameState start, StepFn step, Func<GameState, bool> isGoal, int maxStates = DefaultMaxStates)
        {
            if (step == null) throw new ArgumentNullException(nameof(step));
            if (isGoal == null) throw new ArgumentNullException(nameof(isGoal));
            if (isGoal(start)) return new List<Dir>();

            var parent = new Dictionary<ulong, KeyValuePair<ulong, Dir>>();
            var queue = new Queue<GameState>();
            parent[start.Key] = new KeyValuePair<ulong, Dir>(start.Key, Dir.Up);
            queue.Enqueue(start);
            while (queue.Count > 0)
            {
                var s = queue.Dequeue();
                foreach (var d in Dirs.All)
                {
                    if (step(s, d, out var n) != Outcome.Moved) continue;
                    if (parent.ContainsKey(n.Key)) continue;
                    parent[n.Key] = new KeyValuePair<ulong, Dir>(s.Key, d);
                    if (isGoal(n)) return Rebuild(parent, start.Key, n.Key);
                    if (parent.Count > maxStates) return null;
                    queue.Enqueue(n);
                }
            }
            return null;
        }

        private static List<Dir> Rebuild(Dictionary<ulong, KeyValuePair<ulong, Dir>> parent, ulong startKey, ulong goalKey)
        {
            var path = new List<Dir>();
            for (ulong k = goalKey; k != startKey; k = parent[k].Key) path.Add(parent[k].Value);
            path.Reverse();
            return path;
        }
    }
}
