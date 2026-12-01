namespace Shift.Core;

/// <summary>
/// Every kind of item the game knows about, looked up by <see cref="Item.Id"/>. A save file only stores
/// item ids, so loading one uses the catalog to turn each id back into its <see cref="Item"/>.
/// This class has no Godot references.
/// </summary>
public sealed class ItemCatalog
{
    private readonly Dictionary<string, Item> _items = new();

    public ItemCatalog(params Item[] items)
    {
        ArgumentNullException.ThrowIfNull(items);
        foreach (var item in items)
        {
            Add(item);
        }
    }

    /// <summary>A catalog with every item currently in the game. New items must be added here to be saved.</summary>
    public static ItemCatalog CreateDefault() => new(
        LootTables.Coin,
        LootTables.CopperOre,
        LootTables.RiftShard,
        LootTables.ShiftCrystal,
        LootTables.VoidBlade,
        ForagingSkill.Herb,
        ForagingSkill.Wood,
        MiningSkill.IronOre,
        MiningSkill.Obsidian,
        ForagingSkill.Glowcap,
        ForagingSkill.EmberBloom,
        Consumables.HealingSalve,
        Consumables.GlowcapTonic);

    /// <summary>How many items are in the catalog.</summary>
    public int Count => _items.Count;

    /// <summary>Adds an item.</summary>
    /// <exception cref="ArgumentException">Thrown when an item with the same id is already in the catalog.</exception>
    public void Add(Item item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (!_items.TryAdd(item.Id, item))
        {
            throw new ArgumentException($"The catalog already has an item with id '{item.Id}'.", nameof(item));
        }
    }

    /// <summary>Finds an item by id. Returns false for an unknown or empty id.</summary>
    public bool TryGet(string? id, out Item? item)
    {
        if (id is null)
        {
            item = null;
            return false;
        }

        return _items.TryGetValue(id, out item);
    }
}
