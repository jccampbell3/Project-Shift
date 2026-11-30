using Shift.Core;

namespace Shift.Tests;

public class WeaponTiersTests
{
    private static Inventory RichInventory()
    {
        var inventory = new Inventory(20);
        inventory.Add(LootTables.Coin, 1000);
        inventory.Add(LootTables.CopperOre, 50);
        inventory.Add(LootTables.RiftShard, 50);
        inventory.Add(LootTables.ShiftCrystal, 10);
        return inventory;
    }

    [Fact]
    public void CreateTrack_StartsWithRustySword_AndThreeTiers()
    {
        var track = WeaponTiers.CreateTrack();

        Assert.Equal(WeaponTiers.TrackId, track.Id);
        Assert.Equal(WeaponTiers.StartingWeapon, track.CurrentName);
        Assert.Equal(0, track.Level);
        Assert.Equal(3, track.MaxLevel);
    }

    [Fact]
    public void CreateTrack_ReturnsSeparateCopies()
    {
        var first = WeaponTiers.CreateTrack();
        var second = WeaponTiers.CreateTrack();
        new Shop(first).TryPurchase(WeaponTiers.TrackId, RichInventory());

        Assert.Equal(1, first.Level);
        Assert.Equal(0, second.Level);
    }

    [Fact]
    public void EachTier_GivesMoreDamageThanTheLast()
    {
        var bonuses = WeaponTiers.CreateTrack().Tiers.Select(t => t.Bonus).ToList();

        Assert.True(bonuses[0] > 0);
        for (int i = 1; i < bonuses.Count; i++)
        {
            Assert.True(bonuses[i] > bonuses[i - 1]);
        }
    }

    [Fact]
    public void PurchasedTier_IncreasesMeleeDamage()
    {
        var track = WeaponTiers.CreateTrack();
        var shop = new Shop(track);
        var inventory = RichInventory();
        var baseStats = new MeleeStats();
        int before = baseStats.WithBonusDamage(track.CurrentBonus).Damage;

        Assert.Equal(PurchaseResult.Purchased, shop.TryPurchase(WeaponTiers.TrackId, inventory));
        int after = baseStats.WithBonusDamage(track.CurrentBonus).Damage;

        Assert.Equal(MeleeStats.DefaultDamage, before);
        Assert.Equal(MeleeStats.DefaultDamage + 5, after); // Copper Sword
    }

    [Fact]
    public void WeaponBonus_IsAddedBeforeCombatSkillScaling()
    {
        var track = WeaponTiers.CreateTrack();
        new Shop(track).TryPurchase(WeaponTiers.TrackId, RichInventory());
        var combat = new CombatSkill(new Skill("Combat", _ => 1.5));

        var stats = combat.ScaleMelee(new MeleeStats().WithBonusDamage(track.CurrentBonus));

        Assert.Equal(23, stats.Damage); // (10 + 5) * 1.5 = 22.5, rounds up
    }

    [Fact]
    public void AllTiers_CanBeBought_ThenFinalTierStops()
    {
        var track = WeaponTiers.CreateTrack();
        var shop = new Shop(track);
        var inventory = RichInventory();

        for (int i = 0; i < track.MaxLevel; i++)
        {
            Assert.Equal(PurchaseResult.Purchased, shop.TryPurchase(WeaponTiers.TrackId, inventory));
        }

        Assert.Equal("Shift Blade", track.CurrentName);
        Assert.Equal(PurchaseResult.MaxTier, shop.TryPurchase(WeaponTiers.TrackId, inventory));
    }

    [Fact]
    public void FirstTier_CannotBeBought_WithEmptyInventory()
    {
        var track = WeaponTiers.CreateTrack();

        Assert.Equal(PurchaseResult.NotEnoughResources, new Shop(track).TryPurchase(WeaponTiers.TrackId, new Inventory()));
        Assert.Equal(0, track.Level);
    }
}
