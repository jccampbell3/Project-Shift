namespace Shift.Core;

/// <summary>
/// Storage in the hub. Unlike the <see cref="Inventory"/>, it has no slots and no stack limit:
/// each kind of item is one entry with a total amount. Items match by <see cref="Item.Id"/>.
/// Dying in a rift empties it through <see cref="DeathPenalty"/>; only <see cref="KeepSlots"/> survive.
/// </summary>
public sealed class Bank
{
    // A list instead of a dictionary so entries keep the order they were first deposited in,
    // which keeps the bank UI stable.
    private readonly List<ItemStack> _entries = new();

    /// <summary>Raised whenever the contents change.</summary>
    public event Action? Changed;

    /// <summary>Every item in the bank, in the order it was first deposited. Amounts are always above 0.</summary>
    public IReadOnlyList<ItemStack> Items => _entries;

    /// <summary>True when the bank holds nothing.</summary>
    public bool IsEmpty => _entries.Count == 0;

    /// <summary>
    /// Moves the amount from the inventory into the bank. If the inventory doesn't have that much,
    /// nothing moves.
    /// </summary>
    /// <returns>True when the amount was deposited.</returns>
    public bool Deposit(Inventory inventory, Item item, int amount)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(item);
        ThrowIfNegative(amount);

        // Check before removing anything, so a failed deposit never loses items.
        if (Count(item) > int.MaxValue - amount)
        {
            throw new InvalidOperationException($"The bank can't hold more than {int.MaxValue} of {item.Name}.");
        }

        if (!inventory.Remove(item, amount))
        {
            return false;
        }

        Store(item, amount);
        return true;
    }

    /// <summary>Moves every one of the item the inventory carries into the bank.</summary>
    /// <returns>The amount deposited.</returns>
    public int DepositAll(Inventory inventory, Item item)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(item);

        int amount = inventory.Count(item);
        Deposit(inventory, item, amount);
        return amount;
    }

    /// <summary>
    /// Moves up to the amount from the bank into the inventory. The bank only gives what it has, and
    /// anything the inventory has no room for stays in the bank.
    /// </summary>
    /// <returns>The amount that actually moved into the inventory.</returns>
    public int Withdraw(Inventory inventory, Item item, int amount)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(item);
        ThrowIfNegative(amount);

        int requested = Math.Min(amount, Count(item));
        if (requested == 0)
        {
            return 0;
        }

        int leftover = inventory.Add(item, requested);
        int moved = requested - leftover;
        if (moved > 0)
        {
            Take(item, moved);
        }

        return moved;
    }

    /// <summary>Withdraws as much of the item as the inventory has room for.</summary>
    /// <returns>The amount that moved into the inventory.</returns>
    public int WithdrawAll(Inventory inventory, Item item) => Withdraw(inventory, item, Count(item));

    /// <summary>Total amount of the item in the bank.</summary>
    public int Count(Item item)
    {
        ArgumentNullException.ThrowIfNull(item);

        int index = IndexOf(item);
        return index < 0 ? 0 : _entries[index].Count;
    }

    /// <summary>True when at least one of the item is in the bank.</summary>
    public bool Contains(Item item) => Count(item) > 0;

    /// <summary>Empties the bank, for example on death.</summary>
    /// <returns>Everything that was removed, in deposit order.</returns>
    public IReadOnlyList<ItemStack> Clear()
    {
        var removed = _entries.ToList();
        if (removed.Count > 0)
        {
            _entries.Clear();
            Changed?.Invoke();
        }

        return removed;
    }

    /// <summary>
    /// Adds stacks straight into the bank, for example when loading a save. Stacks of the same item are
    /// merged, and a total that would pass <see cref="int.MaxValue"/> stops there.
    /// </summary>
    internal void Restore(IEnumerable<ItemStack> stacks)
    {
        foreach (var stack in stacks)
        {
            int index = IndexOf(stack.Item);
            if (index < 0)
            {
                _entries.Add(stack);
            }
            else
            {
                long total = (long)_entries[index].Count + stack.Count;
                _entries[index] = _entries[index] with { Count = (int)Math.Min(total, int.MaxValue) };
            }
        }

        Changed?.Invoke();
    }

    private void Store(Item item, int amount)
    {
        if (amount == 0)
        {
            return;
        }

        int index = IndexOf(item);
        if (index < 0)
        {
            _entries.Add(new ItemStack(item, amount));
        }
        else
        {
            _entries[index] = _entries[index] with { Count = _entries[index].Count + amount };
        }

        Changed?.Invoke();
    }

    private void Take(Item item, int amount)
    {
        int index = IndexOf(item);
        int remaining = _entries[index].Count - amount;
        if (remaining == 0)
        {
            _entries.RemoveAt(index);
        }
        else
        {
            _entries[index] = _entries[index] with { Count = remaining };
        }

        Changed?.Invoke();
    }

    private int IndexOf(Item item) => _entries.FindIndex(entry => entry.Item.Id == item.Id);

    private static void ThrowIfNegative(int amount)
    {
        if (amount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), amount, "Amount cannot be negative.");
        }
    }
}
