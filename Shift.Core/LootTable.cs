namespace Shift.Core;

/// <summary>
/// One possible reward in a <see cref="LootTable"/>: which item, how many, and how likely it is
/// compared with the other entries.
/// </summary>
public sealed class LootEntry
{
    /// <summary>
    /// Creates an entry. Fails if the item is missing, the quantities are below 1 or out of
    /// order, or the weight is below 1.
    /// </summary>
    /// <param name="item">The item this entry drops.</param>
    /// <param name="minQuantity">Fewest of the item that can drop (at least 1).</param>
    /// <param name="maxQuantity">Most of the item that can drop (at least <paramref name="minQuantity"/>).</param>
    /// <param name="weight">
    /// How likely this entry is. An entry with weight 20 drops twice as often as one with weight 10.
    /// </param>
    public LootEntry(Item item, int minQuantity, int maxQuantity, int weight)
    {
        ArgumentNullException.ThrowIfNull(item);

        if (minQuantity < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(minQuantity), minQuantity, "Min quantity must be at least 1.");
        }

        if (maxQuantity < minQuantity)
        {
            throw new ArgumentOutOfRangeException(nameof(maxQuantity), maxQuantity, "Max quantity cannot be less than min quantity.");
        }

        if (weight < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(weight), weight, "Weight must be at least 1.");
        }

        Item = item;
        MinQuantity = minQuantity;
        MaxQuantity = maxQuantity;
        Weight = weight;
    }

    /// <summary>The item this entry drops.</summary>
    public Item Item { get; }

    /// <summary>Fewest of the item that can drop.</summary>
    public int MinQuantity { get; }

    /// <summary>Most of the item that can drop.</summary>
    public int MaxQuantity { get; }

    /// <summary>How likely this entry is compared with the others in its table.</summary>
    public int Weight { get; }
}

/// <summary>The result of one roll: which item dropped and how many.</summary>
/// <param name="Item">The item that dropped.</param>
/// <param name="Quantity">How many dropped.</param>
public readonly record struct LootDrop(Item Item, int Quantity);

/// <summary>
/// A list of possible rewards where each entry's chance is its weight divided by the total weight.
/// Bosses and normal enemies can each have their own table.
/// </summary>
/// <remarks>
/// A roll picks a number from 0 up to (but not including) the total weight, then walks the
/// entries adding up their weights until the running total passes that number. Rolls only use the
/// <see cref="Random"/> they are given, so the same seed always gives the same drops.
/// </remarks>
public sealed class LootTable
{
    private readonly LootEntry[] _entries;

    /// <summary>Creates a table. Fails if there are no entries or an entry is missing.</summary>
    public LootTable(params LootEntry[] entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        if (entries.Length == 0)
        {
            throw new ArgumentException("A loot table needs at least one entry.", nameof(entries));
        }

        if (entries.Any(entry => entry is null))
        {
            throw new ArgumentException("Loot entries cannot be null.", nameof(entries));
        }

        _entries = entries.ToArray();
        var total = _entries.Sum(entry => (long)entry.Weight);
        if (total > int.MaxValue)
        {
            throw new ArgumentException("The total weight is too large.", nameof(entries));
        }

        TotalWeight = (int)total;
    }

    /// <summary>The entries in the order they were given.</summary>
    public IReadOnlyList<LootEntry> Entries => _entries;

    /// <summary>The sum of every entry's weight.</summary>
    public int TotalWeight { get; }

    /// <summary>The chance (0 to 1) that one roll picks <paramref name="entry"/>.</summary>
    public double ChanceOf(LootEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (!_entries.Contains(entry))
        {
            throw new ArgumentException("The entry is not in this table.", nameof(entry));
        }

        return (double)entry.Weight / TotalWeight;
    }

    /// <summary>Rolls once using a new <see cref="Random"/> made from <paramref name="seed"/>.</summary>
    public LootDrop Roll(int seed) => Roll(new Random(seed));

    /// <summary>
    /// Rolls once: picks an entry by weight, then a quantity between its min and max (both included).
    /// </summary>
    public LootDrop Roll(Random random)
    {
        ArgumentNullException.ThrowIfNull(random);

        var entry = PickEntry(random);
        var quantity = random.Next(entry.MinQuantity, entry.MaxQuantity + 1);
        return new LootDrop(entry.Item, quantity);
    }

    /// <summary>Picks one entry by weight.</summary>
    public LootEntry PickEntry(Random random)
    {
        ArgumentNullException.ThrowIfNull(random);

        var roll = random.Next(TotalWeight);
        foreach (var entry in _entries)
        {
            if (roll < entry.Weight)
            {
                return entry;
            }

            roll -= entry.Weight;
        }

        // Unreachable: roll is always less than the total weight.
        return _entries[^1];
    }
}
