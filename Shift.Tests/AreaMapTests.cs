using Shift.Core.World;

namespace Shift.Tests;

public class AreaMapTests
{
    private const string Small = """
        // a tiny test area
        id: test_area
        name: Test Area
        biome: caves
        rift: test_rift
        gate 1 east -> other.west arrive -2 0
        ---
        ##########
        #........#
        #.S..R..1#
        ####==#H##
        ##########
        """;

    [Fact]
    public void Parse_ReadsTheHeader()
    {
        AreaMap map = AreaMap.Parse(Small);
        Assert.Equal("test_area", map.Id);
        Assert.Equal("Test Area", map.Name);
        Assert.Equal(Biome.Caves, map.Biome);
        Assert.Equal("test_rift", map.RiftId);
        Assert.Equal(10, map.Width);
        Assert.Equal(5, map.Height);
    }

    [Fact]
    public void Parse_ReadsTilesSpawnEntitiesAndGates()
    {
        AreaMap map = AreaMap.Parse(Small);

        Assert.Equal(TileKind.Solid, map.TileAt(0, 0));
        Assert.Equal(TileKind.Air, map.TileAt(1, 1));
        Assert.Equal(TileKind.OneWay, map.TileAt(4, 3));
        Assert.Equal(TileKind.Climb, map.TileAt(7, 3));
        Assert.Equal(TileKind.Solid, map.TileAt(-1, 2));
        Assert.Equal(TileKind.Solid, map.TileAt(3, 99));

        Assert.Equal(new Cell(2, 2), map.Spawn);
        Assert.Equal(new MapEntity('R', new Cell(5, 2)), Assert.Single(map.Entities));

        MapGate gate = Assert.Single(map.Gates);
        Assert.Equal("east", gate.Name);
        Assert.Equal("other", gate.TargetArea);
        Assert.Equal("west", gate.TargetGate);
        Assert.Equal(new CellRect(8, 2, 1, 1), gate.Bounds);
        Assert.Equal(new Cell(6, 2), gate.Arrival);
        Assert.Same(gate, map.GetGate("EAST"));
    }

    [Fact]
    public void Parse_HandlesWindowsLineEndings()
    {
        AreaMap map = AreaMap.Parse(Small.ReplaceLineEndings("\r\n"));
        Assert.Equal(10, map.Width);
    }

    [Fact]
    public void FeetOf_IsTheBottomCentreOfTheCell()
    {
        Assert.Equal((48f, 96f), AreaMap.FeetOf(new Cell(1, 2)));
    }

    [Theory]
    [InlineData("id: a\nname: A\nbiome: caves\n##\n#S")] // no ---
    [InlineData("name: A\nbiome: caves\n---\n#S#")] // no id
    [InlineData("id: a\nname: A\nbiome: swamp\n---\n#S#")] // bad biome
    [InlineData("id: a\nname: A\nbiome: caves\nsize: 3\n---\n#S#")] // unknown header
    [InlineData("id: a\nname: A\nbiome: caves\n---\n#S#\n##")] // ragged rows
    [InlineData("id: a\nname: A\nbiome: caves\n---\n#..#")] // no spawn
    [InlineData("id: a\nname: A\nbiome: caves\n---\n#SS#")] // two spawns
    [InlineData("id: a\nname: A\nbiome: caves\n---\n#S?#")] // unknown symbol
    [InlineData("id: a\nname: A\nbiome: caves\n---\n#SR#")] // rift with no rift header
    [InlineData("id: a\nname: A\nbiome: caves\n---\n#S1#")] // gate cells with no gate line
    [InlineData("id: a\nname: A\nbiome: caves\ngate 1 e -> b.w arrive 0 0\n---\n#S.#")] // gate line with no cells
    [InlineData("id: a\nname: A\nbiome: caves\ngate 1 e -> bw arrive 0 0\n---\n#S1#")] // bad target
    [InlineData("id: a\nname: A\nbiome: caves\ngate 1 e -> b.w arrive x 0\n---\n#S1#")] // bad offset
    [InlineData("id: a\nname: A\nbiome: caves\ngate 1 e -> b.w arrive 0 0\n---\n#S1.#\n#.11#")] // not a rectangle
    [InlineData("id: a\nname: A\nbiome: caves\ngate 1 e -> b.w arrive 0 0\ngate 2 e -> b.x arrive 0 0\n---\n#S12#")] // same name
    public void Parse_RejectsBrokenMaps(string text)
    {
        Assert.Throws<FormatException>(() => AreaMap.Parse(text));
    }

    [Fact]
    public void MergeRects_CoversEveryCellOfAKindExactlyOnce()
    {
        AreaMap map = AreaMap.Parse(Small);
        IReadOnlyList<CellRect> rects = map.MergeRects(TileKind.Solid);

        for (int y = 0; y < map.Height; y++)
        {
            for (int x = 0; x < map.Width; x++)
            {
                int covering = rects.Count(r => r.Contains(x, y));
                Assert.Equal(map.TileAt(x, y) == TileKind.Solid ? 1 : 0, covering);
            }
        }

        // The full top and bottom rows each merge into one rectangle.
        Assert.Contains(new CellRect(0, 0, 10, 1), rects);
        Assert.Contains(new CellRect(0, 4, 10, 1), rects);
    }

    [Fact]
    public void MergeRects_GrowsDownWhenRowsMatch()
    {
        AreaMap map = AreaMap.Parse("id: a\nname: A\nbiome: caves\n---\n#S..#\n#...#\n#...#");
        Assert.Contains(new CellRect(0, 0, 1, 3), map.MergeRects(TileKind.Solid));
    }

    [Fact]
    public void SurfaceRuns_AreSolidCellsWithOpenTops()
    {
        AreaMap map = AreaMap.Parse(Small);
        IReadOnlyList<CellRect> runs = map.SurfaceRuns();
        Assert.Contains(new CellRect(1, 3, 3, 1), runs);
        Assert.Contains(new CellRect(6, 3, 1, 1), runs);
        Assert.DoesNotContain(runs, r => r.Y == 0);
    }
}
