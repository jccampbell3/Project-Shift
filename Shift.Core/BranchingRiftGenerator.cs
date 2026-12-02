namespace Shift.Core;

/// <summary>
/// Builds a rift on a grid (<see cref="GridRiftLayout"/>). It is a room graph laid out on a grid of cells, made in two passes:
/// <list type="number">
/// <item>A random walk lays out the main path from the start room at (0, 0): right most of the time, sometimes up or down,
/// never back left, so the way forward is always readable. With a boss, the path ends exit room, boss arena, final exit,
/// all joined left to right.</item>
/// <item>Side branches grow off middle rooms in any free direction and end in a dead end.</item>
/// </list>
/// Then rooms are picked for every cell by backtracking: a room must carry the role's tag, have every door the cell needs
/// (the game seals its extra doors), and its side doors must be at the same floor height as the room next door.
/// If the picked shape can't be filled, it walks a new shape, up to <see cref="MaxAttempts"/> times.
/// The same seed and rooms always give the same layout. This class has no Godot references.
/// </summary>
public sealed class BranchingRiftGenerator
{
    public const int DefaultMinMiddleRooms = 3;
    public const int DefaultMaxMiddleRooms = 6;
    public const int DefaultMinBranches = 1;
    public const int DefaultMaxBranches = 3;
    public const int DefaultMaxBranchLength = 2;
    public const float DefaultTurnChance = 0.35f;

    /// <summary>How far above or below the start row the rift may go.</summary>
    public const int MaxRowOffset = 3;

    /// <summary>The most up or down steps in a row on the main path, so a rift doesn't turn into one long shaft.</summary>
    public const int MaxVerticalRun = 2;

    /// <summary>How many shapes to try before giving up.</summary>
    public const int MaxAttempts = 200;

    // How many room picks one attempt may try before walking a new shape.
    private const int PickBudget = 5000;

    private readonly RoomDefinition[] _rooms;
    private readonly int _bossWidth;

    public BranchingRiftGenerator(
        IEnumerable<RoomDefinition> rooms,
        int minMiddleRooms = DefaultMinMiddleRooms,
        int maxMiddleRooms = DefaultMaxMiddleRooms,
        bool includeBoss = true,
        int minBranches = DefaultMinBranches,
        int maxBranches = DefaultMaxBranches,
        float turnChance = DefaultTurnChance,
        int maxBranchLength = DefaultMaxBranchLength)
    {
        ArgumentNullException.ThrowIfNull(rooms);
        if (minMiddleRooms < 0 || maxMiddleRooms < minMiddleRooms)
        {
            throw new ArgumentOutOfRangeException(nameof(maxMiddleRooms), "Middle room counts must be 0 or more, with the most at least the fewest.");
        }

        if (minBranches < 0 || maxBranches < minBranches)
        {
            throw new ArgumentOutOfRangeException(nameof(maxBranches), "Branch counts must be 0 or more, with the most at least the fewest.");
        }

        if (minBranches > minMiddleRooms && minBranches > 0)
        {
            throw new ArgumentOutOfRangeException(nameof(minBranches), "Branches grow off middle rooms, so a rift can't need more branches than its fewest middle rooms.");
        }

        if (float.IsNaN(turnChance) || turnChance < 0f || turnChance > 1f)
        {
            throw new ArgumentOutOfRangeException(nameof(turnChance), turnChance, "The turn chance must be from 0 to 1.");
        }

        if (maxBranchLength < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(maxBranchLength), maxBranchLength, "A branch is at least one room long.");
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

            if (!room.HasTag(RoomTags.Boss) && room.WidthCells != 1)
            {
                throw new ArgumentException($"Room '{room.Id}' is {room.WidthCells} cells wide; only boss rooms may be wider than one cell.", nameof(rooms));
            }
        }

        RequireRole(CellRole.Start);
        RequireRole(CellRole.FinalExit);
        if (maxMiddleRooms > 0)
        {
            RequireRole(CellRole.Middle);
        }

        if (includeBoss)
        {
            RequireRole(CellRole.Boss);
            int[] widths = _rooms.Where(r => r.HasTag(RoomTags.Boss)).Select(r => r.WidthCells).Distinct().ToArray();
            if (widths.Length != 1)
            {
                throw new ArgumentException("Every boss room must be the same width.", nameof(rooms));
            }

            _bossWidth = widths[0];
        }

        MinMiddleRooms = minMiddleRooms;
        MaxMiddleRooms = maxMiddleRooms;
        IncludesBoss = includeBoss;
        MinBranches = minBranches;
        MaxBranches = maxBranches;
        TurnChance = turnChance;
        MaxBranchLength = maxBranchLength;
    }

    public int MinMiddleRooms { get; }
    public int MaxMiddleRooms { get; }
    public bool IncludesBoss { get; }
    public int MinBranches { get; }
    public int MaxBranches { get; }

    /// <summary>The chance that each main path step between middle rooms goes up or down instead of right.</summary>
    public float TurnChance { get; }

    /// <summary>The most rooms in one side branch, counting its dead end.</summary>
    public int MaxBranchLength { get; }

    /// <summary>The rooms the generator picks from.</summary>
    public IReadOnlyList<RoomDefinition> Rooms => _rooms;

    /// <summary>Makes the layout for <paramref name="seed"/>.</summary>
    /// <exception cref="InvalidOperationException">Thrown when the room pool can't fill any shape.</exception>
    public GridRiftLayout Generate(int seed) =>
        TryGenerate(seed, out GridRiftLayout? layout)
            ? layout
            : throw new InvalidOperationException(
                "No grid rift could be built from these rooms. Check that there are rooms with up and down doors for turns, " +
                "and that side door heights can line up.");

    /// <summary>Makes the layout for <paramref name="seed"/>, or returns false if the room pool can't fill any shape.</summary>
    public bool TryGenerate(int seed, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out GridRiftLayout? layout)
    {
        var random = new Random(seed);
        for (int attempt = 0; attempt < MaxAttempts; attempt++)
        {
            Shape? shape = WalkShape(random);
            if (shape != null && TryPickRooms(shape, random, out GridRoom[]? picked))
            {
                layout = new GridRiftLayout(seed, picked, Enumerable.Range(0, shape.MainCount).ToArray());
                return true;
            }
        }

        layout = null;
        return false;
    }

    // ---- Pass 1: the shape ----

    private sealed class Slot
    {
        public Slot(GridCell cell, CellRole role, int width)
        {
            Cell = cell;
            Role = role;
            Width = width;
        }

        public GridCell Cell { get; }
        public CellRole Role { get; }
        public int Width { get; }
        public DoorSides Doors { get; set; }

        public GridCell DoorCell(DoorSides side) => side == DoorSides.Right ? new GridCell(Cell.X + Width - 1, Cell.Y) : Cell;
    }

    private sealed class Shape
    {
        public List<Slot> Slots { get; } = new();
        public Dictionary<GridCell, int> ByCell { get; } = new();
        public int MainCount { get; set; }

        public bool IsFree(GridCell cell, int width = 1) =>
            Enumerable.Range(0, width).All(i => !ByCell.ContainsKey(new GridCell(cell.X + i, cell.Y)))
            && Math.Abs(cell.Y) <= MaxRowOffset;

        public int Add(GridCell cell, CellRole role, int width)
        {
            Slots.Add(new Slot(cell, role, width));
            int index = Slots.Count - 1;
            for (int i = 0; i < width; i++)
            {
                ByCell[new GridCell(cell.X + i, cell.Y)] = index;
            }

            return index;
        }

        public void Join(int from, DoorSides side, int to)
        {
            Slots[from].Doors |= side;
            Slots[to].Doors |= side.Opposite();
        }
    }

    private Shape? WalkShape(Random random)
    {
        var shape = new Shape();
        var roles = new List<CellRole> { CellRole.Start };
        int middles = random.Next(MinMiddleRooms, MaxMiddleRooms + 1);
        roles.AddRange(Enumerable.Repeat(CellRole.Middle, middles));
        if (IncludesBoss)
        {
            roles.Add(CellRole.ExitBeforeBoss);
            roles.Add(CellRole.Boss);
        }

        roles.Add(CellRole.FinalExit);

        int current = shape.Add(new GridCell(0, 0), CellRole.Start, 1);
        DoorSides lastVertical = DoorSides.None;
        int verticalRun = 0;
        for (int i = 1; i < roles.Count; i++)
        {
            CellRole role = roles[i];
            int width = role == CellRole.Boss ? _bossWidth : 1;
            Slot from = shape.Slots[current];

            // Only moves between two middle rooms may turn; the start, exits and boss join left to right.
            DoorSides side = DoorSides.Right;
            bool canTurn = from.Role == CellRole.Middle && role == CellRole.Middle && verticalRun < MaxVerticalRun;
            if (canTurn && random.NextDouble() < TurnChance)
            {
                // Keep going the same way as the last vertical step, or pick up or down at random.
                DoorSides vertical = lastVertical != DoorSides.None && verticalRun > 0
                    ? lastVertical
                    : (random.Next(2) == 0 ? DoorSides.Up : DoorSides.Down);
                if (shape.IsFree(from.DoorCell(vertical).Through(vertical)))
                {
                    side = vertical;
                }
            }

            GridCell next = from.DoorCell(side).Through(side);
            if (!shape.IsFree(next, width))
            {
                return null;
            }

            int added = shape.Add(next, role, width);
            shape.Join(current, side, added);
            current = added;
            if (side == DoorSides.Right)
            {
                verticalRun = 0;
            }
            else
            {
                verticalRun++;
                lastVertical = side;
            }
        }

        shape.MainCount = shape.Slots.Count;
        int wantedBranches = random.Next(MinBranches, MaxBranches + 1);
        int[] anchors = Enumerable.Range(0, shape.MainCount).Where(i => shape.Slots[i].Role == CellRole.Middle).ToArray();
        int made = 0;
        for (int tries = 0; made < wantedBranches && tries < wantedBranches * 10 && anchors.Length > 0; tries++)
        {
            if (TryGrowBranch(shape, anchors[random.Next(anchors.Length)], random))
            {
                made++;
            }
        }

        return made >= MinBranches ? shape : null;
    }

    private bool TryGrowBranch(Shape shape, int anchor, Random random)
    {
        int length = random.Next(1, MaxBranchLength + 1);
        var cells = new List<(GridCell Cell, DoorSides Side)>();
        var taken = new HashSet<GridCell>();
        Slot anchorSlot = shape.Slots[anchor];
        GridCell at = anchorSlot.Cell;
        for (int step = 0; step < length; step++)
        {
            DoorSides[] sides = DoorSidesExtensions.Singles.OrderBy(_ => random.Next()).ToArray();
            bool moved = false;
            foreach (DoorSides side in sides)
            {
                GridCell next = (step == 0 ? anchorSlot.DoorCell(side) : at).Through(side);
                if (shape.IsFree(next) && !taken.Contains(next))
                {
                    cells.Add((next, side));
                    taken.Add(next);
                    at = next;
                    moved = true;
                    break;
                }
            }

            if (!moved)
            {
                break;
            }
        }

        if (cells.Count == 0)
        {
            return false;
        }

        int previous = anchor;
        for (int i = 0; i < cells.Count; i++)
        {
            int added = shape.Add(cells[i].Cell, i == cells.Count - 1 ? CellRole.DeadEnd : CellRole.Branch, 1);
            shape.Join(previous, cells[i].Side, added);
            previous = added;
        }

        return true;
    }

    // ---- Pass 2: the rooms ----

    private bool TryPickRooms(Shape shape, Random random, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out GridRoom[]? picked)
    {
        var chosen = new RoomDefinition?[shape.Slots.Count];
        int budget = PickBudget;
        if (Pick(0))
        {
            picked = shape.Slots.Select((s, i) => new GridRoom(chosen[i]!, s.Cell, s.Role, s.Doors)).ToArray();
            return true;
        }

        picked = null;
        return false;

        bool Pick(int index)
        {
            if (index == shape.Slots.Count)
            {
                return true;
            }

            Slot slot = shape.Slots[index];
            foreach (RoomDefinition room in Candidates(slot, random))
            {
                if (--budget < 0)
                {
                    return false;
                }

                if (!HeightsMatch(shape, chosen, slot, room))
                {
                    continue;
                }

                chosen[index] = room;
                if (Pick(index + 1))
                {
                    return true;
                }

                chosen[index] = null;
            }

            return false;
        }
    }

    // Rooms for a slot, shuffled, with rooms that need no sealed doors first, so junction rooms are kept for turns.
    private IEnumerable<RoomDefinition> Candidates(Slot slot, Random random)
    {
        IEnumerable<RoomDefinition> fitting = _rooms.Where(r => FitsRole(r, slot.Role) && r.HasDoors(slot.Doors)
            && r.WidthCells == slot.Width);
        if (slot.Role == CellRole.DeadEnd && fitting.Any(r => r.HasTag(RoomTags.Side)))
        {
            fitting = fitting.Where(r => r.HasTag(RoomTags.Side));
        }

        RoomDefinition[] list = fitting.ToArray();
        for (int i = list.Length - 1; i > 0; i--)
        {
            int j = random.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }

        return list.OrderBy(r => DoorCount(r.Doors & ~slot.Doors));
    }

    // Side doors must meet at the same floor height. Only checked against neighbours already picked.
    private static bool HeightsMatch(Shape shape, RoomDefinition?[] chosen, Slot slot, RoomDefinition room)
    {
        foreach (DoorSides side in new[] { DoorSides.Left, DoorSides.Right })
        {
            if ((slot.Doors & side) == 0
                || !shape.ByCell.TryGetValue(slot.DoorCell(side).Through(side), out int other)
                || chosen[other] is not RoomDefinition neighbour)
            {
                continue;
            }

            bool ok = side == DoorSides.Right
                ? room.ExitHeight == neighbour.EntryHeight
                : neighbour.ExitHeight == room.EntryHeight;
            if (!ok)
            {
                return false;
            }
        }

        return true;
    }

    private static int DoorCount(DoorSides doors) => DoorSidesExtensions.Singles.Count(s => (doors & s) != 0);

    /// <summary>
    /// True when <paramref name="room"/> may be used for <paramref name="role"/>. Boss rooms are only used as the boss, and
    /// treasure rooms only as dead ends.
    /// </summary>
    public static bool FitsRole(RoomDefinition room, CellRole role)
    {
        ArgumentNullException.ThrowIfNull(room);
        if (role != CellRole.Boss && room.HasTag(RoomTags.Boss))
        {
            return false;
        }

        if (role != CellRole.DeadEnd && room.HasTag(RoomTags.Treasure))
        {
            return false;
        }

        return role switch
        {
            CellRole.Start => room.HasTag(RoomTags.Start),
            CellRole.Middle or CellRole.Branch => room.HasTag(RoomTags.Middle),
            CellRole.DeadEnd => room.HasTag(RoomTags.Side) || room.HasTag(RoomTags.Middle),
            CellRole.ExitBeforeBoss or CellRole.FinalExit => room.HasTag(RoomTags.Exit),
            CellRole.Boss => room.HasTag(RoomTags.Boss),
            _ => false,
        };
    }

    private void RequireRole(CellRole role)
    {
        if (!_rooms.Any(r => FitsRole(r, role)))
        {
            throw new ArgumentException($"The room pool has no room for the {role} role.", "rooms");
        }
    }
}
