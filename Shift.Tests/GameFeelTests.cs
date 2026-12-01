using Shift.Core;

namespace Shift.Tests;

/// <summary>The movement numbers raised 7% in the game feel pass.</summary>
public class SpeedBoostTests
{
    [Theory]
    [InlineData(MovementStats.DefaultRunSpeed, 300f)]
    [InlineData(ClimbStats.DefaultClimbSpeed, 170f)]
    [InlineData(ClimbStats.DefaultSideSpeed, 120f)]
    [InlineData(EnemyStats.DefaultPatrolSpeed, 60f)]
    [InlineData(MiniBossStats.DefaultChargeSpeed, 420f)]
    public void Speeds_AreAbout7PercentFasterThanBefore(float now, float before)
    {
        // Rounded to whole pixels per second, so allow under one pixel either way.
        Assert.InRange(now, (before * 1.07f) - 1f, (before * 1.07f) + 1f);
    }

    [Fact]
    public void NewStats_UseTheFasterDefaults()
    {
        Assert.Equal(321f, new MovementStats().RunSpeed);
        Assert.Equal(182f, new ClimbStats().ClimbSpeed);
        Assert.Equal(128f, new ClimbStats().SideSpeed);
        Assert.Equal(64f, new EnemyStats().PatrolSpeed);
        Assert.Equal(449f, new MiniBossStats().ChargeSpeed);
    }

    [Fact]
    public void AgilityXpPerSecondOfRunning_IsUnchanged()
    {
        var agility = AgilitySkill.AddTo(new SkillSet());
        int xp = agility.AddDistance(MovementStats.DefaultRunSpeed);
        Assert.Equal(1f, agility.Skill.Xp);
        Assert.Equal(0, xp);
    }
}

public class MeleeReachTests
{
    [Fact]
    public void DefaultReach_Is80Pixels()
    {
        Assert.Equal(80f, new MeleeStats().Reach);
        Assert.Equal(MeleeStats.DefaultReach, new MeleeStats().Reach);
    }

    [Fact]
    public void Reach_IsKeptByModifiers()
    {
        var stats = new MeleeStats { Reach = 90f }.WithBonusDamage(5).WithDamageMultiplier(2f).WithCooldownMultiplier(0.5f);
        Assert.Equal(90f, stats.Reach);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(-10f)]
    [InlineData(float.NaN)]
    public void BadReach_Throws(float reach)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new MeleeStats { Reach = reach });
    }
}

public class SwordWaveTests
{
    [Theory]
    [InlineData(10, 5)]
    [InlineData(11, 6)]
    [InlineData(1, 1)]
    [InlineData(0, 0)]
    [InlineData(32, 16)]
    public void Damage_IsHalfTheSwing_RoundedUp(int melee, int expected)
    {
        Assert.Equal(expected, SwordWave.DamageFor(melee));
    }

    [Fact]
    public void NegativeDamage_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => SwordWave.DamageFor(-1));
    }

    [Fact]
    public void Stats_FlyOnly120Pixels_WithNoCooldown()
    {
        RangedStats stats = SwordWave.StatsFor(20);

        Assert.Equal(10, stats.Damage);
        Assert.Equal(SwordWave.Speed, stats.Speed);
        Assert.Equal(120f, stats.Range, 3);
        Assert.Equal(0f, stats.Cooldown);
    }

    [Fact]
    public void Wave_IsShorterRangeThanTheBow()
    {
        Assert.True(SwordWave.Range < new RangedStats().Range);
    }

    [Fact]
    public void Wave_ExpiresAfterItsRange_AndHitsOnlyOnce()
    {
        var wave = new Projectile(new Offset2(0f, 0f), new Offset2(1f, 0f), SwordWave.StatsFor(10));

        Assert.True(wave.TryHit());
        Assert.False(wave.TryHit());

        var flying = new Projectile(new Offset2(0f, 0f), new Offset2(1f, 0f), SwordWave.StatsFor(10));
        for (int i = 0; i < 30; i++)
        {
            flying.Update(1f / 60f);
        }

        Assert.True(flying.IsExpired);
        Assert.InRange(flying.Position.X, 119f, 121f);
    }
}

public class AirJumpsTests
{
    [Fact]
    public void Default_IsADoubleJump()
    {
        Assert.Equal(1, MovementStats.DefaultAirJumps);
        Assert.Equal(1, new MovementStats().AirJumps);
        Assert.Equal(1, new AirJumps().Count);
    }

    [Fact]
    public void FloorJumps_AreAlwaysAllowed_AndUseNothing()
    {
        var jumps = new AirJumps();
        Assert.True(jumps.TryJump(onFloor: true));
        Assert.True(jumps.TryJump(onFloor: true));
        Assert.Equal(1, jumps.Left);
    }

    [Fact]
    public void OneJumpInTheAir_ThenNoMore_UntilRefilled()
    {
        var jumps = new AirJumps();

        Assert.True(jumps.TryJump(onFloor: false));
        Assert.Equal(0, jumps.Left);
        Assert.False(jumps.TryJump(onFloor: false));

        jumps.Refill();
        Assert.Equal(1, jumps.Left);
        Assert.True(jumps.TryJump(onFloor: false));
    }

    [Fact]
    public void ZeroAirJumps_MeansOnlyFloorJumps()
    {
        var jumps = new AirJumps(0);
        Assert.False(jumps.TryJump(onFloor: false));
        Assert.True(jumps.TryJump(onFloor: true));
    }

    [Fact]
    public void TripleJump_AllowsTwoInTheAir()
    {
        var jumps = new AirJumps(2);
        Assert.True(jumps.TryJump(onFloor: false));
        Assert.True(jumps.TryJump(onFloor: false));
        Assert.False(jumps.TryJump(onFloor: false));
    }

    [Fact]
    public void BadCounts_Throw()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new AirJumps(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MovementStats { AirJumps = -1 });
    }
}

public class EnemyAggroStatsTests
{
    [Fact]
    public void Defaults_MatchThePlan()
    {
        var stats = new EnemyStats();
        Assert.Equal(250f, stats.AggroRange);
        Assert.Equal(96f, stats.AggroHeight);
        Assert.Equal(375f, stats.LoseRange);
        Assert.Equal(1.6f, stats.ChaseSpeedMultiplier);
        Assert.Equal(110f, stats.LungeRange);
        Assert.Equal(0.4f, stats.WindupTime);
        Assert.Equal(340f, stats.LungeSpeed);
        Assert.Equal(0.3f, stats.LungeTime);
        Assert.Equal(0.8f, stats.RecoverTime);
        Assert.Equal(15, stats.LungeDamage);
    }

    [Fact]
    public void ChaseSpeed_IsPatrolSpeedTimesTheMultiplier()
    {
        Assert.Equal(64f * 1.6f, new EnemyStats().ChaseSpeed, 3);
        Assert.Equal(200f, new EnemyStats { PatrolSpeed = 100f, ChaseSpeedMultiplier = 2f }.ChaseSpeed);
    }

    [Fact]
    public void Lunge_HitsHarderThanATouch()
    {
        var stats = new EnemyStats();
        Assert.True(stats.LungeDamage > stats.ContactDamage);
    }

    [Fact]
    public void BadValues_Throw()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new EnemyStats { AggroRange = 0f });
        Assert.Throws<ArgumentOutOfRangeException>(() => new EnemyStats { AggroHeight = -1f });
        Assert.Throws<ArgumentOutOfRangeException>(() => new EnemyStats { LoseRange = float.NaN });
        Assert.Throws<ArgumentOutOfRangeException>(() => new EnemyStats { ChaseSpeedMultiplier = -1f });
        Assert.Throws<ArgumentOutOfRangeException>(() => new EnemyStats { LungeRange = 0f });
        Assert.Throws<ArgumentOutOfRangeException>(() => new EnemyStats { WindupTime = -0.1f });
        Assert.Throws<ArgumentOutOfRangeException>(() => new EnemyStats { LungeSpeed = float.PositiveInfinity });
        Assert.Throws<ArgumentOutOfRangeException>(() => new EnemyStats { LungeTime = 0f });
        Assert.Throws<ArgumentOutOfRangeException>(() => new EnemyStats { RecoverTime = -1f });
        Assert.Throws<ArgumentOutOfRangeException>(() => new EnemyStats { LungeDamage = -1 });
    }

    [Fact]
    public void LoseRangeShorterThanAggroRange_IsRejected()
    {
        var stats = new EnemyStats { AggroRange = 300f, LoseRange = 200f };
        Assert.Throws<ArgumentException>(() => new EnemyAggro(stats));
    }
}

public class EnemyAggroTests
{
    private const float Frame = 1f / 60f;

    private static EnemyAggro NewAggro() => new(new EnemyStats());

    [Fact]
    public void StartsPatrolling_AndUsesThePatrolDirection()
    {
        var aggro = NewAggro();
        Assert.Equal(AggroState.Patrolling, aggro.State);
        Assert.False(aggro.IsAggro);
        Assert.Equal(-64f, aggro.VelocityX(-1));
    }

    [Fact]
    public void FarPlayer_IsIgnored()
    {
        var aggro = NewAggro();
        Assert.Equal(AggroState.Patrolling, aggro.Update(Frame, true, 300f, 0f));
    }

    [Fact]
    public void PlayerTooHighOrLow_IsIgnored()
    {
        var aggro = NewAggro();
        Assert.Equal(AggroState.Patrolling, aggro.Update(Frame, true, 100f, -200f));
        Assert.Equal(AggroState.Patrolling, aggro.Update(Frame, true, 100f, 200f));
    }

    [Fact]
    public void NoTarget_IsIgnored()
    {
        var aggro = NewAggro();
        Assert.Equal(AggroState.Patrolling, aggro.Update(Frame, false, 10f, 0f));
    }

    [Theory]
    [InlineData(200f, 1)]
    [InlineData(-200f, -1)]
    public void PlayerInRange_StartsAChaseTowardThem_AtChaseSpeed(float dx, int expectedDirection)
    {
        var aggro = NewAggro();

        Assert.Equal(AggroState.Chasing, aggro.Update(Frame, true, dx, 0f));
        Assert.Equal(expectedDirection, aggro.Direction);
        Assert.True(aggro.IsAggro);
        Assert.Equal(expectedDirection * new EnemyStats().ChaseSpeed, aggro.VelocityX(-expectedDirection), 3);
    }

    [Fact]
    public void Chase_FollowsThePlayer_WhenTheyCrossOver()
    {
        var aggro = NewAggro();
        aggro.Update(Frame, true, 200f, 0f);
        aggro.Update(Frame, true, -200f, 0f);
        Assert.Equal(-1, aggro.Direction);
    }

    [Fact]
    public void Chase_KeepsGoingBetweenAggroAndLoseRange_ThenGivesUp()
    {
        var aggro = NewAggro();
        aggro.Update(Frame, true, 200f, 0f);

        Assert.Equal(AggroState.Chasing, aggro.Update(Frame, true, 350f, 0f));
        Assert.Equal(AggroState.Patrolling, aggro.Update(Frame, true, 400f, 0f));
    }

    [Fact]
    public void Chase_StopsWhenThePlayerIsGone()
    {
        var aggro = NewAggro();
        aggro.Update(Frame, true, 200f, 0f);
        Assert.Equal(AggroState.Patrolling, aggro.Update(Frame, false, 0f, 0f));
    }

    [Fact]
    public void CloseEnough_WindsUp_StandingStill_AndFiresTheEvent()
    {
        var aggro = NewAggro();
        int windups = 0;
        aggro.WindupStarted += () => windups++;

        aggro.Update(Frame, true, 200f, 0f);
        Assert.Equal(AggroState.WindingUp, aggro.Update(Frame, true, 100f, 0f));

        Assert.Equal(1, windups);
        Assert.Equal(0f, aggro.VelocityX(1));
        Assert.Equal(0.4f, aggro.TimeLeft, 4);
    }

    [Fact]
    public void PlayerNoticedAlreadyClose_WindsUpRightAway()
    {
        var aggro = NewAggro();
        Assert.Equal(AggroState.WindingUp, aggro.Update(Frame, true, -50f, 0f));
        Assert.Equal(-1, aggro.Direction);
    }

    [Fact]
    public void FullAttack_GoesWindupLungeRecoverChase()
    {
        var aggro = NewAggro();
        int lunges = 0;
        aggro.LungeStarted += () => lunges++;

        aggro.Update(Frame, true, 80f, 0f);
        Assert.Equal(AggroState.WindingUp, aggro.State);

        Assert.Equal(AggroState.Lunging, aggro.Update(0.4f, true, 80f, 0f));
        Assert.Equal(1, lunges);
        Assert.True(aggro.IsLunging);
        Assert.Equal(340f, aggro.VelocityX(-1));
        Assert.Equal(15, aggro.CurrentDamage);

        Assert.Equal(AggroState.Recovering, aggro.Update(0.3f, true, 80f, 0f));
        Assert.Equal(0f, aggro.VelocityX(1));
        Assert.Equal(10, aggro.CurrentDamage);

        Assert.Equal(AggroState.Chasing, aggro.Update(0.8f, true, 200f, 0f));
    }

    [Fact]
    public void Lunge_DirectionIsLocked_EvenIfThePlayerJumpsOver()
    {
        var aggro = NewAggro();
        aggro.Update(Frame, true, 80f, 0f);

        aggro.Update(0.2f, true, -80f, 0f);
        Assert.Equal(1, aggro.Direction);

        aggro.Update(0.2f, true, -80f, 0f);
        Assert.True(aggro.IsLunging);
        Assert.Equal(340f, aggro.VelocityX(1));
    }

    [Fact]
    public void AfterRest_PlayerFarAway_GoesBackToPatrolling()
    {
        var aggro = NewAggro();
        aggro.Update(Frame, true, 80f, 0f);
        aggro.Update(0.4f, true, 80f, 0f);
        aggro.Update(0.3f, true, 80f, 0f);

        Assert.Equal(AggroState.Patrolling, aggro.Update(0.8f, true, 500f, 0f));
    }

    [Fact]
    public void StopLunge_EndsTheLungeEarly_AndRests()
    {
        var aggro = NewAggro();
        aggro.Update(Frame, true, 80f, 0f);
        aggro.Update(0.4f, true, 80f, 0f);

        aggro.StopLunge();

        Assert.Equal(AggroState.Recovering, aggro.State);
        Assert.Equal(0.8f, aggro.TimeLeft, 4);
    }

    [Fact]
    public void StopLunge_OutsideALunge_DoesNothing()
    {
        var aggro = NewAggro();
        aggro.Update(Frame, true, 200f, 0f);
        aggro.StopLunge();
        Assert.Equal(AggroState.Chasing, aggro.State);
    }

    [Fact]
    public void Reset_GoesBackToPatrolling()
    {
        var aggro = NewAggro();
        aggro.Update(Frame, true, 80f, 0f);
        aggro.Reset();
        Assert.Equal(AggroState.Patrolling, aggro.State);
        Assert.Equal(0f, aggro.TimeLeft);
    }

    [Fact]
    public void Contact_OutsideALunge_DealsContactDamage()
    {
        Assert.Equal(EnemyStats.DefaultContactDamage, NewAggro().CurrentDamage);
    }

    [Theory]
    [InlineData(-0.1f)]
    [InlineData(float.NaN)]
    public void BadDelta_Throws(float delta)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => NewAggro().Update(delta, true, 0f, 0f));
    }
}
