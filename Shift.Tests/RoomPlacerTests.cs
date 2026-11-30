using Shift.Core;

namespace Shift.Tests;

public class RoomPlacerTests
{
    private static List<RoomDefinition> SamplePool() => new()
    {
        new("start_flat", 0, 0, RoomTags.Start),
        new("hall_flat", 0, 0, RoomTags.Middle),
        new("hall_up", 0, 1, RoomTags.Middle),
        new("hall_high", 1, 1, RoomTags.Middle),
        new("hall_down", 1, 0, RoomTags.Middle),
        new("exit_flat", 0, 0, RoomTags.Exit),
        new("boss_arena", 0, 0, RoomTags.Boss),
    };

    /// <summary>Gives rooms different widths so the test catches a placer that assumes one width.</summary>
    private static int WidthOf(RoomDefinition room) => room.Id switch
    {
        "start_flat" => 800,
        "hall_flat" => 1200,
        "hall_up" => 1000,
        "hall_high" => 1400,
        "hall_down" => 1000,
        "exit_flat" => 900,
        "boss_arena" => 1600,
        _ => throw new InvalidOperationException(room.Id),
    };

    private static RiftLayout Layout(params string[] ids)
    {
        Dictionary<string, RoomDefinition> pool = SamplePool().ToDictionary(r => r.Id);
        return new RiftLayout(7, ids.Select(id => pool[id]).ToList());
    }

    [Fact]
    public void Place_FirstRoomStartsAtStartX()
    {
        RiftLayout layout = Layout("start_flat", "hall_flat", "exit_flat", "boss_arena", "exit_flat");

        IReadOnlyList<RoomPlacement> placements = RoomPlacer.Place(layout, WidthOf, startX: 250);

        Assert.Equal(250, placements[0].X);
    }

    [Fact]
    public void Place_DefaultStartXIsZero()
    {
        RiftLayout layout = Layout("start_flat", "hall_flat", "exit_flat", "boss_arena", "exit_flat");

        Assert.Equal(0, RoomPlacer.Place(layout, WidthOf)[0].X);
    }

    [Fact]
    public void Place_KeepsLayoutOrderAndIndexes()
    {
        RiftLayout layout = Layout("start_flat", "hall_up", "hall_down", "exit_flat", "boss_arena", "exit_flat");

        IReadOnlyList<RoomPlacement> placements = RoomPlacer.Place(layout, WidthOf);

        Assert.Equal(layout.Rooms.Select(r => r.Id), placements.Select(p => p.Room.Id));
        Assert.Equal(Enumerable.Range(0, layout.Rooms.Count), placements.Select(p => p.Index));
    }

    [Fact]
    public void Place_UsesEachRoomsWidth()
    {
        RiftLayout layout = Layout("start_flat", "hall_up", "hall_high", "hall_down", "exit_flat", "boss_arena", "exit_flat");

        IReadOnlyList<RoomPlacement> placements = RoomPlacer.Place(layout, WidthOf);

        Assert.Equal(new[] { 800, 1000, 1400, 1000, 900, 1600, 900 }, placements.Select(p => p.Width));
        Assert.Equal(new[] { 0, 800, 1800, 3200, 4200, 5100, 6700 }, placements.Select(p => p.X));
    }

    [Fact]
    public void Place_GeneratedLayouts_HaveNoGapsOrOverlaps()
    {
        var generator = new RiftGenerator(SamplePool());

        for (int seed = 0; seed < 1000; seed++)
        {
            RiftLayout layout = generator.Generate(seed);
            IReadOnlyList<RoomPlacement> placements = RoomPlacer.Place(layout, WidthOf, startX: -100);

            Assert.Equal(layout.Rooms.Count, placements.Count);
            for (int i = 0; i < placements.Count - 1; i++)
            {
                // The next room must start exactly where this one ends: a bigger X is a gap, a smaller X is an overlap.
                Assert.True(
                    placements[i].Right == placements[i + 1].X,
                    $"Seed {seed}: room {i} ends at {placements[i].Right} but room {i + 1} starts at {placements[i + 1].X}.");
            }
        }
    }

    [Fact]
    public void RoomPlacement_RightIsXPlusWidth()
    {
        var placement = new RoomPlacement(0, SamplePool()[0], 300, 800);

        Assert.Equal(1100, placement.Right);
    }

    [Fact]
    public void TotalWidth_IsSumOfWidths()
    {
        RiftLayout layout = Layout("start_flat", "hall_flat", "exit_flat", "boss_arena", "exit_flat");

        IReadOnlyList<RoomPlacement> placements = RoomPlacer.Place(layout, WidthOf, startX: 500);

        Assert.Equal(800 + 1200 + 900 + 1600 + 900, RoomPlacer.TotalWidth(placements));
    }

    [Fact]
    public void TotalWidth_NoRooms_IsZero()
    {
        Assert.Equal(0, RoomPlacer.TotalWidth(Array.Empty<RoomPlacement>()));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-50)]
    public void Place_WidthNotAboveZero_Throws(int badWidth)
    {
        RiftLayout layout = Layout("start_flat", "hall_flat", "exit_flat", "boss_arena", "exit_flat");

        var ex = Assert.Throws<ArgumentException>(() =>
            RoomPlacer.Place(layout, room => room.Id == "hall_flat" ? badWidth : 800));

        Assert.Contains("hall_flat", ex.Message);
    }

    [Fact]
    public void Place_NullArguments_Throw()
    {
        RiftLayout layout = Layout("start_flat", "hall_flat", "exit_flat", "boss_arena", "exit_flat");

        Assert.Throws<ArgumentNullException>(() => RoomPlacer.Place(null!, WidthOf));
        Assert.Throws<ArgumentNullException>(() => RoomPlacer.Place(layout, null!));
        Assert.Throws<ArgumentNullException>(() => RoomPlacer.TotalWidth(null!));
    }
}
