namespace Shift.Core;

/// <summary>
/// Loot lying on the ground, waiting for the player to pick it up. Picking it up moves as much
/// as fits into the inventory; anything that doesn't fit stays on the ground for later.
/// This class has no Godot references.
/// </summary>
public sealed class LootPickup
{
    /// <summary>Creates a pickup holding <paramref name="quantity"/> of <paramref name="item"/>.</summary>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="item"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="quantity"/> is below 1.</exception>
    public LootPickup(Item item, int quantity)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (quantity < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(quantity), quantity, "Quantity must be at least 1.");
        }

        Item = item;
        Remaining = quantity;
    }

    /// <summary>Creates a pickup holding a loot table roll.</summary>
    public LootPickup(LootDrop drop)
        : this(drop.Item, drop.Quantity)
    {
    }

    /// <summary>The item on the ground.</summary>
    public Item Item { get; }

    /// <summary>How many are still on the ground.</summary>
    public int Remaining { get; private set; }

    /// <summary>True once everything has been picked up.</summary>
    public bool IsEmpty => Remaining == 0;

    /// <summary>
    /// Moves as much as fits into <paramref name="inventory"/>.
    /// </summary>
    /// <returns>How many were picked up (0 if the inventory is full or the pickup is empty).</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="inventory"/> is null.</exception>
    public int Collect(Inventory inventory)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        if (IsEmpty)
        {
            return 0;
        }

        int leftover = inventory.Add(Item, Remaining);
        int collected = Remaining - leftover;
        Remaining = leftover;
        return collected;
    }
}
