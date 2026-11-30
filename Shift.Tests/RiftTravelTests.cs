using Shift.Core;

namespace Shift.Tests;

public class RiftTravelTests
{
    private static readonly RiftDefinition TestRift = new("test_rift", "res://RiftLevel.tscn");
    private static readonly ReturnPoint BesideRift = new("hub", 120f, 80f);

    private static RiftTravel CreateWithTestRift()
    {
        var travel = new RiftTravel();
        travel.Register(TestRift);
        return travel;
    }

    [Fact]
    public void New_IsNotInRift()
    {
        var travel = new RiftTravel();

        Assert.False(travel.IsInRift);
        Assert.Null(travel.CurrentRift);
        Assert.Null(travel.ReturnPoint);
        Assert.Empty(travel.Rifts);
    }

    [Fact]
    public void Register_NewRift_CanBeFound()
    {
        var travel = CreateWithTestRift();

        Assert.True(travel.Contains("test_rift"));
        Assert.Same(TestRift, travel.Get("test_rift"));
        Assert.Single(travel.Rifts);
    }

    [Fact]
    public void Contains_IgnoresCase()
    {
        var travel = CreateWithTestRift();

        Assert.True(travel.Contains("TEST_RIFT"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Register_BlankId_Throws(string id)
    {
        var travel = new RiftTravel();

        Assert.Throws<ArgumentException>(() => travel.Register(new RiftDefinition(id, "res://RiftLevel.tscn")));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Register_BlankScenePath_Throws(string path)
    {
        var travel = new RiftTravel();

        Assert.Throws<ArgumentException>(() => travel.Register(new RiftDefinition("test_rift", path)));
    }

    [Fact]
    public void Register_Null_Throws()
    {
        var travel = new RiftTravel();

        Assert.Throws<ArgumentNullException>(() => travel.Register(null!));
    }

    [Fact]
    public void Register_DuplicateId_Throws()
    {
        var travel = CreateWithTestRift();

        Assert.Throws<InvalidOperationException>(
            () => travel.Register(new RiftDefinition("Test_Rift", "res://Other.tscn")));
    }

    [Fact]
    public void Contains_UnknownOrBlank_IsFalse()
    {
        var travel = CreateWithTestRift();

        Assert.False(travel.Contains("missing"));
        Assert.False(travel.Contains(""));
    }

    [Fact]
    public void Get_Unknown_Throws()
    {
        var travel = CreateWithTestRift();

        Assert.Throws<KeyNotFoundException>(() => travel.Get("missing"));
    }

    [Fact]
    public void Enter_ReturnsRiftAndRemembersReturnPoint()
    {
        var travel = CreateWithTestRift();

        RiftDefinition entered = travel.Enter("test_rift", BesideRift);

        Assert.Same(TestRift, entered);
        Assert.True(travel.IsInRift);
        Assert.Same(TestRift, travel.CurrentRift);
        Assert.Equal(BesideRift, travel.ReturnPoint);
    }

    [Fact]
    public void Enter_UnknownRift_ThrowsAndStaysOutside()
    {
        var travel = CreateWithTestRift();

        Assert.Throws<KeyNotFoundException>(() => travel.Enter("missing", BesideRift));
        Assert.False(travel.IsInRift);
        Assert.Null(travel.ReturnPoint);
    }

    [Fact]
    public void Enter_BlankReturnArea_Throws()
    {
        var travel = CreateWithTestRift();

        Assert.Throws<ArgumentException>(() => travel.Enter("test_rift", new ReturnPoint("", 0f, 0f)));
        Assert.False(travel.IsInRift);
    }

    [Fact]
    public void Enter_WhileInRift_ThrowsAndKeepsFirstTrip()
    {
        var travel = CreateWithTestRift();
        travel.Enter("test_rift", BesideRift);

        Assert.Throws<InvalidOperationException>(() => travel.Enter("test_rift", new ReturnPoint("hub", 0f, 0f)));
        Assert.Equal(BesideRift, travel.ReturnPoint);
    }

    [Fact]
    public void Exit_ReturnsSavedPointAndLeavesRift()
    {
        var travel = CreateWithTestRift();
        travel.Enter("test_rift", BesideRift);

        ReturnPoint back = travel.Exit();

        Assert.Equal(BesideRift, back);
        Assert.False(travel.IsInRift);
        Assert.Null(travel.CurrentRift);
        Assert.Null(travel.ReturnPoint);
    }

    [Fact]
    public void Exit_WhenNotInRift_Throws()
    {
        var travel = CreateWithTestRift();

        Assert.Throws<InvalidOperationException>(() => travel.Exit());
    }

    [Fact]
    public void TryTakePendingSpawn_BeforeAnyTrip_IsFalse()
    {
        var travel = CreateWithTestRift();

        Assert.False(travel.TryTakePendingSpawn("hub", out _));
    }

    [Fact]
    public void TryTakePendingSpawn_WhileInRift_IsFalse()
    {
        var travel = CreateWithTestRift();
        travel.Enter("test_rift", BesideRift);

        Assert.False(travel.TryTakePendingSpawn("hub", out _));
    }

    [Fact]
    public void TryTakePendingSpawn_AfterExit_GivesReturnPointOnce()
    {
        var travel = CreateWithTestRift();
        travel.Enter("test_rift", BesideRift);
        travel.Exit();

        Assert.True(travel.TryTakePendingSpawn("hub", out ReturnPoint spawn));
        Assert.Equal(BesideRift, spawn);
        Assert.False(travel.TryTakePendingSpawn("hub", out _));
    }

    [Fact]
    public void TryTakePendingSpawn_IgnoresAreaIdCase()
    {
        var travel = CreateWithTestRift();
        travel.Enter("test_rift", BesideRift);
        travel.Exit();

        Assert.True(travel.TryTakePendingSpawn("HUB", out _));
    }

    [Fact]
    public void TryTakePendingSpawn_OtherArea_IsFalseAndKeepsSpawnWaiting()
    {
        var travel = CreateWithTestRift();
        travel.Enter("test_rift", BesideRift);
        travel.Exit();

        Assert.False(travel.TryTakePendingSpawn("forest", out _));
        Assert.True(travel.TryTakePendingSpawn("hub", out _));
    }

    [Fact]
    public void Enter_AfterExit_StartsFreshTripAndClearsOldSpawn()
    {
        var travel = CreateWithTestRift();
        travel.Enter("test_rift", BesideRift);
        travel.Exit();
        var secondReturn = new ReturnPoint("hub", -50f, 10f);

        travel.Enter("test_rift", secondReturn);

        Assert.False(travel.TryTakePendingSpawn("hub", out _));
        Assert.Equal(secondReturn, travel.Exit());
    }

    [Fact]
    public void ForgetPendingSpawn_DropsTheReturnPoint()
    {
        RiftTravel travel = CreateWithTestRift();
        travel.Enter("test_rift", BesideRift);
        travel.Exit();

        travel.ForgetPendingSpawn();

        Assert.False(travel.TryTakePendingSpawn("hub", out _));
    }
}
