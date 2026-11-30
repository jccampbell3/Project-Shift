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
