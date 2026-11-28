using System;
using System.Collections.Generic;

namespace TeachAI.Core
{
    /// <summary>
    /// 빠른 너비 우선 탐색. 상태 (칸, 시간, 조각 3비트, 레버 3비트)마다 고정 번호를 매겨 방문 기록을 배열에 둔다.
    /// 배열은 스레드마다 하나씩 재사용하고, 호출마다 세대 번호를 올려 지우는 비용을 없앤다.
    /// 탐색 순서(방향 순서, 먼저 찾은 부모)는 Planner 기준 구현과 같아서 같은 경로를 낸다.
    /// 명세: docs/ai/04-test-run-and-diagnosis.md §3 PLAN-07·08
    /// </summary>
    internal static class DensePlanner
    {
        private const int Bits = 3;               // 조각·레버 각각 최대 3비트
        private const int BitCombos = 1 << (Bits * 2);

        private sealed class Pool
        {
            public int[] Stamp = new int[0];
            public int[] Parent = new int[0];
            public byte[] Move = new byte[0];
            public GameState[] Queue = new GameState[256];
            public int[] Depth = new int[256];
            public int Generation;

            public void Prepare(int size)
            {
                if (Stamp.Length < size)
                {
                    Stamp = new int[size];
                    Parent = new int[size];
                    Move = new byte[size];
                    Generation = 0;
                }
                if (++Generation == int.MaxValue)
                {
                    Array.Clear(Stamp, 0, Stamp.Length);
                    Generation = 1;
                }
            }
        }

        [ThreadStatic] private static Pool pool;

        /// <summary>조각 3개 이하, 레버 짝 번호 0~2 인 맵 (그리고 그 범위 안의 시작 상태)만 배열 번호에 들어간다.</summary>
        public static bool Fits(GridMap map, GameState start)
        {
            const int mask = (1 << Bits) - 1;
            if (map.Fragments.Count > Bits || (start.Fragments & ~mask) != 0 || (start.Levers & ~mask) != 0) return false;
            if (!map.InBounds(start.Pos)) return false;
            foreach (var p in map.AllPositions())
            {
                var t = map[p];
                if (t.Type == CellType.Lever && (t.Param < 0 || t.Param >= Bits)) return false;
            }
            return true;
        }

        public static List<Dir> Find(GridMap map, GameState start, Planner.StepFn step, Func<GameState, bool> isGoal, int maxStates)
        {
            if (isGoal(start)) return new List<Dir>();
            int width = map.Width;
            int Index(GameState s) => ((s.Pos.Y * width + s.Pos.X) * GameState.Cycle + s.T) * BitCombos + (s.Fragments << Bits) + s.Levers;

            var p = pool ?? (pool = new Pool());
            p.Prepare(map.Width * map.Height * GameState.Cycle * BitCombos);
            int gen = p.Generation;

            int startIndex = Index(start);
            p.Stamp[startIndex] = gen;
            int visited = 1, head = 0, tail = 0;
            p.Queue[tail++] = start;
            while (head < tail)
            {
                var s = p.Queue[head++];
                int si = Index(s);
                foreach (var d in Dirs.All)
                {
                    if (step(s, d, out var n) != Outcome.Moved) continue;
                    int ni = Index(n);
                    if (p.Stamp[ni] == gen) continue;
                    p.Stamp[ni] = gen;
                    p.Parent[ni] = si;
                    p.Move[ni] = (byte)d;
                    visited++;
                    if (isGoal(n)) return Rebuild(p, startIndex, ni);
                    if (visited > maxStates) return null;
                    if (tail == p.Queue.Length) Array.Resize(ref p.Queue, p.Queue.Length * 2);
                    p.Queue[tail++] = n;
                }
            }
            return null;
        }

        /// <summary>
        /// 너비 우선으로 목표들을 차례로 만나며 (깊이 + 벌점)이 가장 낮은 것을 고른다. 같으면 먼저 만난 것.
        /// 깊이가 지금까지의 최저 점수 이상이 되면 더 나아질 수 없으므로 멈춘다. 벌점이 모두 0이면 Find 와 같은 답.
        /// </summary>
        public static List<Dir> FindBest(GridMap map, GameState start, Planner.StepFn step, Func<GameState, bool> isGoal,
            Func<List<Dir>, int> penalty, int maxStates)
        {
            if (isGoal(start)) return new List<Dir>();
            int width = map.Width;
            int Index(GameState s) => ((s.Pos.Y * width + s.Pos.X) * GameState.Cycle + s.T) * BitCombos + (s.Fragments << Bits) + s.Levers;

            var p = pool ?? (pool = new Pool());
            p.Prepare(map.Width * map.Height * GameState.Cycle * BitCombos);
            int gen = p.Generation;
            if (p.Depth.Length < p.Queue.Length) p.Depth = new int[p.Queue.Length];

            int startIndex = Index(start);
            p.Stamp[startIndex] = gen;
            int visited = 1, head = 0, tail = 0;
            p.Queue[tail] = start; p.Depth[tail] = 0; tail++;
            List<Dir> best = null;
            int bestScore = int.MaxValue;
            while (head < tail)
            {
                var s = p.Queue[head];
                int depth = p.Depth[head];
                head++;
                if (depth + 1 >= bestScore) break;
                int si = Index(s);
                foreach (var d in Dirs.All)
                {
                    if (step(s, d, out var n) != Outcome.Moved) continue;
                    int ni = Index(n);
                    if (p.Stamp[ni] == gen) continue;
                    p.Stamp[ni] = gen;
                    p.Parent[ni] = si;
                    p.Move[ni] = (byte)d;
                    visited++;
                    if (isGoal(n))
                    {
                        var path = Rebuild(p, startIndex, ni);
                        int score = path.Count + penalty(path);
                        if (score < bestScore) { bestScore = score; best = path; }
                        continue; // 목표 칸 너머로는 넓히지 않는다 (Find 와 같음)
                    }
                    if (visited > maxStates) return best;
                    if (tail == p.Queue.Length)
                    {
                        Array.Resize(ref p.Queue, p.Queue.Length * 2);
                        Array.Resize(ref p.Depth, p.Queue.Length);
                    }
                    p.Queue[tail] = n; p.Depth[tail] = depth + 1; tail++;
                }
            }
            return best;
        }

        private static List<Dir> Rebuild(Pool p, int startIndex, int goalIndex)
        {
            var path = new List<Dir>();
            for (int i = goalIndex; i != startIndex; i = p.Parent[i]) path.Add((Dir)p.Move[i]);
            path.Reverse();
            return path;
        }
    }
}
