namespace TeachAI.Core
{
    public enum ObjectKind { Lever, Door, OneWay, Spike, Laser, Fragment }

    /// <summary>
    /// 오브젝트 하나의 배치. 좌표와 방향은 바닥-위 기준(친구 MapData 방식: 왼쪽 아래 (0,0), 위쪽 +y).
    /// Param: 레버·문 = 짝 번호 0~2 / 일방통행·레이저 = 방향 (North=0, East=1, South=2, West=3) / 그 밖 = 0.
    /// 친구 쪽 배치 형식이 정해지면 Bridge가 이 형식으로 바꿔 넘긴다.
    /// </summary>
    public readonly struct ObjectPlacement
    {
        public readonly int X, Y;
        public readonly ObjectKind Kind;
        public readonly int Param;

        public ObjectPlacement(int x, int y, ObjectKind kind, int param)
        {
            X = x; Y = y; Kind = kind; Param = param;
        }

        public override string ToString() { return Kind + "(" + Param + ") at (" + X + "," + Y + ")"; }
    }
}
