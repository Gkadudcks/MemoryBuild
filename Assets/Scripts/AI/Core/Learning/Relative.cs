namespace TeachAI.Core
{
    /// <summary>일방통행 칸에 화살표 기준으로 어느 방향에서 들어갔나 (비트). 회전된 칸에도 같은 뜻으로 적용된다.</summary>
    public static class Relative
    {
        /// <summary>화살표 방향으로</summary>
        public const int Forward = 1;
        /// <summary>화살표와 수직으로</summary>
        public const int Side = 2;
        /// <summary>화살표 반대로</summary>
        public const int Backward = 4;

        public static int Of(Dir move, Dir arrow)
        {
            if (move == arrow) return Forward;
            if (move == Dirs.Opposite(arrow)) return Backward;
            return Side;
        }
    }
}
