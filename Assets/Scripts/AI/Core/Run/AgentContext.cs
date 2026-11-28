namespace TeachAI.Core
{
    /// <summary>
    /// 시험 주행 중 AI가 쓰는 것: 배운 사전·습관, 그리고 습관에 필요한 지금 방 방문 정보.
    /// 습관이 하나도 기울지 않았으면(기록 없음) 방 추정을 하지 않아 습관 없는 주행과 똑같다.
    /// </summary>
    internal sealed class AgentContext
    {
        public readonly KnowledgeBook Book;
        public readonly HabitProfile Habits;
        public readonly bool UseRoomPenalties;
        public readonly bool UseInRoomPreferences;

        /// <summary>이번 턴 본 칸으로 추정한 방 (습관을 쓸 때만).</summary>
        public RoomMap Rooms;
        /// <summary>지금 방에 들어올 때 이동 방향 / 지나온 통로 칸 (시작 방이면 없음).</summary>
        public Dir? EntryDir;
        public Pos? EntryCorridor;
        /// <summary>습관 점수로 고른 탐색 목표 (안 본 칸). 보이거나 갈 수 없게 될 때까지 유지.</summary>
        public Pos? ExploreTarget;
        /// <summary>지금 방 안에서 한 직전 걸음 (방에 막 들어왔으면 없음).</summary>
        public Dir? LastMoveInRoom;

        public AgentContext(LearnedModel model)
        {
            Book = model.Knowledge;
            Habits = model.Habits;
            UseRoomPenalties = HabitScorer.HasRoomPenalties(Habits);
            UseInRoomPreferences = HabitScorer.HasInRoomPreferences(Habits);
        }

        public bool UsesHabits { get { return UseRoomPenalties || UseInRoomPreferences; } }

        /// <summary>한 걸음 실행 뒤 방문 정보 갱신 (이번 턴 추정 기준).</summary>
        public void AfterMove(Pos from, Dir move, Pos to)
        {
            if (Rooms == null) return;
            int a = Rooms.RoomIdAt(from), b = Rooms.RoomIdAt(to);
            if (b >= 0 && b == a) { LastMoveInRoom = move; return; }
            LastMoveInRoom = null;
            if (b >= 0) { EntryDir = move; EntryCorridor = a < 0 ? from : (Pos?)null; }
            else { EntryDir = null; EntryCorridor = null; }
        }
    }
}
