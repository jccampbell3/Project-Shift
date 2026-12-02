namespace Shift.Core;

/// <summary>The loot tables used in the game.</summary>
public static class LootTables
{
    /// <summary>Coins, the most common reward.</summary>
    public static readonly Item Coin = new("coin", "Coin", maxStackSize: 1000);

    /// <summary>Copper ore, the same item mined from ore nodes.</summary>
    public static readonly Item CopperOre = new("copper_ore", "Copper Ore");

    /// <summary>A shard left behind when a rift boss falls.</summary>
    public static readonly Item RiftShard = new("rift_shard", "Rift Shard");

    /// <summary>An uncommon crystal from rift bosses.</summary>
    public static readonly Item ShiftCrystal = new("shift_crystal", "Shift Crystal");

    /// <summary>The very rare, high-value mini-boss drop. It does not stack.</summary>
    public static readonly Item VoidBlade = new("void_blade", "Void Blade", maxStackSize: 1);

    /// <summary>The very rare entry in <see cref="MiniBoss"/> (15 of 1000 weight, a 1.5% chance).</summary>
    public static readonly LootEntry MiniBossRareEntry = new(VoidBlade, 1, 1, 15);

    /// <summary>
    /// What the rift mini-boss drops. Weights add up to 1000, so each weight is the chance in
    /// tenths of a percent: coins 45%, copper ore 30%, rift shards 15%, shift crystal 8.5%,
    /// Void Blade 1.5%.
    /// </summary>
    public static readonly LootTable MiniBoss = new(
        new LootEntry(Coin, 10, 25, 450),
        new LootEntry(CopperOre, 3, 6, 300),
        new LootEntry(RiftShard, 1, 3, 150),
        new LootEntry(ShiftCrystal, 1, 1, 85),
        MiniBossRareEntry);

    /// <summary>
    /// What a treasure chest rolls (2-3 times per chest). Weights add up to 1000: coins 40%, copper ore 25%,
    /// rift shards 20%, a Healing Salve 10%, shift crystal 5%.
    /// </summary>
    public static readonly LootTable Treasure = new(
        new LootEntry(Coin, 15, 35, 400),
        new LootEntry(CopperOre, 2, 5, 250),
        new LootEntry(RiftShard, 1, 2, 200),
        new LootEntry(Consumables.HealingSalve, 1, 1, 100),
        new LootEntry(ShiftCrystal, 1, 1, 50));

    /// <summary>
    /// What an elite enemy's extra loot roll gives. Weights add up to 1000: coins 50%, copper ore 30%,
    /// rift shards 15%, shift crystal 5%.
    /// </summary>
    public static readonly LootTable Elite = new(
        new LootEntry(Coin, 10, 20, 500),
        new LootEntry(CopperOre, 2, 4, 300),
        new LootEntry(RiftShard, 1, 2, 150),
        new LootEntry(ShiftCrystal, 1, 1, 50));
}
