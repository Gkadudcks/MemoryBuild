using System;

namespace TeachAI.Core
{
    /// <summary>칸 좌표. 왼쪽 위가 (0,0), 오른쪽 +X, 아래쪽 +Y.</summary>
    public readonly struct Pos : IEquatable<Pos>
    {
        public readonly int X, Y;

        public Pos(int x, int y) { X = x; Y = y; }

        public Pos Step(Dir d)
        {
            switch (d)
            {
                case Dir.Up: return new Pos(X, Y - 1);
                case Dir.Right: return new Pos(X + 1, Y);
                case Dir.Down: return new Pos(X, Y + 1);
                default: return new Pos(X - 1, Y);
            }
        }

        public bool Equals(Pos o) { return X == o.X && Y == o.Y; }
        public override bool Equals(object obj) { return obj is Pos p && Equals(p); }
        public override int GetHashCode() { return (X * 73856093) ^ (Y * 19349663); }
        public static bool operator ==(Pos a, Pos b) { return a.Equals(b); }
        public static bool operator !=(Pos a, Pos b) { return !a.Equals(b); }
        public override string ToString() { return "(" + X + "," + Y + ")"; }
    }
}
