namespace Shift.Core;

/// <summary>
/// Armor sold in the hub shop. Each tier's <see cref="UpgradeTier.Bonus"/> is extra max health
/// added on top of the player's base max health.
/// </summary>
public static class ArmorTiers
{
    /// <summary>Shop track id for armor.</summary>
    public const string TrackId = "armor";

    /// <summary>Name of the armor the player starts with.</summary>
    public const string StartingArmor = "Cloth Shirt";

    /// <summary>Builds a fresh armor track at level 0.</summary>
    public static UpgradeTrack CreateTrack() => new(
        TrackId,
        StartingArmor,
        new UpgradeTier("Padded Vest", 25,
            new ItemCost(LootTables.Coin, 25),
            new ItemCost(ForagingSkill.Herb, 10)),
        new UpgradeTier("Copper Mail", 50,
            new ItemCost(LootTables.Coin, 60),
            new ItemCost(LootTables.CopperOre, 20)),
        new UpgradeTier("Rift Plate", 100,
            new ItemCost(LootTables.Coin, 150),
            new ItemCost(LootTables.RiftShard, 6),
            new ItemCost(LootTables.ShiftCrystal, 1)));

    /// <summary>Max health with the current armor: <paramref name="baseMaxHealth"/> plus the tier bonus.</summary>
    public static int MaxHealthFor(UpgradeTrack armor, int baseMaxHealth)
    {
        ArgumentNullException.ThrowIfNull(armor);
        return baseMaxHealth + armor.CurrentBonus;
    }
}

/// <summary>
/// Gathering tools sold in the hub shop. Each tier's <see cref="UpgradeTier.Bonus"/> is how many
/// percent faster Mining and Foraging gathers are. It stacks with the skill's own level bonus.
/// </summary>
public static class ToolTiers
{
    /// <summary>Shop track id for tools.</summary>
    public const string TrackId = "tools";

    /// <summary>Name of the tools the player starts with.</summary>
    public const string StartingTools = "Worn Tools";

    /// <summary>Builds a fresh tool track at level 0.</summary>
    public static UpgradeTrack CreateTrack() => new(
        TrackId,
        StartingTools,
        new UpgradeTier("Sturdy Tools", 20,
            new ItemCost(LootTables.Coin, 20),
            new ItemCost(ForagingSkill.Wood, 10)),
        new UpgradeTier("Copper Tools", 40,
            new ItemCost(LootTables.Coin, 50),
            new ItemCost(LootTables.CopperOre, 15),
            new ItemCost(ForagingSkill.Wood, 10)),
        new UpgradeTier("Rift Tools", 75,
            new ItemCost(LootTables.Coin, 120),
            new ItemCost(LootTables.RiftShard, 5)));

    /// <summary>
    /// Gather speed multiplier for <see cref="ResourceNode.StartGather"/>: 1 with the starting
    /// tools, 1.2 at +20%, and so on. Gather time is divided by this.
    /// </summary>
    public static float SpeedFor(UpgradeTrack tools)
    {
        ArgumentNullException.ThrowIfNull(tools);
        return 1f + tools.CurrentBonus / 100f;
    }
}

/// <summary>
/// Bags sold in the hub shop. Each tier's <see cref="UpgradeTier.Bonus"/> is the total number of
/// extra inventory slots over the starting <see cref="Inventory.DefaultSlotCount"/>.
/// </summary>
public static class BagTiers
{
    /// <summary>Shop track id for bags.</summary>
    public const string TrackId = "bag";

    /// <summary>Name of the bag the player starts with.</summary>
    public const string StartingBag = "Small Pouch";

    /// <summary>Builds a fresh bag track at level 0.</summary>
    public static UpgradeTrack CreateTrack() => new(
        TrackId,
        StartingBag,
        new UpgradeTier("Satchel", 5,
            new ItemCost(LootTables.Coin, 15),
            new ItemCost(ForagingSkill.Herb, 10)),
        new UpgradeTier("Backpack", 10,
            new ItemCost(LootTables.Coin, 40),
            new ItemCost(ForagingSkill.Wood, 20)),
        new UpgradeTier("Rift Pack", 20,
            new ItemCost(LootTables.Coin, 100),
            new ItemCost(LootTables.RiftShard, 4)));

    /// <summary>Slot count the current bag gives: <paramref name="baseSlots"/> plus the tier bonus.</summary>
    public static int SlotCountFor(UpgradeTrack bag, int baseSlots = Inventory.DefaultSlotCount)
    {
        ArgumentNullException.ThrowIfNull(bag);
        return baseSlots + bag.CurrentBonus;
    }

    /// <summary>
    /// Adds empty slots until the inventory has at least as many as the current bag gives.
    /// Safe to call again after every purchase or load: slots are never removed or added twice.
    /// </summary>
    /// <returns>How many slots were added.</returns>
    public static int ApplyTo(UpgradeTrack bag, Inventory inventory, int baseSlots = Inventory.DefaultSlotCount)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        int missing = SlotCountFor(bag, baseSlots) - inventory.SlotCount;
        if (missing <= 0)
        {
            return 0;
        }

        inventory.AddSlots(missing);
        return missing;
    }
}
