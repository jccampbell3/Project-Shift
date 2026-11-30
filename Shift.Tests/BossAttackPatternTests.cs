using Shift.Core;

namespace Shift.Tests;

public class BossAttackPatternTests
{
    /// <summary>Round numbers so the timing math is exact: windup 0.5, charge 1, jump 2, recover 1.</summary>
    private static readonly MiniBossStats Stats = new()
    {
        WindupTime = 0.5f,
        ChargeTime = 1f,
        JumpTime = 2f,
        RecoverTime = 1f,
    };

    [Fact]
    public void NewPattern_IsIdleWithFirstAttackReady()
    {
        var pattern = new BossAttackPattern(Stats);

        Assert.Equal(BossPhase.Idle, pattern.Phase);
        Assert.Equal(BossAttack.Charge, pattern.CurrentAttack);
        Assert.False(pattern.IsAttacking);
    }

    [Fact]
    public void Idle_DoesNotAttackOnItsOwn()
    {
        var pattern = new BossAttackPattern(Stats);

        pattern.Update(100f);

        Assert.Equal(BossPhase.Idle, pattern.Phase);
    }

    [Fact]
    public void Engage_StartsWindup()
    {
        var pattern = new BossAttackPattern(Stats);

        pattern.Engage();

        Assert.Equal(BossPhase.Windup, pattern.Phase);
        Assert.Equal(0.5f, pattern.TimeLeft);
    }

    [Fact]
    public void FullCycle_GoesWindupAttackRecoverThenNextWindup()
    {
        var pattern = new BossAttackPattern(Stats);
        pattern.Engage();

        pattern.Update(0.5f);
        Assert.Equal(BossPhase.Attacking, pattern.Phase);
        Assert.Equal(BossAttack.Charge, pattern.CurrentAttack);
        Assert.True(pattern.IsAttacking);

        pattern.Update(1f);
        Assert.Equal(BossPhase.Recovering, pattern.Phase);

        pattern.Update(1f);
        Assert.Equal(BossPhase.Windup, pattern.Phase);
        Assert.Equal(BossAttack.JumpSlam, pattern.CurrentAttack);
    }

    [Fact]
    public void Attacks_AlternateBetweenTwoDistinctAttacks()
    {
        var pattern = new BossAttackPattern(Stats);
        var seen = new List<BossAttack>();
        pattern.PhaseChanged += phase =>
        {
            if (phase == BossPhase.Attacking)
            {
                seen.Add(pattern.CurrentAttack);
            }
        };

        pattern.Engage();
        for (int i = 0; i < 4; i++)
        {
            pattern.Update(0.5f);   // windup
            pattern.EndAttack();    // attack ends early (wall hit or landing)
            pattern.Update(1f);     // recover
        }

        Assert.Equal(
            new[] { BossAttack.Charge, BossAttack.JumpSlam, BossAttack.Charge, BossAttack.JumpSlam },
            seen);
    }

    [Fact]
    public void FirstAttack_CanBeJumpSlam()
    {
        var pattern = new BossAttackPattern(Stats, BossAttack.JumpSlam);
        pattern.Engage();

        pattern.Update(0.5f);

        Assert.Equal(BossAttack.JumpSlam, pattern.CurrentAttack);
        Assert.Equal(2f, pattern.TimeLeft);
    }

    [Fact]
    public void LongFrame_CarriesLeftoverTimeIntoLaterPhases()
    {
        var pattern = new BossAttackPattern(Stats);
        pattern.Engage();

        // 0.5 windup + 1 charge = 1.5, plus 0.25 into the 1 s recovery.
        pattern.Update(1.75f);

        Assert.Equal(BossPhase.Recovering, pattern.Phase);
        Assert.Equal(0.75f, pattern.TimeLeft, 3);
    }

    [Fact]
    public void EndAttack_OutsideAttack_DoesNothing()
    {
        var pattern = new BossAttackPattern(Stats);
        pattern.Engage();

        pattern.EndAttack();

        Assert.Equal(BossPhase.Windup, pattern.Phase);
    }

    [Fact]
    public void Stop_FreezesThePattern()
    {
        var pattern = new BossAttackPattern(Stats);
        pattern.Engage();
        pattern.Update(0.5f);

        pattern.Stop();
        pattern.Update(100f);
        pattern.Engage();
        pattern.EndAttack();

        Assert.Equal(BossPhase.Stopped, pattern.Phase);
        Assert.False(pattern.IsAttacking);
    }

    [Fact]
    public void PhaseChanged_FiresForEachChange()
    {
        var pattern = new BossAttackPattern(Stats);
        var phases = new List<BossPhase>();
        pattern.PhaseChanged += phases.Add;

        pattern.Engage();
        pattern.Update(0.5f);
        pattern.Update(1f);
        pattern.Stop();

        Assert.Equal(
            new[] { BossPhase.Windup, BossPhase.Attacking, BossPhase.Recovering, BossPhase.Stopped },
            phases);
    }

    [Theory]
    [InlineData(-0.1f)]
    [InlineData(float.NaN)]
    public void BadDelta_Throws(float delta)
    {
        var pattern = new BossAttackPattern(Stats);

        Assert.Throws<ArgumentOutOfRangeException>(() => pattern.Update(delta));
    }

    [Fact]
    public void NullStats_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new BossAttackPattern(null!));
    }
}
