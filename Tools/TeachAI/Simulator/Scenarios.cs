using System.Linq;
using TeachAI.Core;

namespace TeachAI.Simulator
{
    /// <summary>
    /// 시뮬레이터 시나리오. 사용자 맵과 테스트 맵은 벽·시작·출구가 같고 오브젝트만 다르다 (조각은 테스트 맵에만).
    /// Teach: 시범 동작. "R3" = 오른쪽 3번, "@x,y" = 그 칸까지 진짜 규칙의 가장 빠른 길로 (가시 타이밍도 맞춤).
    /// ExpectCulprits: null 이면 원인은 확인하지 않음.
    /// </summary>
    internal sealed class Scenario
    {
        public string Section, Title, Desc, Teach;
        public string[] User, Test;
        public bool ExpectSuccess;
        public CellType[] ExpectCulprits;
    }

    internal static class Scenarios
    {
        // 두 방 + 가운데 통로 (4,2). 왼쪽 방 3×3, 오른쪽 방 5×3.
        static string[] Rooms(string r1, string r2, string r3)
        {
            return new[] { "###########", r1, r2, r3, "###########" };
        }

        // 다섯 방 맵 (21×13). A 시작 방(1..4,1..4), B(6..12,1..4), C 막다른 방(14..19,1..4),
        // D(1..7,7..11), E 출구 방(9..19,7..11). 통로: A–B (5,3) / A–D (3,5..6) / B–E (9,5..6) / C–E (17,5..6) / D–E (8,9).
        static readonly string[] FiveRooms =
        {
            "#####################",
            "#S...#.......#......#",
            "#....#.......#......#",
            "#............#......#",
            "#....#.......#......#",
            "###.#####.#######.###",
            "###.#####.#######.###",
            "#.......#...........#",
            "#.......#...........#",
            "#...................#",
            "#.......#..........E#",
            "#.......#...........#",
            "#####################",
        };

        /// <summary>바탕 맵에 오브젝트를 얹는다. "x,y c" (예: "17,5 A") — 바닥 칸에만.</summary>
        static string[] On(string[] layout, params string[] objects)
        {
            var rows = layout.Select(r => r.ToCharArray()).ToArray();
            foreach (var o in objects)
            {
                var parts = o.Split(' ');
                var xy = parts[0].Split(',');
                int x = int.Parse(xy[0]), y = int.Parse(xy[1]);
                if (rows[y][x] != '.') throw new System.ArgumentException("바닥이 아닌 칸에 오브젝트: " + o);
                rows[y][x] = parts[1][0];
            }
            return rows.Select(r => new string(r)).ToArray();
        }

        // 다섯 방 테스트 맵 공통: 조각 B·C·D, 문 A 가 C 입구(17,5)를 막고 레버 a 는 D. A→D 통로 일방통행, B–E 통로 가시, E 레이저.
        static readonly string[] FiveFragments = { "11,2 *", "18,1 *", "2,11 *" };
        static string[] FiveTest(params string[] extra)
        {
            return On(FiveRooms, FiveFragments.Concat(new[] { "17,5 A", "4,9 a", "3,5 v", "9,6 x", "15,10 L" }).Concat(extra).ToArray());
        }

        public static Scenario[] All()
        {
            return Basic().Concat(Complex()).ToArray();
        }

        static Scenario[] Complex()
        {
            return new[]
            {
                new Scenario
                {
                    Section = "복합 (다섯 방)", Title = "다섯 가지를 모두 제대로 가르침",
                    Desc = "방 다섯 개(A 시작 · B · C 막다른 방 · D · E 출구 방), 조각 3개. 시범에서 시작 방 레이저 빛줄기 앞에서 꺾고, 레버를 켜기 전에 가시와 일방통행(앞으로 한 번, 옆으로 한 번)을 지나고, 레버를 켜 문을 지났어요. 테스트 맵은 오브젝트 자리가 전부 달라요 — 레버는 D, 문은 C 입구, 일방통행은 A→D 통로, 가시는 B–E 통로, 레이저는 E. 사전이 모두 정답이라 성공해요.",
                    User = On(FiveRooms, "3,3 K", "10,2 v", "5,3 x", "12,10 a", "8,9 A"),
                    Test = FiveTest(),
                    Teach = "R D @5,3 @10,1 D L R @12,10 @8,9 L @9,9 @19,10", ExpectSuccess = true,
                },
                new Scenario
                {
                    Section = "복합 (다섯 방)", Title = "레버·문을 하나도 안 보여 줌 (여러 원인)",
                    Desc = "레버와 문을 사용자 맵에 놓지 않았어요. 문은 바닥으로 여겨서 C 입구 문에 막혀요. 진단이 레버만 고쳐 봐도, 문만 고쳐 봐도 실패하고 둘 다 고쳐야 성공해서 \"여러 오브젝트를 함께 잘못 배웠다\"고 말해요.",
                    User = On(FiveRooms, "3,3 K", "10,2 v", "5,3 x"),
                    Test = FiveTest(),
                    Teach = "R D @5,3 @10,1 D L R @19,10", ExpectSuccess = false, ExpectCulprits = new[] { CellType.Lever, CellType.Door },
                },
                new Scenario
                {
                    Section = "복합 (다섯 방)", Title = "가시와 레이저를 안 가르침 (진짜 원인만 찾기)",
                    Desc = "가시와 레이저를 둘 다 안 가르쳐서 사전에 틀린 게 두 개예요. AI는 B–E 통로 가시에 맞아요. 진단은 하나씩 정답으로 고쳐 다시 달려 보고, 고쳤을 때 성공한 가시만 원인으로 짚어요 (레이저만 고쳐서는 여전히 실패).",
                    User = On(FiveRooms, "10,2 v", "12,10 a", "8,9 A"),
                    Test = FiveTest(),
                    Teach = "@10,1 D L R @12,10 @8,9 L @9,9 @19,10", ExpectSuccess = false, ExpectCulprits = new[] { CellType.Spike },
                },
                new Scenario
                {
                    Section = "복합 (다섯 방)", Title = "일방통행을 옆으로만 지나가 봄",
                    Desc = "사용자 맵에서 일방통행을 옆으로만 지나갔어요. 그래서 \"화살표 방향으로 들어가도 된다\"는 걸 몰라요. 테스트 맵의 A→D 통로 일방통행은 화살표 방향으로 들어가야 해서 AI는 그 통로를 쓰지 않고 B와 E를 거쳐 D로 돌아가요. 그래도 성공해요. 일방통행을 아예 모르는 AI는 이 맵에서 실패하므로 맵 검사는 통과해요.",
                    User = On(FiveRooms, "3,3 K", "10,2 >", "5,3 x", "12,10 a", "8,9 A"),
                    Test = FiveTest(),
                    Teach = "R D @5,3 @10,1 D @12,10 @8,9 L @9,9 @19,10", ExpectSuccess = true,
                },
                new Scenario
                {
                    Section = "습관 (다섯 방)", Title = "습관이 도는 순서를 바꿈",
                    Desc = "다 제대로 가르친 시범이에요 (먼저 아래 방 D로 내려감). ② 탭은 시범에서 배운 습관을 쓴 길, ④ 탭은 습관을 뺀 길이에요. 습관을 쓰면 A→D→E→B 순서로, 빼면 A→B→E→D 순서로 돌아요. 습관은 어디부터 갈지만 바꾸고 지나갈 수 있는지는 바꾸지 않아서 둘 다 성공해요 (원칙 ⑤). 습관대로 가면 몇 턴 더 돌아가기도 해요. 오른쪽 \"배운 습관\"에서 드문 선택을 볼 수 있어요.",
                    User = On(FiveRooms, "3,3 K", "5,8 v", "8,9 x", "12,10 a", "9,6 A"),
                    Test = FiveTest(),
                    Teach = "R D @3,8 @5,7 D L R @8,9 @9,9 @12,10 @9,6 @19,10", ExpectSuccess = true,
                },
            };
        }

        static Scenario[] Basic()
        {
            return new[]
            {
                new Scenario
                {
                    Section = "레버·문", Title = "제대로 가르침 (레버를 켜고 문을 지남)",
                    Desc = "레버를 밟아 문을 여는 걸 보여 줬어요. 테스트 맵에서도 레버를 찾아 켜고 지나가요.",
                    User = Rooms("#S..#.....#", "#...A.....#", "#.a.#....E#"),
                    Test = Rooms("#S..#*...*#", "#...A.....#", "#.a.#..*.E#"),
                    Teach = "@2,3 @9,3", ExpectSuccess = true,
                },
                new Scenario
                {
                    Section = "레버·문", Title = "문 없이 레버만 보여 줌",
                    Desc = "사용자 맵에 문을 안 놓았어요. 레버는 밟았지만 \"짝 문이 바뀐다\"는 건 못 배웠고, 문은 모름(바닥)이라 그냥 걸어가다 막혀요.",
                    User = Rooms("#S..#.....#", "#.........#", "#.a.#....E#"),
                    Test = Rooms("#S..#*...*#", "#...A.....#", "#.a.#..*.E#"),
                    Teach = "@2,3 @9,3", ExpectSuccess = false, ExpectCulprits = new[] { CellType.Lever, CellType.Door },
                },
                new Scenario
                {
                    Section = "가시", Title = "제대로 가르침 (내려간 때에 밟음)",
                    Desc = "통로의 가시를 내려간 때에 맞춰 밟았어요. 테스트 맵에서도 시간을 맞춰 지나가요.",
                    User = Rooms("#S..#.....#", "#...x.....#", "#...#....E#"),
                    Test = Rooms("#S..#*...*#", "#...x.....#", "#...#..*.E#"),
                    Teach = "@9,3", ExpectSuccess = true,
                },
                new Scenario
                {
                    Section = "가시", Title = "가시를 안 가르침",
                    Desc = "사용자 맵에 가시를 안 놓았어요. 모르는 가시는 바닥으로 여겨서 올라온 가시를 밟아요.",
                    User = Rooms("#S..#.....#", "#.........#", "#...#....E#"),
                    Test = Rooms("#S..#*...*#", "#...x.....#", "#...#..*.E#"),
                    Teach = "@9,3", ExpectSuccess = false, ExpectCulprits = new[] { CellType.Spike },
                },
                new Scenario
                {
                    Section = "가시", Title = "레버를 켠 채로만 가시를 밟음",
                    Desc = "원칙 ①: 가시를 밟을 때마다 레버가 켜져 있어서 \"레버가 켜져 있을 때만 밟는다\"로 배웠어요. 테스트 맵엔 레버가 없어서 가시를 못 지나가요.",
                    User = Rooms("#S..#.....#", "#...x.....#", "#.a.#....E#"),
                    Test = Rooms("#S..#*...*#", "#...x.....#", "#...#..*.E#"),
                    Teach = "@2,3 @9,3", ExpectSuccess = false, ExpectCulprits = new[] { CellType.Spike },
                },
                new Scenario
                {
                    Section = "일방통행", Title = "화살표 방향으로만 지나감",
                    Desc = "화살표 방향으로만 지나가 봤어요. 테스트 맵의 일방통행은 옆에서 들어가야 해서 \"지나가 본 방향\"이 아니라 못 가요. (참고: 이 테스트 맵은 일방통행을 몰라도 지나갈 수 있어서 맵 검사 ②에서는 버려져요.)",
                    User = Rooms("#S..#.....#", "#...>.....#", "#...#....E#"),
                    Test = Rooms("#S..#*...*#", "#...^.....#", "#...#..*.E#"),
                    Teach = "@9,3", ExpectSuccess = false, ExpectCulprits = new[] { CellType.OneWay },
                },
                new Scenario
                {
                    Section = "일방통행", Title = "화살표 방향과 옆 둘 다 보여 줌",
                    Desc = "방 안 일방통행을 앞으로 한 번, 옆에서 한 번 지나갔어요. 테스트 맵에서 옆으로 들어가는 일방통행도 지나가요. (참고: 이 테스트 맵은 맵 검사 ②에서 버려져요 — 일방통행을 몰라도 지나갈 수 있음.)",
                    User = Rooms("#S..#.....#", "#.........#", "#...#.>..E#"),
                    Test = Rooms("#S..#*...*#", "#...^.....#", "#...#..*.E#"),
                    Teach = "@5,3 R U D @9,3", ExpectSuccess = true,
                },
                new Scenario
                {
                    Section = "레이저", Title = "빛줄기 앞에서 꺾음",
                    Desc = "오른쪽으로 가다 앞 칸에 빛줄기가 올 때 아래로 꺾었어요 → \"빛줄기는 위험하다\". 테스트 맵에서 빛줄기를 피해 지나가요.",
                    User = Rooms("#S..#.....#", "#.........#", "#..K#....E#"),
                    Test = Rooms("#S..#*...*#", "#.L.......#", "#...#..*.E#"),
                    Teach = "R D @9,3", ExpectSuccess = true,
                },
                new Scenario
                {
                    Section = "레이저", Title = "레이저를 안 가르침",
                    Desc = "레이저를 본 적이 없어서 빛줄기를 무시하고 걸어가다 맞아요.",
                    User = Rooms("#S..#.....#", "#.........#", "#...#....E#"),
                    Test = Rooms("#S..#*...*#", "#.L.......#", "#...#..*.E#"),
                    Teach = "@9,3", ExpectSuccess = false, ExpectCulprits = new[] { CellType.Laser },
                },
                new Scenario
                {
                    Section = "맵 검사", Title = "운 좋게 통과하는 맵 (버려야 함)",
                    Desc = "가시가 길에서 벗어난 구석에 있어서 가시를 몰라도 통과해요. 맵 검사 ②가 이 맵을 버려요.",
                    User = Rooms("#S..#.....#", "#.........#", "#...#....E#"),
                    Test = Rooms("#S..#*...x#", "#......*..#", "#...#..*.E#"),
                    Teach = "@9,3", ExpectSuccess = true,
                },
                new Scenario
                {
                    Section = "맵 검사", Title = "갇힐 수 있는 맵 (버려야 함)",
                    Desc = "일방통행으로 오른쪽 방에 먼저 들어가면 왼쪽 방 조각을 가지러 돌아올 수 없어요. 맵 검사 ①이 이 맵을 버려요.",
                    User = Rooms("#S..#.....#", "#...>.....#", "#...#....E#"),
                    Test = Rooms("#S..#*....#", "#...>.....#", "#.*.#..*.E#"),
                    Teach = "@9,3", ExpectSuccess = true,
                },
            };
        }
    }
}
