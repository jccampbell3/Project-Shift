namespace Shift.Core;

/// <summary>
/// The weapon upgrades sold in the hub shop. Each tier's <see cref="UpgradeTier.Bonus"/> is extra
/// melee damage added to the base swing before the Combat skill bonus is applied.
/// </summary>
public static class WeaponTiers
{
    /// <summary>Shop track id for weapons.</summary>
    public const string TrackId = "weapon";

    /// <summary>Name of the sword the player starts with.</summary>
    public const string StartingWeapon = "Rusty Sword";

    /// <summary>Builds a fresh weapon track at level 0. Each save/game state owns its own copy.</summary>
    public static UpgradeTrack CreateTrack() => new(
        TrackId,
        StartingWeapon,
        new UpgradeTier("Copper Sword", 5,
            new ItemCost(LootTables.Coin, 20),
            new ItemCost(LootTables.CopperOre, 10)),
        new UpgradeTier("Rift Sword", 12,
            new ItemCost(LootTables.Coin, 60),
            new ItemCost(LootTables.CopperOre, 20),
            new ItemCost(LootTables.RiftShard, 3)),
        new UpgradeTier("Shift Blade", 20,
            new ItemCost(LootTables.Coin, 150),
            new ItemCost(LootTables.RiftShard, 8),
            new ItemCost(LootTables.ShiftCrystal, 2)));
}
