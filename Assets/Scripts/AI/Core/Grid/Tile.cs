using System;

namespace TeachAI.Core
{
    /// <summary>칸 종류. Floor~Fragment는 기본 지식, 나머지 5종은 학습 대상 오브젝트. (포탈은 이번 버전에서 제외)</summary>
    public enum CellType { Floor, Wall, Exit, Fragment, Lever, Door, Laser, Spike, OneWay }

    public static class CellTypes
    {
        /// <summary>플레이어가 가르쳐야 하는 오브젝트 5종.</summary>
        public static readonly CellType[] Learnable =
            { CellType.Lever, CellType.Door, CellType.Laser, CellType.Spike, CellType.OneWay };

        public static bool IsLearnable(CellType t) { return Array.IndexOf(Learnable, t) >= 0; }

        public static string Name(CellType t)
        {
            switch (t)
            {
                case CellType.Floor: return "바닥";
                case CellType.Wall: return "벽";
                case CellType.Exit: return "출구";
                case CellType.Fragment: return "기억의 조각";
                case CellType.Lever: return "레버";
                case CellType.Door: return "문";
                case CellType.Laser: return "레이저";
                case CellType.Spike: return "가시";
                default: return "일방통행";
            }
        }
    }

    /// <summary>
    /// 칸 하나. Param 의 뜻은 종류마다 다르다.
    /// 레버·문: 짝 번호(0~2, 같은 번호끼리 짝) / 일방통행: 지나갈 수 있는 방향 / 레이저: 0턴일 때 빛줄기 방향
    /// </summary>
    public readonly struct Tile : IEquatable<Tile>
    {
        public readonly CellType Type;
        public readonly int Param;

        public Tile(CellType type, int param = 0) { Type = type; Param = param; }

        public bool Equals(Tile o) { return Type == o.Type && Param == o.Param; }
        public override bool Equals(object obj) { return obj is Tile t && Equals(t); }
        public override int GetHashCode() { return ((int)Type * 31) ^ Param; }
        public override string ToString() { return Type + "(" + Param + ")"; }
    }
}
