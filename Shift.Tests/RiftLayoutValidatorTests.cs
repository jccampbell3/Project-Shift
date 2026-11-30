using Shift.Core;

namespace Shift.Tests;

public class RiftLayoutValidatorTests
{
    private static readonly RoomDefinition Start = new("start", 0, 0, RoomTags.Start);
    private static readonly RoomDefinition Middle = new("middle", 0, 0, RoomTags.Middle);
    private static readonly RoomDefinition Exit = new("exit", 0, 0, RoomTags.Exit);
    private static readonly RoomDefinition Boss = new("boss", 0, 0, RoomTags.Boss);

    [Fact]
    public void Validate_CorrectOrder_NoProblems()
    {
        var rooms = new[] { Start, Middle, Middle, Exit, Boss, Exit };

        Assert.Empty(RiftLayoutValidator.Validate(rooms));
        Assert.True(RiftLayoutValidator.IsValid(rooms));
    }

    [Fact]
    public void Validate_NoMiddleRooms_IsValid()
    {
        Assert.True(RiftLayoutValidator.IsValid(new[] { Start, Exit, Boss, Exit }));
    }

    [Fact]
    public void Validate_TooFewRooms_Invalid()
    {
        Assert.False(RiftLayoutValidator.IsValid(new[] { Start, Boss, Exit }));
    }

    [Fact]
    public void Validate_MissingStart_Invalid()
    {
        Assert.False(RiftLayoutValidator.IsValid(new[] { Middle, Middle, Exit, Boss, Exit }));
    }

    [Fact]
    public void Validate_NoExitBeforeBoss_Invalid()
    {
        Assert.False(RiftLayoutValidator.IsValid(new[] { Start, Middle, Middle, Boss, Exit }));
    }

    [Fact]
    public void Validate_NoExitAfterBoss_Invalid()
    {
        Assert.False(RiftLayoutValidator.IsValid(new[] { Start, Middle, Exit, Boss, Middle }));
    }

    [Fact]
    public void Validate_BossNotSecondToLast_Invalid()
    {
        Assert.False(RiftLayoutValidator.IsValid(new[] { Start, Boss, Exit, Middle, Exit }));
    }

    [Fact]
    public void Validate_TwoBosses_Invalid()
    {
        var bossMiddle = new RoomDefinition("boss_middle", 0, 0, RoomTags.Middle, RoomTags.Boss);

        Assert.False(RiftLayoutValidator.IsValid(new[] { Start, bossMiddle, Exit, Boss, Exit }));
    }

    [Fact]
    public void Validate_NonMiddleRoomInMiddle_Invalid()
    {
        Assert.False(RiftLayoutValidator.IsValid(new[] { Start, Exit, Exit, Boss, Exit }));
    }

    [Fact]
    public void Validate_HeightMismatch_ReportsTheJoin()
    {
        var high = new RoomDefinition("high", 0, 2, RoomTags.Middle);

        IReadOnlyList<string> problems = RiftLayoutValidator.Validate(new[] { Start, high, Exit, Boss, Exit });

        string problem = Assert.Single(problems);
        Assert.Contains("high", problem);
        Assert.Contains("height 2", problem);
    }
}
