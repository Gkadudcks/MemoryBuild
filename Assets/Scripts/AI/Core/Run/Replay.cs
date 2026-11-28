using System;
using System.Collections.Generic;

namespace TeachAI.Core
{
    /// <summary>리플레이 한 프레임 = 한 턴이 시작될 때의 모습.</summary>
    public sealed class ReplayFrame
    {
        public readonly GameState State;
        /// <summary>이 프레임에서 처음 본 칸 (앞 프레임까지의 합 + 이것 = 지금까지 본 칸).</summary>
        public readonly IReadOnlyList<Pos> NewlySeen;
        /// <summary>이 프레임에서 한 이동. 마지막 프레임이면 null.</summary>
        public readonly Dir? NextMove;
        /// <summary>이 칸에서 위험에 맞았음.</summary>
        public readonly bool Dead;

        public ReplayFrame(GameState state, IReadOnlyList<Pos> newlySeen, Dir? nextMove, bool dead)
        {
            State = state; NewlySeen = newlySeen; NextMove = nextMove; Dead = dead;
        }
    }

    /// <summary>
    /// 결과에서 턴별 화면 정보를 다시 만든다 (실패 후 리플레이, 시뮬레이터). 게임이 결정적이라 지나간 칸만으로 충분하다.
    /// 시야는 AI와 같은 때에 넓힌다: 매 턴 결정하기 전. 성공·위험으로 끝난 마지막 칸에서는 둘러보지 않는다.
    /// 명세: docs/ai/04-test-run-and-diagnosis.md §6
    /// </summary>
    public static class Replay
    {
        private static readonly Pos[] None = new Pos[0];

        public static IReadOnlyList<ReplayFrame> OfRun(GridMap testMap, RunResult result)
        {
            if (testMap == null) throw new ArgumentNullException(nameof(testMap));
            if (result == null) throw new ArgumentNullException(nameof(result));

            var view = new MapView(testMap, allSeen: false);
            var frames = new List<ReplayFrame>();
            var state = GameState.Initial(testMap);
            bool firstLook = true;
            int last = result.Trail.Count - 1;
            for (int i = 0; i <= last; i++)
            {
                bool looks = i < last || result.Kind == RunKind.Blocked || result.Kind == RunKind.Stuck;
                IReadOnlyList<Pos> seen = looks ? Look(view, state.Pos, firstLook) : (IReadOnlyList<Pos>)None;
                firstLook = false;

                Dir? move = i < last ? DirBetween(result.Trail[i], result.Trail[i + 1]) : (Dir?)null;
                bool dead = i == last && result.Kind == RunKind.Died;
                frames.Add(new ReplayFrame(state, seen, move, dead));
                if (move.HasValue) TrueRules.Step(testMap, state, move.Value, out state);
            }
            return frames;
        }

        public static IReadOnlyList<ReplayFrame> OfDemo(Demonstration demo)
        {
            if (demo == null) throw new ArgumentNullException(nameof(demo));
            var frames = new List<ReplayFrame>();
            var state = GameState.Initial(demo.Map);
            foreach (var st in demo.Steps)
            {
                frames.Add(new ReplayFrame(state, None, st.Move, false));
                state = st.After;
            }
            frames.Add(new ReplayFrame(state, None, null, false));
            return frames;
        }

        /// <summary>둘러보고 새로 본 칸. 첫 프레임에는 처음부터 아는 출구 칸도 넣는다.</summary>
        private static List<Pos> Look(MapView view, Pos at, bool includeAlreadyKnown)
        {
            var map = view.Map;
            var before = new bool[map.Width, map.Height];
            foreach (var p in map.AllPositions()) before[p.X, p.Y] = view.Seen(p) && !includeAlreadyKnown;
            view.LookAround(at);
            var seen = new List<Pos>();
            foreach (var p in map.AllPositions())
                if (view.Seen(p) && !before[p.X, p.Y]) seen.Add(p);
            return seen;
        }

        private static Dir DirBetween(Pos a, Pos b)
        {
            foreach (var d in Dirs.All) if (a.Step(d) == b) return d;
            throw new ArgumentException("지나간 칸이 이어져 있지 않습니다: " + a + " → " + b);
        }
    }
}
