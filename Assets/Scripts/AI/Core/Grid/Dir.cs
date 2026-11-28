namespace TeachAI.Core
{
    /// <summary>방향. 시계 방향 순서라서 (방향 + 1) % 4 가 90도 회전이다.</summary>
    public enum Dir { Up = 0, Right = 1, Down = 2, Left = 3 }

    public static class Dirs
    {
        public static readonly Dir[] All = { Dir.Up, Dir.Right, Dir.Down, Dir.Left };

        public static Dir Opposite(Dir d) { return (Dir)(((int)d + 2) % 4); }

        public static Dir Rotate(Dir d, int quarterTurns) { return (Dir)((((int)d + quarterTurns) % 4 + 4) % 4); }

        public static bool IsValid(int value) { return value >= 0 && value < 4; }

        public static string Name(Dir d)
        {
            switch (d)
            {
                case Dir.Up: return "위";
                case Dir.Right: return "오른쪽";
                case Dir.Down: return "아래";
                default: return "왼쪽";
            }
        }
    }
}
