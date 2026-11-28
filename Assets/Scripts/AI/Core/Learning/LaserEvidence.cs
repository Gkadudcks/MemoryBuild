namespace TeachAI.Core
{
    /// <summary>
    /// 레이저 학습 기준: 빛줄기 바로 앞에서 방향을 꺾었을 때만 "빛줄기는 위험하다"로 배운다.
    /// 1. 직전 이동 방향 d 로 지금 위치에 왔다 (첫 이동은 해당 없음)
    /// 2. 진행 방향 바로 앞 칸이 이번 턴이 지난 뒤(T+1) 빛줄기 안이다 (빛줄기는 벽·본체 칸에 닿지 않음)
    /// 3. 이번에 d 가 아닌 방향으로 이동했다
    /// 명세: docs/ai/03-learning.md §3 "레이저 학습"
    /// </summary>
    internal static class LaserEvidence
    {
        public static bool Found(Demonstration demo)
        {
            var map = demo.Map;
            if (map.Lasers.Count == 0) return false;
            for (int i = 1; i < demo.Steps.Count; i++)
            {
                var prev = demo.Steps[i - 1];
                var st = demo.Steps[i];
                if (prev.Outcome != Outcome.Moved || st.Outcome != Outcome.Moved) continue;
                if (st.Move == prev.Move) continue;

                var ahead = st.Before.Pos.Step(prev.Move);
                int nextT = (st.Before.T + 1) % GameState.Cycle;
                if (Motion.InAnyBeam(p => map[p], map.Lasers, ahead, nextT)) return true;
            }
            return false;
        }
    }
}
