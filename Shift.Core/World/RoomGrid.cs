namespace Shift.Core.World;

/// <summary>A place where the player enters or leaves a rift room, as the grid area to reach and a cell to start from.</summary>
public sealed record RoomDoor(DoorSides Side, CellRect Area, Cell Start);

/// <summary>
/// The ground of a rift room as a grid of <see cref="CellSize"/> pixel cells, in the area-map symbols. A room cell is
/// 768 px tall (48 rows) from its top at y = <see cref="TopY"/>; height level h has its floor top on row
/// <see cref="FloorRow"/>. The stored grid has every door open; <see cref="Apply"/> seals the side doors, plugs the shaft
/// and closes the ceiling over it for the doors a placed room doesn't use, and hangs climbing vines in an open shaft.
/// This class has no Godot references.
/// </summary>
public static class RoomGrid
{
    /// <summary>Pixels per room grid cell: small enough to line up with every room height and the shaft.</summary>
    public const int CellSize = 16;

    /// <summary>The y of the top of a room cell (the grid's top edge).</summary>
    public const int TopY = -604;

    /// <summary>Rows in a room cell (768 px).</summary>
    public const int Rows = 48;

    /// <summary>The y of the height-0 floor top.</summary>
    public const int GroundY = 100;

    /// <summary>Pixels between height levels.</summary>
    public const int HeightStep = 64;

    /// <summary>The shaft hole for up and down doors: columns <see cref="ShaftLeftCol"/> to <see cref="ShaftRightCol"/> (exclusive).</summary>
    public const int ShaftLeftCol = 34;

    /// <summary>The column just right of the shaft hole.</summary>
    public const int ShaftRightCol = 41;

    /// <summary>How many columns a door seal is (32 px).</summary>
    public const int SealCols = 2;

    /// <summary>How many rows the ceiling band at the top of the room is (32 px).</summary>
    public const int CeilingRows = 2;

    /// <summary>The vine's columns in an open shaft (64 px wide, centred).</summary>
    public const int VineLeftCol = 35;

    /// <summary>The column just right of the vine.</summary>
    public const int VineRightCol = 40;

    /// <summary>The row whose top is the floor of height level <paramref name="height"/>.</summary>
    public static int FloorRow(int height) => (GroundY - (height * HeightStep) - TopY) / CellSize;

    /// <summary>
    /// The room's ground for a placed room: <paramref name="rows"/> with the doors in <paramref name="open"/> left open and
    /// the rest closed. <paramref name="entryHeight"/>, <paramref name="exitHeight"/> and <paramref name="shaftHeight"/>
    /// are the room's floor heights at the left door, right door and shaft. Open shafts get a climbing vine
    /// (<c>H</c>): from the floor down through the hole for a down door, and up to the top for an up door.
    /// </summary>
    public static string[] Apply(
        IReadOnlyList<string> rows, int entryHeight, int exitHeight, int shaftHeight, DoorSides open)
    {
        ArgumentNullException.ThrowIfNull(rows);
        if (rows.Count != Rows)
        {
            throw new ArgumentException($"A room grid has {Rows} rows, not {rows.Count}.", nameof(rows));
        }

        char[][] g = rows.Select(r => r.ToCharArray()).ToArray();
        int width = g[0].Length;
        int shaftFloor = FloorRow(shaftHeight);

        void Set(int x0, int x1, int y0, int y1, char c)
        {
            for (int y = Math.Max(0, y0); y < Math.Min(Rows, y1); y++)
            {
                for (int x = Math.Max(0, x0); x < Math.Min(width, x1); x++)
                {
                    g[y][x] = c;
                }
            }
        }

        if ((open & DoorSides.Left) == 0)
        {
            Set(0, SealCols, 0, FloorRow(entryHeight), '#');
        }

        if ((open & DoorSides.Right) == 0)
        {
            Set(width - SealCols, width, 0, FloorRow(exitHeight), '#');
        }

        if ((open & DoorSides.Down) == 0)
        {
            Set(ShaftLeftCol, ShaftRightCol, shaftFloor, Rows, '#');
        }
        else
        {
            Set(ShaftLeftCol, ShaftRightCol, shaftFloor, Rows, '.');
            Set(VineLeftCol, VineRightCol, shaftFloor - 3, Rows, 'H');
        }

        if ((open & DoorSides.Up) == 0)
        {
            Set(ShaftLeftCol, ShaftRightCol, 0, CeilingRows, '#');
        }
        else
        {
            Set(ShaftLeftCol, ShaftRightCol, 0, CeilingRows, '.');
            Set(VineLeftCol, VineRightCol, 0, shaftFloor, 'H');
        }

        return g.Select(r => new string(r)).ToArray();
    }

    /// <summary>
    /// The doors of a room <paramref name="width"/> columns wide that are in <paramref name="doors"/>: the area that counts
    /// as reaching it and a cell to start from when arriving through it.
    /// </summary>
    public static IReadOnlyList<RoomDoor> Doors(int width, int entryHeight, int exitHeight, int shaftHeight, DoorSides doors)
    {
        var list = new List<RoomDoor>();
        int mid = (ShaftLeftCol + ShaftRightCol) / 2;
        if ((doors & DoorSides.Left) != 0)
        {
            int feet = FloorRow(entryHeight) - 1;
            list.Add(new RoomDoor(DoorSides.Left, new CellRect(0, feet - 2, 2, 3), new Cell(1, feet)));
        }

        if ((doors & DoorSides.Right) != 0)
        {
            int feet = FloorRow(exitHeight) - 1;
            list.Add(new RoomDoor(DoorSides.Right, new CellRect(width - 2, feet - 2, 2, 3), new Cell(width - 2, feet)));
        }

        if ((doors & DoorSides.Up) != 0)
        {
            list.Add(new RoomDoor(DoorSides.Up, new CellRect(ShaftLeftCol, 0, ShaftRightCol - ShaftLeftCol, 4), new Cell(mid, 3)));
        }

        if ((doors & DoorSides.Down) != 0)
        {
            list.Add(new RoomDoor(DoorSides.Down, new CellRect(ShaftLeftCol, Rows - 4, ShaftRightCol - ShaftLeftCol, 4), new Cell(mid, Rows - 1)));
        }

        return list;
    }
}
