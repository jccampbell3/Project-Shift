namespace Shift.Core;

/// <summary>An amount of one item sitting in an inventory slot.</summary>
public readonly record struct ItemStack(Item Item, int Count);

/// <summary>
/// A bag with a limited number of slots. Each slot holds one stack of a single item, up to that item's
/// <see cref="Item.MaxStackSize"/>. Items match by <see cref="Item.Id"/>.
/// </summary>
public sealed class Inventory
{
    public const int DefaultSlotCount = 20;

    private readonly List<ItemStack?> _slots;

    public Inventory(int slotCount = DefaultSlotCount)
    {
        if (slotCount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(slotCount), slotCount, "Slot count must be greater than 0.");
        }

        _slots = new List<ItemStack?>(new ItemStack?[slotCount]);
    }

    /// <summary>Raised whenever the contents or the slot count change.</summary>
    public event Action? Changed;

    /// <summary>How many slots the inventory has.</summary>
    public int SlotCount => _slots.Count;

    /// <summary>Each slot in order. An empty slot is <c>null</c>.</summary>
    public IReadOnlyList<ItemStack?> Slots => _slots;

    /// <summary>How many slots hold nothing.</summary>
    public int FreeSlots => _slots.Count(slot => slot is null);

    /// <summary>
    /// True when every slot is in use. A full inventory can still top up a stack that isn't at its max.
    /// </summary>
    public bool IsFull => FreeSlots == 0;

    /// <summary>
    /// Adds as much of the item as fits. It first tops up stacks of the same item, then fills empty slots.
    /// </summary>
    /// <returns>The amount that didn't fit. 0 means everything was added.</returns>
    public int Add(Item item, int amount)
    {
        ArgumentNullException.ThrowIfNull(item);
        ThrowIfNegative(amount);

        int left = amount;

        for (int i = 0; i < _slots.Count && left > 0; i++)
        {
            if (_slots[i] is { } stack && stack.Item.Id == item.Id && stack.Count < stack.Item.MaxStackSize)
            {
                int moved = Math.Min(left, stack.Item.MaxStackSize - stack.Count);
                _slots[i] = stack with { Count = stack.Count + moved };
                left -= moved;
            }
        }

        for (int i = 0; i < _slots.Count && left > 0; i++)
        {
            if (_slots[i] is null)
            {
                int moved = Math.Min(left, item.MaxStackSize);
                _slots[i] = new ItemStack(item, moved);
                left -= moved;
            }
        }

        if (left != amount)
        {
            Changed?.Invoke();
        }

        return left;
    }

    /// <summary>True when the whole amount would fit, without changing anything.</summary>
    public bool CanAdd(Item item, int amount)
    {
        ArgumentNullException.ThrowIfNull(item);
        ThrowIfNegative(amount);

        int room = 0;
        foreach (var slot in _slots)
        {
            if (slot is null)
            {
                room += item.MaxStackSize;
            }
            else if (slot.Value.Item.Id == item.Id)
            {
                room += Math.Max(0, slot.Value.Item.MaxStackSize - slot.Value.Count);
            }

            if (room >= amount)
            {
                return true;
            }
        }

        return room >= amount;
    }

    /// <summary>
    /// Removes the amount if the inventory has that much. If it doesn't, nothing is removed.
    /// Stacks are taken from the last slot first, so earlier slots stay put.
    /// </summary>
    /// <returns>True when the amount was removed.</returns>
    public bool Remove(Item item, int amount)
    {
        ArgumentNullException.ThrowIfNull(item);
        ThrowIfNegative(amount);

        if (Count(item) < amount)
        {
            return false;
        }

        int left = amount;
        for (int i = _slots.Count - 1; i >= 0 && left > 0; i--)
        {
            if (_slots[i] is { } stack && stack.Item.Id == item.Id)
            {
                int taken = Math.Min(left, stack.Count);
                _slots[i] = stack.Count == taken ? null : stack with { Count = stack.Count - taken };
                left -= taken;
            }
        }

        if (amount > 0)
        {
            Changed?.Invoke();
        }

        return true;
    }

    /// <summary>Total amount of the item across all slots.</summary>
    public int Count(Item item)
    {
        ArgumentNullException.ThrowIfNull(item);

        return _slots.Sum(slot => slot is { } stack && stack.Item.Id == item.Id ? stack.Count : 0);
    }

    /// <summary>True when at least one of the item is in the inventory.</summary>
    public bool Contains(Item item) => Count(item) > 0;

    /// <summary>
    /// Empties one slot and returns what was in it, for example to move the whole stack somewhere else.
    /// </summary>
    /// <returns>The stack that was in the slot, or <c>null</c> if it was already empty.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="index"/> isn't a slot.</exception>
    public ItemStack? TakeSlot(int index)
    {
        if (index < 0 || index >= _slots.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(index), index, $"Slot must be between 0 and {_slots.Count - 1}.");
        }

        ItemStack? taken = _slots[index];
        if (taken is not null)
        {
            _slots[index] = null;
            Changed?.Invoke();
        }

        return taken;
    }

    /// <summary>Empties every slot. The slot count stays the same.</summary>
    /// <returns>Everything that was removed, in slot order.</returns>
    public IReadOnlyList<ItemStack> Clear()
    {
        var removed = new List<ItemStack>();
        for (int i = 0; i < _slots.Count; i++)
        {
            if (_slots[i] is { } stack)
            {
                removed.Add(stack);
                _slots[i] = null;
            }
        }

        if (removed.Count > 0)
        {
            Changed?.Invoke();
        }

        return removed;
    }

    /// <summary>Replaces every slot with the given stacks, for example when loading a save.</summary>
    /// <exception cref="ArgumentException">Thrown when the number of slots doesn't match <see cref="SlotCount"/>.</exception>
    internal void Restore(IReadOnlyList<ItemStack?> slots)
    {
        if (slots.Count != _slots.Count)
        {
            throw new ArgumentException($"Expected {_slots.Count} slots but got {slots.Count}.", nameof(slots));
        }

        for (int i = 0; i < slots.Count; i++)
        {
            _slots[i] = slots[i];
        }

        Changed?.Invoke();
    }

    /// <summary>
    /// Empties the inventory and sets it back to <paramref name="slotCount"/> slots (the starting size by default),
    /// for example when a new game starts. Unlike <see cref="Clear"/>, it can also remove slots a bag added.
    /// </summary>
    public void ResetSlots(int slotCount = DefaultSlotCount)
    {
        if (slotCount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(slotCount), slotCount, "Slot count must be greater than 0.");
        }

        _slots.Clear();
        _slots.AddRange(new ItemStack?[slotCount]);
        Changed?.Invoke();
    }

    /// <summary>Adds empty slots at the end, for example from a bag upgrade.</summary>
    public void AddSlots(int extraSlots)
    {
        if (extraSlots <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(extraSlots), extraSlots, "Extra slots must be greater than 0.");
        }

        _slots.AddRange(new ItemStack?[extraSlots]);
        Changed?.Invoke();
    }

    private static void ThrowIfNegative(int amount)
    {
        if (amount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), amount, "Amount cannot be negative.");
        }
    }
}
