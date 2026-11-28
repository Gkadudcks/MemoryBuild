using System;
using NUnit.Framework;

namespace TeachAI.Core.Tests.Grid
{
    /// <summary>명세 docs/ai/01-map-input-and-steps.md — 문자 맵 파서와 격자.</summary>
    public class GridMapParseTests
    {
        [Test, Property("Spec", "MAP-01")]
        public void Parse_SimpleCorridor_ReadsSizeStartExitAndFloor()
        {
            var map = GridMap.Parse(
                "#####",
                "#S.E#",
                "#####");

            Assert.That(map.Width, Is.EqualTo(5));
            Assert.That(map.Height, Is.EqualTo(3));
            Assert.That(map.Start, Is.EqualTo(new Pos(1, 1)));
            Assert.That(map.Exit, Is.EqualTo(new Pos(3, 1)));
            Assert.That(map[new Pos(1, 1)].Type, Is.EqualTo(CellType.Floor));
            Assert.That(map[new Pos(2, 1)].Type, Is.EqualTo(CellType.Floor));
            Assert.That(map[new Pos(3, 1)].Type, Is.EqualTo(CellType.Exit));
            Assert.That(map[new Pos(0, 0)].Type, Is.EqualTo(CellType.Wall));
        }

        [Test, Property("Spec", "MAP-01")]
        public void Parse_AllSymbols_ReadsTypesAndParams()
        {
            var map = GridMap.Parse(
                "###########",
                "#S*aA^>v<x#",
                "#KLJHbBcCE#",
                "###########");

            Assert.That(map[new Pos(2, 1)].Type, Is.EqualTo(CellType.Fragment));
            Assert.That(map[new Pos(3, 1)], Is.EqualTo(new Tile(CellType.Lever, 0)));
            Assert.That(map[new Pos(4, 1)], Is.EqualTo(new Tile(CellType.Door, 0)));
            Assert.That(map[new Pos(5, 1)], Is.EqualTo(new Tile(CellType.OneWay, (int)Dir.Up)));
            Assert.That(map[new Pos(6, 1)], Is.EqualTo(new Tile(CellType.OneWay, (int)Dir.Right)));
            Assert.That(map[new Pos(7, 1)], Is.EqualTo(new Tile(CellType.OneWay, (int)Dir.Down)));
            Assert.That(map[new Pos(8, 1)], Is.EqualTo(new Tile(CellType.OneWay, (int)Dir.Left)));
            Assert.That(map[new Pos(9, 1)].Type, Is.EqualTo(CellType.Spike));
            Assert.That(map[new Pos(1, 2)], Is.EqualTo(new Tile(CellType.Laser, (int)Dir.Up)));
            Assert.That(map[new Pos(2, 2)], Is.EqualTo(new Tile(CellType.Laser, (int)Dir.Right)));
            Assert.That(map[new Pos(3, 2)], Is.EqualTo(new Tile(CellType.Laser, (int)Dir.Down)));
            Assert.That(map[new Pos(4, 2)], Is.EqualTo(new Tile(CellType.Laser, (int)Dir.Left)));
            Assert.That(map[new Pos(5, 2)], Is.EqualTo(new Tile(CellType.Lever, 1)));
            Assert.That(map[new Pos(6, 2)], Is.EqualTo(new Tile(CellType.Door, 1)));
            Assert.That(map[new Pos(7, 2)], Is.EqualTo(new Tile(CellType.Lever, 2)));
            Assert.That(map[new Pos(8, 2)], Is.EqualTo(new Tile(CellType.Door, 2)));
            Assert.That(map.Fragments, Is.EqualTo(new[] { new Pos(2, 1) }));
            Assert.That(map.Lasers, Is.EqualTo(new[] { new Pos(1, 2), new Pos(2, 2), new Pos(3, 2), new Pos(4, 2) }));
        }

        [Test, Property("Spec", "MAP-01")]
        public void Indexer_OutOfBounds_IsWall()
        {
            var map = GridMap.Parse("SE");

            Assert.That(map[new Pos(-1, 0)].Type, Is.EqualTo(CellType.Wall));
            Assert.That(map[new Pos(2, 0)].Type, Is.EqualTo(CellType.Wall));
            Assert.That(map[new Pos(0, 1)].Type, Is.EqualTo(CellType.Wall));
        }

        [Test, Property("Spec", "MAP-02")]
        public void Parse_RowsWithDifferentLength_Throws()
        {
            Assert.Throws<ArgumentException>(() => GridMap.Parse("S.E", "##"));
        }

        [Test, Property("Spec", "MAP-02")]
        public void Parse_UnknownSymbol_Throws()
        {
            Assert.Throws<ArgumentException>(() => GridMap.Parse("S?E"));
        }

        [Test, Property("Spec", "MAP-02")]
        public void Parse_MissingStartOrExit_Throws()
        {
            Assert.Throws<ArgumentException>(() => GridMap.Parse("..E"));
            Assert.Throws<ArgumentException>(() => GridMap.Parse("S.."));
        }

        [Test, Property("Spec", "MAP-02")]
        public void Parse_FourFragments_Throws()
        {
            Assert.Throws<ArgumentException>(() => GridMap.Parse("S****E"));
        }

        [Test, Property("Spec", "MAP-03")]
        public void Parse_PortalSymbol_Throws()
        {
            Assert.Throws<ArgumentException>(() => GridMap.Parse("S1.1E"));
        }

        [Test, Property("Spec", "MAP-09")]
        public void Constructor_WiderThan255_Throws()
        {
            Assert.Throws<ArgumentException>(() => new GridMap(256, 10));
            Assert.DoesNotThrow(() => new GridMap(255, 255));
        }

        [Test]
        public void Parse_ThenRender_RoundTrips()
        {
            var rows = new[] { "#####", "#S*a#", "#A>E#", "#####" };
            var map = GridMap.Parse(rows);

            Assert.That(map.Render(), Is.EqualTo(string.Join("\n", rows) + "\n"));
        }
    }
}
