namespace Shift.Core;

/// <summary>
/// A few protected slots that survive death. Each slot holds one stack of any item, the same as an
/// <see cref="Inventory"/> slot. Items move in and out as whole stacks.
/// Keep slots are separate from the inventory, so <see cref="DeathPenalty"/> never touches them.
/// This class has no Godot references.
/// </summary>
public sealed class KeepSlots
{
    /// <summary>How many keep slots the player starts with.</summary>
    public const int DefaultSlotCount = 3;

    private readonly ItemStack?[] _slots;

    public KeepSlots(int slotCount = DefaultSlotCount)
    {
        if (slotCount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(slotCount), slotCount, "Slot count must be greater than 0.");
        }

        _slots = new ItemStack?[slotCount];
    }

    /// <summary>Raised whenever the contents change.</summary>
    public event Action? Changed;

    /// <summary>How many keep slots there are.</summary>
    public int SlotCount => _slots.Length;

    /// <summary>Each slot in order. An empty slot is <c>null</c>.</summary>
    public IReadOnlyList<ItemStack?> Slots => _slots;

    /// <summary>How many slots hold nothing.</summary>
    public int FreeSlots => _slots.Count(slot => slot is null);

    /// <summary>True when every keep slot is in use.</summary>
    public bool IsFull => FreeSlots == 0;

    /// <summary>
    /// Moves the whole stack in an inventory slot into the first empty keep slot.
    /// If the inventory slot is empty or every keep slot is full, nothing moves.
    /// </summary>
    /// <returns>True when the stack was moved.</returns>
    public bool StoreFrom(Inventory inventory, int inventorySlot)
    {
        ArgumentNullException.ThrowIfNull(inventory);

        int keepSlot = Array.FindIndex(_slots, slot => slot is null);
        if (keepSlot < 0 || inventory.Slots[inventorySlot] is null)
        {
            return false;
        }

        _slots[keepSlot] = inventory.TakeSlot(inventorySlot);
        Changed?.Invoke();
        return true;
    }

    /// <summary>
    /// Moves a keep slot's stack back into the inventory. Whatever doesn't fit stays in the keep slot,
    /// so nothing is ever lost.
    /// </summary>
    /// <returns>How many items moved into the inventory.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="keepSlot"/> isn't a slot.</exception>
    public int RetrieveTo(Inventory inventory, int keepSlot)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        if (keepSlot < 0 || keepSlot >= _slots.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(keepSlot), keepSlot, $"Slot must be between 0 and {_slots.Length - 1}.");
        }

        if (_slots[keepSlot] is not { } stack)
        {
            return 0;
        }

        int leftover = inventory.Add(stack.Item, stack.Count);
        int moved = stack.Count - leftover;
        if (moved == 0)
        {
            return 0;
        }

        _slots[keepSlot] = leftover == 0 ? null : stack with { Count = leftover };
        Changed?.Invoke();
        return moved;
    }

    /// <summary>Replaces every keep slot with the given stacks, for example when loading a save.</summary>
    /// <exception cref="ArgumentException">Thrown when the number of slots doesn't match <see cref="SlotCount"/>.</exception>
    internal void Restore(IReadOnlyList<ItemStack?> slots)
    {
        if (slots.Count != _slots.Length)
        {
            throw new ArgumentException($"Expected {_slots.Length} slots but got {slots.Count}.", nameof(slots));
        }

        for (int i = 0; i < slots.Count; i++)
        {
            _slots[i] = slots[i];
        }

        Changed?.Invoke();
    }

    /// <summary>Total amount of the item across all keep slots.</summary>
    public int Count(Item item)
    {
        ArgumentNullException.ThrowIfNull(item);

        return _slots.Sum(slot => slot is { } stack && stack.Item.Id == item.Id ? stack.Count : 0);
    }
}
