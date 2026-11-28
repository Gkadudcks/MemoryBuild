using NUnit.Framework;

namespace TeachAI.Core.Tests.Learning
{
    /// <summary>명세 docs/ai/03-learning.md §3 — 레이저 학습(빛줄기 앞에서 꺾음)과 피함 판정.</summary>
    public class LearnerLaserAndAvoidTests
    {
        static KnowledgeBook Learn(string[] rows, params Dir[] moves)
        {
            var r = new Recorder(GridMap.Parse(rows));
            foreach (var d in moves)
                Assert.That(r.Apply(d), Is.EqualTo(Outcome.Moved), "시범 이동이 막히거나 죽으면 안 됨: " + d);
            return Learner.LearnKnowledge(r.Finish());
        }

        // ── 레이저 ──

        [Test, Property("Spec", "LEARN-07")]
        public void Learn_TurnsWhenCellAheadWillBeLit_LaserDeadly()
        {
            // K(2,1) 처음 위쪽: T0~2 에 (2,0) 이 빛. 오른쪽으로 (1,0)에 온 뒤(T1), 앞 칸 (2,0)이 T2 에 빛 → 아래로 꺾음.
            var book = Learn(new[]
            {
                "S...E",
                "#.K.#",
                "#...#",
            }, Dir.Right, Dir.Down, Dir.Up, Dir.Right, Dir.Right, Dir.Right);

            Assert.That(book.Get(CellType.Laser), Is.EqualTo(Knowledge.DeadlyLaser));
            Assert.That(book.Get(CellType.Laser), Is.EqualTo(KnowledgeBook.Truth().Get(CellType.Laser)), "LEARN-16 레이저");
        }

        [Test, Property("Spec", "LEARN-08")]
        public void Learn_WalksStraightPastLitSideCells_LaserUnknown()
        {
            // H(5,1) 처음 왼쪽: T0~2 에 아랫줄 (1..4,1) 이 빛. 윗줄을 직진만 한다.
            var book = Learn(new[]
            {
                "S...E#",
                "#....H",
            }, Dir.Right, Dir.Right, Dir.Right, Dir.Right);

            Assert.That(book.Get(CellType.Laser), Is.EqualTo(Knowledge.Unknown));
        }

        [Test, Property("Spec", "LEARN-09")]
        public void Learn_TurnsBecauseAheadIsWall_LaserUnknown()
        {
            // L(0,2) 처음 오른쪽: T0~2 에 (1,2),(2,2) 이 빛. 앞이 벽이라 꺾었을 뿐.
            var book = Learn(new[]
            {
                "S.#",
                "#.E",
                "L..",
            }, Dir.Right, Dir.Down, Dir.Right);

            Assert.That(book.Get(CellType.Laser), Is.EqualTo(Knowledge.Unknown));
        }

        [Test, Property("Spec", "LEARN-10")]
        public void Learn_FirstMoveHasNoPreviousDirection_LaserUnknown()
        {
            // H(2,0) 처음 왼쪽: T0~2 에 (1,0) 이 빛. 첫 이동으로 아래로 감 (직전 방향 없음).
            var book = Learn(new[]
            {
                "S.H",
                "..E",
            }, Dir.Down, Dir.Right, Dir.Right);

            Assert.That(book.Get(CellType.Laser), Is.EqualTo(Knowledge.Unknown));
        }

        // ── 피함 ──

        [Test, Property("Spec", "LEARN-11")]
        public void Learn_StoodNextToSpikeAndTookLongerWay_SpikeAvoided()
        {
            // (1,0)에서 가시를 넘으면 3턴, 실제로는 아래로 돌아 5턴.
            var book = Learn(new[]
            {
                "S.x.E",
                "#...#",
            }, Dir.Right, Dir.Down, Dir.Right, Dir.Right, Dir.Up, Dir.Right);

            Assert.That(book.Get(CellType.Spike), Is.EqualTo(Knowledge.Avoided));
        }

        [Test, Property("Spec", "LEARN-12")]
        public void Learn_PassedNextToSpikeButItWasNotShorter_SpikeUnknown()
        {
            var book = Learn(new[]
            {
                "S...E",
                "..x..",
            }, Dir.Right, Dir.Right, Dir.Right, Dir.Right);

            Assert.That(book.Get(CellType.Spike), Is.EqualTo(Knowledge.Unknown));
        }

        [Test, Property("Spec", "LEARN-13")]
        public void Learn_AvoidedOneSpikeButSteppedAnother_SpikeUsed()
        {
            // (2,0) 가시는 피했지만 (3,0) 가시는 T5(내려감)에 밟음
            var book = Learn(new[]
            {
                "S.xxE",
                "#...#",
            }, Dir.Right, Dir.Down, Dir.Right, Dir.Right, Dir.Up, Dir.Right);

            Assert.That(book.Get(CellType.Spike), Is.EqualTo(Knowledge.Used(Condition.None)));
        }

        [Test, Property("Spec", "LEARN-11")]
        public void Learn_StoodNextToClosedDoorAndWentAround_DoorAvoided()
        {
            // 레버 없는 닫힌 문. 문을 지나면 3턴, 실제로는 돌아서 5턴.
            var book = Learn(new[]
            {
                "S.A.E",
                "#...#",
            }, Dir.Right, Dir.Down, Dir.Right, Dir.Right, Dir.Up, Dir.Right);

            Assert.That(book.Get(CellType.Door), Is.EqualTo(Knowledge.Avoided));
        }

        [Test, Property("Spec", "LEARN-15")]
        public void Learn_StoodNextToLaserBodyAndWentAround_LaserNotAvoided()
        {
            // L(2,0) 처음 오른쪽. 빛줄기를 피하는 길로 돌아감. 본체를 지나는 길이 더 짧아도 레이저는 피함 대상이 아님.
            var book = Learn(new[]
            {
                "S.L.E",
                "#.#.#",
                "#...#",
            }, Dir.Right, Dir.Down, Dir.Down, Dir.Right, Dir.Right, Dir.Up, Dir.Up, Dir.Right);

            Assert.That(book.Get(CellType.Laser), Is.EqualTo(Knowledge.Unknown));
        }

        [Test, Property("Spec", "LEARN-11")]
        public void Learn_AvoidCheckDoesNotChangeOtherKinds()
        {
            var book = Learn(new[]
            {
                "S.x.E",
                "#...#",
            }, Dir.Right, Dir.Down, Dir.Right, Dir.Right, Dir.Up, Dir.Right);

            Assert.That(book.Get(CellType.Lever), Is.EqualTo(Knowledge.Unknown));
            Assert.That(book.Get(CellType.Door), Is.EqualTo(Knowledge.Unknown));
            Assert.That(book.Get(CellType.OneWay), Is.EqualTo(Knowledge.Unknown));
        }
    }
}
