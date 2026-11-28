using System;
using System.Collections.Generic;

namespace TeachAI.Core
{
    /// <summary>움직이는 방식 = 기본 지식 (원칙 ④). 인공지능도 처음부터 안다.</summary>
    public static class Motion
    {
        /// <summary>빛줄기 길이 안전 한도 (맵 한 변 최대 255칸보다 크게).</summary>
        private const int MaxBeamLength = 512;

        /// <summary>가시: 2턴 올라오고 1턴 내려감. t % 3 == 2 일 때만 내려가 있다.</summary>
        public static bool SpikeUp(int t) { return t % 3 != 2; }

        /// <summary>레이저: 3턴마다 시계 방향으로 90도.</summary>
        public static Dir LaserDir(int initialDir, int t) { return Dirs.Rotate((Dir)initialDir, t / 3); }

        /// <summary>
        /// 시각 t 에 빛줄기가 닿는 칸들. 벽과 다른 레이저 본체에서만 막힌다.
        /// cellAt: 그 칸을 무엇으로 보는가 (진짜 맵이면 진짜, 인공지능이면 본 칸만 진짜고 나머지는 바닥).
        /// </summary>
        public static IEnumerable<Pos> Beam(Func<Pos, Tile> cellAt, Pos laser, int initialDir, int t)
        {
            var d = LaserDir(initialDir, t);
            var p = laser.Step(d);
            for (int i = 0; i < MaxBeamLength; i++)
            {
                var c = cellAt(p).Type;
                if (c == CellType.Wall || c == CellType.Laser) yield break;
                yield return p;
                p = p.Step(d);
            }
        }

        public static bool InAnyBeam(Func<Pos, Tile> cellAt, IEnumerable<Pos> lasers, Pos target, int t)
        {
            foreach (var l in lasers)
                foreach (var b in Beam(cellAt, l, cellAt(l).Param, t))
                    if (b == target) return true;
            return false;
        }
    }
}
