namespace Shift.Core;

/// <summary>
/// Builds random rift layouts from a pool of room chunks. A layout always goes, left to right:
/// start room, some middle rooms, an exit room, the boss room, then another exit room.
/// A rift made without a boss (a special rift) is just the start room, middle rooms and one exit room.
/// Rooms are only joined when one room's exit height matches the next room's entry height.
/// </summary>
/// <remarks>
/// The same seed with the same room pool always gives the same layout, because the generator
/// only draws random numbers from <see cref="Random"/> made with that seed.
/// When a random choice leads to a dead end (no room fits the next spot), the generator steps
/// back and tries another room, so it only fails when no valid layout exists at all.
/// </remarks>
public sealed class RiftGenerator
{
    /// <summary>The default fewest middle rooms in a rift.</summary>
    public const int DefaultMinMiddleRooms = 3;

    /// <summary>The default most middle rooms in a rift.</summary>
    public const int DefaultMaxMiddleRooms = 6;

    private readonly RoomDefinition[] _rooms;

    /// <summary>
    /// Creates a generator. Fails if the pool is empty, has two rooms with the same ID, is missing
    /// a start, exit or boss room (or middle rooms when at least one is needed), or the middle-room
    /// range is negative or backwards. With <paramref name="includeBoss"/> false the layouts have no
    /// boss room, so the pool doesn't need one.
    /// </summary>
    public RiftGenerator(
        IEnumerable<RoomDefinition> rooms,
        int minMiddleRooms = DefaultMinMiddleRooms,
        int maxMiddleRooms = DefaultMaxMiddleRooms,
        bool includeBoss = true)
    {
        ArgumentNullException.ThrowIfNull(rooms);

        if (minMiddleRooms < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(minMiddleRooms), "Cannot have fewer than 0 middle rooms.");
        }

        if (maxMiddleRooms < minMiddleRooms)
        {
            throw new ArgumentOutOfRangeException(nameof(maxMiddleRooms), "The most middle rooms cannot be below the fewest.");
        }

        _rooms = rooms.ToArray();
        if (_rooms.Length == 0)
        {
            throw new ArgumentException("The room pool is empty.", nameof(rooms));
        }

        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (RoomDefinition room in _rooms)
        {
            ArgumentNullException.ThrowIfNull(room, nameof(rooms));
            if (!ids.Add(room.Id))
            {
                throw new ArgumentException($"Two rooms share the ID '{room.Id}'.", nameof(rooms));
            }
        }

        RequireTag(RoomTags.Start);
        RequireTag(RoomTags.Exit);
        if (includeBoss)
        {
            RequireTag(RoomTags.Boss);
        }

        if (minMiddleRooms > 0 || maxMiddleRooms > 0)
        {
            RequireTag(RoomTags.Middle);
        }

        MinMiddleRooms = minMiddleRooms;
        MaxMiddleRooms = maxMiddleRooms;
        IncludesBoss = includeBoss;
    }

    /// <summary>True if layouts end with a boss room and a second exit; false for a special rift.</summary>
    public bool IncludesBoss { get; }

    /// <summary>The fewest middle rooms a layout can have.</summary>
    public int MinMiddleRooms { get; }

    /// <summary>The most middle rooms a layout can have.</summary>
    public int MaxMiddleRooms { get; }

    /// <summary>Every room in the pool.</summary>
    public IReadOnlyList<RoomDefinition> Rooms => _rooms;

    /// <summary>
    /// Builds the layout for this seed. Fails if the rooms' heights make every layout impossible.
    /// </summary>
    public RiftLayout Generate(int seed)
    {
        if (TryGenerate(seed, out RiftLayout? layout))
        {
            return layout;
        }

        throw new InvalidOperationException(
            "No valid rift can be built from these rooms: their entry and exit heights never line up " +
            "from a start room through to a final exit.");
    }

    /// <summary>
    /// Builds the layout for this seed, or returns false if the rooms' heights make every layout
    /// impossible.
    /// </summary>
    public bool TryGenerate(int seed, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out RiftLayout? layout)
    {
        var random = new Random(seed);
        int wanted = random.Next(MinMiddleRooms, MaxMiddleRooms + 1);

        // Try the randomly picked number of middle rooms first. If that can't work, try the
        // nearest other counts so a tight room pool still gets a rift.
        foreach (int middleCount in CountsNearest(wanted))
        {
            string[] slots = BuildSlots(middleCount);
            var picked = new RoomDefinition[slots.Length];
            var deadEnds = new HashSet<(int Slot, int Height)>();

            if (Fill(0, slots, picked, random, deadEnds))
            {
                layout = new RiftLayout(seed, picked);
                return true;
            }
        }

        layout = null;
        return false;
    }

    /// <summary>
    /// Fills slot <paramref name="index"/> and every slot after it, stepping back on dead ends.
    /// <paramref name="deadEnds"/> remembers (slot, height) pairs already shown to fail, so each
    /// is only explored once and generation stays fast.
    /// </summary>
    private bool Fill(int index, string[] slots, RoomDefinition[] picked, Random random, HashSet<(int, int)> deadEnds)
    {
        if (index == slots.Length)
        {
            return true;
        }

        int? neededHeight = index == 0 ? null : picked[index - 1].ExitHeight;
        if (neededHeight is int height && deadEnds.Contains((index, height)))
        {
            return false;
        }

        List<RoomDefinition> candidates = _rooms
            .Where(r => FitsSlot(r, slots[index]) && (neededHeight == null || r.EntryHeight == neededHeight))
            .ToList();
        Shuffle(candidates, random);

        foreach (RoomDefinition room in candidates)
        {
            picked[index] = room;
            if (Fill(index + 1, slots, picked, random, deadEnds))
            {
                return true;
            }
        }

        if (neededHeight is int failedHeight)
        {
            deadEnds.Add((index, failedHeight));
        }

        return false;
    }

    /// <summary>
    /// True if the room may go in a slot. Boss rooms only go in the boss slot, so a layout never
    /// ends up with two bosses.
    /// </summary>
    private static bool FitsSlot(RoomDefinition room, string slotTag)
    {
        if (!room.HasTag(slotTag))
        {
            return false;
        }

        return slotTag == RoomTags.Boss || !room.HasTag(RoomTags.Boss);
    }

    private string[] BuildSlots(int middleCount)
    {
        var slots = new List<string> { RoomTags.Start };
        for (int i = 0; i < middleCount; i++)
        {
            slots.Add(RoomTags.Middle);
        }

        slots.Add(RoomTags.Exit);
        if (IncludesBoss)
        {
            slots.Add(RoomTags.Boss);
            slots.Add(RoomTags.Exit);
        }

        return slots.ToArray();
    }

    /// <summary>The allowed middle-room counts, starting at <paramref name="wanted"/> and moving outward.</summary>
    private IEnumerable<int> CountsNearest(int wanted)
    {
        yield return wanted;
        for (int step = 1; wanted - step >= MinMiddleRooms || wanted + step <= MaxMiddleRooms; step++)
        {
            if (wanted - step >= MinMiddleRooms)
            {
                yield return wanted - step;
            }

            if (wanted + step <= MaxMiddleRooms)
            {
                yield return wanted + step;
            }
        }
    }

    /// <summary>Fisher-Yates shuffle using the seeded random, so the order is repeatable.</summary>
    private static void Shuffle(List<RoomDefinition> list, Random random)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = random.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    private void RequireTag(string tag)
    {
        if (!_rooms.Any(r => FitsSlot(r, tag)))
        {
            throw new ArgumentException($"The room pool has no '{tag}' room.", "rooms");
        }
    }
}
