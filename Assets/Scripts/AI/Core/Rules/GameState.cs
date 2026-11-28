using System;

namespace TeachAI.Core
{
    /// <summary>
    /// 게임 진행 상태: 위치, 시간(12턴 주기 안의 위치), 모은 조각, 켜진 레버.
    /// 레이저(3턴마다 회전, 한 바퀴 12턴)와 가시(3턴 주기)가 모두 12턴마다 같은 모양으로 돌아오므로
    /// 시간은 12로 나눈 나머지만 알면 된다.
    /// </summary>
    public readonly struct GameState : IEquatable<GameState>
    {
        public const int Cycle = 12;

        public readonly Pos Pos;
        /// <summary>0~11</summary>
        public readonly int T;
        /// <summary>모은 조각 비트 (조각 번호 = GridMap.Fragments 순서)</summary>
        public readonly int Fragments;
        /// <summary>켜진 레버 짝 비트 (켜짐 = 짝 문 열림)</summary>
        public readonly int Levers;

        public GameState(Pos pos, int t, int fragments, int levers)
        {
            Pos = pos; T = ((t % Cycle) + Cycle) % Cycle; Fragments = fragments; Levers = levers;
        }

        public static GameState Initial(GridMap map) { return new GameState(map.Start, 0, 0, 0); }

        public bool LeverOn(int pair) { return (Levers & (1 << pair)) != 0; }

        /// <summary>좌표 8비트씩, T 4비트, 조각 4비트, 레버 나머지.</summary>
        public ulong Key
        {
            get
            {
                return (ulong)(uint)Pos.X | ((ulong)(uint)Pos.Y << 8) | ((ulong)(uint)T << 16)
                     | ((ulong)(uint)Fragments << 20) | ((ulong)(uint)Levers << 24);
            }
        }

        public bool Equals(GameState o) { return Key == o.Key; }
        public override bool Equals(object obj) { return obj is GameState s && Equals(s); }
        public override int GetHashCode() { return Key.GetHashCode(); }
        public override string ToString() { return Pos + " 턴" + T + " 조각" + Fragments + " 레버" + Levers; }
    }
}
