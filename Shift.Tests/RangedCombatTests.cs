using Shift.Core;

namespace Shift.Tests;

public class RangedStatsTests
{
    [Fact]
    public void Defaults_MatchConstants()
    {
        var stats = new RangedStats();

        Assert.Equal(RangedStats.DefaultDamage, stats.Damage);
        Assert.Equal(RangedStats.DefaultSpeed, stats.Speed);
        Assert.Equal(RangedStats.DefaultLifetime, stats.Lifetime);
        Assert.Equal(RangedStats.DefaultCooldown, stats.Cooldown);
    }

    [Fact]
    public void Defaults_HitForLessThanMelee_AndHaveNoCooldown()
    {
        var ranged = new RangedStats();
        var melee = new MeleeStats();

        Assert.True(ranged.Damage < melee.Damage);
        Assert.Equal(0f, ranged.Cooldown);
    }

    [Fact]
    public void DefaultAttack_FiresOnEveryClick()
    {
        var attack = new RangedAttack(new RangedStats());
        for (int i = 0; i < 5; i++)
        {
            Assert.True(attack.TryFire());
        }

        Assert.True(attack.IsReady);
    }

    [Fact]
    public void Range_IsSpeedTimesLifetime()
    {
        var stats = new RangedStats { Speed = 500f, Lifetime = 2f };

        Assert.Equal(1000f, stats.Range);
    }

    [Fact]
    public void NegativeDamage_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new RangedStats { Damage = -1 });
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(-5f)]
    [InlineData(float.NaN)]
    public void NonPositiveSpeed_Throws(float speed)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new RangedStats { Speed = speed });
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(-1f)]
    [InlineData(float.NaN)]
    public void NonPositiveLifetime_Throws(float lifetime)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new RangedStats { Lifetime = lifetime });
    }

    [Theory]
    [InlineData(-0.1f)]
    [InlineData(float.NaN)]
    public void BadCooldown_Throws(float cooldown)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new RangedStats { Cooldown = cooldown });
    }

    [Fact]
    public void ZeroCooldown_IsAllowed()
    {
        Assert.Equal(0f, new RangedStats { Cooldown = 0f }.Cooldown);
    }

    [Fact]
    public void WithBonusDamage_AddsFlatDamage_AndLeavesOriginalAlone()
    {
        var baseStats = new RangedStats { Damage = 6 };

        var upgraded = baseStats.WithBonusDamage(7);

        Assert.Equal(13, upgraded.Damage);
        Assert.Equal(6, baseStats.Damage);
        Assert.Equal(baseStats.Speed, upgraded.Speed);
    }

    [Fact]
    public void WithBonusDamage_Negative_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new RangedStats().WithBonusDamage(-1));
    }

    [Theory]
    [InlineData(6, 1.0f, 6)]
    [InlineData(6, 1.5f, 9)]
    [InlineData(5, 1.5f, 8)] // 7.5 rounds up
    [InlineData(6, 0f, 0)]
    public void WithDamageMultiplier_RoundsHalfUp(int damage, float multiplier, int expected)
    {
        Assert.Equal(expected, new RangedStats { Damage = damage }.WithDamageMultiplier(multiplier).Damage);
    }

    [Fact]
    public void WithDamageMultiplier_Negative_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new RangedStats().WithDamageMultiplier(-1f));
    }
}

public class RangedAttackTests
{
    [Fact]
    public void NullStats_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new RangedAttack(null!));
    }

    [Fact]
    public void StartsReady()
    {
        var attack = new RangedAttack(new RangedStats());

        Assert.True(attack.IsReady);
        Assert.Equal(0f, attack.CooldownLeft);
    }

    [Fact]
    public void TryFire_StartsCooldown_AndBlocksTheNextShot()
    {
        var attack = new RangedAttack(new RangedStats { Cooldown = 0.5f });

        Assert.True(attack.TryFire());
        Assert.False(attack.IsReady);
        Assert.Equal(0.5f, attack.CooldownLeft);
        Assert.False(attack.TryFire());
    }

    [Fact]
    public void AfterCooldown_CanFireAgain()
    {
        var attack = new RangedAttack(new RangedStats { Cooldown = 0.5f });
        attack.TryFire();

        attack.Update(0.3f);
        Assert.False(attack.TryFire());

        attack.Update(0.2f);
        Assert.True(attack.TryFire());
    }

    [Fact]
    public void Update_NeverGoesBelowZero()
    {
        var attack = new RangedAttack(new RangedStats { Cooldown = 0.5f });
        attack.TryFire();

        attack.Update(10f);

        Assert.Equal(0f, attack.CooldownLeft);
    }

    [Fact]
    public void ZeroCooldown_FiresEveryTime()
    {
        var attack = new RangedAttack(new RangedStats { Cooldown = 0f });

        Assert.True(attack.TryFire());
        Assert.True(attack.TryFire());
    }

    [Theory]
    [InlineData(-0.1f)]
    [InlineData(float.NaN)]
    public void Update_BadDelta_Throws(float delta)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new RangedAttack(new RangedStats()).Update(delta));
    }
}

public class ProjectileTests
{
    private static readonly RangedStats Stats = new() { Damage = 6, Speed = 100f, Lifetime = 1f };

    [Fact]
    public void NewProjectile_StartsAtStart_WithStatsCopied()
    {
        var projectile = new Projectile(new Offset2(10f, 20f), new Offset2(1f, 0f), Stats);

        Assert.Equal(new Offset2(10f, 20f), projectile.Position);
        Assert.Equal(100f, projectile.Speed);
        Assert.Equal(6, projectile.Damage);
        Assert.Equal(1f, projectile.TimeLeft);
        Assert.False(projectile.IsFinished);
    }

    [Fact]
    public void Direction_IsNormalized()
    {
        var projectile = new Projectile(new Offset2(0f, 0f), new Offset2(3f, 4f), Stats);

        Assert.Equal(0.6f, projectile.Direction.X, 5);
        Assert.Equal(0.8f, projectile.Direction.Y, 5);
    }

    [Fact]
    public void ZeroDirection_Throws()
    {
        Assert.Throws<ArgumentException>(() => new Projectile(new Offset2(0f, 0f), new Offset2(0f, 0f), Stats));
    }

    [Fact]
    public void NaNDirection_Throws()
    {
        Assert.Throws<ArgumentException>(() => new Projectile(new Offset2(0f, 0f), new Offset2(float.NaN, 1f), Stats));
    }

    [Fact]
    public void NullStats_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new Projectile(new Offset2(0f, 0f), new Offset2(1f, 0f), null!));
    }

    [Fact]
    public void Update_MovesAlongDirectionAtSpeed()
    {
        var projectile = new Projectile(new Offset2(0f, 0f), new Offset2(0f, -1f), Stats);

        Offset2 step = projectile.Update(0.25f);

        Assert.Equal(0f, step.X, 5);
        Assert.Equal(-25f, step.Y, 5);
        Assert.Equal(-25f, projectile.Position.Y, 5);
        Assert.Equal(0.75f, projectile.TimeLeft, 5);
    }

    [Fact]
    public void Angle_MatchesDirection()
    {
        var right = new Projectile(new Offset2(0f, 0f), new Offset2(1f, 0f), Stats);
        var down = new Projectile(new Offset2(0f, 0f), new Offset2(0f, 1f), Stats);

        Assert.Equal(0f, right.Angle, 5);
        Assert.Equal(MathF.PI / 2f, down.Angle, 5);
    }

    [Fact]
    public void ExpiresAfterLifetime_AndNeverFliesPastItsRange()
    {
        var projectile = new Projectile(new Offset2(0f, 0f), new Offset2(1f, 0f), Stats);

        for (int i = 0; i < 7; i++)
        {
            projectile.Update(0.3f); // 2.1 s in total, more than the 1 s lifetime
        }

        Assert.True(projectile.IsExpired);
        Assert.True(projectile.IsFinished);
        Assert.Equal(Stats.Range, projectile.Position.X, 3);
    }

    [Fact]
    public void ExpiredProjectile_DoesNotMove_OrHit()
    {
        var projectile = new Projectile(new Offset2(0f, 0f), new Offset2(1f, 0f), Stats);
        projectile.Update(1f);

        Offset2 step = projectile.Update(0.5f);

        Assert.Equal(new Offset2(0f, 0f), step);
        Assert.False(projectile.TryHit());
    }

    [Fact]
    public void TryHit_SucceedsOnce_ThenFinishes()
    {
        var projectile = new Projectile(new Offset2(0f, 0f), new Offset2(1f, 0f), Stats);

        Assert.True(projectile.TryHit());
        Assert.True(projectile.HasHit);
        Assert.True(projectile.IsFinished);
        Assert.False(projectile.TryHit());
    }

    [Fact]
    public void ProjectileThatHit_StopsMoving()
    {
        var projectile = new Projectile(new Offset2(5f, 5f), new Offset2(1f, 0f), Stats);
        projectile.TryHit();

        projectile.Update(0.5f);

        Assert.Equal(new Offset2(5f, 5f), projectile.Position);
    }

    [Fact]
    public void HitWall_FinishesWithoutAHit()
    {
        var projectile = new Projectile(new Offset2(0f, 0f), new Offset2(1f, 0f), Stats);

        projectile.HitWall();

        Assert.True(projectile.IsFinished);
        Assert.False(projectile.TryHit());
    }

    [Theory]
    [InlineData(-0.1f)]
    [InlineData(float.NaN)]
    public void Update_BadDelta_Throws(float delta)
    {
        var projectile = new Projectile(new Offset2(0f, 0f), new Offset2(1f, 0f), Stats);

        Assert.Throws<ArgumentOutOfRangeException>(() => projectile.Update(delta));
    }
}

public class RangedTiersTests
{
    private static Inventory RichInventory()
    {
        var inventory = new Inventory(20);
        inventory.Add(LootTables.Coin, 1000);
        inventory.Add(LootTables.CopperOre, 50);
        inventory.Add(ForagingSkill.Wood, 50);
        inventory.Add(LootTables.RiftShard, 50);
        inventory.Add(LootTables.ShiftCrystal, 10);
        return inventory;
    }

    [Fact]
    public void CreateTrack_StartsWithSlingshot_AndThreeTiers()
    {
        var track = RangedTiers.CreateTrack();

        Assert.Equal(RangedTiers.TrackId, track.Id);
        Assert.Equal(RangedTiers.StartingWeapon, track.CurrentName);
        Assert.Equal(0, track.Level);
        Assert.Equal(0, track.CurrentBonus);
        Assert.Equal(3, track.MaxLevel);
    }

    [Fact]
    public void EachTier_GivesMoreDamageThanTheLast()
    {
        var bonuses = RangedTiers.CreateTrack().Tiers.Select(t => t.Bonus).ToList();

        Assert.True(bonuses[0] > 0);
        for (int i = 1; i < bonuses.Count; i++)
        {
            Assert.True(bonuses[i] > bonuses[i - 1]);
        }
    }

    [Fact]
    public void TrackId_DiffersFromEveryOtherShopTrack()
    {
        var ids = new[] { WeaponTiers.TrackId, ArmorTiers.TrackId, ToolTiers.TrackId, BagTiers.TrackId };

        Assert.DoesNotContain(RangedTiers.TrackId, ids);
    }

    [Fact]
    public void BuyingEveryTier_RaisesProjectileDamage_AndUsesUpResources()
    {
        var track = RangedTiers.CreateTrack();
        var shop = new Shop(track);
        var inventory = RichInventory();
        int coinsBefore = inventory.Count(LootTables.Coin);
        int lastDamage = new RangedStats().WithBonusDamage(track.CurrentBonus).Damage;

        for (int i = 0; i < track.MaxLevel; i++)
        {
            Assert.Equal(PurchaseResult.Purchased, shop.TryPurchase(RangedTiers.TrackId, inventory));
            int damage = new RangedStats().WithBonusDamage(track.CurrentBonus).Damage;
            Assert.True(damage > lastDamage);
            lastDamage = damage;
        }

        Assert.True(track.IsMaxed);
        Assert.Equal(PurchaseResult.MaxTier, shop.TryPurchase(RangedTiers.TrackId, inventory));
        Assert.True(inventory.Count(LootTables.Coin) < coinsBefore);
    }

    [Fact]
    public void FirstTier_CannotBeBoughtWithAnEmptyInventory()
    {
        var track = RangedTiers.CreateTrack();

        Assert.Equal(PurchaseResult.NotEnoughResources, new Shop(track).TryPurchase(RangedTiers.TrackId, new Inventory()));
        Assert.Equal(0, track.Level);
    }

    [Fact]
    public void RangedTier_IsSaved_AndRestored()
    {
        var skills = new SkillSet();
        CombatSkill.AddTo(skills);
        var ranged = RangedTiers.CreateTrack();
        var shop = new Shop(WeaponTiers.CreateTrack(), ranged);
        shop.TryPurchase(RangedTiers.TrackId, RichInventory());
        shop.TryPurchase(RangedTiers.TrackId, RichInventory());

        var data = SaveData.Capture(skills, new Inventory(), new Bank(), new KeepSlots(), shop);
        string json = SaveSerializer.ToJson(data);

        var loadedRanged = RangedTiers.CreateTrack();
        var loadedShop = new Shop(WeaponTiers.CreateTrack(), loadedRanged);
        SaveLoadResult result = SaveSerializer.FromJson(json);
        result.Data!.ApplyTo(new SkillSet(), new Inventory(), new Bank(), new KeepSlots(), loadedShop, ItemCatalog.CreateDefault());

        Assert.Equal(2, loadedRanged.Level);
    }

    [Fact]
    public void OldSaveWithoutRangedTrack_LoadsAtTheStartingWeapon()
    {
        var oldShop = new Shop(WeaponTiers.CreateTrack());
        var data = SaveData.Capture(new SkillSet(), new Inventory(), new Bank(), new KeepSlots(), oldShop);

        var ranged = RangedTiers.CreateTrack();
        var report = data.ApplyTo(new SkillSet(), new Inventory(), new Bank(), new KeepSlots(),
            new Shop(WeaponTiers.CreateTrack(), ranged), ItemCatalog.CreateDefault());

        Assert.Equal(0, ranged.Level);
        Assert.Empty(report.Warnings);
    }

    [Fact]
    public void Death_DoesNotLoseTheRangedTier()
    {
        var ranged = RangedTiers.CreateTrack();
        new Shop(ranged).TryPurchase(RangedTiers.TrackId, RichInventory());
        var skills = new SkillSet();
        CombatSkill.AddTo(skills);

        DeathPenalty.Apply(new Inventory(), new Bank(), skills);

        Assert.Equal(1, ranged.Level);
    }
}

public class CombatSkillRangedTests
{
    [Fact]
    public void ScaleRanged_AtLevelOne_KeepsDamage()
    {
        var combat = CombatSkill.AddTo(new SkillSet());

        Assert.Equal(RangedStats.DefaultDamage, combat.ScaleRanged(new RangedStats()).Damage);
    }

    [Fact]
    public void ScaleRanged_UsesTheSameBonusAsMelee()
    {
        var combat = CombatSkill.AddTo(new SkillSet());
        combat.AwardEvent(XpCurve.TotalXpForLevel(10));
        float bonus = (float)combat.Skill.GetBonus();

        int ranged = combat.ScaleRanged(new RangedStats { Damage = 20 }).Damage;
        int melee = combat.ScaleMelee(new MeleeStats { Damage = 20 }).Damage;

        Assert.True(bonus > 1f);
        Assert.Equal(melee, ranged);
        Assert.True(ranged > 20);
    }

    [Fact]
    public void ScaleRanged_DoesNotChangeBaseStats()
    {
        var combat = CombatSkill.AddTo(new SkillSet());
        combat.AwardEvent(XpCurve.TotalXpForLevel(10));
        var baseStats = new RangedStats();

        combat.ScaleRanged(baseStats);

        Assert.Equal(RangedStats.DefaultDamage, baseStats.Damage);
    }

    [Fact]
    public void ScaleRanged_Null_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => CombatSkill.AddTo(new SkillSet()).ScaleRanged(null!));
    }

    [Fact]
    public void RangedHit_GivesTheSameHitXpAsMelee()
    {
        var combat = CombatSkill.AddTo(new SkillSet());

        combat.AwardHit();

        Assert.Equal(CombatSkill.XpPerHit, combat.Skill.Xp);
    }
}
