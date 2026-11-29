namespace Shift.Core;

/// <summary>
/// Describes a kind of item, such as "Copper Ore". It holds no amount; the inventory tracks how many
/// the player carries. Items with the same <see cref="Id"/> stack together.
/// </summary>
public sealed record Item
{
    /// <summary>Stack size for items that don't say otherwise.</summary>
    public const int DefaultMaxStackSize = 50;

    public Item(string id, string name, int maxStackSize = DefaultMaxStackSize)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new ArgumentException("Item id cannot be empty.", nameof(id));
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Item name cannot be empty.", nameof(name));
        }

        if (maxStackSize <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxStackSize), maxStackSize, "Max stack size must be greater than 0.");
        }

        Id = id;
        Name = name;
        MaxStackSize = maxStackSize;
    }

    /// <summary>Unique key for this kind of item, for example <c>"copper_ore"</c>.</summary>
    public string Id { get; }

    /// <summary>Name shown to the player.</summary>
    public string Name { get; }

    /// <summary>Most of this item one inventory slot can hold. A value of 1 means it doesn't stack.</summary>
    public int MaxStackSize { get; }
}
