using System;

namespace TeachAI.Core
{
    /// <summary>습관 기록 항목. 명세: docs/ai/05-habits.md §2</summary>
    public enum HabitItem
    {
        /// <summary>갈림 방 출구의 꺾는 방향 (TurnChoice)</summary>
        Turn,
        /// <summary>갈림 방 출구가 목표(출구 위치) 쪽인가</summary>
        TowardGoal,
        /// <summary>갈림 방 출구가 막다른 방으로 이어지는가</summary>
        ToDeadEnd,
        /// <summary>갈림 방에서 아이템(레버) 쪽 출구를 골랐는가</summary>
        Item,
        /// <summary>지나간 방과 이웃한 막다른 방에 들어갔는가</summary>
        DeadEndEntry,
        /// <summary>방에 들어갔다가 들어온 출구로 바로 나갔는가</summary>
        Backtrack,
        /// <summary>방 안에서 연속 두 걸음이 방향을 바꿨는가 (지그재그)</summary>
        Zigzag,
        /// <summary>방 안 첫 구간이 가로였는가</summary>
        HorizontalFirst,
        /// <summary>방 안 걸음의 도착 칸이 벽과 맞닿았는가</summary>
        WallFollow,
    }

    public enum TurnChoice { Straight, Left, Right, Back }

    /// <summary>
    /// 이동 습관 기록 (불변). 드문 선택: 값이 k가지인 항목에서 (그 값 기록 수 + 1) / (전체 + k) &lt; 1/k.
    /// 가상 기록 1번씩 깔고 시작하므로 기록이 없으면 드문 선택도 없다.
    /// 명세: docs/ai/05-habits.md §3
    /// </summary>
    public sealed class HabitProfile
    {
        private static readonly int ItemCount = Enum.GetValues(typeof(HabitItem)).Length;
        private readonly int[][] counts;

        /// <summary>방마다 밟은 칸 비율의 평균 (기록만, 선택에는 안 씀).</summary>
        public readonly double ExploreRatio;

        private HabitProfile(int[][] counts, double exploreRatio)
        {
            this.counts = counts; ExploreRatio = exploreRatio;
        }

        public static readonly HabitProfile Empty = new HabitProfile(NewCounts(), 0);

        private static int[][] NewCounts()
        {
            var c = new int[ItemCount][];
            for (int i = 0; i < ItemCount; i++) c[i] = new int[ValueCount((HabitItem)i)];
            return c;
        }

        public static int ValueCount(HabitItem item) { return item == HabitItem.Turn ? 4 : 2; }

        public int Count(HabitItem item, int value) { return counts[(int)item][value]; }
        public int Count(HabitItem item, bool value) { return Count(item, value ? 1 : 0); }

        public int Total(HabitItem item)
        {
            int sum = 0;
            foreach (var c in counts[(int)item]) sum += c;
            return sum;
        }

        /// <summary>가상 기록을 넣은 비율.</summary>
        public double Share(HabitItem item, int value)
        {
            int k = ValueCount(item);
            return (Count(item, value) + 1.0) / (Total(item) + k);
        }

        public bool IsRare(HabitItem item, int value) { return Share(item, value) < 1.0 / ValueCount(item); }
        public bool IsRare(HabitItem item, bool value) { return IsRare(item, value ? 1 : 0); }

        public HabitProfile With(HabitItem item, int value)
        {
            var copy = new int[ItemCount][];
            for (int i = 0; i < ItemCount; i++) copy[i] = (int[])counts[i].Clone();
            copy[(int)item][value]++;
            return new HabitProfile(copy, ExploreRatio);
        }

        public HabitProfile With(HabitItem item, bool value) { return With(item, value ? 1 : 0); }

        public HabitProfile WithExploreRatio(double ratio) { return new HabitProfile(counts, ratio); }
    }
}
