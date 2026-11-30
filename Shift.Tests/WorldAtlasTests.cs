using Shift.Core.World;

namespace Shift.Tests;

public class WorldAtlasTests
{
    private static AreaMap Area(string id, params string[] gateLines) =>
        AreaMap.Parse($"id: {id}\nname: {id}\nbiome: forest\n{string.Join("\n", gateLines)}\n---\n#####\n#...#\n#S.{(gateLines.Length > 0 ? '1' : '.')}#\n#####");

    [Fact]
    public void CheckLinks_TwoWayLinks_HaveNoProblems()
    {
        var atlas = new WorldAtlas(
            new[] { Area("a", "gate 1 east -> hub.west arrive -1 0") },
            new[] { new HubGate("west", "a", "east") });

        Assert.Empty(atlas.CheckLinks());
        Assert.Equal(new[] { "hub", "a" }, atlas.ConnectedTo("hub").OrderBy(x => x == "a"));
        Assert.Equal(new[] { "a" }, atlas.NeighboursOf("hub"));
        Assert.Equal(new[] { "hub" }, atlas.NeighboursOf("a"));
    }

    [Fact]
    public void CheckLinks_FindsMissingAndOneWayGates()
    {
        var atlas = new WorldAtlas(
            new[] { Area("a", "gate 1 east -> b.west arrive -1 0"), Area("b", "gate 1 west -> hub.west arrive -1 0") },
            new[] { new HubGate("west", "b", "west"), new HubGate("north", "nowhere", "x") });

        IReadOnlyList<string> problems = atlas.CheckLinks();
        Assert.Contains(problems, p => p.StartsWith("hub.north", StringComparison.Ordinal) && p.Contains("doesn't exist"));
        Assert.Contains(problems, p => p.StartsWith("a.east", StringComparison.Ordinal) && p.Contains("not back here"));
    }

    [Fact]
    public void Constructor_RejectsDuplicateIdsAndTheHubId()
    {
        Assert.Throws<ArgumentException>(() => new WorldAtlas(new[] { Area("a"), Area("a") }, Array.Empty<HubGate>()));
        Assert.Throws<ArgumentException>(() => new WorldAtlas(new[] { Area("hub") }, Array.Empty<HubGate>()));
    }

    [Fact]
    public void GetAndContains_KnowTheHubAndTheAreas()
    {
        var atlas = new WorldAtlas(new[] { Area("a") }, Array.Empty<HubGate>());
        Assert.True(atlas.Contains("hub"));
        Assert.True(atlas.Contains("A"));
        Assert.False(atlas.Contains("b"));
        Assert.False(atlas.Contains(null));
        Assert.False(atlas.TryGet("hub", out _));
        Assert.Throws<KeyNotFoundException>(() => atlas.Get("b"));
    }

    [Fact]
    public void AreaTravel_HandsOutTheArrivalOnce_AndOnlyToItsArea()
    {
        var travel = new AreaTravel();
        travel.SetArrival("forest_edge", "east");

        Assert.False(travel.TryTakeArrival("hub", out _));
        Assert.True(travel.HasPendingArrival);
        Assert.True(travel.TryTakeArrival("FOREST_EDGE", out string gate));
        Assert.Equal("east", gate);
        Assert.False(travel.TryTakeArrival("forest_edge", out _));
    }

    [Fact]
    public void AreaTravel_ClearForgetsTheArrival_AndBlankArrivalsAreRejected()
    {
        var travel = new AreaTravel();
        travel.SetArrival("a", "b");
        travel.Clear();
        Assert.False(travel.HasPendingArrival);
        Assert.Throws<ArgumentException>(() => travel.SetArrival("", "b"));
        Assert.Throws<ArgumentException>(() => travel.SetArrival("a", " "));
    }
}
