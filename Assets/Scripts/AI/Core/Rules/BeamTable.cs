using System;
using System.Collections.Generic;

namespace TeachAI.Core
{
    /// <summary>
    /// 시간 12가지마다 빛줄기가 닿는 칸을 미리 계산한 표. Motion.InAnyBeam 과 같은 답을 O(1)에 준다.
    /// 레이저는 3턴마다 방향이 바뀌므로 방향 4개만 따라가 시간 3개씩 표시한다.
    /// </summary>
    internal sealed class BeamTable
    {
        private readonly int width, height;
        private readonly bool[] lit;

        private BeamTable(int width, int height)
        {
            this.width = width; this.height = height;
            lit = new bool[GameState.Cycle * width * height];
        }

        public static BeamTable Build(int width, int height, Func<Pos, Tile> cellAt, IEnumerable<Pos> lasers)
        {
            var table = new BeamTable(width, height);
            foreach (var laser in lasers)
            {
                int initial = cellAt(laser).Param;
                for (int quarter = 0; quarter < 4; quarter++)
                {
                    int t0 = quarter * 3;
                    foreach (var p in Motion.Beam(cellAt, laser, initial, t0))
                    {
                        if (p.X < 0 || p.Y < 0 || p.X >= width || p.Y >= height) break;
                        for (int t = t0; t < t0 + 3; t++) table.lit[table.Index(p, t)] = true;
                    }
                }
            }
            return table;
        }

        public bool IsLit(Pos p, int t)
        {
            if (p.X < 0 || p.Y < 0 || p.X >= width || p.Y >= height) return false;
            return lit[Index(p, t)];
        }

        private int Index(Pos p, int t) { return (t * height + p.Y) * width + p.X; }
    }
}
