using Shift.Core;

namespace Shift.Tests;

public class ClimbingTests
{
    private static ClimbStep Step(Climbing climbing, bool touching = true, float x = 0, float y = 0, bool jump = false, bool floor = false) =>
        climbing.Update(touching, x, y, jump, floor);

    [Fact]
    public void PressingUp_OnAClimbableWall_Grabs_AndMovesUp()
    {
        var climbing = new Climbing();
        ClimbStep step = Step(climbing, y: -1, floor: true);

        Assert.True(step.IsClimbing);
        Assert.Equal(ClimbEvent.Grabbed, step.Event);
        Assert.Equal(-ClimbStats.DefaultClimbSpeed, step.VelocityY);
        Assert.True(climbing.IsClimbing);
    }

    [Fact]
    public void PressingUp_AwayFromAClimbableWall_DoesNothing()
    {
        var climbing = new Climbing();
        ClimbStep step = Step(climbing, touching: false, y: -1);
        Assert.False(step.IsClimbing);
        Assert.Equal(ClimbEvent.None, step.Event);
    }

    [Fact]
    public void PressingDown_GrabsInTheAir_ButNotWhenStandingOnTheFloor()
    {
        Assert.False(Step(new Climbing(), y: 1, floor: true).IsClimbing);
        Assert.True(Step(new Climbing(), y: 1, floor: false).IsClimbing);
    }

    [Fact]
    public void WhileClimbing_NoKeys_HoldsStill_AndSidewaysMovesSlower()
    {
        var climbing = new Climbing();
        Step(climbing, y: -1);

        ClimbStep still = Step(climbing);
        Assert.True(still.IsClimbing);
        Assert.Equal(0f, still.VelocityY);

        ClimbStep side = Step(climbing, x: 1);
        Assert.Equal(ClimbStats.DefaultSideSpeed, side.VelocityX);
    }

    [Fact]
    public void ClimbingOffTheTop_GivesAHop()
    {
        var climbing = new Climbing();
        Step(climbing, y: -1);
        Step(climbing, y: -1);

        ClimbStep top = Step(climbing, touching: false, y: -1);

        Assert.False(top.IsClimbing);
        Assert.Equal(ClimbEvent.ClimbedOffTop, top.Event);
        Assert.Equal(-ClimbStats.DefaultTopHop, top.VelocityY);
    }

    [Fact]
    public void MovingOffTheSide_LetsGo_WithNoHop()
    {
        var climbing = new Climbing();
        Step(climbing, y: -1);
        Step(climbing, x: 1);

        ClimbStep off = Step(climbing, touching: false, x: 1);

        Assert.Equal(ClimbEvent.LetGo, off.Event);
        Assert.Equal(0f, off.VelocityY);
    }

    [Fact]
    public void ClimbingDownOntoTheFloor_LetsGo()
    {
        var climbing = new Climbing();
        Step(climbing, y: 1);
        ClimbStep landed = Step(climbing, y: 1, floor: true);
        Assert.Equal(ClimbEvent.LetGo, landed.Event);
        Assert.False(climbing.IsClimbing);
    }

    [Fact]
    public void Jump_LetsGo()
    {
        var climbing = new Climbing();
        Step(climbing, y: -1);
        ClimbStep jumped = Step(climbing, jump: true);
        Assert.Equal(ClimbEvent.JumpedOff, jumped.Event);
        Assert.False(climbing.IsClimbing);
    }

    [Fact]
    public void Release_StopsClimbingStraightAway()
    {
        var climbing = new Climbing();
        Step(climbing, y: -1);
        climbing.Release();
        Assert.False(climbing.IsClimbing);
        Assert.Equal(ClimbEvent.None, Step(climbing).Event);
    }

    [Fact]
    public void Stats_RejectNegativeSpeeds()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ClimbStats { ClimbSpeed = -1 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new ClimbStats { TopHop = float.NaN });
    }

    [Fact]
    public void Grab_HoldsTheWallWithNoKeys()
    {
        var climbing = new Climbing();
        climbing.Grab();

        ClimbStep step = Step(climbing);

        Assert.True(step.IsClimbing);
        Assert.Equal(0f, step.VelocityY);
    }
}
