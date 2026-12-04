namespace Shift.Core.World;

/// <summary>The four sides of a cell.</summary>
[Flags]
public enum CellSides
{
    None = 0,
    Top = 1,
    Bottom = 2,
    Left = 4,
    Right = 8,
}

/// <summary>The four corners of a cell.</summary>
[Flags]
public enum CellCorners
{
    None = 0,
    TopLeft = 1,
    TopRight = 2,
    BottomLeft = 4,
    BottomRight = 8,
}

/// <summary>What one cell of a <see cref="TerrainShape"/> is: air, solid, or a half-solid slope.</summary>
public enum TerrainCell
{
    Air,
    Solid,

    /// <summary>Floor rising to the right: lower-right half solid.</summary>
    SlopeUp,

    /// <summary>Floor falling to the right: lower-left half solid.</summary>
    SlopeDown,

    /// <summary>Ceiling with the upper-left half solid.</summary>
    CeilingLeft,

    /// <summary>Ceiling with the upper-right half solid.</summary>
    CeilingRight,
}

/// <summary>A straight run of exposed cell faces on one side, such as the open top of a floor.</summary>
/// <param name="X">The first cell's column.</param>
/// <param name="Y">The cells' row.</param>
/// <param name="Length">How many cells long the run is (along x for tops and bottoms, along y for sides).</param>
/// <param name="Side">Which side of the cells is open to the air.</param>
public readonly record struct FaceRun(int X, int Y, int Length, CellSides Side);

/// <summary>
/// The shape of solid ground on a grid of cells, worked out for drawing it as natural rock: how deep each solid cell
/// is below the surface, which of its faces are open to the air, which corners stick out (to be rounded off) and which
/// air corners sit in a bend between two walls (to be filled in smoothly). It is built from an area map or from the
/// rectangles of a room. Drawing it is up to the game; this class has no Godot references.
/// </summary>
public sealed class TerrainShape
{
    /// <summary>Depths are counted up to this; anything deeper is reported as this.</summary>
    public const int MaxDepth = 4;

    private readonly TerrainCell[,] _cells;
    private readonly int[,] _depth;
    private readonly bool _outsideSolid;

    /// <summary>
    /// A shape <paramref name="width"/> x <paramref name="height"/> cells where <paramref name="isSolid"/> says which
    /// cells are solid. <paramref name="outsideSolid"/> says whether cells beyond the edges count as solid (true for an
    /// area map, whose border is rock) or as air.
    /// </summary>
    public TerrainShape(int width, int height, Func<int, int, bool> isSolid, bool outsideSolid = true)
        : this(width, height, Wrap(isSolid), outsideSolid)
    {
    }

    /// <summary>
    /// A shape where <paramref name="cellAt"/> says what each cell is, including slopes. Slopes count as open air
    /// for the faces and depth of the solid cells next to them, except on the side where the slope itself is solid.
    /// </summary>
    public TerrainShape(int width, int height, Func<int, int, TerrainCell> cellAt, bool outsideSolid = true)
    {
        ArgumentNullException.ThrowIfNull(cellAt);
        if (width <= 0 || height <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(width), "A terrain shape needs at least one cell.");
        }

        Width = width;
        Height = height;
        _outsideSolid = outsideSolid;
        _cells = new TerrainCell[width, height];
        for (int x = 0; x < width; x++)
        {
            for (int y = 0; y < height; y++)
            {
                _cells[x, y] = cellAt(x, y);
            }
        }

        _depth = ComputeDepths();
    }

    /// <summary>Columns.</summary>
    public int Width { get; }

    /// <summary>Rows.</summary>
    public int Height { get; }

    /// <summary>
    /// A shape sampled from rectangles (in pixels): a cell is solid when its centre is inside any rectangle. The grid
    /// starts at (<paramref name="originX"/>, <paramref name="originY"/>) and covers every rectangle. Cells outside count as air.
    /// </summary>
    public static TerrainShape FromRects(
        IReadOnlyList<(float X, float Y, float Width, float Height)> rects, float cellSize, float originX, float originY)
    {
        ArgumentNullException.ThrowIfNull(rects);
        if (cellSize <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(cellSize));
        }

        float right = originX + cellSize;
        float bottom = originY + cellSize;
        foreach (var r in rects)
        {
            right = Math.Max(right, r.X + r.Width);
            bottom = Math.Max(bottom, r.Y + r.Height);
        }

        int width = Math.Max(1, (int)Math.Ceiling((right - originX) / cellSize));
        int height = Math.Max(1, (int)Math.Ceiling((bottom - originY) / cellSize));
        return new TerrainShape(width, height, (x, y) =>
        {
            float cx = originX + ((x + 0.5f) * cellSize);
            float cy = originY + ((y + 0.5f) * cellSize);
            foreach (var r in rects)
            {
                if (cx >= r.X && cx < r.X + r.Width && cy >= r.Y && cy < r.Y + r.Height)
                {
                    return true;
                }
            }

            return false;
        }, outsideSolid: false);
    }

    /// <summary>True for a fully solid cell. Cells beyond the edges follow the outside rule given when it was made.</summary>
    public bool IsSolid(int x, int y) => CellAt(x, y) == TerrainCell.Solid;

    /// <summary>What a cell is. Cells beyond the edges are solid or air, following the outside rule.</summary>
    public TerrainCell CellAt(int x, int y) =>
        x < 0 || y < 0 || x >= Width || y >= Height
            ? (_outsideSolid ? TerrainCell.Solid : TerrainCell.Air)
            : _cells[x, y];

    /// <summary>True for the four slope kinds.</summary>
    public static bool IsSlope(TerrainCell cell) => cell is not (TerrainCell.Air or TerrainCell.Solid);

    /// <summary>True when the side <paramref name="side"/> of a cell of kind <paramref name="cell"/> is solid all the way along.</summary>
    public static bool CoversSide(TerrainCell cell, CellSides side) => cell switch
    {
        TerrainCell.Solid => true,
        TerrainCell.SlopeUp => side is CellSides.Right or CellSides.Bottom,
        TerrainCell.SlopeDown => side is CellSides.Left or CellSides.Bottom,
        TerrainCell.CeilingLeft => side is CellSides.Left or CellSides.Top,
        TerrainCell.CeilingRight => side is CellSides.Right or CellSides.Top,
        _ => false,
    };

    /// <summary>Every slope cell, for drawing.</summary>
    public IEnumerable<(int X, int Y, TerrainCell Cell)> Slopes()
    {
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                if (IsSlope(_cells[x, y]))
                {
                    yield return (x, y, _cells[x, y]);
                }
            }
        }
    }

    private static Func<int, int, TerrainCell> Wrap(Func<int, int, bool> isSolid)
    {
        ArgumentNullException.ThrowIfNull(isSolid);
        return (x, y) => isSolid(x, y) ? TerrainCell.Solid : TerrainCell.Air;
    }

    /// <summary>
    /// How many steps (up, down, left or right) a solid cell is from the nearest air or slope cell: 1 on the surface,
    /// more inside, at most <see cref="MaxDepth"/>. Air and slope cells are 0.
    /// </summary>
    public int Depth(int x, int y) =>
        x < 0 || y < 0 || x >= Width || y >= Height ? (_outsideSolid ? MaxDepth : 0) : _depth[x, y];

    /// <summary>The faces of a solid cell that touch air. None for air cells.</summary>
    public CellSides OpenSides(int x, int y)
    {
        if (!IsSolid(x, y))
        {
            return CellSides.None;
        }

        CellSides sides = CellSides.None;
        if (!CoversSide(CellAt(x, y - 1), CellSides.Bottom)) sides |= CellSides.Top;
        if (!CoversSide(CellAt(x, y + 1), CellSides.Top)) sides |= CellSides.Bottom;
        if (!CoversSide(CellAt(x - 1, y), CellSides.Right)) sides |= CellSides.Left;
        if (!CoversSide(CellAt(x + 1, y), CellSides.Left)) sides |= CellSides.Right;
        return sides;
    }

    /// <summary>
    /// The corners of a solid cell that stick out into the air (both sides next to that corner are open), which are
    /// drawn rounded off. None for air cells.
    /// </summary>
    public CellCorners OuterCorners(int x, int y)
    {
        CellSides open = OpenSides(x, y);
        CellCorners corners = CellCorners.None;
        if (open.HasFlag(CellSides.Top) && open.HasFlag(CellSides.Left)) corners |= CellCorners.TopLeft;
        if (open.HasFlag(CellSides.Top) && open.HasFlag(CellSides.Right)) corners |= CellCorners.TopRight;
        if (open.HasFlag(CellSides.Bottom) && open.HasFlag(CellSides.Left)) corners |= CellCorners.BottomLeft;
        if (open.HasFlag(CellSides.Bottom) && open.HasFlag(CellSides.Right)) corners |= CellCorners.BottomRight;
        return corners;
    }

    /// <summary>
    /// The corners of an air cell that sit in a bend between two solid neighbours (for example a floor meeting a wall),
    /// which are drawn filled in with a small curve so the bend looks worn smooth. None for solid cells.
    /// </summary>
    public CellCorners InnerCorners(int x, int y)
    {
        if (CellAt(x, y) != TerrainCell.Air)
        {
            return CellCorners.None;
        }

        bool up = CoversSide(CellAt(x, y - 1), CellSides.Bottom), down = CoversSide(CellAt(x, y + 1), CellSides.Top);
        bool left = CoversSide(CellAt(x - 1, y), CellSides.Right), right = CoversSide(CellAt(x + 1, y), CellSides.Left);
        CellCorners corners = CellCorners.None;
        if (up && left) corners |= CellCorners.TopLeft;
        if (up && right) corners |= CellCorners.TopRight;
        if (down && left) corners |= CellCorners.BottomLeft;
        if (down && right) corners |= CellCorners.BottomRight;
        return corners;
    }

    /// <summary>Every run of open faces on <paramref name="side"/> (exactly one side flag), merged along the face.</summary>
    public IEnumerable<FaceRun> Runs(CellSides side)
    {
        bool horizontal = side is CellSides.Top or CellSides.Bottom;
        if (!horizontal && side is not (CellSides.Left or CellSides.Right))
        {
            throw new ArgumentException("Pass exactly one side.", nameof(side));
        }

        int lines = horizontal ? Height : Width;
        int along = horizontal ? Width : Height;
        for (int line = 0; line < lines; line++)
        {
            int start = -1;
            for (int i = 0; i <= along; i++)
            {
                bool open = i < along && (horizontal
                    ? OpenSides(i, line).HasFlag(side)
                    : OpenSides(line, i).HasFlag(side));
                if (open && start < 0)
                {
                    start = i;
                }
                else if (!open && start >= 0)
                {
                    yield return horizontal
                        ? new FaceRun(start, line, i - start, side)
                        : new FaceRun(line, start, i - start, side);
                    start = -1;
                }
            }
        }
    }

    /// <summary>A small, stable number for a cell (0 to 999), so decorations land in the same places every time.</summary>
    public static int Noise(int x, int y, int salt = 0)
    {
        unchecked
        {
            uint h = (uint)((x * 73856093) ^ (y * 19349663) ^ (salt * 83492791));
            h ^= h >> 13;
            h *= 0x5bd1e995;
            h ^= h >> 15;
            return (int)(h % 1000);
        }
    }

    private int[,] ComputeDepths()
    {
        var depth = new int[Width, Height];
        var queue = new Queue<(int X, int Y)>();
        for (int x = 0; x < Width; x++)
        {
            for (int y = 0; y < Height; y++)
            {
                if (_cells[x, y] != TerrainCell.Solid)
                {
                    continue;
                }

                // Surface rock touches air or a slope on some side (rock under a slope shades like the slope itself).
                depth[x, y] = MaxDepth;
                if (CellAt(x, y - 1) != TerrainCell.Solid || CellAt(x, y + 1) != TerrainCell.Solid
                    || CellAt(x - 1, y) != TerrainCell.Solid || CellAt(x + 1, y) != TerrainCell.Solid)
                {
                    depth[x, y] = 1;
                    queue.Enqueue((x, y));
                }
            }
        }

        // Spread inwards one step at a time from the surface cells.
        while (queue.Count > 0)
        {
            var (x, y) = queue.Dequeue();
            int next = depth[x, y] + 1;
            if (next > MaxDepth)
            {
                continue;
            }

            foreach (var (nx, ny) in new[] { (x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1) })
            {
                if (nx >= 0 && ny >= 0 && nx < Width && ny < Height && _cells[nx, ny] == TerrainCell.Solid && depth[nx, ny] > next)
                {
                    depth[nx, ny] = next;
                    queue.Enqueue((nx, ny));
                }
            }
        }

        return depth;
    }
}
