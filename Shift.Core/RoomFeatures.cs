namespace Shift.Core;

/// <summary>Damage numbers for the hazards placed in rift rooms.</summary>
public static class RoomHazards
{
    /// <summary>Damage from touching a spike strip. Less than lava (20), since spikes are smaller and more common.</summary>
    public const int SpikeDamage = 15;

    /// <summary>How hard spikes bounce the player up and off them, in pixels per second.</summary>
    public const float SpikeBounceSpeed = 420f;
}

/// <summary>
/// A treasure chest in a dead-end rift room. It opens once and gives <see cref="MinRolls"/> to <see cref="MaxRolls"/>
/// rolls of <see cref="LootTables.Treasure"/>, with rolls of the same item added together. This class has no Godot references.
/// </summary>
public sealed class TreasureChest
{
    public const int MinRolls = 2;
    public const int MaxRolls = 3;

    public TreasureChest(LootTable? table = null)
    {
        Table = table ?? LootTables.Treasure;
    }

    /// <summary>The table the chest rolls.</summary>
    public LootTable Table { get; }

    /// <summary>True once the chest has been opened. It never closes again.</summary>
    public bool IsOpen { get; private set; }

    /// <summary>Fires once, when the chest opens, with what it gave.</summary>
    public event Action<IReadOnlyList<LootDrop>>? Opened;

    /// <summary>
    /// Opens the chest and returns its loot, one entry per item. Returns an empty list if it was already open.
    /// </summary>
    public IReadOnlyList<LootDrop> TryOpen(Random random)
    {
        ArgumentNullException.ThrowIfNull(random);
        if (IsOpen)
        {
            return Array.Empty<LootDrop>();
        }

        IsOpen = true;
        int rolls = random.Next(MinRolls, MaxRolls + 1);
        var totals = new List<LootDrop>();
        for (int i = 0; i < rolls; i++)
        {
            LootDrop drop = Table.Roll(random);
            int existing = totals.FindIndex(d => d.Item == drop.Item);
            if (existing >= 0)
            {
                totals[existing] = totals[existing] with { Quantity = totals[existing].Quantity + drop.Quantity };
            }
            else
            {
                totals.Add(drop);
            }
        }

        Opened?.Invoke(totals);
        return totals;
    }
}

/// <summary>
/// An ambush in a rift room: the first time the player walks in, enemies appear. It only ever fires once.
/// This class has no Godot references.
/// </summary>
public sealed class AmbushTrigger
{
    /// <summary>True once the ambush has gone off.</summary>
    public bool IsTriggered { get; private set; }

    /// <summary>Fires once, when the ambush goes off.</summary>
    public event Action? Triggered;

    /// <summary>Sets off the ambush. Returns true the first time and false after that.</summary>
    public bool TryTrigger()
    {
        if (IsTriggered)
        {
            return false;
        }

        IsTriggered = true;
        Triggered?.Invoke();
        return true;
    }
}
