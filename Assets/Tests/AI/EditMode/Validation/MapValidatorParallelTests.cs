using System.Linq;
using NUnit.Framework;

namespace TeachAI.Core.Tests.Validation
{
    /// <summary>명세 docs/ai/06-map-validation.md VAL-14 — 병렬 검사와 순차 검사의 결과가 같다.</summary>
    public class MapValidatorParallelTests
    {
        static readonly string[][] Maps =
        {
            new[] { ".###########", "S*.x...A*.*E", "#####a######" },     // 통과
            new[] { "S*.*.*E", "###x###" },                               // LuckyPass(가시)
            new[] { "S.....*.*.*.E", "####K########" },                   // LuckyPass(레이저)
            new[] { "S.>.#", "a##A#", "**.*E" },                          // TrapState
            new[] { "S.a*A*b.B*E", "###########" },                       // LuckyPass 여러 종류
            new[] { "S**.E#*" },                                          // Unsolvable
        };

        static string Describe(ValidationResult r)
        {
            return string.Join(";", r.Errors.Select(e => e.Code + "/" + e.Kind + "/" + e.Pos + "/" + e.Message)) + "|" + r.SolveTurns;
        }

        [Test, Property("Spec", "VAL-14")]
        public void Validate_ParallelAndSequential_SameErrorsInSameOrder()
        {
            foreach (var rows in Maps)
            {
                var map = GridMap.Parse(rows);

                var sequential = MapValidator.Validate(map, parallel: false);
                var parallel = MapValidator.Validate(map, parallel: true);

                Assert.That(Describe(parallel), Is.EqualTo(Describe(sequential)), string.Join("/", rows));
            }
        }

        [Test, Property("Spec", "VAL-14")]
        public void Validate_DefaultIsParallel_SameAsSequential()
        {
            var map = GridMap.Parse(Maps[4]);

            Assert.That(Describe(MapValidator.Validate(map)), Is.EqualTo(Describe(MapValidator.Validate(map, parallel: false))));
        }

        [Test, Property("Spec", "VAL-14")]
        public void Validate_ManyKindsLucky_ReportedInLearnableOrder()
        {
            var r = MapValidator.Validate(GridMap.Parse(Maps[4]), parallel: true);

            var kinds = r.Errors.Where(e => e.Code == ValidationCode.LuckyPass).Select(e => e.Kind.Value).ToList();
            Assert.That(kinds.Count, Is.GreaterThanOrEqualTo(2), "전제: 여러 종류가 운 좋게 통과");
            Assert.That(kinds, Is.Ordered.Using(new System.Comparison<CellType>((a, b) =>
                System.Array.IndexOf(CellTypes.Learnable, a).CompareTo(System.Array.IndexOf(CellTypes.Learnable, b)))));
        }
    }
}
