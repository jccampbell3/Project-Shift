using Shift.Core;
using Shift.Core.World;

namespace Shift.Tests;

/// <summary>
/// Checks the real overworld maps built into Shift.Core: they load, every gate links both ways, every area can be
/// reached from the hub, and inside each area every gate, rift and resource can be reached from every way in.
/// That last check is what keeps the big, interconnected world from ever trapping the player.
/// </summary>
public class WorldMapsTests
{
    private static WorldAtlas World => WorldAtlas.Default;

    public static IEnumerable<object[]> AreaIds() => World.Areas.Select(a => new object[] { a.Id });

    [Fact]
    public void Default_LoadsTheSixAreasAcrossThreeBiomes()
    {
        Assert.Equal(
            new[] { "caves_depths", "caves_entrance", "forest_canopy", "forest_edge", "lava_core", "lava_crossing" },
            World.Areas.Select(a => a.Id).OrderBy(id => id));
        Assert.Equal(2, World.Areas.Count(a => a.Biome == Biome.Forest));
        Assert.Equal(2, World.Areas.Count(a => a.Biome == Biome.Caves));
        Assert.Equal(2, World.Areas.Count(a => a.Biome == Biome.LavaDeep));
    }

    [Fact]
    public void EveryGate_LeadsToAGateThatLeadsBack()
    {
        Assert.Empty(World.CheckLinks());
    }

    [Fact]
    public void EveryArea_CanBeReachedFromTheHub()
    {
        IReadOnlySet<string> connected = World.ConnectedTo(WorldAtlas.HubId);
        foreach (AreaMap area in World.Areas)
        {
            Assert.Contains(area.Id, connected);
        }
    }

    [Fact]
    public void TheWorld_IsInterconnected_WithLoopsNotJustAChain()
    {
        // A chain of 7 areas has 6 links. More links than that means there are loops and shortcuts.
        int links = (World.HubGates.Count + World.Areas.Sum(a => a.Gates.Count)) / 2;
        Assert.True(links >= 9, $"Only {links} links between areas.");
    }

    [Fact]
    public void TheAreas_AreBig()
    {
        foreach (AreaMap area in World.Areas)
        {
            Assert.True(area.Width * area.Height >= 10_000, $"{area.Id} is only {area.Width}x{area.Height} cells.");
        }
    }

    [Theory]
    [MemberData(nameof(AreaIds))]
    public void EveryArrivalAndTheSpawn_AreSafeAndNotInsideAGate(string id)
    {
        AreaMap area = World.Get(id);
        foreach (Cell cell in area.Gates.Select(g => g.Arrival).Append(area.Spawn))
        {
            Assert.True(area.InBounds(cell.X, cell.Y), $"{id}: {cell} is outside the map.");
            Assert.NotEmpty(new AreaNavigator(area).ReachableFrom(cell));
            Assert.DoesNotContain(area.Gates, g => g.Bounds.Contains(cell.X, cell.Y) || g.Bounds.Contains(cell.X, cell.Y - 1));
        }
    }

    [Theory]
    [MemberData(nameof(AreaIds))]
    public void FromEveryWayIn_EveryGateRiftAndResource_CanBeReached(string id)
    {
        AreaMap area = World.Get(id);
        var navigator = new AreaNavigator(area);
        var problems = new List<string>();

        foreach (Cell start in area.Gates.Select(g => g.Arrival).Append(area.Spawn).Distinct())
        {
            IReadOnlySet<NavState> reachable = navigator.ReachableFrom(start);
            foreach (MapGate gate in area.Gates)
            {
                if (!AreaNavigator.Touches(reachable, gate.Bounds))
                {
                    problems.Add($"from {start}: can't reach gate '{gate.Name}'");
                }
            }

            foreach (MapEntity entity in area.Entities.Where(e => e.Symbol is not ('e' or 'E')))
            {
                if (!AreaNavigator.CanUse(reachable, entity.Cell))
                {
                    problems.Add($"from {start}: can't reach '{entity.Symbol}' at {entity.Cell}");
                }
            }
        }

        Assert.True(problems.Count == 0, $"{id}:\n" + string.Join("\n", problems.Distinct().Take(20)));
    }

    [Fact]
    public void TheDash_IsNeededSomewhere()
    {
        var withoutDash = new NavigatorReach { CanDash = false };
        Assert.Contains(World.Areas, area => SomethingNeeds(area, withoutDash));
    }

    [Fact]
    public void Climbing_IsNeededSomewhere()
    {
        var withoutClimbing = new NavigatorReach { CanClimb = false };
        Assert.Contains(World.Areas, area => SomethingNeeds(area, withoutClimbing));
    }

    [Fact]
    public void EachBiome_HasARift_AndRiftsUseTheirOwnIds()
    {
        var rifts = World.Areas.Where(a => a.Entities.Any(e => e.Symbol == 'R')).ToList();
        Assert.Equal(3, rifts.Count);
        Assert.Equal(3, rifts.Select(a => a.Biome).Distinct().Count());
        Assert.Equal(3, rifts.Select(a => a.RiftId).Distinct().Count());
    }

    [Fact]
    public void EveryItemTheMapsCanGive_IsInTheItemCatalog()
    {
        ItemCatalog catalog = ItemCatalog.CreateDefault();
        foreach (Item item in new[] { MiningSkill.IronOre, MiningSkill.Obsidian, ForagingSkill.Glowcap, ForagingSkill.EmberBloom })
        {
            Assert.True(catalog.TryGet(item.Id, out _), item.Id);
        }
    }

    [Fact]
    public void HubGates_MatchTheAreaLoaderHubId()
    {
        Assert.Equal(AreaLoader.HubId, WorldAtlas.HubId);
        Assert.Equal(new[] { "west", "east" }, World.HubGates.Select(g => g.Name));
    }

    /// <summary>True if something reachable with every ability isn't reachable with <paramref name="weaker"/>.</summary>
    private static bool SomethingNeeds(AreaMap area, NavigatorReach weaker)
    {
        IReadOnlySet<NavState> all = new AreaNavigator(area).ReachableFrom(area.Spawn);
        IReadOnlySet<NavState> less = new AreaNavigator(area, weaker).ReachableFrom(area.Spawn);
        return area.Gates.Any(g => AreaNavigator.Touches(all, g.Bounds) && !AreaNavigator.Touches(less, g.Bounds))
            || area.Entities.Any(e => AreaNavigator.CanUse(all, e.Cell) && !AreaNavigator.CanUse(less, e.Cell));
    }
}
