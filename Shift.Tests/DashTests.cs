using Shift.Core;

namespace Shift.Tests;

public class DashTests
{
    [Fact]
    public void Defaults_Match160PixelsAnd03SecondCooldownWithOneAirDash()
    {
        var dash = new Dash();
        Assert.Equal(160f, dash.Stats.Distance);
        Assert.Equal(0.3f, dash.Stats.Cooldown);
        Assert.Equal(0.25f, dash.Stats.InvulnerableTime);
        Assert.Equal(1, dash.Stats.AirDashes);
        Assert.True(dash.IsReady);
    }

    [Theory]
    [InlineData(1, 0, 1, 0)]
    [InlineData(-1, 0, -1, 0)]
    [InlineData(0, -1, 0, -1)]
    [InlineData(0, 1, 0, 1)]
    public void DirectionFrom_StraightKeys_GoThatWay(float x, float y, float expectedX, float expectedY)
    {
        Offset2 direction = Dash.DirectionFrom(x, y, facing: 1);
        Assert.Equal(expectedX, direction.X, 3);
        Assert.Equal(expectedY, direction.Y, 3);
    }

    [Fact]
    public void DirectionFrom_Diagonal_IsTheSameLengthAsStraight()
    {
        Offset2 direction = Dash.DirectionFrom(1, -1, facing: 1);
        Assert.Equal(1f, direction.Length, 3);
        Assert.True(direction.X > 0 && direction.Y < 0);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(-1, -1)]
    public void DirectionFrom_NothingHeld_UsesFacing(int facing, float expectedX)
    {
        Assert.Equal(new Offset2(expectedX, 0), Dash.DirectionFrom(0, 0, facing));
    }

    [Fact]
    public void DirectionFrom_OutOfRangeOrNaN_IsClamped()
    {
        Assert.Equal(new Offset2(1, 0), Dash.DirectionFrom(5, float.NaN, facing: -1));
    }

    [Fact]
    public void TryStart_DashesTheFullDistance_AndStartsTheCooldown()
    {
        var dash = new Dash();
        int dashed = 0;
        dash.Dashed += () => dashed++;

        Assert.Equal(DashResult.Dashed, dash.TryStart(-1, 0, 1, onGround: true));

        Assert.Equal(new Offset2(-160, 0), dash.LastOffset);
        Assert.Equal(0.3f, dash.CooldownLeft);
        Assert.False(dash.IsReady);
        Assert.Equal(1, dashed);
    }

    [Fact]
    public void TryStart_DuringCooldown_Fails_UntilTheCooldownEnds()
    {
        var dash = new Dash();
        dash.TryStart(1, 0, 1, onGround: true);

        dash.Update(0.15f);
        Assert.Equal(DashResult.OnCooldown, dash.TryStart(1, 0, 1, onGround: true));

        dash.Update(0.2f);
        Assert.Equal(DashResult.Dashed, dash.TryStart(1, 0, 1, onGround: true));
    }

    [Fact]
    public void AirDashes_RunOut_UntilRefilled()
    {
        var dash = new Dash(new DashStats { Cooldown = 0 });

        Assert.Equal(DashResult.Dashed, dash.TryStart(0, -1, 1, onGround: false));
        Assert.Equal(0, dash.AirDashesLeft);
        Assert.Equal(DashResult.NoAirDashes, dash.TryStart(0, -1, 1, onGround: false));

        dash.Refill();
        Assert.Equal(DashResult.Dashed, dash.TryStart(0, -1, 1, onGround: false));
    }

    [Fact]
    public void GroundDashes_DontUseAirDashes()
    {
        var dash = new Dash(new DashStats { Cooldown = 0 });
        dash.TryStart(1, 0, 1, onGround: true);
        dash.TryStart(1, 0, 1, onGround: true);
        Assert.Equal(1, dash.AirDashesLeft);
    }

    [Fact]
    public void Update_NeverGoesBelowZero_AndIgnoresNegativeTime()
    {
        var dash = new Dash();
        dash.TryStart(1, 0, 1, onGround: true);
        dash.Update(-5f);
        Assert.Equal(0.3f, dash.CooldownLeft);
        dash.Update(10f);
        Assert.Equal(0f, dash.CooldownLeft);
    }

    [Fact]
    public void Stats_RejectBadValues()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new DashStats { Distance = 0 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new DashStats { Cooldown = -1 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new DashStats { AirDashes = -1 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new DashStats { InvulnerableTime = -0.1f });
        Assert.Throws<ArgumentOutOfRangeException>(() => new DashStats { InvulnerableTime = float.NaN });
    }

    // ---- Invulnerable while dashing ----

    [Fact]
    public void NewDash_IsNotInvulnerable()
    {
        var dash = new Dash();
        Assert.False(dash.IsInvulnerable);
        Assert.Equal(0f, dash.InvulnerableLeft);
    }

    [Fact]
    public void Dashing_MakesThePlayerInvulnerable_ForTheWindow()
    {
        var dash = new Dash();
        dash.TryStart(1, 0, 1, onGround: true);

        Assert.True(dash.IsInvulnerable);
        dash.Update(0.2f);
        Assert.True(dash.IsInvulnerable);
        dash.Update(0.06f);
        Assert.False(dash.IsInvulnerable);
    }

    [Fact]
    public void FailedDash_DoesNotGiveInvulnerability()
    {
        var dash = new Dash(new DashStats { AirDashes = 0 });
        Assert.Equal(DashResult.NoAirDashes, dash.TryStart(1, 0, 1, onGround: false));
        Assert.False(dash.IsInvulnerable);
    }

    [Fact]
    public void InvulnerableWindow_IsNotShortenedByRiftBoots()
    {
        var dash = new Dash { CooldownMultiplier = 0.75f };
        dash.TryStart(1, 0, 1, onGround: true);
        Assert.Equal(0.225f, dash.CooldownLeft, 4);
        Assert.Equal(DashStats.DefaultInvulnerableTime, dash.InvulnerableLeft);
    }

    [Fact]
    public void ZeroInvulnerableTime_GivesNoWindow()
    {
        var dash = new Dash(new DashStats { InvulnerableTime = 0f });
        dash.TryStart(1, 0, 1, onGround: true);
        Assert.False(dash.IsInvulnerable);
    }
}
