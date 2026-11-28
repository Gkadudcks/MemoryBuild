using System;
using System.Collections.Generic;

namespace TeachAI.Core
{
    /// <summary>
    /// 인공지능이 아는 맵. 본 칸만 진짜이고, 안 본 칸은 바닥이라고 가정한다(낙관적 탐색). 맵 바깥은 벽.
    /// 출구 위치는 처음부터 안다 (출구 칸은 처음부터 본 것). 맵 전체를 볼 때는 allSeen.
    /// 명세: docs/ai/04-test-run-and-diagnosis.md §1
    /// </summary>
    public sealed class MapView
    {
        public const int SightRadius = 2;

        public readonly GridMap Map;
        private readonly bool[,] seen;
        private readonly List<Pos> knownLasers = new List<Pos>();
        private readonly HashSet<Pos> lasersWithKnownRays = new HashSet<Pos>();

        public int SeenCount { get; private set; }
        public IReadOnlyList<Pos> KnownLasers { get { return knownLasers; } }

        public MapView(GridMap map, bool allSeen)
        {
            Map = map ?? throw new ArgumentNullException(nameof(map));
            seen = new bool[map.Width, map.Height];
            See(map.Exit);
            if (allSeen) foreach (var p in map.AllPositions()) See(p);
        }

        public bool Seen(Pos p) { return Map.InBounds(p) && seen[p.X, p.Y]; }

        public Tile this[Pos p]
        {
            get
            {
                if (!Map.InBounds(p)) return new Tile(CellType.Wall);
                return seen[p.X, p.Y] ? Map[p] : new Tile(CellType.Floor);
            }
        }

        /// <summary>
        /// 시야 5×5 (반경 2), 벽에 가려지지 않음.
        /// 레이저가 4방향으로 쏠 수 있는 줄 중 한 칸이라도 이번 시야에 있으면, 본체와 줄 전체를 본 것으로 한다.
        /// </summary>
        public void LookAround(Pos center)
        {
            for (int dx = -SightRadius; dx <= SightRadius; dx++)
                for (int dy = -SightRadius; dy <= SightRadius; dy++)
                    See(new Pos(center.X + dx, center.Y + dy));

            foreach (var laser in Map.Lasers)
            {
                if (lasersWithKnownRays.Contains(laser)) continue;
                var rays = Rays(laser);
                if (!rays.Exists(r => InSight(center, r))) continue;
                See(laser);
                foreach (var r in rays) See(r);
                lasersWithKnownRays.Add(laser);
            }
        }

        private BeamTable beams;
        private int beamsSeenCount = -1;

        /// <summary>시각 t 에 칸 p 가 아는 레이저의 빛줄기 안인지 (안 본 칸은 바닥으로 보고 계산). 본 칸이 늘면 다시 계산한다.</summary>
        public bool IsLit(Pos p, int t)
        {
            if (beams == null || beamsSeenCount != SeenCount)
            {
                beams = BeamTable.Build(Map.Width, Map.Height, q => this[q], knownLasers);
                beamsSeenCount = SeenCount;
            }
            return beams.IsLit(p, t);
        }

        private static bool InSight(Pos center, Pos p)
        {
            return Math.Abs(p.X - center.X) <= SightRadius && Math.Abs(p.Y - center.Y) <= SightRadius;
        }

        private void See(Pos p)
        {
            if (!Map.InBounds(p) || seen[p.X, p.Y]) return;
            seen[p.X, p.Y] = true;
            SeenCount++;
            if (Map[p].Type == CellType.Laser) knownLasers.Add(p);
        }

        /// <summary>레이저가 4방향으로 쏠 수 있는 모든 칸 (멈추는 벽·레이저 칸 포함).</summary>
        private List<Pos> Rays(Pos laser)
        {
            var list = new List<Pos>();
            foreach (var d in Dirs.All)
            {
                var p = laser.Step(d);
                while (Map.InBounds(p))
                {
                    list.Add(p);
                    var t = Map[p].Type;
                    if (t == CellType.Wall || t == CellType.Laser) break;
                    p = p.Step(d);
                }
            }
            return list;
        }
    }
}
