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

        public static Scenario[] All()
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
