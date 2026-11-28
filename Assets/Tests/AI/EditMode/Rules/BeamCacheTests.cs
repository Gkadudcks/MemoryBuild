using NUnit.Framework;

namespace TeachAI.Core.Tests.Rules
{
    /// <summary>
    /// 빛줄기 미리 계산(시간 12가지 × 칸)이 Motion.InAnyBeam 과 같은지.
    /// 진짜 맵(GridMap.IsLit)과 AI가 본 맵(MapView.IsLit) 모두. 계획기 성능용 (docs/ai/07 성능).
    /// </summary>
    public class BeamCacheTests
    {
        static readonly string[] Lasers =
        {
            "S....K.....",
            ".#.......#.",
            "...L...J...",
            "..A..x..>..",
            "H.........E",
        };

        [Test]
        public void GridMapIsLit_MatchesInAnyBeam_EveryCellEveryTime()
        {
            var map = GridMap.Parse(Lasers);

            foreach (var p in map.AllPositions())
                for (int t = 0; t < GameState.Cycle; t++)
                    Assert.That(map.IsLit(p, t), Is.EqualTo(Motion.InAnyBeam(q => map[q], map.Lasers, p, t)), p + " T" + t);
        }

        [Test]
        public void GridMapIsLit_OutsideMap_NotLit()
        {
            var map = GridMap.Parse(Lasers);

            Assert.That(map.IsLit(new Pos(-1, 0), 0), Is.False);
            Assert.That(map.IsLit(new Pos(0, 99), 3), Is.False);
        }

        [Test]
        public void GridMapIsLit_AfterTileChange_Recomputed()
        {
            var map = GridMap.Parse("SL...E");
            Assert.That(map.IsLit(new Pos(4, 0), 0), Is.True);

            map[new Pos(3, 0)] = new Tile(CellType.Wall);

            Assert.That(map.IsLit(new Pos(4, 0), 0), Is.False, "칸을 바꾸면 다시 계산");
            Assert.That(map.IsLit(new Pos(2, 0), 0), Is.True);
        }

        [Test]
        public void MapViewIsLit_MatchesInAnyBeamOverViewAsViewGrows()
        {
            var map = GridMap.Parse(Lasers);
            var view = new MapView(map, allSeen: false);
            var walk = new[] { new Pos(0, 0), new Pos(2, 0), new Pos(4, 2), new Pos(7, 3), new Pos(10, 4) };

            foreach (var at in walk)
            {
                view.LookAround(at);
                foreach (var p in map.AllPositions())
                    for (int t = 0; t < GameState.Cycle; t++)
                        Assert.That(view.IsLit(p, t), Is.EqualTo(Motion.InAnyBeam(q => view[q], view.KnownLasers, p, t)), at + " 에서 본 뒤 " + p + " T" + t);
            }
        }

        [Test]
        public void MapViewIsLit_AllSeen_SameAsTrueMap()
        {
            var map = GridMap.Parse(Lasers);
            var view = new MapView(map, allSeen: true);

            foreach (var p in map.AllPositions())
                for (int t = 0; t < GameState.Cycle; t++)
                    Assert.That(view.IsLit(p, t), Is.EqualTo(map.IsLit(p, t)));
        }
    }
}
