using System;
using System.Collections.Generic;
using System.Text;

namespace TeachAI.Core
{
    /// <summary>칸 단위 맵. 유니티와 상관없는 순수 데이터. 맵 바깥은 벽으로 본다.</summary>
    public sealed class GridMap
    {
        /// <summary>상태 키에 좌표를 8비트로 넣으므로 한 변은 255칸까지.</summary>
        public const int MaxSize = 255;
        public const int MaxFragments = 3;

        public readonly int Width, Height;
        private readonly Tile[,] tiles;
        public Pos Start;
        public Pos Exit;
        /// <summary>조각 위치. 순서가 곧 조각 번호(상태 비트)다.</summary>
        public readonly List<Pos> Fragments = new List<Pos>();
        public readonly List<Pos> Lasers = new List<Pos>();

        public GridMap(int w, int h)
        {
            if (w < 1 || h < 1 || w > MaxSize || h > MaxSize)
                throw new ArgumentException("맵 크기는 1~" + MaxSize + "칸만 지원합니다: " + w + "x" + h);
            Width = w; Height = h;
            tiles = new Tile[w, h];
            for (int x = 0; x < w; x++)
                for (int y = 0; y < h; y++)
                    tiles[x, y] = new Tile(CellType.Wall);
        }

        public bool InBounds(Pos p) { return p.X >= 0 && p.Y >= 0 && p.X < Width && p.Y < Height; }

        public Tile this[Pos p]
        {
            get { return InBounds(p) ? tiles[p.X, p.Y] : new Tile(CellType.Wall); }
            set { tiles[p.X, p.Y] = value; beams = null; }
        }

        private BeamTable beams;
        private int beamsLaserCount;

        /// <summary>시각 t 에 칸 p 가 어떤 레이저의 빛줄기 안인지. 미리 계산한 표를 쓰고, 칸·레이저 목록이 바뀌면 다시 계산한다.</summary>
        public bool IsLit(Pos p, int t)
        {
            var table = beams;
            if (table == null || beamsLaserCount != Lasers.Count)
            {
                table = BeamTable.Build(Width, Height, q => this[q], Lasers);
                beamsLaserCount = Lasers.Count;
                beams = table;
            }
            return table.IsLit(p, t);
        }

        public int AllFragmentsMask { get { return (1 << Fragments.Count) - 1; } }

        public int FragmentIndex(Pos p) { return Fragments.IndexOf(p); }

        public IEnumerable<Pos> AllPositions()
        {
            for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++)
                    yield return new Pos(x, y);
        }

        /// <summary>
        /// 문자열로 맵 만들기 (테스트용).
        /// '#' 벽 '.' 바닥 'S' 시작 'E' 출구 '*' 기억의 조각
        /// 'a' 'b' 'c' 레버(짝 0~2)  'A' 'B' 'C' 문(짝 0~2)
        /// '^' '&gt;' 'v' '&lt;' 일방통행(지나갈 수 있는 방향)  'x' 가시
        /// 'K' 'L' 'J' 'H' 레이저(0턴 방향: 위, 오른쪽, 아래, 왼쪽)
        /// </summary>
        public static GridMap Parse(params string[] rows)
        {
            if (rows == null || rows.Length == 0) throw new ArgumentException("빈 맵입니다.");
            var m = new GridMap(rows[0].Length, rows.Length);
            bool hasStart = false, hasExit = false;
            for (int y = 0; y < rows.Length; y++)
            {
                if (rows[y].Length != m.Width) throw new ArgumentException((y + 1) + "번째 줄의 길이가 다릅니다.");
                for (int x = 0; x < m.Width; x++)
                {
                    var p = new Pos(x, y);
                    char c = rows[y][x];
                    if (c == 'S') { m.Start = p; hasStart = true; }
                    if (c == 'E') { m.Exit = p; hasExit = true; }
                    m.Place(p, TileOf(c, p));
                }
            }
            if (!hasStart || !hasExit) throw new ArgumentException("시작(S)과 출구(E)가 있어야 합니다.");
            if (m.Fragments.Count > MaxFragments) throw new ArgumentException("조각은 " + MaxFragments + "개까지입니다.");
            return m;
        }

        private static Tile TileOf(char c, Pos p)
        {
            switch (c)
            {
                case '#': return new Tile(CellType.Wall);
                case '.': case 'S': return new Tile(CellType.Floor);
                case 'E': return new Tile(CellType.Exit);
                case '*': return new Tile(CellType.Fragment);
                case 'a': case 'b': case 'c': return new Tile(CellType.Lever, c - 'a');
                case 'A': case 'B': case 'C': return new Tile(CellType.Door, c - 'A');
                case '^': return new Tile(CellType.OneWay, (int)Dir.Up);
                case '>': return new Tile(CellType.OneWay, (int)Dir.Right);
                case 'v': return new Tile(CellType.OneWay, (int)Dir.Down);
                case '<': return new Tile(CellType.OneWay, (int)Dir.Left);
                case 'x': return new Tile(CellType.Spike);
                case 'K': return new Tile(CellType.Laser, (int)Dir.Up);
                case 'L': return new Tile(CellType.Laser, (int)Dir.Right);
                case 'J': return new Tile(CellType.Laser, (int)Dir.Down);
                case 'H': return new Tile(CellType.Laser, (int)Dir.Left);
                default: throw new ArgumentException("알 수 없는 기호 '" + c + "' " + p);
            }
        }

        /// <summary>칸을 놓고, 조각·레이저면 목록에도 넣는다.</summary>
        internal void Place(Pos p, Tile t)
        {
            this[p] = t;
            if (t.Type == CellType.Fragment) Fragments.Add(p);
            if (t.Type == CellType.Laser) Lasers.Add(p);
        }

        /// <summary>
        /// kind 칸을 모두 replacement 로 바꾼 사본. 조각·레이저 목록은 순서를 그대로 둔다 (조각 번호 = 상태 비트).
        /// 조각·레이저·출구 칸은 목록·출구와 어긋나므로 바꿀 수 없다.
        /// </summary>
        internal GridMap CopyReplacing(CellType kind, Tile replacement)
        {
            if (IsListed(kind) || IsListed(replacement.Type))
                throw new ArgumentException("조각·레이저·출구 칸은 바꾸거나 새로 만들 수 없습니다: " + kind + " → " + replacement.Type);
            var m = new GridMap(Width, Height) { Start = Start, Exit = Exit };
            foreach (var p in AllPositions())
                m[p] = this[p].Type == kind ? replacement : this[p];
            m.Fragments.AddRange(Fragments);
            m.Lasers.AddRange(Lasers);
            return m;
        }

        private static bool IsListed(CellType t)
        {
            return t == CellType.Fragment || t == CellType.Laser || t == CellType.Exit;
        }

        public static char Symbol(Tile t)
        {
            switch (t.Type)
            {
                case CellType.Floor: return '.';
                case CellType.Wall: return '#';
                case CellType.Exit: return 'E';
                case CellType.Fragment: return '*';
                case CellType.Lever: return (char)('a' + t.Param);
                case CellType.Door: return (char)('A' + t.Param);
                case CellType.Spike: return 'x';
                case CellType.Laser: return "KLJH"[t.Param];
                default: return "^>v<"[t.Param];
            }
        }

        /// <summary>콘솔·디버그 출력용. trail 위의 바닥 칸은 '+' 로 표시.</summary>
        public string Render(ICollection<Pos> trail = null)
        {
            var sb = new StringBuilder();
            for (int y = 0; y < Height; y++)
            {
                for (int x = 0; x < Width; x++)
                {
                    var p = new Pos(x, y);
                    char c = Symbol(this[p]);
                    if (p == Start) c = 'S';
                    else if (trail != null && c == '.' && trail.Contains(p)) c = '+';
                    sb.Append(c);
                }
                sb.Append('\n');
            }
            return sb.ToString();
        }
    }
}
