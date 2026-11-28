using System.Linq;
using NUnit.Framework;

namespace TeachAI.Core.Tests.Validation
{
    /// <summary>명세 docs/ai/06-map-validation.md — 맵 검사 ⓪ 엔진 조건 / ① 풀 수 있는가 / ② 빠뜨리면 실패하는가.</summary>
    public class MapValidatorTests
    {
        static readonly ValidationCode[] EngineCodes =
        {
            ValidationCode.FragmentCount, ValidationCode.LeverLimit, ValidationCode.PairRange,
            ValidationCode.DoorWithoutLever, ValidationCode.NoObjectSpot,
        };

        // 가시·레버·문을 모두 지나야 하는 맵. 레버는 곧장 가는 길에서 벗어난 아래 칸, 가시 앞 위 칸은 시간 맞추기용.
        static readonly string[] ValidMap =
        {
            ".###########",
            "S*.x...A*.*E",
            "#####a######",
        };

        static ValidationCode[] Codes(ValidationResult r) { return r.Errors.Select(e => e.Code).ToArray(); }

        [Test, Property("Spec", "VAL-10")]
        public void Validate_EveryKindOnMustPassPath_Valid()
        {
            var r = MapValidator.Validate(GridMap.Parse(ValidMap));

            Assert.That(r.Errors, Is.Empty, string.Join(", ", r.Errors.Select(e => e.Message)));
            Assert.That(r.IsValid, Is.True);
            Assert.That(r.SolveTurns, Is.GreaterThan(0));
        }

        // ── ⓪ 엔진 조건 ──

        [Test, Property("Spec", "VAL-01")]
        public void Validate_TwoFragments_FragmentCount()
        {
            var r = MapValidator.Validate(GridMap.Parse("S*.*E"));

            Assert.That(r.IsValid, Is.False);
            Assert.That(Codes(r), Does.Contain(ValidationCode.FragmentCount));
        }

        [Test, Property("Spec", "VAL-02")]
        public void Validate_FourLevers_LeverLimit()
        {
            var r = MapValidator.Validate(GridMap.Parse("Sabca***E"));

            Assert.That(Codes(r), Does.Contain(ValidationCode.LeverLimit));
        }

        [Test, Property("Spec", "VAL-03")]
        public void Validate_DoorWithoutPairLever_DoorWithoutLever()
        {
            var r = MapValidator.Validate(GridMap.Parse("Sa*A*B*E"));

            var errors = r.Errors.Where(e => e.Code == ValidationCode.DoorWithoutLever).ToList();
            Assert.That(errors, Has.Count.EqualTo(1));
            Assert.That(errors[0].Pos, Is.EqualTo(new Pos(5, 0)));
        }

        [Test, Property("Spec", "VAL-03")]
        public void Validate_PairOutOfRange_PairRange()
        {
            var floor = new System.Func<int, int, bool>((x, y) => true);
            var objects = new[]
            {
                new ObjectPlacement(1, 0, ObjectKind.Lever, 5),
                new ObjectPlacement(2, 0, ObjectKind.Fragment, 0),
                new ObjectPlacement(3, 0, ObjectKind.Fragment, 0),
                new ObjectPlacement(4, 0, ObjectKind.Fragment, 0),
            };
            var map = GridMapFactory.FromBottomUp(6, 1, floor, (0, 0), (5, 0), objects);

            Assert.That(Codes(MapValidator.Validate(map)), Does.Contain(ValidationCode.PairRange));
        }

        [Test, Property("Spec", "VAL-03")]
        public void Validate_ObjectOnStart_NoObjectSpot()
        {
            var map = GridMap.Parse("S***E");
            map[map.Start] = new Tile(CellType.Spike); // 파서·변환기는 막지만 직접 만든 맵은 검사가 잡는다

            Assert.That(Codes(MapValidator.Validate(map)), Does.Contain(ValidationCode.NoObjectSpot));
        }

        [Test, Property("Spec", "VAL-11")]
        public void Validate_EngineFailure_SkipsExpensiveChecks()
        {
            // 조각 2개 + 피할 수 있는 가시: ⓪만 보고 ①② 는 하지 않는다
            var r = MapValidator.Validate(GridMap.Parse(
                "S*.*E",
                "##x##"));

            Assert.That(Codes(r), Is.EqualTo(new[] { ValidationCode.FragmentCount }));
            Assert.That(r.SolveTurns, Is.EqualTo(-1));
        }

        [Test, Property("Spec", "VAL-13")]
        public void Validate_FragmentAtCorridorDeadEnd_PassesEngineChecks()
        {
            // 배치 정책(조각을 어느 방에 둘지)은 검사하지 않는다
            var r = MapValidator.Validate(GridMap.Parse(
                "S.....E",
                "#*#*#*#"));

            Assert.That(Codes(r).Intersect(EngineCodes), Is.Empty);
        }

        // ── ① 풀 수 있는가 ──

        [Test, Property("Spec", "VAL-04")]
        public void Validate_FragmentWalledOff_Unsolvable()
        {
            var r = MapValidator.Validate(GridMap.Parse("S**.E#*"));

            Assert.That(Codes(r), Does.Contain(ValidationCode.Unsolvable));
            Assert.That(r.SolveTurns, Is.EqualTo(-1));
        }

        [Test, Property("Spec", "VAL-05")]
        public void Validate_OneWayIntoDeadEnd_TrapState()
        {
            // (3,0) 은 일방통행 '>' 로만 들어가고 되돌아 나올 수 없다
            var r = MapValidator.Validate(GridMap.Parse(
                "S.>.#",
                "*.###",
                "*..*E"));

            Assert.That(Codes(r), Does.Contain(ValidationCode.TrapState));
            Assert.That(Codes(r), Does.Not.Contain(ValidationCode.Unsolvable));
            var trap = r.Errors.First(e => e.Code == ValidationCode.TrapState);
            Assert.That(trap.Pos, Is.EqualTo(new Pos(3, 0)));
        }

        [Test, Property("Spec", "VAL-06")]
        public void Validate_TrapDependsOnLeverState_TrapState()
        {
            // 일방통행으로 들어간 (3,0)의 유일한 출구는 문 A. 레버 a 를 켜지 않고 들어가면 갇힌다.
            var r = MapValidator.Validate(GridMap.Parse(
                "S.>.#",
                "a##A#",
                "**.*E"));

            Assert.That(Codes(r), Does.Contain(ValidationCode.TrapState));
        }

        [Test, Property("Spec", "VAL-06")]
        public void Validate_OneWayLoopWithReturnPath_NoTrap()
        {
            // 일방통행이 있어도 돌아 나오는 길이 있으면 갇힘 아님
            var r = MapValidator.Validate(GridMap.Parse(
                "S>..*",
                "..#.#",
                "*...*",
                "###.E"));

            Assert.That(Codes(r), Does.Not.Contain(ValidationCode.TrapState));
        }

        [Test, Property("Spec", "VAL-07")]
        public void Validate_PassingMaps_TruthAgentAlwaysSucceeds()
        {
            var maps = new[]
            {
                ValidMap,
                new[] { "S>..*", "..#.#", "*...*", "###.E" },
                new[] { "S.......*", ".#####.#.", "*.....#..", ".###.#.#.", "...*....E" },
            };

            foreach (var rows in maps)
                Assert.That(Codes(MapValidator.Validate(GridMap.Parse(rows))), Does.Not.Contain(ValidationCode.TruthAgentFails),
                    string.Join("/", rows));
        }

        // ── ② 빠뜨리면 실패하는가 ──

        [Test, Property("Spec", "VAL-08")]
        public void Validate_SpikeOffThePath_LuckyPass()
        {
            var r = MapValidator.Validate(GridMap.Parse(
                "S*.*.*E",
                "###x###"));

            var lucky = r.Errors.Where(e => e.Code == ValidationCode.LuckyPass).ToList();
            Assert.That(lucky, Has.Count.EqualTo(1));
            Assert.That(lucky[0].Kind, Is.EqualTo(CellType.Spike));
            Assert.That(r.IsValid, Is.False);
        }

        [Test, Property("Spec", "VAL-09")]
        public void Validate_LaserBeamMissesByTiming_LuckyPass()
        {
            // K(4,1) 은 T0~2 에만 (4,0) 을 비추고 나머지 방향은 벽. 모르고 지나가도 T4 에 지나가서 안 맞는다.
            var r = MapValidator.Validate(GridMap.Parse(
                "S.....*.*.*.E",
                "####K########"));

            var lucky = r.Errors.Where(e => e.Code == ValidationCode.LuckyPass).Select(e => e.Kind).ToList();
            Assert.That(lucky, Is.EqualTo(new CellType?[] { CellType.Laser }));
        }

        [Test, Property("Spec", "VAL-12")]
        public void Validate_SameMapTwice_SameResult()
        {
            var map = GridMap.Parse(ValidMap);

            var a = MapValidator.Validate(map);
            var b = MapValidator.Validate(map);

            Assert.That(Codes(b), Is.EqualTo(Codes(a)));
            Assert.That(b.SolveTurns, Is.EqualTo(a.SolveTurns));
        }
    }
}
