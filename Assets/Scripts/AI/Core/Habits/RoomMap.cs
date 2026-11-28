using System.Collections.Generic;

namespace TeachAI.Core
{
    /// <summary>방을 점, 통로를 선으로 볼 때 출구 수로 나눈 방 종류.</summary>
    public enum RoomKind
    {
        /// <summary>출구 0 (방 하나뿐인 맵, 또는 아직 출구를 못 봄)</summary>
        Isolated,
        /// <summary>출구 1</summary>
        DeadEnd,
        /// <summary>출구 2</summary>
        PassThrough,
        /// <summary>출구 3·4 (습관 학습의 핵심)</summary>
        Junction,
    }

    /// <summary>방의 출구: 방 칸에서 통로 칸으로 나가는 곳.</summary>
    public sealed class RoomExit
    {
        public readonly Pos From;
        public readonly Pos Corridor;
        public readonly Dir Dir;
        /// <summary>이 통로가 이어지는 다른 방. 모르거나 여럿이면 -1.</summary>
        public readonly int LeadsTo;

        public RoomExit(Pos from, Pos corridor, Dir dir, int leadsTo)
        {
            From = from; Corridor = corridor; Dir = dir; LeadsTo = leadsTo;
        }
    }

    public sealed class EstimatedRoom
    {
        public readonly int Id;
        /// <summary>방 칸 (기둥 칸 포함 — 기둥은 걸을 수 없음).</summary>
        public readonly IReadOnlyList<Pos> Cells;
        public readonly IReadOnlyList<RoomExit> Exits;

        public EstimatedRoom(int id, IReadOnlyList<Pos> cells, IReadOnlyList<RoomExit> exits)
        {
            Id = id; Cells = cells; Exits = exits;
        }

        public RoomKind Kind
        {
            get
            {
                if (Exits.Count == 0) return RoomKind.Isolated;
                if (Exits.Count == 1) return RoomKind.DeadEnd;
                return Exits.Count == 2 ? RoomKind.PassThrough : RoomKind.Junction;
            }
        }
    }

    /// <summary>추정한 방·통로 지도.</summary>
    public sealed class RoomMap
    {
        public readonly IReadOnlyList<EstimatedRoom> Rooms;
        private readonly int width, height;
        private readonly int[] roomId;
        private readonly bool[] corridor;

        internal RoomMap(int width, int height, IReadOnlyList<EstimatedRoom> rooms, int[] roomId, bool[] corridor)
        {
            this.width = width; this.height = height; Rooms = rooms; this.roomId = roomId; this.corridor = corridor;
        }

        /// <summary>방 번호. 방이 아니면 -1.</summary>
        public int RoomIdAt(Pos p) { return InBounds(p) ? roomId[p.Y * width + p.X] : -1; }

        public bool IsCorridor(Pos p) { return InBounds(p) && corridor[p.Y * width + p.X]; }

        private bool InBounds(Pos p) { return p.X >= 0 && p.Y >= 0 && p.X < width && p.Y < height; }
    }
}
