namespace Shift.Core;

/// <summary>
/// The tags a room chunk can have. A tag says where in a rift the room may be placed.
/// A room can have more than one tag.
/// </summary>
public static class RoomTags
{
    /// <summary>The first room of a rift, where the player arrives.</summary>
    public const string Start = "start";

    /// <summary>A normal room between the start and the pre-boss exit.</summary>
    public const string Middle = "middle";

    /// <summary>A room with a rift exit. One sits just before the boss and one just after it.</summary>
    public const string Exit = "exit";

    /// <summary>The boss room.</summary>
    public const string Boss = "boss";

    /// <summary>A room for the end of a side branch. Dead ends use a middle room when none is tagged side.</summary>
    public const string Side = "side";

    /// <summary>A dead-end room with a treasure chest. Only ever placed at the end of a side branch.</summary>
    public const string Treasure = "treasure";

    /// <summary>A room built for going up or down (shafts, corners, drops). For grouping only; the doors decide where it fits.</summary>
    public const string Vertical = "vertical";

    /// <summary>A room with spikes or lava. For grouping only.</summary>
    public const string Hazard = "hazard";

    /// <summary>A room whose enemies appear when the player walks in. For grouping only.</summary>
    public const string Ambush = "ambush";
}

/// <summary>
/// One room chunk a rift can be built from. Rooms join left to right: the player leaves a room
/// through its right side at <see cref="ExitHeight"/> and enters the next room through its left
/// side at <see cref="EntryHeight"/>. Two rooms can only join when those heights match.
/// </summary>
/// <remarks>
/// Heights are whole-number levels (0 = ground, 1 = one step up, and so on), not pixels, so the
/// Godot side decides how tall a level is.
/// </remarks>
public sealed class RoomDefinition
{
    private readonly HashSet<string> _tags;

    /// <summary>Creates a room. Fails if the ID is blank, a height is negative, or it has no tags.</summary>
    /// <param name="id">A short unique key, such as "cave_start".</param>
    /// <param name="entryHeight">The height of the opening on the left side.</param>
    /// <param name="exitHeight">The height of the opening on the right side.</param>
    /// <param name="tags">Where the room may be placed, from <see cref="RoomTags"/>.</param>
    public RoomDefinition(string id, int entryHeight, int exitHeight, params string[] tags)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new ArgumentException("Room ID cannot be blank.", nameof(id));
        }

        if (entryHeight < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(entryHeight), "Entry height cannot be negative.");
        }

        if (exitHeight < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(exitHeight), "Exit height cannot be negative.");
        }

        ArgumentNullException.ThrowIfNull(tags);
        _tags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string tag in tags)
        {
            if (string.IsNullOrWhiteSpace(tag))
            {
                throw new ArgumentException($"Room '{id}' has a blank tag.", nameof(tags));
            }

            _tags.Add(tag.Trim());
        }

        if (_tags.Count == 0)
        {
            throw new ArgumentException($"Room '{id}' needs at least one tag.", nameof(tags));
        }

        Id = id;
        EntryHeight = entryHeight;
        ExitHeight = exitHeight;
    }

    /// <summary>
    /// The sides this room can open onto in a grid rift (<see cref="BranchingRiftGenerator"/>). Left and right doors
    /// are at <see cref="EntryHeight"/> and <see cref="ExitHeight"/>; up and down doors are the shaft in the middle of
    /// the cell. A room can be used where it has at least the doors needed; the game seals the rest. Left and right by default.
    /// </summary>
    public DoorSides Doors
    {
        get => _doors;
        init => _doors = value != DoorSides.None && (value & ~DoorSides.All) == 0
            ? value
            : throw new ArgumentOutOfRangeException(nameof(Doors), value, "A room needs at least one door, and only the four sides are allowed.");
    }

    /// <summary>How many grid cells wide the room is (the boss arena is 2). 1 by default.</summary>
    public int WidthCells
    {
        get => _widthCells;
        init => _widthCells = value >= 1
            ? value
            : throw new ArgumentOutOfRangeException(nameof(WidthCells), value, "A room is at least one cell wide.");
    }

    private readonly DoorSides _doors = DoorSides.Left | DoorSides.Right;
    private readonly int _widthCells = 1;

    /// <summary>True when the room has every door in <paramref name="needed"/>.</summary>
    public bool HasDoors(DoorSides needed) => (Doors & needed) == needed;

    /// <summary>The room's unique key.</summary>
    public string Id { get; }

    /// <summary>The height of the opening on the left side.</summary>
    public int EntryHeight { get; }

    /// <summary>The height of the opening on the right side.</summary>
    public int ExitHeight { get; }

    /// <summary>Every tag on this room.</summary>
    public IReadOnlyCollection<string> Tags => _tags;

    /// <summary>True if the room has this tag (case is ignored).</summary>
    public bool HasTag(string tag) => !string.IsNullOrWhiteSpace(tag) && _tags.Contains(tag);

    /// <summary>True if the player can walk from this room straight into <paramref name="next"/>.</summary>
    public bool CanJoin(RoomDefinition next)
    {
        ArgumentNullException.ThrowIfNull(next);
        return ExitHeight == next.EntryHeight;
    }

    /// <inheritdoc />
    public override string ToString() => $"{Id} ({EntryHeight}->{ExitHeight})";
}
