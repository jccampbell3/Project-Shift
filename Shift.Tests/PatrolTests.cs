using Shift.Core;

namespace Shift.Tests;

public class PatrolTests
{
    [Fact]
    public void DefaultDirection_IsRight()
    {
        Assert.Equal(1, new Patrol().Direction);
    }

    [Fact]
    public void StartDirection_Left_IsKept()
    {
        Assert.Equal(-1, new Patrol(-1).Direction);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(-3)]
    public void InvalidStartDirection_Throws(int direction)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Patrol(direction));
    }

    [Fact]
    public void OpenGround_KeepsWalking()
    {
        var patrol = new Patrol();

        Assert.False(patrol.Update(wallAhead: false, groundAhead: true, onFloor: true));
        Assert.Equal(1, patrol.Direction);
    }

    [Fact]
    public void WallAhead_TurnsAround()
    {
        var patrol = new Patrol();

        Assert.True(patrol.Update(wallAhead: true, groundAhead: true, onFloor: true));
        Assert.Equal(-1, patrol.Direction);
    }

    [Fact]
    public void LedgeAhead_OnFloor_TurnsAround()
    {
        var patrol = new Patrol();

        Assert.True(patrol.Update(wallAhead: false, groundAhead: false, onFloor: true));
        Assert.Equal(-1, patrol.Direction);
    }

    [Fact]
    public void NoGroundAhead_InAir_DoesNotTurn()
    {
        var patrol = new Patrol();

        Assert.False(patrol.Update(wallAhead: false, groundAhead: false, onFloor: false));
        Assert.Equal(1, patrol.Direction);
    }

    [Fact]
    public void WallAndLedge_TurnsOnlyOnce()
    {
        var patrol = new Patrol();

        patrol.Update(wallAhead: true, groundAhead: false, onFloor: true);

        Assert.Equal(-1, patrol.Direction);
    }

    [Fact]
    public void TurningTwice_ReturnsToStart()
    {
        var patrol = new Patrol();

        patrol.Update(wallAhead: true, groundAhead: true, onFloor: true);
        patrol.Update(wallAhead: false, groundAhead: false, onFloor: true);

        Assert.Equal(1, patrol.Direction);
    }

    [Fact]
    public void VelocityX_FollowsDirection()
    {
        var patrol = new Patrol();
        Assert.Equal(60f, patrol.VelocityX(60f));

        patrol.Update(wallAhead: true, groundAhead: true, onFloor: true);
        Assert.Equal(-60f, patrol.VelocityX(60f));
    }
}
