namespace Shift.Core;

/// <summary>The sides of a grid cell a room can open onto.</summary>
[Flags]
public enum DoorSides
{
    None = 0,
    Left = 1,
    Right = 2,
    Up = 4,
    Down = 8,
    All = Left | Right | Up | Down,
}

/// <summary>Helpers for <see cref="DoorSides"/>.</summary>
public static class DoorSidesExtensions
{
    /// <summary>The side that faces back: left for right, up for down, and so on.</summary>
    public static DoorSides Opposite(this DoorSides side) => side switch
    {
        DoorSides.Left => DoorSides.Right,
        DoorSides.Right => DoorSides.Left,
        DoorSides.Up => DoorSides.Down,
        DoorSides.Down => DoorSides.Up,
        _ => throw new ArgumentOutOfRangeException(nameof(side), side, "Only a single side has an opposite."),
    };

    /// <summary>The cell offset one step through this side. +Y is down, the same as Godot.</summary>
    public static (int Dx, int Dy) Step(this DoorSides side) => side switch
    {
        DoorSides.Left => (-1, 0),
        DoorSides.Right => (1, 0),
        DoorSides.Up => (0, -1),
        DoorSides.Down => (0, 1),
        _ => throw new ArgumentOutOfRangeException(nameof(side), side, "Only a single side has a step."),
    };

    /// <summary>The four single sides, in a fixed order.</summary>
    public static readonly DoorSides[] Singles = { DoorSides.Left, DoorSides.Right, DoorSides.Up, DoorSides.Down };
}

/// <summary>A cell in the rift grid. +X is right and +Y is down. The start room is at (0, 0).</summary>
public readonly record struct GridCell(int X, int Y)
{
    /// <summary>The next cell through <paramref name="side"/>.</summary>
    public GridCell Through(DoorSides side)
    {
        var (dx, dy) = side.Step();
        return new GridCell(X + dx, Y + dy);
    }

    public override string ToString() => $"({X},{Y})";
}

/// <summary>What a room is for in a grid rift.</summary>
public enum CellRole
{
    /// <summary>Where the player arrives.</summary>
    Start,

    /// <summary>A room on the main path between the start and the exit or boss.</summary>
    Middle,

    /// <summary>The exit room before the boss (leave early).</summary>
    ExitBeforeBoss,

    /// <summary>The boss arena.</summary>
    Boss,

    /// <summary>The last room: the exit after the boss, or the reward room in a rift without a boss.</summary>
    FinalExit,

    /// <summary>A room on a side branch that leads on to more rooms.</summary>
    Branch,

    /// <summary>The last room of a side branch.</summary>
    DeadEnd,
}

/// <summary>One room placed in a grid rift.</summary>
/// <param name="Room">The room picked for this spot.</param>
/// <param name="Cell">The room's leftmost cell. A room <see cref="RoomDefinition.WidthCells"/> wide covers the cells to its right too.</param>
/// <param name="Role">What the room is for.</param>
/// <param name="OpenDoors">The doors that connect to another room. The game seals every other door the room has.</param>
public sealed record GridRoom(RoomDefinition Room, GridCell Cell, CellRole Role, DoorSides OpenDoors)
{
    /// <summary>Every cell the room covers, left to right.</summary>
    public IEnumerable<GridCell> Cells => Enumerable.Range(0, Room.WidthCells).Select(i => new GridCell(Cell.X + i, Cell.Y));

    /// <summary>The cell a door on <paramref name="side"/> opens from: the rightmost cell for a right door, else the leftmost.</summary>
    public GridCell DoorCell(DoorSides side) => side == DoorSides.Right ? new GridCell(Cell.X + Room.WidthCells - 1, Cell.Y) : Cell;

    /// <summary>Doors the room has that lead nowhere. The game blocks these off.</summary>
    public DoorSides SealedDoors => Room.Doors & ~OpenDoors;
}

/// <summary>
/// A rift laid out on a grid by <see cref="BranchingRiftGenerator"/>: a main path from the start room to the boss
/// (or the final room) that can turn up and down, plus side branches that end in dead ends.
/// </summary>
public sealed class GridRiftLayout
{
    private readonly Dictionary<GridCell, int> _byCell = new();

    public GridRiftLayout(int seed, IReadOnlyList<GridRoom> rooms, IReadOnlyList<int> mainPath)
    {
        ArgumentNullException.ThrowIfNull(rooms);
        ArgumentNullException.ThrowIfNull(mainPath);
        Seed = seed;
        Rooms = rooms;
        MainPath = mainPath;
        for (int i = 0; i < rooms.Count; i++)
        {
            foreach (GridCell cell in rooms[i].Cells)
            {
                _byCell.TryAdd(cell, i);
            }
        }
    }

    /// <summary>The seed the layout was made from. The same seed and rooms always give the same layout.</summary>
    public int Seed { get; }

    /// <summary>Every room: the main path first, in order, then the branches.</summary>
    public IReadOnlyList<GridRoom> Rooms { get; }

    /// <summary>Indexes into <see cref="Rooms"/> of the main path, from the start to the last room.</summary>
    public IReadOnlyList<int> MainPath { get; }

    /// <summary>True when the rift has a boss room.</summary>
    public bool HasBoss => IndexOf(CellRole.Boss) >= 0;

    /// <summary>Index of the boss room, or -1 without a boss.</summary>
    public int BossIndex => IndexOf(CellRole.Boss);

    /// <summary>Index of the exit room before the boss, or -1 without a boss.</summary>
    public int ExitBeforeBossIndex => IndexOf(CellRole.ExitBeforeBoss);

    /// <summary>Index of the last room on the main path.</summary>
    public int FinalExitIndex => IndexOf(CellRole.FinalExit);

    /// <summary>How many side branches the rift has (one dead end each).</summary>
    public int BranchCount => Rooms.Count(r => r.Role == CellRole.DeadEnd);

    /// <summary>The room covering <paramref name="cell"/>, or -1 if the cell is empty.</summary>
    public int RoomAt(GridCell cell) => _byCell.TryGetValue(cell, out int index) ? index : -1;

    /// <summary>The lowest and highest rows and columns used.</summary>
    public (int MinX, int MaxX, int MinY, int MaxY) Bounds
    {
        get
        {
            IEnumerable<GridCell> cells = Rooms.SelectMany(r => r.Cells);
            return (cells.Min(c => c.X), cells.Max(c => c.X), cells.Min(c => c.Y), cells.Max(c => c.Y));
        }
    }

    /// <summary>The rooms joined to room <paramref name="index"/>: an open door on its side and an open door back.</summary>
    public IEnumerable<int> Neighbours(int index)
    {
        GridRoom room = Rooms[index];
        foreach (DoorSides side in DoorSidesExtensions.Singles)
        {
            if ((room.OpenDoors & side) == 0 || RoomAt(room.DoorCell(side).Through(side)) is not (int other and >= 0))
            {
                continue;
            }

            // A connection needs the door open on both sides.
            GridRoom neighbour = Rooms[other];
            if ((neighbour.OpenDoors & side.Opposite()) != 0 && neighbour.DoorCell(side.Opposite()) == room.DoorCell(side).Through(side))
            {
                yield return other;
            }
        }
    }

    /// <summary>
    /// A small text map of the rift for logs and checks, one row per grid row. S start, M middle, E exit before the boss,
    /// B boss (two cells), F final exit, b branch, d dead end; "-" joins rooms side by side and "|" joins rows.
    /// </summary>
    public string ToMap()
    {
        var (minX, maxX, minY, maxY) = Bounds;
        var lines = new List<string>();
        for (int y = minY; y <= maxY; y++)
        {
            var row = new System.Text.StringBuilder();
            var below = new System.Text.StringBuilder();
            for (int x = minX; x <= maxX; x++)
            {
                int index = RoomAt(new GridCell(x, y));
                row.Append(index < 0 ? ' ' : Letter(Rooms[index].Role));
                below.Append(index >= 0 && Joined(index, new GridCell(x, y), DoorSides.Down) ? '|' : ' ');
                if (x < maxX)
                {
                    int right = RoomAt(new GridCell(x + 1, y));
                    row.Append(index >= 0 && right == index ? '=' : index >= 0 && Joined(index, new GridCell(x, y), DoorSides.Right) ? '-' : ' ');
                    below.Append(' ');
                }
            }

            lines.Add(row.ToString().TrimEnd());
            if (y < maxY)
            {
                lines.Add(below.ToString().TrimEnd());
            }
        }

        return string.Join("\n", lines);

        bool Joined(int index, GridCell cell, DoorSides side) =>
            Rooms[index].DoorCell(side) == cell && (Rooms[index].OpenDoors & side) != 0
            && Neighbours(index).Any(n => Rooms[n].Cells.Contains(cell.Through(side)));

        static char Letter(CellRole role) => role switch
        {
            CellRole.Start => 'S',
            CellRole.Middle => 'M',
            CellRole.ExitBeforeBoss => 'E',
            CellRole.Boss => 'B',
            CellRole.FinalExit => 'F',
            CellRole.Branch => 'b',
            _ => 'd',
        };
    }

    private int IndexOf(CellRole role)
    {
        for (int i = 0; i < Rooms.Count; i++)
        {
            if (Rooms[i].Role == role)
            {
                return i;
            }
        }

        return -1;
    }

    public override string ToString() =>
        string.Join(" > ", MainPath.Select(i => $"{Rooms[i].Room.Id}{Rooms[i].Cell}")) +
        (BranchCount > 0 ? $" | {BranchCount} branch(es)" : "");
}

/// <summary>Checks a <see cref="GridRiftLayout"/> for every rule the game relies on. Returns the problems found.</summary>
public static class GridRiftLayoutValidator
{
    /// <summary>True when the layout has no problems.</summary>
    public static bool IsValid(GridRiftLayout layout) => Validate(layout).Count == 0;

    /// <summary>Lists every rule the layout breaks. An empty list means it is fine.</summary>
    public static IReadOnlyList<string> Validate(GridRiftLayout layout)
    {
        ArgumentNullException.ThrowIfNull(layout);
        var problems = new List<string>();
        IReadOnlyList<GridRoom> rooms = layout.Rooms;
        if (rooms.Count == 0)
        {
            problems.Add("The layout has no rooms.");
            return problems;
        }

        // No two rooms share a cell.
        var seen = new Dictionary<GridCell, int>();
        for (int i = 0; i < rooms.Count; i++)
        {
            foreach (GridCell cell in rooms[i].Cells)
            {
                if (!seen.TryAdd(cell, i))
                {
                    problems.Add($"Rooms {seen[cell]} and {i} both cover cell {cell}.");
                }
            }
        }

        // Exactly one start, at most one boss, one final exit; boss rifts have an exit before the boss.
        Count(CellRole.Start, 1, 1);
        Count(CellRole.FinalExit, 1, 1);
        Count(CellRole.Boss, 0, 1);
        Count(CellRole.ExitBeforeBoss, layout.HasBoss ? 1 : 0, layout.HasBoss ? 1 : 0);

        // Each open door is a real door of the room, and it meets an open door of the room on the other side.
        for (int i = 0; i < rooms.Count; i++)
        {
            GridRoom room = rooms[i];
            if (!room.Room.HasDoors(room.OpenDoors))
            {
                problems.Add($"Room {i} ({room.Room.Id}) opens doors it doesn't have ({room.OpenDoors} vs {room.Room.Doors}).");
            }

            foreach (DoorSides side in DoorSidesExtensions.Singles)
            {
                if ((room.OpenDoors & side) == 0)
                {
                    continue;
                }

                GridCell next = room.DoorCell(side).Through(side);
                int other = layout.RoomAt(next);
                if (other < 0)
                {
                    problems.Add($"Room {i} ({room.Room.Id}) has an open {side} door into empty cell {next}.");
                    continue;
                }

                GridRoom neighbour = rooms[other];
                if ((neighbour.OpenDoors & side.Opposite()) == 0 || neighbour.DoorCell(side.Opposite()) != next)
                {
                    problems.Add($"Room {i} ({room.Room.Id}) opens {side} but room {other} ({neighbour.Room.Id}) doesn't open back.");
                }

                if (side == DoorSides.Right && room.Room.ExitHeight != neighbour.Room.EntryHeight)
                {
                    problems.Add($"Room {i} ({room.Room.Id}) exits at height {room.Room.ExitHeight} but room {other} ({neighbour.Room.Id}) enters at {neighbour.Room.EntryHeight}.");
                }
            }
        }

        // The main path is joined room to room, starts at the start and ends at the final exit.
        IReadOnlyList<int> path = layout.MainPath;
        if (path.Count == 0 || rooms[path[0]].Role != CellRole.Start || rooms[path[^1]].Role != CellRole.FinalExit)
        {
            problems.Add("The main path must run from the start room to the final exit.");
        }

        for (int i = 1; i < path.Count; i++)
        {
            if (!layout.Neighbours(path[i - 1]).Contains(path[i]))
            {
                problems.Add($"Main path rooms {path[i - 1]} and {path[i]} aren't joined by a door.");
            }
        }

        // The boss is entered from the left and left to the right, so its arena works the same as before.
        if (layout.HasBoss)
        {
            GridRoom boss = rooms[layout.BossIndex];
            if (boss.OpenDoors != (DoorSides.Left | DoorSides.Right))
            {
                problems.Add($"The boss room must open only left and right, not {boss.OpenDoors}.");
            }
        }

        // Every room can be reached from the start.
        int start = Enumerable.Range(0, rooms.Count).FirstOrDefault(i => rooms[i].Role == CellRole.Start);
        var reached = new HashSet<int> { start };
        var queue = new Queue<int>(reached);
        while (queue.Count > 0)
        {
            foreach (int next in layout.Neighbours(queue.Dequeue()))
            {
                if (reached.Add(next))
                {
                    queue.Enqueue(next);
                }
            }
        }

        for (int i = 0; i < rooms.Count; i++)
        {
            if (!reached.Contains(i))
            {
                problems.Add($"Room {i} ({rooms[i].Room.Id}) can't be reached from the start.");
            }
        }

        return problems;

        void Count(CellRole role, int min, int max)
        {
            int n = rooms.Count(r => r.Role == role);
            if (n < min || n > max)
            {
                problems.Add(min == max ? $"Expected {min} {role} room(s), found {n}." : $"Expected {min}-{max} {role} room(s), found {n}.");
            }
        }
    }
}
