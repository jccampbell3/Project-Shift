using Shift.Core;

namespace Shift.Tests;

public class RoomDefinitionTests
{
    [Fact]
    public void New_StoresValues()
    {
        var room = new RoomDefinition("cave_start", 0, 1, RoomTags.Start);

        Assert.Equal("cave_start", room.Id);
        Assert.Equal(0, room.EntryHeight);
        Assert.Equal(1, room.ExitHeight);
        Assert.Single(room.Tags);
    }

    [Fact]
    public void HasTag_IgnoresCase()
    {
        var room = new RoomDefinition("hall", 0, 0, RoomTags.Middle);

        Assert.True(room.HasTag("MIDDLE"));
        Assert.False(room.HasTag(RoomTags.Boss));
        Assert.False(room.HasTag(""));
    }

    [Fact]
    public void New_MultipleTags_KeepsAllAndDropsDuplicates()
    {
        var room = new RoomDefinition("hall_exit", 0, 0, RoomTags.Middle, RoomTags.Exit, "EXIT");

        Assert.Equal(2, room.Tags.Count);
        Assert.True(room.HasTag(RoomTags.Middle));
        Assert.True(room.HasTag(RoomTags.Exit));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void New_BlankId_Throws(string id)
    {
        Assert.Throws<ArgumentException>(() => new RoomDefinition(id, 0, 0, RoomTags.Middle));
    }

    [Fact]
    public void New_NegativeHeight_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new RoomDefinition("a", -1, 0, RoomTags.Middle));
        Assert.Throws<ArgumentOutOfRangeException>(() => new RoomDefinition("a", 0, -1, RoomTags.Middle));
    }

    [Fact]
    public void New_NoTags_Throws()
    {
        Assert.Throws<ArgumentException>(() => new RoomDefinition("a", 0, 0));
    }

    [Fact]
    public void New_BlankTag_Throws()
    {
        Assert.Throws<ArgumentException>(() => new RoomDefinition("a", 0, 0, RoomTags.Middle, " "));
    }

    [Fact]
    public void CanJoin_MatchingHeights_True()
    {
        var left = new RoomDefinition("left", 0, 2, RoomTags.Middle);
        var right = new RoomDefinition("right", 2, 1, RoomTags.Middle);

        Assert.True(left.CanJoin(right));
        Assert.False(right.CanJoin(left));
    }
}
