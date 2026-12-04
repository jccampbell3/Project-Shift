using Shift.Core.World;

namespace Shift.Tests;

public class TerrainShapeTests
{
    // '#' solid, '.' air. Row 0 is the top.
    private static TerrainShape Parse(bool outsideSolid, params string[] rows) =>
        new(rows[0].Length, rows.Length, (x, y) => rows[y][x] == '#', outsideSolid);

    [Fact]
    public void Depth_CountsStepsToTheNearestAir_UpToTheMax()
    {
        TerrainShape shape = Parse(true,
            ".......",
            "#######",
            "#######",
            "#######",
            "#######",
            "#######",
            "#######",
            "#######");

        Assert.Equal(0, shape.Depth(0, 0));
        Assert.Equal(1, shape.Depth(3, 1));
        Assert.Equal(2, shape.Depth(3, 2));
        Assert.Equal(3, shape.Depth(3, 3));
        Assert.Equal(TerrainShape.MaxDepth, shape.Depth(3, 6));
    }

    [Fact]
    public void Depth_UsesSideAir_Too()
    {
        TerrainShape shape = Parse(false,
            "###",
            "###",
            "###");

        // Outside counts as air here, so every edge cell is on the surface and the middle is one deeper.
        Assert.Equal(1, shape.Depth(0, 1));
        Assert.Equal(2, shape.Depth(1, 1));
    }

    [Fact]
    public void OutsideSolid_MakesTheBorderRock()
    {
        TerrainShape rock = Parse(true, "###", "#.#", "###");
        TerrainShape open = Parse(false, "###", "#.#", "###");

        Assert.True(rock.IsSolid(-1, 0));
        Assert.False(open.IsSolid(-1, 0));
        Assert.Equal(CellSides.Bottom, rock.OpenSides(1, 0));
        // With air outside, the top of the frame is open above and the hole is open below.
        Assert.Equal(CellSides.Top | CellSides.Bottom, open.OpenSides(1, 0));
    }

    [Fact]
    public void OpenSides_AreTheFacesTouchingAir()
    {
        TerrainShape shape = Parse(false,
            ".....",
            ".###.",
            ".###.",
            ".....");

        Assert.Equal(CellSides.Top | CellSides.Left, shape.OpenSides(1, 1));
        Assert.Equal(CellSides.Top, shape.OpenSides(2, 1));
        Assert.Equal(CellSides.Bottom | CellSides.Right, shape.OpenSides(3, 2));
        Assert.Equal(CellSides.None, shape.OpenSides(0, 0));
    }

    [Fact]
    public void OuterCorners_AreCornersWithBothSidesOpen()
    {
        TerrainShape shape = Parse(false,
            "....",
            ".##.",
            ".##.",
            "....");

        Assert.Equal(CellCorners.TopLeft, shape.OuterCorners(1, 1));
        Assert.Equal(CellCorners.TopRight, shape.OuterCorners(2, 1));
        Assert.Equal(CellCorners.BottomLeft, shape.OuterCorners(1, 2));
        Assert.Equal(CellCorners.BottomRight, shape.OuterCorners(2, 2));
    }

    [Fact]
    public void ASinglePillarCell_HasAllFourCornersRounded()
    {
        TerrainShape shape = Parse(false, "...", ".#.", "...");

        Assert.Equal(CellCorners.TopLeft | CellCorners.TopRight | CellCorners.BottomLeft | CellCorners.BottomRight, shape.OuterCorners(1, 1));
    }

    [Fact]
    public void InnerCorners_AreAirCornersInABend()
    {
        // A floor meeting a wall on the right: the air cell in the bend has a bottom-right inner corner.
        TerrainShape shape = Parse(false,
            "...#",
            "...#",
            "####");

        Assert.Equal(CellCorners.BottomRight, shape.InnerCorners(2, 1));
        Assert.Equal(CellCorners.None, shape.InnerCorners(1, 1));
        Assert.Equal(CellCorners.None, shape.InnerCorners(3, 0));
    }

    [Fact]
    public void Runs_MergeOpenFacesAlongEachSide()
    {
        TerrainShape shape = Parse(false,
            "........",
            "###..###",
            "########");

        FaceRun[] tops = shape.Runs(CellSides.Top).ToArray();
        Assert.Contains(new FaceRun(0, 1, 3, CellSides.Top), tops);
        Assert.Contains(new FaceRun(5, 1, 3, CellSides.Top), tops);
        Assert.Contains(new FaceRun(3, 2, 2, CellSides.Top), tops);
        Assert.Equal(3, tops.Length);

        FaceRun[] rights = shape.Runs(CellSides.Right).ToArray();
        Assert.Contains(new FaceRun(2, 1, 1, CellSides.Right), rights);
        Assert.Contains(new FaceRun(7, 1, 2, CellSides.Right), rights);
    }

    [Fact]
    public void Runs_NeedExactlyOneSide()
    {
        TerrainShape shape = Parse(false, "#");

        Assert.Throws<ArgumentException>(() => shape.Runs(CellSides.Top | CellSides.Left).ToArray());
    }

    [Fact]
    public void FromRects_SamplesCellCentres()
    {
        // A 64 x 32 floor at (0, 4) on a 16 px grid starting at (0, 4): 4 x 2 solid cells.
        TerrainShape shape = TerrainShape.FromRects(new[] { (0f, 4f, 64f, 32f) }, 16f, 0f, 4f);

        Assert.Equal(4, shape.Width);
        Assert.Equal(2, shape.Height);
        Assert.True(shape.IsSolid(0, 0));
        Assert.True(shape.IsSolid(3, 1));
        Assert.False(shape.IsSolid(4, 0));
        Assert.False(shape.IsSolid(-1, 0));
    }

    [Fact]
    public void FromRects_JoinsTouchingRects()
    {
        TerrainShape shape = TerrainShape.FromRects(new[] { (0f, 0f, 32f, 16f), (32f, 0f, 32f, 16f) }, 16f, 0f, 0f);

        Assert.Single(shape.Runs(CellSides.Top));
    }

    [Fact]
    public void Noise_IsStableAndInRange()
    {
        Assert.Equal(TerrainShape.Noise(5, 9, 2), TerrainShape.Noise(5, 9, 2));
        Assert.NotEqual(TerrainShape.Noise(5, 9, 2), TerrainShape.Noise(5, 9, 3));
        for (int i = 0; i < 200; i++)
        {
            Assert.InRange(TerrainShape.Noise(i, i * 7, i % 5), 0, 999);
        }
    }

    [Fact]
    public void BadInput_IsRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new TerrainShape(0, 1, (_, _) => true));
        Assert.Throws<ArgumentNullException>(() => new TerrainShape(1, 1, (Func<int, int, bool>)null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => TerrainShape.FromRects(new[] { (0f, 0f, 1f, 1f) }, 0f, 0f, 0f));
    }
}
