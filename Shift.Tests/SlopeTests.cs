using Shift.Core.World;

namespace Shift.Tests;

public class SlopeTests
{
    private static AreaMap Map(params string[] rows) =>
        AreaMap.Parse("id: t\nname: T\nbiome: forest\n---\n" + string.Join("\n", rows));

    // A ramp four cells high rising to the right, with flat ground at the top.
    private static readonly string[] Ramp =
    {
        "##############",
        "#............#",
        "#............#",
        "#............#",
        "#......./#####",
        "#....../######",
        "#...../#######",
        "#S.../########",
        "##############",
    };

    // Walking only: no jumping, dashing or climbing, so only slopes can take the player up.
    private static readonly NavigatorReach WalkOnly = new() { JumpRise = 0, JumpAcross = 0, CanDash = false, CanClimb = false };

    private static bool Reaches(AreaMap map, int x, int y, NavigatorReach reach) =>
        AreaNavigator.CanUse(new AreaNavigator(map, reach).ReachableFrom(map.Spawn), new Cell(x, y));

    [Fact]
    public void Symbols_AreReadAsSlopes()
    {
        Assert.Equal(TileKind.SlopeUp, AreaMap.KindOf('/'));
        Assert.Equal(TileKind.SlopeDown, AreaMap.KindOf('\\'));
        Assert.Equal(TileKind.CeilingLeft, AreaMap.KindOf('{'));
        Assert.Equal(TileKind.CeilingRight, AreaMap.KindOf('}'));
        Assert.True(AreaMap.IsFloorSlope(TileKind.SlopeUp));
        Assert.True(AreaMap.IsFloorSlope(TileKind.SlopeDown));
        Assert.False(AreaMap.IsFloorSlope(TileKind.CeilingLeft));
        Assert.True(AreaMap.IsSlope(TileKind.CeilingRight));
        Assert.False(AreaMap.IsSlope(TileKind.Solid));
    }

    [Fact]
    public void SlopeRuns_JoinADiagonalIntoOneRun()
    {
        AreaMap map = Map(Ramp);

        SlopeRun run = Assert.Single(map.SlopeRuns());
        Assert.Equal(TileKind.SlopeUp, run.Kind);
        Assert.Equal(new Cell(5, 7), run.Start);
        Assert.Equal(4, run.Length);
        Assert.Equal(new Cell(8, 4), run.CellAt(3));
    }

    [Fact]
    public void SlopeTriangle_RunsAlongTheDiagonalAndDownToTheBase()
    {
        var run = new SlopeRun(TileKind.SlopeUp, new Cell(5, 7), 4);

        (float X, float Y)[] points = AreaMap.SlopeTriangle(run);

        const int T = AreaMap.TileSize;
        Assert.Equal((5f * T, 8f * T), points[0]);
        Assert.Equal((9f * T, 4f * T), points[1]);
        Assert.Equal((9f * T, 8f * T), points[2]);
    }

    [Theory]
    [InlineData(TileKind.SlopeDown, 0f, 0f, 2f, 2f, 0f, 2f)]
    [InlineData(TileKind.CeilingLeft, 0f, 1f, 2f, -1f, 0f, -1f)]
    [InlineData(TileKind.CeilingRight, 0f, 0f, 2f, 2f, 2f, 0f)]
    public void SlopeTriangle_CoversEveryKind(TileKind kind, float ax, float ay, float bx, float by, float cx, float cy)
    {
        const int T = AreaMap.TileSize;
        (float X, float Y)[] points = AreaMap.SlopeTriangle(new SlopeRun(kind, new Cell(0, 0), 2));

        Assert.Equal(new[] { (ax * T, ay * T), (bx * T, by * T), (cx * T, cy * T) }, points);
    }

    [Fact]
    public void Parse_RejectsASlopeWithNoRockUnderIt()
    {
        var ex = Assert.Throws<FormatException>(() => Map(
            "########",
            "#......#",
            "#..../.#",
            "#S../..#",
            "########"));

        Assert.Contains("needs solid rock", ex.Message);
    }

    [Fact]
    public void Walking_UpARamp_ReachesTheTop_WithoutJumping()
    {
        Assert.True(Reaches(Map(Ramp), 10, 3, WalkOnly));
    }

    [Fact]
    public void Without_TheRamp_WalkingAloneCantClimb()
    {
        string[] steps = Ramp.Select(r => r.Replace('/', '#')).ToArray();

        Assert.False(Reaches(Map(steps), 10, 3, WalkOnly));
    }

    [Fact]
    public void Walking_DownARamp_ReachesTheBottom()
    {
        string[] fromTop = Ramp.Select(r => r.Replace('S', '.')).ToArray();
        fromTop[3] = "#.........S..#";

        Assert.True(Reaches(Map(fromTop), 2, 7, WalkOnly));
    }

    [Fact]
    public void Walking_UpAFallingSlope_FromTheRight_ReachesTheTop()
    {
        string[] mirrored = Ramp.Select(r => new string(r.Reverse().ToArray()).Replace('/', '\\')).ToArray();

        // Spawn is now at the bottom right; the top flat is on the left.
        Assert.True(Reaches(Map(mirrored), 3, 3, WalkOnly));
    }

    [Fact]
    public void CeilingSlopes_AreWalls()
    {
        // A low tunnel whose ceiling slopes down to one cell high: too low for the two-cell body to pass.
        AreaMap map = Map(
            "##########",
            "##}#######",
            "#.S}.....#",
            "##########");

        Assert.False(Reaches(map, 7, 2, WalkOnly));
    }

    [Fact]
    public void TerrainShape_TreatsTheSolidSideOfASlopeAsCovered()
    {
        // A solid cell under a "/" slope and one to the right of a "\" slope.
        var cells = new Dictionary<(int, int), TerrainCell>
        {
            [(1, 0)] = TerrainCell.SlopeUp,
            [(1, 1)] = TerrainCell.Solid,
            [(3, 1)] = TerrainCell.SlopeDown,
            [(4, 1)] = TerrainCell.Solid,
        };
        var shape = new TerrainShape(6, 3, (x, y) => cells.GetValueOrDefault((x, y), TerrainCell.Air), outsideSolid: false);

        Assert.False(shape.OpenSides(1, 1).HasFlag(CellSides.Top));
        Assert.True(shape.OpenSides(4, 1).HasFlag(CellSides.Left));
        Assert.False(TerrainShape.CoversSide(TerrainCell.SlopeDown, CellSides.Right));
        Assert.True(TerrainShape.CoversSide(TerrainCell.SlopeDown, CellSides.Left));
        Assert.Equal(2, shape.Slopes().Count());
        Assert.False(shape.IsSolid(1, 0));
        Assert.Equal(TerrainCell.SlopeUp, shape.CellAt(1, 0));

        // Rock right under a slope is surface rock, so it shades like the slope above it.
        Assert.Equal(1, shape.Depth(1, 1));
    }
}
