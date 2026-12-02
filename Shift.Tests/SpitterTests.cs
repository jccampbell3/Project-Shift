using Shift.Core;

namespace Shift.Tests;

public class SpitterStatsTests
{
    [Fact]
    public void Defaults_MatchConstants()
    {
        var stats = new SpitterStats();

        Assert.Equal(SpitterStats.DefaultMaxHealth, stats.MaxHealth);
        Assert.Equal(SpitterStats.DefaultKillXp, stats.KillXp);
        Assert.Equal(SpitterStats.DefaultShotDamage, stats.ShotDamage);
        Assert.Equal(SpitterStats.DefaultFireRange, stats.FireRange);
        Assert.Equal(SpitterStats.DefaultTooCloseRange, stats.TooCloseRange);
        Assert.Equal(SpitterStats.DefaultFireCooldown, stats.FireCooldown);
    }

    [Fact]
    public void Defaults_AreFrailerThanTheBasicEnemy_ButWorthSomeXp()
    {
        var spitter = new SpitterStats();
        var basic = new EnemyStats();

        Assert.True(spitter.MaxHealth > basic.MaxHealth / 2);
        Assert.True(spitter.ContactDamage < basic.ContactDamage);
        Assert.True(spitter.KillXp > 0);
    }

    [Fact]
    public void Defaults_FireFromFurtherThanTheyBackAway()
    {
        var stats = new SpitterStats();

        Assert.True(stats.TooCloseRange < stats.FireRange);
        Assert.True(stats.FireRange <= stats.AggroRange);
        Assert.True(stats.AggroRange <= stats.LoseRange);
    }

    [Fact]
    public void BadValues_Throw()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SpitterStats { MaxHealth = 0 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new SpitterStats { ShotDamage = -1 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new SpitterStats { FireRange = 0f });
        Assert.Throws<ArgumentOutOfRangeException>(() => new SpitterStats { ShotSpeed = float.NaN });
        Assert.Throws<ArgumentOutOfRangeException>(() => new SpitterStats { ShotGravity = -1f });
        Assert.Throws<ArgumentOutOfRangeException>(() => new SpitterStats { FireCooldown = -0.1f });
    }

    [Fact]
    public void Brain_RejectsStatsThatCanNeverSettle()
    {
        Assert.Throws<ArgumentException>(() => new SpitterBrain(new SpitterStats { TooCloseRange = 300f, FireRange = 300f }));
        Assert.Throws<ArgumentException>(() => new SpitterBrain(new SpitterStats { AggroRange = 400f, LoseRange = 300f }));
    }
}

public class SpitterBrainTests
{
    private static readonly SpitterStats Quick = new() { FirstShotDelay = 0.5f, WindupTime = 0.3f, FireCooldown = 1f };

    [Fact]
    public void StartsPatrolling_AndWalksThePatrolWay()
    {
        var brain = new SpitterBrain();

        Assert.Equal(SpitterState.Patrolling, brain.State);
        Assert.Equal(-SpitterStats.DefaultPatrolSpeed, brain.VelocityX(-1, 0f));
    }

    [Fact]
    public void NoticesPlayer_InAggroRange_AndFacesThem()
    {
        var brain = new SpitterBrain();

        brain.Update(0.1f, true, -250f, 0f);

        Assert.Equal(SpitterState.Engaged, brain.State);
        Assert.Equal(-1, brain.Facing);
    }

    [Fact]
    public void IgnoresPlayer_OutOfRange_OrTooFarAboveOrBelow()
    {
        var brain = new SpitterBrain();

        brain.Update(0.1f, true, SpitterStats.DefaultAggroRange + 1f, 0f);
        brain.Update(0.1f, true, 100f, SpitterStats.DefaultAggroHeight + 1f);
        brain.Update(0.1f, false, 50f, 0f);

        Assert.Equal(SpitterState.Patrolling, brain.State);
    }

    [Fact]
    public void BacksAway_WhenPlayerIsTooClose()
    {
        var brain = new SpitterBrain();
        brain.Update(0.1f, true, 100f, 0f);

        // Player is to the right, so it backs off to the left.
        Assert.Equal(-SpitterStats.DefaultRetreatSpeed, brain.VelocityX(1, 100f));
    }

    [Fact]
    public void StepsCloser_WhenPlayerIsPastFireRange()
    {
        var brain = new SpitterBrain();
        brain.Update(0.1f, true, -320f, 0f);

        Assert.Equal(-SpitterStats.DefaultPatrolSpeed, brain.VelocityX(1, -320f));
    }

    [Fact]
    public void HoldsStill_AtAComfortableDistance()
    {
        var brain = new SpitterBrain();
        brain.Update(0.1f, true, 220f, 0f);

        Assert.Equal(0f, brain.VelocityX(1, 220f));
    }

    [Fact]
    public void WaitsForTheFirstShotDelay_ThenWindsUp_ThenFires()
    {
        var brain = new SpitterBrain(Quick);
        int windups = 0;
        var shots = new List<Offset2>();
        brain.WindupStarted += () => windups++;
        brain.Fired += shots.Add;

        brain.Update(0.1f, true, 200f, 0f);
        brain.Update(0.3f, true, 200f, 0f);
        Assert.Equal(SpitterState.Engaged, brain.State);
        Assert.Equal(0, windups);

        brain.Update(0.25f, true, 200f, 0f);
        Assert.Equal(SpitterState.WindingUp, brain.State);
        Assert.Equal(1, windups);
        Assert.Equal(0f, brain.VelocityX(1, 200f));

        brain.Update(0.3f, true, 210f, -20f);
        Assert.Equal(SpitterState.Engaged, brain.State);
        Assert.Single(shots);
        Assert.Equal(new Offset2(210f, -20f), shots[0]);
    }

    [Fact]
    public void AimsAtWhereThePlayerIs_WhenTheWindupEnds()
    {
        var brain = new SpitterBrain(Quick with { FirstShotDelay = 0f });
        Offset2? shot = null;
        brain.Fired += o => shot = o;

        brain.Update(0.1f, true, 200f, 0f);
        brain.Update(0.1f, true, 200f, 0f);
        brain.Update(0.1f, true, 150f, 0f);
        brain.Update(0.25f, true, -120f, 10f);

        Assert.Equal(new Offset2(-120f, 10f), shot);
        Assert.Equal(-1, brain.Facing);
    }

    [Fact]
    public void WaitsForTheCooldown_BetweenShots()
    {
        var brain = new SpitterBrain(Quick with { FirstShotDelay = 0f });
        int shots = 0;
        brain.Fired += _ => shots++;

        brain.Update(0.1f, true, 200f, 0f);
        brain.Update(0.1f, true, 200f, 0f);
        brain.Update(0.3f, true, 200f, 0f);
        Assert.Equal(1, shots);

        for (int i = 0; i < 9; i++)
        {
            brain.Update(0.1f, true, 200f, 0f);
        }

        Assert.Equal(1, shots);
        Assert.Equal(SpitterState.Engaged, brain.State);

        brain.Update(0.11f, true, 200f, 0f);
        Assert.Equal(SpitterState.WindingUp, brain.State);
        brain.Update(0.3f, true, 200f, 0f);
        Assert.Equal(2, shots);
    }

    [Fact]
    public void DoesNotFire_WhenPlayerIsPastFireRange()
    {
        var brain = new SpitterBrain(Quick with { FirstShotDelay = 0f });
        int shots = 0;
        brain.Fired += _ => shots++;

        for (int i = 0; i < 30; i++)
        {
            brain.Update(0.1f, true, 330f, 0f);
        }

        Assert.Equal(0, shots);
        Assert.Equal(SpitterState.Engaged, brain.State);
    }

    [Fact]
    public void StillFires_WhenPlayerIsTooClose()
    {
        var brain = new SpitterBrain(Quick with { FirstShotDelay = 0f });
        int shots = 0;
        brain.Fired += _ => shots++;

        for (int i = 0; i < 10; i++)
        {
            brain.Update(0.1f, true, 40f, 0f);
        }

        Assert.True(shots >= 1);
    }

    [Fact]
    public void GivesUp_WhenPlayerGetsPastLoseRange_OrDies()
    {
        var brain = new SpitterBrain();
        brain.Update(0.1f, true, 200f, 0f);
        brain.Update(0.1f, true, SpitterStats.DefaultLoseRange + 1f, 0f);
        Assert.Equal(SpitterState.Patrolling, brain.State);

        brain.Update(0.1f, true, 200f, 0f);
        brain.Update(0.1f, false, 0f, 0f);
        Assert.Equal(SpitterState.Patrolling, brain.State);
    }

    [Fact]
    public void CancelsTheShot_WhenPlayerDiesDuringTheWindup()
    {
        var brain = new SpitterBrain(Quick with { FirstShotDelay = 0f });
        int shots = 0;
        brain.Fired += _ => shots++;

        brain.Update(0.1f, true, 200f, 0f);
        brain.Update(0.1f, true, 200f, 0f);
        Assert.Equal(SpitterState.WindingUp, brain.State);
        brain.Update(0.5f, false, 0f, 0f);

        Assert.Equal(0, shots);
        Assert.Equal(SpitterState.Patrolling, brain.State);
    }

    [Fact]
    public void Reset_GoesBackToPatrolling()
    {
        var brain = new SpitterBrain();
        brain.Update(0.1f, true, 200f, 0f);

        brain.Reset();

        Assert.Equal(SpitterState.Patrolling, brain.State);
        Assert.Equal(0f, brain.CooldownLeft);
    }

    [Fact]
    public void NegativeDelta_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SpitterBrain().Update(-1f, false, 0f, 0f));
    }
}

public class ArcShotTests
{
    private const float Gravity = 900f;

    [Theory]
    [InlineData(250f, 0f)]
    [InlineData(-250f, 0f)]
    [InlineData(200f, -80f)]
    [InlineData(-150f, 60f)]
    [InlineData(20f, 0f)]
    [InlineData(0f, 0f)]
    public void AimedShot_PassesThroughTheTarget(float dx, float dy)
    {
        var target = new Offset2(dx, dy);
        Offset2 velocity = ArcShot.AimVelocity(target, 320f, Gravity);
        var shot = new ArcShot(new Offset2(0f, 0f), velocity, Gravity, 12, 5f);
        float flightTime = MathF.Max(MathF.Abs(dx) / 320f, ArcShot.MinFlightTime);

        // Step in small frames, as the game does, until the planned flight time.
        float elapsed = 0f;
        const float frame = 1f / 60f;
        while (elapsed + frame <= flightTime)
        {
            shot.Update(frame);
            elapsed += frame;
        }

        shot.Update(flightTime - elapsed);

        Assert.Equal(dx, shot.Position.X, 0.5f);
        Assert.Equal(dy, shot.Position.Y, 0.5f);
    }

    [Fact]
    public void AimedShot_ArcsUpward_ThenFalls()
    {
        Offset2 velocity = ArcShot.AimVelocity(new Offset2(250f, 0f), 320f, Gravity);
        var shot = new ArcShot(new Offset2(0f, 0f), velocity, Gravity, 12, 5f);

        Assert.True(velocity.Y < 0f);
        float highest = 0f;
        for (int i = 0; i < 40; i++)
        {
            shot.Update(1f / 60f);
            highest = MathF.Min(highest, shot.Position.Y);
        }

        Assert.True(highest < -20f);
        Assert.True(shot.Velocity.Y > 0f);
    }

    [Fact]
    public void CloseTargets_GetASlowerHigherLob()
    {
        Offset2 near = ArcShot.AimVelocity(new Offset2(30f, 0f), 320f, Gravity);
        Offset2 far = ArcShot.AimVelocity(new Offset2(250f, 0f), 320f, Gravity);

        Assert.True(MathF.Abs(near.X) < MathF.Abs(far.X));
        Assert.True(near.Y < 0f);
    }

    [Fact]
    public void PathIsTheSame_AtAnyFrameRate()
    {
        var velocity = new Offset2(300f, -400f);
        var fine = new ArcShot(new Offset2(0f, 0f), velocity, Gravity, 12, 5f);
        var coarse = new ArcShot(new Offset2(0f, 0f), velocity, Gravity, 12, 5f);

        for (int i = 0; i < 120; i++)
        {
            fine.Update(1f / 120f);
        }

        for (int i = 0; i < 20; i++)
        {
            coarse.Update(1f / 20f);
        }

        Assert.Equal(fine.Position.X, coarse.Position.X, 0.1f);
        Assert.Equal(fine.Position.Y, coarse.Position.Y, 0.1f);
    }

    [Fact]
    public void Aimed_UsesTheSpitterStats()
    {
        var stats = new SpitterStats { ShotDamage = 20, ShotLifetime = 2f };
        ArcShot shot = ArcShot.Aimed(new Offset2(10f, 5f), new Offset2(200f, 0f), stats);

        Assert.Equal(20, shot.Damage);
        Assert.Equal(2f, shot.TimeLeft);
        Assert.Equal(stats.ShotGravity, shot.Gravity);
        Assert.Equal(new Offset2(10f, 5f), shot.Position);
    }

    [Fact]
    public void HitsOnlyOnce()
    {
        var shot = new ArcShot(new Offset2(0f, 0f), new Offset2(100f, 0f), Gravity, 12, 1f);

        Assert.True(shot.TryHit());
        Assert.False(shot.TryHit());
        Assert.True(shot.IsFinished);
    }

    [Fact]
    public void StopsAtWalls_WithoutHitting()
    {
        var shot = new ArcShot(new Offset2(0f, 0f), new Offset2(100f, 0f), Gravity, 12, 1f);

        shot.HitWall();

        Assert.True(shot.IsFinished);
        Assert.False(shot.TryHit());
        Assert.Equal(new Offset2(0f, 0f), shot.Update(0.1f));
    }

    [Fact]
    public void Expires_AfterItsLifetime_AndCannotHitThen()
    {
        var shot = new ArcShot(new Offset2(0f, 0f), new Offset2(100f, 0f), 0f, 12, 0.5f);

        shot.Update(0.3f);
        Assert.False(shot.IsFinished);
        shot.Update(0.3f);

        Assert.True(shot.IsExpired);
        Assert.Equal(50f, shot.Position.X, 0.01f);
        Assert.False(shot.TryHit());
    }

    [Fact]
    public void Angle_FollowsTheVelocity()
    {
        var shot = new ArcShot(new Offset2(0f, 0f), new Offset2(100f, 0f), Gravity, 12, 1f);
        Assert.Equal(0f, shot.Angle, 0.001f);

        shot.Update(0.5f);
        Assert.True(shot.Angle > 0f);
    }

    [Fact]
    public void BadValues_Throw()
    {
        var zero = new Offset2(0f, 0f);
        Assert.Throws<ArgumentException>(() => new ArcShot(zero, new Offset2(float.NaN, 0f), Gravity, 1, 1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ArcShot(zero, zero, -1f, 1, 1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ArcShot(zero, zero, Gravity, -1, 1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ArcShot(zero, zero, Gravity, 1, 0f));
        Assert.Throws<ArgumentOutOfRangeException>(() => ArcShot.AimVelocity(zero, 0f, Gravity));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ArcShot(zero, zero, Gravity, 1, 1f).Update(-1f));
    }
}
