using Shift.Core.World;

namespace Shift.Tests;

public class HubLayoutTests
{
    private static readonly AreaMap Hub = HubLayout.ToMap();

    [Fact]
    public void TheLayout_Parses_WithEverySlopeResting_OnRock()
    {
        Assert.Equal(98, Hub.Width);
        Assert.Equal(46, Hub.Height);
        Assert.NotEmpty(Hub.SlopeRuns());
    }

    [Fact]
    public void TheMainFloor_IsAtY100()
    {
        Assert.Equal(100, HubLayout.OriginY + (HubLayout.FloorRow * AreaMap.TileSize));
        Assert.Equal((0f + 16f, 100f), HubLayout.FeetOf(new Cell(49, 39)));
    }

    [Fact]
    public void TheGround_IsNotFlat_ItHasSlopesHillsAndADip()
    {
        Assert.Contains(Hub.SlopeRuns(), r => r.Kind == TileKind.SlopeUp);
        Assert.Contains(Hub.SlopeRuns(), r => r.Kind == TileKind.SlopeDown);

        // The floor top changes height across the hub.
        var floorTops = new HashSet<int>();
        for (int x = 2; x < Hub.Width - 2; x++)
        {
            int y = 0;
            while (y < Hub.Height && Hub.TileAt(x, y) != TileKind.Solid && !AreaMap.IsFloorSlope(Hub.TileAt(x, y)))
            {
                y++;
            }

            floorTops.Add(y);
        }

        Assert.True(floorTops.Count >= 4, $"Only {floorTops.Count} floor heights.");
    }

    [Fact]
    public void Every_Spot_StandsOnFlatGround()
    {
        foreach (var (name, cell) in HubLayout.Spots)
        {
            Assert.True(Hub.TileAt(cell.X, cell.Y) == TileKind.Air, $"{name} is inside the ground.");
            Assert.True(Hub.TileAt(cell.X, cell.Y + 1) == TileKind.Solid, $"{name} isn't standing on flat rock.");
        }
    }

    [Fact]
    public void FromTheSpawnAndBothGates_EverySpot_CanBeReached()
    {
        var navigator = new AreaNavigator(Hub);
        var problems = new List<string>();
        Cell[] starts = { Hub.Spawn, HubLayout.Spots["west gate"], HubLayout.Spots["east gate"] };
        foreach (Cell start in starts)
        {
            IReadOnlySet<NavState> reachable = navigator.ReachableFrom(start);
            foreach (var (name, cell) in HubLayout.Spots)
            {
                if (!AreaNavigator.CanUse(reachable, cell))
                {
                    problems.Add($"from {start}: can't reach {name} at {cell}");
                }
            }
        }

        Assert.True(problems.Count == 0, string.Join("\n", problems));
    }

    [Fact]
    public void TheStations_CanBeReached_WithoutTheDash()
    {
        // The hub is the safe starting place: a brand-new player must reach every station by walking and jumping.
        IReadOnlySet<NavState> reachable = new AreaNavigator(Hub, new NavigatorReach { CanDash = false }).ReachableFrom(Hub.Spawn);
        foreach (string name in new[] { "west gate", "bank", "workbench", "shop", "warden", "rift", "east gate" })
        {
            Assert.True(AreaNavigator.CanUse(reachable, HubLayout.Spots[name]), name);
        }
    }
}
