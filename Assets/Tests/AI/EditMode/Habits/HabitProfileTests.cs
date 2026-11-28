using NUnit.Framework;

namespace TeachAI.Core.Tests.Habits
{
    /// <summary>명세 docs/ai/05-habits.md §3 — 드문 선택 판정 (가상 기록 1번씩).</summary>
    public class HabitProfileTests
    {
        [Test, Property("Spec", "HAB-01")]
        public void Empty_NothingIsRare()
        {
            var p = HabitProfile.Empty;

            foreach (HabitItem item in System.Enum.GetValues(typeof(HabitItem)))
                for (int v = 0; v < HabitProfile.ValueCount(item); v++)
                {
                    Assert.That(p.IsRare(item, v), Is.False, item + " " + v);
                    Assert.That(p.Count(item, v), Is.EqualTo(0));
                }
        }

        [Test, Property("Spec", "HAB-02")]
        public void StraightThreeTimes_OtherTurnsRare()
        {
            var p = HabitProfile.Empty;
            for (int i = 0; i < 3; i++) p = p.With(HabitItem.Turn, (int)TurnChoice.Straight);

            Assert.That(p.IsRare(HabitItem.Turn, (int)TurnChoice.Straight), Is.False);
            Assert.That(p.IsRare(HabitItem.Turn, (int)TurnChoice.Left), Is.True);
            Assert.That(p.IsRare(HabitItem.Turn, (int)TurnChoice.Right), Is.True);
            Assert.That(p.IsRare(HabitItem.Turn, (int)TurnChoice.Back), Is.True);
            Assert.That(p.Share(HabitItem.Turn, (int)TurnChoice.Straight), Is.EqualTo(4.0 / 7).Within(1e-9));
        }

        [Test, Property("Spec", "HAB-02")]
        public void BinaryItem_RareWhenBelowHalf()
        {
            var once = HabitProfile.Empty.With(HabitItem.TowardGoal, true);

            Assert.That(once.IsRare(HabitItem.TowardGoal, false), Is.True, "(0+1)/(1+2) = 1/3 < 1/2");
            Assert.That(once.IsRare(HabitItem.TowardGoal, true), Is.False);

            var balanced = once.With(HabitItem.TowardGoal, false);
            Assert.That(balanced.IsRare(HabitItem.TowardGoal, false), Is.False, "반반이면 드물지 않음");
        }

        [Test, Property("Spec", "HAB-02")]
        public void With_ReturnsNewProfile()
        {
            var a = HabitProfile.Empty;

            var b = a.With(HabitItem.Backtrack, true);

            Assert.That(a.Count(HabitItem.Backtrack, true), Is.EqualTo(0));
            Assert.That(b.Count(HabitItem.Backtrack, true), Is.EqualTo(1));
            Assert.That(b.Total(HabitItem.Backtrack), Is.EqualTo(1));
        }
    }
}
