using Shift.Core;

namespace Shift.Tests;

public class BatStatsTests
{
    [Fact]
    public void Defaults_MatchConstants()
    {
        var stats = new BatStats();

        Assert.Equal(BatStats.DefaultMaxHealth, stats.MaxHealth);
        Assert.Equal(BatStats.DefaultSwoopDamage, stats.SwoopDamage);
        Assert.Equal(BatStats.DefaultKillXp, stats.KillXp);
        Assert.Equal(BatStats.DefaultHoverHeight, stats.HoverHeight);
        Assert.Equal(BatStats.DefaultWindupTime, stats.WindupTime);
        Assert.Equal(BatStats.DefaultSwoopCooldown, stats.SwoopCooldown);
    }

    [Fact]
    public void Defaults_SwoopHitsHarderThanTouching_AndReachesThePlayerBelow()
    {
        var stats = new BatStats();

        Assert.True(stats.SwoopDamage > stats.ContactDamage);
        Assert.True(stats.AggroBelow > stats.HoverHeight);
        Assert.True(stats.SwoopRange <= stats.AggroRange);
        Assert.True(stats.SwoopSpeed * stats.MaxSwoopTime > stats.HoverHeight);
    }

    [Fact]
    public void BadValues_Throw()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new BatStats { MaxHealth = 0 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new BatStats { SwoopDamage = -1 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new BatStats { SwoopSpeed = 0f });
        Assert.Throws<ArgumentOutOfRangeException>(() => new BatStats { HoverHeight = -1f });
        Assert.Throws<ArgumentOutOfRangeException>(() => new BatStats { WindupTime = float.NaN });
        Assert.Throws<ArgumentException>(() => new BatBrain(new BatStats { AggroRange = 400f, LoseRange = 300f }));
        Assert.Throws<ArgumentOutOfRangeException>(() => new BatBrain(null, 0));
    }
}

public class BatBrainTests
{
    private static readonly BatStats Quick = new() { FirstSwoopDelay = 0f, WindupTime = 0.3f, SwoopCooldown = 1f };
    private static readonly Offset2 Home = new(0f, 0f);
    private static readonly Offset2 Below = new(100f, 140f);
    private static readonly Offset2 FarAway = new(2000f, 0f);

    [Fact]
    public void StartsHovering_AndDriftsThePatrolWay()
    {
        var brain = new BatBrain(null, -1);

        Assert.Equal(BatState.Hovering, brain.State);
        Assert.False(brain.IsAggro);
        Assert.Equal(new Offset2(-BatStats.DefaultHoverSpeed, 0f), brain.Velocity(FarAway, Home));
    }

    [Fact]
    public void TurnsAround_AtTheEndOfItsPatrolRange()
    {
        var brain = new BatBrain();

        brain.Update(0.1f, false, FarAway, new Offset2(BatStats.DefaultPatrolRange + 1f, 0f));

        Assert.Equal(-1, brain.PatrolDirection);
    }

    [Fact]
    public void TurnsAround_WhenItHitsAWallWhileHovering()
    {
        var brain = new BatBrain();

        brain.Blocked();

        Assert.Equal(-1, brain.PatrolDirection);
        Assert.Equal(-1, brain.Facing);
    }

    [Fact]
    public void HoldsHoverHeight_WhileHovering()
    {
        var brain = new BatBrain();

        Assert.True(brain.Velocity(FarAway, new Offset2(0f, 30f)).Y < 0f);
        Assert.True(brain.Velocity(FarAway, new Offset2(0f, -30f)).Y > 0f);
        Assert.Equal(0f, brain.Velocity(FarAway, Home).Y);
    }

    [Fact]
    public void NoticesAPlayerBelow_AndFacesThem()
    {
        var brain = new BatBrain(null, 1);

        brain.Update(0.1f, true, new Offset2(-150f, 140f), Home);

        Assert.True(brain.HasNoticed);
        Assert.True(brain.IsAggro);
        Assert.Equal(-1, brain.Facing);
    }

    [Fact]
    public void IgnoresAPlayerFarAbove_OrFarAway_OrDead()
    {
        var brain = new BatBrain();

        brain.Update(0.1f, true, new Offset2(50f, -BatStats.DefaultAggroAbove - 1f), Home);
        brain.Update(0.1f, true, new Offset2(BatStats.DefaultAggroRange + 1f, 140f), Home);
        brain.Update(0.1f, false, Below, Home);

        Assert.False(brain.HasNoticed);
        Assert.Equal(BatState.Hovering, brain.State);
    }

    [Fact]
    public void FollowsThePlayerSideways_ButNotPastItsLeash()
    {
        var brain = new BatBrain();
        brain.Update(0.1f, true, new Offset2(250f, 140f), Home);

        Assert.Equal(BatStats.DefaultHoverSpeed, brain.Velocity(new Offset2(250f, 140f), Home).X);

        var atLeash = new Offset2(BatStats.DefaultLeashRange, 0f);
        Assert.Equal(0f, brain.Velocity(new Offset2(BatStats.DefaultLeashRange + 100f, 140f), atLeash).X);
    }

    [Fact]
    public void WaitsForTheFirstSwoopDelay_AfterNoticing()
    {
        var brain = new BatBrain();

        brain.Update(0.1f, true, Below, Home);
        Assert.Equal(BatState.Hovering, brain.State);

        brain.Update(0.3f, true, Below, Home);
        Assert.Equal(BatState.Hovering, brain.State);

        brain.Update(0.25f, true, Below, Home);
        Assert.Equal(BatState.WindingUp, brain.State);
    }

    [Fact]
    public void WindsUp_StandingStill_WithTheTargetLockedAtTheStart()
    {
        var brain = new BatBrain(Quick);
        int windups = 0;
        brain.WindupStarted += () => windups++;

        brain.Update(0.1f, true, Below, Home);
        Assert.Equal(BatState.WindingUp, brain.State);
        Assert.Equal(1, windups);
        Assert.Equal(Below, brain.SwoopTarget);

        // The player moves away during the glow; the target stays where they were.
        brain.Update(0.1f, true, new Offset2(-50f, 140f), Home);
        Assert.Equal(Below, brain.SwoopTarget);
        Assert.Equal(new Offset2(0f, 0f), brain.Velocity(new Offset2(-50f, 140f), Home));
    }

    [Fact]
    public void Swoops_TowardTheLockedTarget_AtSwoopSpeed_AndHitsHarder()
    {
        var brain = new BatBrain(Quick);
        int swoops = 0;
        brain.SwoopStarted += () => swoops++;
        brain.Update(0.1f, true, Below, Home);
        Assert.Equal(Quick.ContactDamage, brain.CurrentDamage);

        brain.Update(0.35f, true, new Offset2(-50f, 140f), Home);

        Assert.Equal(BatState.Swooping, brain.State);
        Assert.Equal(1, swoops);
        Assert.Equal(Quick.SwoopDamage, brain.CurrentDamage);
        Offset2 v = brain.Velocity(new Offset2(-50f, 140f), Home);
        Assert.Equal(Quick.SwoopSpeed, v.Length, 0.01f);
        Assert.True(v.X > 0f && v.Y > 0f);
    }

    [Fact]
    public void SwoopEnds_WhenItArrives()
    {
        BatBrain brain = Swooping();

        brain.Update(0.01f, true, Below, new Offset2(Below.X - 3f, Below.Y - 3f));

        Assert.Equal(BatState.Returning, brain.State);
        Assert.Equal(Quick.ContactDamage, brain.CurrentDamage);
    }

    [Fact]
    public void SwoopEnds_AfterTheTimeLimit()
    {
        BatBrain brain = Swooping();

        brain.Update(Quick.MaxSwoopTime + 0.01f, true, Below, new Offset2(0f, 50f));

        Assert.Equal(BatState.Returning, brain.State);
    }

    [Fact]
    public void SwoopEnds_WhenBlocked()
    {
        BatBrain brain = Swooping();
        brain.Blocked();
        Assert.Equal(BatState.Returning, brain.State);

        BatBrain other = Swooping();
        other.StopSwoop();
        Assert.Equal(BatState.Returning, other.State);
    }

    [Fact]
    public void FliesBackUp_ThenHovers_WithACooldown()
    {
        BatBrain brain = Swooping();
        brain.StopSwoop();

        Assert.Equal(new Offset2(0f, -Quick.ReturnSpeed), brain.Velocity(Below, new Offset2(60f, 90f)));

        brain.Update(0.1f, true, Below, new Offset2(60f, 40f));
        Assert.Equal(BatState.Returning, brain.State);

        brain.Update(0.1f, true, Below, new Offset2(60f, 3f));
        Assert.Equal(BatState.Hovering, brain.State);
        Assert.Equal(Quick.SwoopCooldown, brain.CooldownLeft);
    }

    [Fact]
    public void WaitsForTheCooldown_BeforeTheNextSwoop()
    {
        BatBrain brain = Swooping();
        brain.StopSwoop();
        brain.Update(0.1f, true, Below, Home);
        Assert.Equal(BatState.Hovering, brain.State);

        brain.Update(0.5f, true, Below, Home);
        Assert.Equal(BatState.Hovering, brain.State);

        brain.Update(0.6f, true, Below, Home);
        Assert.Equal(BatState.WindingUp, brain.State);
    }

    [Fact]
    public void GivesUp_WhenThePlayerGetsAway()
    {
        var brain = new BatBrain();
        brain.Update(0.1f, true, Below, Home);

        brain.Update(0.1f, true, new Offset2(BatStats.DefaultLoseRange + 1f, 140f), Home);

        Assert.False(brain.HasNoticed);
        Assert.False(brain.IsAggro);
    }

    [Fact]
    public void CancelsTheSwoop_WhenThePlayerDiesDuringTheWindup()
    {
        var brain = new BatBrain(Quick);
        int swoops = 0;
        brain.SwoopStarted += () => swoops++;
        brain.Update(0.1f, true, Below, Home);

        brain.Update(0.5f, false, Below, Home);

        // It was already at hover height, so the climb back ends at once.
        Assert.Equal(0, swoops);
        Assert.Equal(BatState.Hovering, brain.State);
        Assert.False(brain.IsAggro);
    }

    [Fact]
    public void Simulated_SwoopReachesTheSpotThePlayerWasAt_ThenReturnsToHoverHeight()
    {
        var brain = new BatBrain();
        var bat = Home;
        var player = new Offset2(120f, 140f);
        float closest = float.MaxValue;
        bool returned = false;
        const float dt = 1f / 60f;

        for (int i = 0; i < 240; i++)
        {
            brain.Update(dt, true, player, bat);
            Offset2 v = brain.Velocity(player, bat);
            bat = new Offset2(bat.X + (v.X * dt), bat.Y + (v.Y * dt));
            closest = MathF.Min(closest, new Offset2(player.X - bat.X, player.Y - bat.Y).Length);
            if (closest < 15f && brain.State == BatState.Hovering)
            {
                returned = true;
                break;
            }
        }

        Assert.True(closest < 15f, $"closest {closest}");
        Assert.True(returned);
        Assert.True(MathF.Abs(bat.Y) <= 8f, $"bat y {bat.Y}");
    }

    [Fact]
    public void NegativeDelta_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new BatBrain().Update(-1f, false, Home, Home));
    }

    private static BatBrain Swooping()
    {
        var brain = new BatBrain(Quick);
        brain.Update(0.1f, true, Below, Home);
        brain.Update(0.35f, true, Below, Home);
        Assert.Equal(BatState.Swooping, brain.State);
        return brain;
    }
}

public class BatSpawnTests
{
    [Fact]
    public void Lift_IsTheFullHoverHeight_UnderAnOpenSky()
    {
        Assert.Equal(140f, BatSpawn.Lift(float.PositiveInfinity, 140f));
        Assert.Equal(140f, BatSpawn.Lift(500f, 140f));
    }

    [Fact]
    public void Lift_KeepsHeadroom_UnderALowCeiling()
    {
        Assert.Equal(76f, BatSpawn.Lift(100f, 140f));
        Assert.Equal(0f, BatSpawn.Lift(10f, 140f));
    }

    [Fact]
    public void Lift_RejectsBadValues()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => BatSpawn.Lift(-1f, 140f));
        Assert.Throws<ArgumentOutOfRangeException>(() => BatSpawn.Lift(100f, -1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => BatSpawn.Lift(100f, 140f, float.NaN));
    }

    [Fact]
    public void AirSeed_DiffersFromTheRiftSeed()
    {
        for (int seed = -5; seed < 50; seed++)
        {
            Assert.NotEqual(seed, RiftEnemies.AirSeed(seed));
            Assert.Equal(RiftEnemies.AirSeed(seed), RiftEnemies.AirSeed(seed));
        }
    }

    [Fact]
    public void AirPass_FillsAboutTheFillChance_AndAlwaysAtLeastOneBat()
    {
        var points = Enumerable.Range(0, 20).Select(i => new SpawnPoint(i, 0, SpawnKind.Air)).ToArray();
        var filler = new SpawnFiller(new[] { new SpawnTable(SpawnKind.Air, 0.5, RiftEnemies.Bat) });

        int total = 0;
        for (int seed = 0; seed < 200; seed++)
        {
            var results = filler.Fill(RiftEnemies.AirSeed(seed), points);
            Assert.NotEmpty(results);
            Assert.All(results, r => Assert.Equal(RiftEnemies.Bat, r.ContentId));
            total += results.Count;
        }

        Assert.InRange(total / (200.0 * points.Length), 0.4, 0.6);
    }
}
