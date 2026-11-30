namespace Shift.Core;

/// <summary>
/// A finished rift: the rooms in order from left to right and the seed that made them.
/// The order is always start, middle rooms, pre-boss exit, boss, post-boss exit.
/// </summary>
public sealed class RiftLayout
{
    /// <summary>Wraps a list of rooms. Use <see cref="RiftGenerator"/> to make one.</summary>
    public RiftLayout(int seed, IReadOnlyList<RoomDefinition> rooms)
    {
        ArgumentNullException.ThrowIfNull(rooms);
        Seed = seed;
        Rooms = rooms.ToArray();
    }

    /// <summary>The seed that produced this layout.</summary>
    public int Seed { get; }

    /// <summary>The rooms from left to right.</summary>
    public IReadOnlyList<RoomDefinition> Rooms { get; }

    /// <summary>The position of the boss room in <see cref="Rooms"/>.</summary>
    public int BossIndex => Rooms.Count - 2;

    /// <summary>How many middle rooms sit between the start and the pre-boss exit.</summary>
    public int MiddleRoomCount => Math.Max(0, Rooms.Count - 4);

    /// <summary>The room IDs joined with " > ", handy for logs and test messages.</summary>
    public override string ToString() => string.Join(" > ", Rooms.Select(r => r.Id));
}

/// <summary>
/// Checks that a list of rooms makes a rift the player can finish: the rooms are in the right
/// order and every opening lines up with the next room.
/// </summary>
public static class RiftLayoutValidator
{
    /// <summary>True if the rooms make a valid rift.</summary>
    public static bool IsValid(IReadOnlyList<RoomDefinition> rooms) => Validate(rooms).Count == 0;

    /// <summary>
    /// Returns every problem with the rooms, or an empty list if the rift is valid. The rules:
    /// <list type="bullet">
    /// <item>At least 4 rooms: start, pre-boss exit, boss, post-boss exit.</item>
    /// <item>The first room is a start room.</item>
    /// <item>The rooms between the start and the pre-boss exit are middle rooms.</item>
    /// <item>The third-from-last room is an exit, the second-from-last is the boss, and the last is an exit.</item>
    /// <item>There is exactly one boss room.</item>
    /// <item>Each room's exit height matches the next room's entry height.</item>
    /// </list>
    /// </summary>
    public static IReadOnlyList<string> Validate(IReadOnlyList<RoomDefinition> rooms)
    {
        ArgumentNullException.ThrowIfNull(rooms);
        var problems = new List<string>();

        if (rooms.Count < 4)
        {
            problems.Add($"A rift needs at least 4 rooms but has {rooms.Count}.");
            return problems;
        }

        int last = rooms.Count - 1;
        int boss = last - 1;
        int preBossExit = last - 2;

        if (!rooms[0].HasTag(RoomTags.Start))
        {
            problems.Add($"The first room '{rooms[0].Id}' is not a start room.");
        }

        for (int i = 1; i < preBossExit; i++)
        {
            if (!rooms[i].HasTag(RoomTags.Middle))
            {
                problems.Add($"Room {i} '{rooms[i].Id}' should be a middle room.");
            }
        }

        if (!rooms[preBossExit].HasTag(RoomTags.Exit))
        {
            problems.Add($"The room before the boss '{rooms[preBossExit].Id}' is not an exit room.");
        }

        if (!rooms[boss].HasTag(RoomTags.Boss))
        {
            problems.Add($"The second-to-last room '{rooms[boss].Id}' is not a boss room.");
        }

        if (!rooms[last].HasTag(RoomTags.Exit))
        {
            problems.Add($"The last room '{rooms[last].Id}' is not an exit room.");
        }

        int bossCount = rooms.Count(r => r.HasTag(RoomTags.Boss));
        if (bossCount != 1)
        {
            problems.Add($"A rift needs exactly 1 boss room but has {bossCount}.");
        }

        for (int i = 0; i < last; i++)
        {
            if (!rooms[i].CanJoin(rooms[i + 1]))
            {
                problems.Add(
                    $"Room {i} '{rooms[i].Id}' exits at height {rooms[i].ExitHeight} but room {i + 1} " +
                    $"'{rooms[i + 1].Id}' is entered at height {rooms[i + 1].EntryHeight}.");
            }
        }

        return problems;
    }
}
