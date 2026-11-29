using Shift.Core;

namespace Shift.Tests;

public class MovementStatsTests
{
    [Fact]
    public void Defaults_MatchDefaultConstants()
    {
        var stats = new MovementStats();

        Assert.Equal(MovementStats.DefaultRunSpeed, stats.RunSpeed);
        Assert.Equal(MovementStats.DefaultJumpForce, stats.JumpForce);
        Assert.Equal(MovementStats.DefaultGravity, stats.Gravity);
    }

    [Fact]
    public void Defaults_ArePositive()
    {
        var stats = new MovementStats();

        Assert.True(stats.RunSpeed > 0);
        Assert.True(stats.JumpForce > 0);
        Assert.True(stats.Gravity > 0);
    }

    [Fact]
    public void CustomValues_AreKept()
    {
        var stats = new MovementStats { RunSpeed = 100f, JumpForce = 200f, Gravity = 900f };

        Assert.Equal(100f, stats.RunSpeed);
        Assert.Equal(200f, stats.JumpForce);
        Assert.Equal(900f, stats.Gravity);
    }

    [Fact]
    public void WithRunSpeedMultiplier_ScalesOnlyRunSpeed()
    {
        var stats = new MovementStats().WithRunSpeedMultiplier(1.5f);

        Assert.Equal(MovementStats.DefaultRunSpeed * 1.5f, stats.RunSpeed);
        Assert.Equal(MovementStats.DefaultJumpForce, stats.JumpForce);
        Assert.Equal(MovementStats.DefaultGravity, stats.Gravity);
    }

    [Fact]
    public void WithJumpForceMultiplier_ScalesOnlyJumpForce()
    {
        var stats = new MovementStats().WithJumpForceMultiplier(2f);

        Assert.Equal(MovementStats.DefaultRunSpeed, stats.RunSpeed);
        Assert.Equal(MovementStats.DefaultJumpForce * 2f, stats.JumpForce);
        Assert.Equal(MovementStats.DefaultGravity, stats.Gravity);
    }

    [Fact]
    public void WithGravityMultiplier_ScalesOnlyGravity()
    {
        var stats = new MovementStats().WithGravityMultiplier(0.5f);

        Assert.Equal(MovementStats.DefaultRunSpeed, stats.RunSpeed);
        Assert.Equal(MovementStats.DefaultJumpForce, stats.JumpForce);
        Assert.Equal(MovementStats.DefaultGravity * 0.5f, stats.Gravity);
    }

    [Fact]
    public void Multipliers_StackAndLeaveOriginalUnchanged()
    {
        var baseStats = new MovementStats();

        var boosted = baseStats.WithRunSpeedMultiplier(2f).WithRunSpeedMultiplier(1.5f);

        Assert.Equal(MovementStats.DefaultRunSpeed * 3f, boosted.RunSpeed);
        Assert.Equal(MovementStats.DefaultRunSpeed, baseStats.RunSpeed);
    }

    [Fact]
    public void ZeroMultiplier_IsAllowed()
    {
        var frozen = new MovementStats().WithRunSpeedMultiplier(0f);

        Assert.Equal(0f, frozen.RunSpeed);
    }

    [Theory]
    [InlineData(-1f)]
    [InlineData(float.NaN)]
    public void NegativeOrNaNStat_Throws(float bad)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new MovementStats { RunSpeed = bad });
        Assert.Throws<ArgumentOutOfRangeException>(() => new MovementStats { JumpForce = bad });
        Assert.Throws<ArgumentOutOfRangeException>(() => new MovementStats { Gravity = bad });
    }

    [Theory]
    [InlineData(-0.5f)]
    [InlineData(float.NaN)]
    public void NegativeOrNaNMultiplier_Throws(float bad)
    {
        var stats = new MovementStats();

        Assert.Throws<ArgumentOutOfRangeException>(() => stats.WithRunSpeedMultiplier(bad));
        Assert.Throws<ArgumentOutOfRangeException>(() => stats.WithJumpForceMultiplier(bad));
        Assert.Throws<ArgumentOutOfRangeException>(() => stats.WithGravityMultiplier(bad));
    }
}
