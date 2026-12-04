using System.Globalization;

namespace Shift.Core.World;

/// <summary>What a map cell is made of.</summary>
public enum TileKind
{
    /// <summary>Empty space. Entities, gates and the spawn sit in air cells.</summary>
    Air,

    /// <summary>Solid ground or wall.</summary>
    Solid,

    /// <summary>A thin platform the player can jump up through and stand on.</summary>
    OneWay,

    /// <summary>A climbable wall (vines or a ladder). It isn't solid; the player holds on to it.</summary>
    Climb,

    /// <summary>Lava. It isn't solid; touching it hurts and bounces the player out.</summary>
    Lava,

    /// <summary>A floor slope rising to the right (<c>/</c>): the lower-right half of the cell is solid.</summary>
    SlopeUp,

    /// <summary>A floor slope falling to the right (<c>\</c>): the lower-left half of the cell is solid.</summary>
    SlopeDown,

    /// <summary>A ceiling slope (<c>{</c>): the upper-left half of the cell is solid, so the ceiling rises to the right.</summary>
    CeilingLeft,

    /// <summary>A ceiling slope (<c>}</c>): the upper-right half of the cell is solid, so the ceiling falls to the right.</summary>
    CeilingRight,
}

/// <summary>
/// A straight diagonal run of slope cells of one kind. <see cref="Start"/> is its leftmost cell; <c>/</c> and
/// <c>{</c> runs go up and right from there, <c>\</c> and <c>}</c> runs go down and right.
/// </summary>
public readonly record struct SlopeRun(TileKind Kind, Cell Start, int Length)
{
    /// <summary>True for runs that climb to the right (<c>/</c> and <c>{</c>).</summary>
    public bool Rises => Kind is TileKind.SlopeUp or TileKind.CeilingLeft;

    /// <summary>The cell <paramref name="i"/> steps along the run.</summary>
    public Cell CellAt(int i) => new(Start.X + i, Rises ? Start.Y - i : Start.Y + i);
}

/// <summary>The biome an area belongs to. It picks the look and which enemies the map's enemy symbols become.</summary>
public enum Biome
{
    Forest,
    Caves,
    LavaDeep,
}

/// <summary>A cell position in a map. X goes right and Y goes down, starting at 0 in the top left.</summary>
public readonly record struct Cell(int X, int Y);

/// <summary>A rectangle of cells, used to merge many tiles into a few collision shapes.</summary>
public readonly record struct CellRect(int X, int Y, int Width, int Height)
{
    public int Right => X + Width;

    public int Bottom => Y + Height;

    public bool Contains(int x, int y) => x >= X && x < Right && y >= Y && y < Bottom;
}

/// <summary>
/// A way from one area to another. Walking into its cells sends the player to <see cref="TargetArea"/>, where they
/// arrive at the target gate's <see cref="Arrival"/> cell.
/// </summary>
/// <param name="Name">The gate's name in this area, such as "east".</param>
/// <param name="Symbol">The digit that marks the gate's cells in the map.</param>
/// <param name="TargetArea">The area this gate leads to.</param>
/// <param name="TargetGate">The gate in the target area that the player comes out of.</param>
/// <param name="Bounds">The gate's trigger cells.</param>
/// <param name="Arrival">Where a player coming in through this gate appears (the cell their feet are in).</param>
public sealed record MapGate(string Name, char Symbol, string TargetArea, string TargetGate, CellRect Bounds, Cell Arrival);

/// <summary>Something placed in the map, such as an ore rock, a tree, an enemy or a rift. It stands on the floor of its cell.</summary>
public sealed record MapEntity(char Symbol, Cell Cell);

/// <summary>
/// One overworld area loaded from a text map. Each character is one <see cref="TileSize"/> pixel cell.
/// </summary>
/// <remarks>
/// <para>The file has a header, a line with <c>---</c>, then the grid. Header lines:</para>
/// <list type="bullet">
/// <item><c>id: forest_edge</c>, <c>name: Whisperwood</c>, <c>biome: forest|caves|lava</c> (all required)</item>
/// <item><c>rift: forest_rift</c>, the rift id used by <c>R</c> cells</item>
/// <item><c>gate 1 east -> hub.west arrive -3 0</c>: digit, name, target area and gate, and the arrival cell
/// measured from the gate's bottom-centre cell</item>
/// <item>Lines starting with <c>//</c> are comments.</item>
/// </list>
/// <para>Grid symbols: <c>#</c> solid, <c>=</c> one-way platform, <c>H</c> climbable wall, <c>L</c> lava,
/// <c>/</c> and <c>\</c> floor slopes (rising and falling to the right), <c>{</c> and <c>}</c> ceiling slopes,
/// <c>.</c> or space air, <c>S</c> the default spawn, <c>1</c>-<c>9</c> gate cells, and the entities in
/// <see cref="EntitySymbols"/>.</para>
/// </remarks>
public sealed class AreaMap
{
    /// <summary>Pixels per cell.</summary>
    public const int TileSize = 32;

    /// <summary>
    /// Entity symbols: <c>o</c> copper ore, <c>i</c> iron ore, <c>x</c> obsidian, <c>p</c> herb plant,
    /// <c>t</c> tree, <c>c</c> glowcap, <c>f</c> ember bloom, <c>e</c> the biome's common enemy,
    /// <c>E</c> the biome's tough enemy, <c>R</c> a rift.
    /// </summary>
    public const string EntitySymbols = "oixptcfeER";

    private readonly char[][] _rows;

    private AreaMap(string id, string name, Biome biome, string? riftId, char[][] rows,
        IReadOnlyList<MapGate> gates, IReadOnlyList<MapEntity> entities, Cell spawn)
    {
        Id = id;
        Name = name;
        Biome = biome;
        RiftId = riftId;
        _rows = rows;
        Gates = gates;
        Entities = entities;
        Spawn = spawn;
    }

    /// <summary>The area's id, such as "forest_edge".</summary>
    public string Id { get; }

    /// <summary>The name shown to the player, such as "Whisperwood".</summary>
    public string Name { get; }

    public Biome Biome { get; }

    /// <summary>The rift that <c>R</c> cells lead to, or null if the area has none.</summary>
    public string? RiftId { get; }

    /// <summary>Width in cells.</summary>
    public int Width => _rows[0].Length;

    /// <summary>Height in cells.</summary>
    public int Height => _rows.Length;

    /// <summary>Every gate in the area.</summary>
    public IReadOnlyList<MapGate> Gates { get; }

    /// <summary>Every entity in the area, top to bottom, left to right.</summary>
    public IReadOnlyList<MapEntity> Entities { get; }

    /// <summary>The default spawn cell, used when a save loads into this area.</summary>
    public Cell Spawn { get; }

    /// <summary>The character at a cell, or '#' outside the map.</summary>
    public char SymbolAt(int x, int y) => InBounds(x, y) ? _rows[y][x] : '#';

    /// <summary>What a cell is made of. Everything outside the map counts as solid.</summary>
    public TileKind TileAt(int x, int y) => KindOf(SymbolAt(x, y));

    public bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;

    /// <summary>Finds a gate by name.</summary>
    public MapGate? GetGate(string name) =>
        Gates.FirstOrDefault(g => string.Equals(g.Name, name, StringComparison.OrdinalIgnoreCase));

    /// <summary>The bottom-centre of a cell in pixels: where something standing in that cell has its feet.</summary>
    public static (float X, float Y) FeetOf(Cell cell) =>
        ((cell.X * TileSize) + (TileSize / 2f), (cell.Y + 1) * TileSize);

    /// <summary>
    /// Covers every cell of one kind with as few rectangles as it can: it takes the longest runs across each row,
    /// then grows each run down while the rows below have the same run. Used to make collision shapes.
    /// </summary>
    public IReadOnlyList<CellRect> MergeRects(TileKind kind)
    {
        var used = new bool[Height, Width];
        var rects = new List<CellRect>();
        for (int y = 0; y < Height; y++)
        {
            int x = 0;
            while (x < Width)
            {
                if (used[y, x] || TileAt(x, y) != kind)
                {
                    x++;
                    continue;
                }

                int end = x;
                while (end < Width && !used[y, end] && TileAt(end, y) == kind)
                {
                    end++;
                }

                int bottom = y + 1;
                while (bottom < Height && RunMatches(bottom, x, end, kind, used))
                {
                    bottom++;
                }

                for (int yy = y; yy < bottom; yy++)
                {
                    for (int xx = x; xx < end; xx++)
                    {
                        used[yy, xx] = true;
                    }
                }

                rects.Add(new CellRect(x, y, end - x, bottom - y));
                x = end;
            }
        }

        return rects;
    }

    /// <summary>
    /// Runs of solid cells whose top is open (the cell above isn't solid), one rectangle per run, one cell tall.
    /// The game draws grass, moss or glowing crust along these.
    /// </summary>
    public IReadOnlyList<CellRect> SurfaceRuns()
    {
        var runs = new List<CellRect>();
        for (int y = 0; y < Height; y++)
        {
            int x = 0;
            while (x < Width)
            {
                if (!IsOpenTop(x, y))
                {
                    x++;
                    continue;
                }

                int start = x;
                while (x < Width && IsOpenTop(x, y))
                {
                    x++;
                }

                runs.Add(new CellRect(start, y, x - start, 1));
            }
        }

        return runs;
    }

    private bool IsOpenTop(int x, int y) =>
        TileAt(x, y) == TileKind.Solid && y > 0 && TileAt(x, y - 1) != TileKind.Solid;

    private bool RunMatches(int y, int start, int end, TileKind kind, bool[,] used)
    {
        for (int x = start; x < end; x++)
        {
            if (used[y, x] || TileAt(x, y) != kind)
            {
                return false;
            }
        }

        // Only grow down if the run doesn't continue past its ends in the lower row; otherwise that row's
        // longer run would be split.
        bool extendsLeft = start > 0 && !used[y, start - 1] && TileAt(start - 1, y) == kind;
        bool extendsRight = end < Width && !used[y, end] && TileAt(end, y) == kind;
        return !extendsLeft && !extendsRight;
    }

    /// <summary>What a grid character is made of.</summary>
    public static TileKind KindOf(char symbol) => symbol switch
    {
        '#' => TileKind.Solid,
        '=' => TileKind.OneWay,
        'H' => TileKind.Climb,
        'L' => TileKind.Lava,
        '/' => TileKind.SlopeUp,
        '\\' => TileKind.SlopeDown,
        '{' => TileKind.CeilingLeft,
        '}' => TileKind.CeilingRight,
        _ => TileKind.Air,
    };

    /// <summary>True for the two floor slopes, which can be walked on.</summary>
    public static bool IsFloorSlope(TileKind kind) => kind is TileKind.SlopeUp or TileKind.SlopeDown;

    /// <summary>True for any of the four slope kinds.</summary>
    public static bool IsSlope(TileKind kind) =>
        kind is TileKind.SlopeUp or TileKind.SlopeDown or TileKind.CeilingLeft or TileKind.CeilingRight;

    /// <summary>
    /// Every slope cell grouped into straight diagonal runs of the same kind, so each run can be one collision shape.
    /// </summary>
    public IReadOnlyList<SlopeRun> SlopeRuns()
    {
        var used = new bool[Width, Height];
        var runs = new List<SlopeRun>();
        for (int x = 0; x < Width; x++)
        {
            for (int y = 0; y < Height; y++)
            {
                TileKind kind = TileAt(x, y);
                if (used[x, y] || !IsSlope(kind))
                {
                    continue;
                }

                // Walk back to the leftmost cell of this diagonal, then forward to its end.
                bool rises = kind is TileKind.SlopeUp or TileKind.CeilingLeft;
                int dy = rises ? -1 : 1;
                int sx = x, sy = y;
                while (InBounds(sx - 1, sy - dy) && TileAt(sx - 1, sy - dy) == kind && !used[sx - 1, sy - dy])
                {
                    sx--;
                    sy -= dy;
                }

                int length = 0;
                while (InBounds(sx + length, sy + (dy * length)) && TileAt(sx + length, sy + (dy * length)) == kind)
                {
                    used[sx + length, sy + (dy * length)] = true;
                    length++;
                }

                runs.Add(new SlopeRun(kind, new Cell(sx, sy), length));
            }
        }

        return runs;
    }

    /// <summary>
    /// The collision triangle for a slope run, in pixels: the run's diagonal plus the solid rock it rests against (below
    /// a floor slope, above a ceiling slope). <see cref="Parse"/> checks that rock really is solid.
    /// </summary>
    public static (float X, float Y)[] SlopeTriangle(SlopeRun run)
    {
        int n = run.Length;
        int x = run.Start.X, y = run.Start.Y;
        (float, float) P(int cx, int cy) => (cx * TileSize, cy * TileSize);
        return run.Kind switch
        {
            // Diagonal from the first cell's bottom-left to the last cell's top-right.
            TileKind.SlopeUp => new[] { P(x, y + 1), P(x + n, y - n + 1), P(x + n, y + 1) },
            TileKind.CeilingLeft => new[] { P(x, y + 1), P(x + n, y - n + 1), P(x, y - n + 1) },

            // Diagonal from the first cell's top-left to the last cell's bottom-right.
            TileKind.SlopeDown => new[] { P(x, y), P(x + n, y + n), P(x, y + n) },
            _ => new[] { P(x, y), P(x + n, y + n), P(x + n, y) },
        };
    }

    /// <summary>
    /// The cells that lie fully inside a slope run's collision triangle (the rock it rests against), which must be solid
    /// or slope cells of the same run.
    /// </summary>
    public static IEnumerable<Cell> SupportCells(SlopeRun run)
    {
        int n = run.Length;
        for (int i = 0; i < n; i++)
        {
            Cell c = run.CellAt(i);
            // The cells between this slope cell and the triangle's flat side: below a floor slope, above a ceiling one.
            // On "/" and "}" runs that side gets longer along the run; on "\" and "{" runs it gets shorter.
            bool towardsBottom = run.Kind is TileKind.SlopeUp or TileKind.SlopeDown;
            int count = run.Kind is TileKind.SlopeUp or TileKind.CeilingRight ? i : n - 1 - i;

            for (int k = 1; k <= count; k++)
            {
                yield return new Cell(c.X, towardsBottom ? c.Y + k : c.Y - k);
            }
        }
    }

    /// <summary>
    /// A terrain-only map from grid rows (no header, gates or entities), such as a rift room's ground. Only terrain
    /// symbols are allowed (<c>#</c>, <c>=</c>, <c>H</c>, <c>L</c>, slopes and air), slopes must rest on rock, and the
    /// spawn is the first air cell. Throws <see cref="FormatException"/> when something is wrong.
    /// </summary>
    public static AreaMap FromGrid(string id, IReadOnlyList<string> rows, Biome biome = Biome.Forest)
    {
        ArgumentNullException.ThrowIfNull(rows);
        if (rows.Count == 0 || rows[0].Length == 0)
        {
            throw new FormatException($"Grid '{id}' is empty.");
        }

        int width = rows[0].Length;
        var grid = new char[rows.Count][];
        Cell? firstAir = null;
        for (int y = 0; y < rows.Count; y++)
        {
            if (rows[y].Length != width)
            {
                throw new FormatException($"Grid '{id}' row {y} is {rows[y].Length} wide, expected {width}.");
            }

            grid[y] = rows[y].ToCharArray();
            for (int x = 0; x < width; x++)
            {
                char c = grid[y][x];
                if (c is not ('#' or '=' or 'H' or 'L' or '.' or '/' or '\\' or '{' or '}'))
                {
                    throw new FormatException($"Grid '{id}' has a non-terrain symbol '{c}' at ({x}, {y}).");
                }

                if (c == '.' && firstAir is null)
                {
                    firstAir = new Cell(x, y);
                }
            }
        }

        var map = new AreaMap(id, id, biome, null, grid, Array.Empty<MapGate>(), Array.Empty<MapEntity>(), firstAir ?? new Cell(0, 0));
        CheckSlopes(map);
        return map;
    }

    private static void CheckSlopes(AreaMap map)
    {
        foreach (SlopeRun run in map.SlopeRuns())
        {
            foreach (Cell support in SupportCells(run))
            {
                if (map.TileAt(support.X, support.Y) != TileKind.Solid)
                {
                    throw new FormatException(
                        $"Map '{map.Id}' slope at ({run.Start.X}, {run.Start.Y}) needs solid rock at ({support.X}, {support.Y}).");
                }
            }
        }
    }

    /// <summary>Reads a map from its text. Throws <see cref="FormatException"/> with the line number when something is wrong.</summary>
    public static AreaMap Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        string[] lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        int separator = Array.FindIndex(lines, l => l.Trim() == "---");
        if (separator < 0)
        {
            throw new FormatException("The map has no '---' line between the header and the grid.");
        }

        string? id = null, name = null, riftId = null;
        Biome? biome = null;
        var gateLines = new List<(int Line, char Symbol, string Name, string TargetArea, string TargetGate, int Dx, int Dy)>();

        for (int i = 0; i < separator; i++)
        {
            string line = lines[i].Trim();
            if (line.Length == 0 || line.StartsWith("//", StringComparison.Ordinal))
            {
                continue;
            }

            if (line.StartsWith("gate ", StringComparison.Ordinal))
            {
                gateLines.Add(ParseGateLine(line, i + 1));
                continue;
            }

            int colon = line.IndexOf(':');
            if (colon < 0)
            {
                throw new FormatException($"Line {i + 1}: expected 'key: value' or a gate line, got '{line}'.");
            }

            string key = line[..colon].Trim();
            string value = line[(colon + 1)..].Trim();
            switch (key)
            {
                case "id": id = value; break;
                case "name": name = value; break;
                case "rift": riftId = value; break;
                case "biome": biome = ParseBiome(value, i + 1); break;
                default: throw new FormatException($"Line {i + 1}: unknown header '{key}'.");
            }
        }

        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(name) || biome is null)
        {
            throw new FormatException("The map header needs 'id', 'name' and 'biome'.");
        }

        // The grid: trailing blank lines are ignored, every row must be the same width.
        var gridLines = lines.Skip(separator + 1).ToList();
        while (gridLines.Count > 0 && gridLines[^1].Trim().Length == 0)
        {
            gridLines.RemoveAt(gridLines.Count - 1);
        }

        if (gridLines.Count == 0)
        {
            throw new FormatException($"Map '{id}' has an empty grid.");
        }

        int width = gridLines[0].Length;
        var rows = new char[gridLines.Count][];
        for (int y = 0; y < gridLines.Count; y++)
        {
            if (gridLines[y].Length != width)
            {
                throw new FormatException($"Map '{id}' grid row {y} is {gridLines[y].Length} wide, expected {width}.");
            }

            rows[y] = gridLines[y].Replace(' ', '.').ToCharArray();
        }

        var entities = new List<MapEntity>();
        var gateCells = new Dictionary<char, List<Cell>>();
        Cell? spawn = null;
        for (int y = 0; y < rows.Length; y++)
        {
            for (int x = 0; x < width; x++)
            {
                char c = rows[y][x];
                if (c is '#' or '=' or 'H' or 'L' or '.' or '/' or '\\' or '{' or '}')
                {
                    continue;
                }

                if (c == 'S')
                {
                    if (spawn is not null)
                    {
                        throw new FormatException($"Map '{id}' has more than one spawn 'S'.");
                    }

                    spawn = new Cell(x, y);
                }
                else if (c is >= '1' and <= '9')
                {
                    if (!gateCells.TryGetValue(c, out var cells))
                    {
                        gateCells[c] = cells = new List<Cell>();
                    }

                    cells.Add(new Cell(x, y));
                }
                else if (EntitySymbols.Contains(c))
                {
                    entities.Add(new MapEntity(c, new Cell(x, y)));
                }
                else
                {
                    throw new FormatException($"Map '{id}' has an unknown symbol '{c}' at ({x}, {y}).");
                }
            }
        }

        if (spawn is null)
        {
            throw new FormatException($"Map '{id}' has no spawn 'S'.");
        }

        if (entities.Any(e => e.Symbol == 'R') && string.IsNullOrWhiteSpace(riftId))
        {
            throw new FormatException($"Map '{id}' has a rift 'R' but no 'rift:' header.");
        }

        var gates = new List<MapGate>();
        foreach (var g in gateLines)
        {
            if (!gateCells.Remove(g.Symbol, out var cells))
            {
                throw new FormatException($"Line {g.Line}: gate '{g.Symbol}' has no cells in the grid.");
            }

            var bounds = BoundsOf(cells);
            if (cells.Count != bounds.Width * bounds.Height)
            {
                throw new FormatException($"Map '{id}' gate '{g.Symbol}' cells don't form a rectangle.");
            }

            var arrival = new Cell(bounds.X + (bounds.Width / 2) + g.Dx, bounds.Bottom - 1 + g.Dy);
            gates.Add(new MapGate(g.Name, g.Symbol, g.TargetArea, g.TargetGate, bounds, arrival));
        }

        if (gateCells.Count > 0)
        {
            throw new FormatException($"Map '{id}' has gate cells '{gateCells.Keys.First()}' with no gate line.");
        }

        if (gates.GroupBy(g => g.Name, StringComparer.OrdinalIgnoreCase).Any(group => group.Count() > 1))
        {
            throw new FormatException($"Map '{id}' has two gates with the same name.");
        }

        var map = new AreaMap(id, name, biome.Value, riftId, rows, gates, entities, spawn.Value);
        CheckSlopes(map);
        return map;
    }

    private static (int, char, string, string, string, int, int) ParseGateLine(string line, int lineNumber)
    {
        // gate 1 east -> hub.west arrive -3 0
        string[] parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 8 || parts[3] != "->" || parts[5] != "arrive" || parts[1].Length != 1
            || parts[1][0] is < '1' or > '9')
        {
            throw new FormatException($"Line {lineNumber}: expected 'gate <1-9> <name> -> <area>.<gate> arrive <dx> <dy>'.");
        }

        string[] target = parts[4].Split('.');
        if (target.Length != 2 || target[0].Length == 0 || target[1].Length == 0)
        {
            throw new FormatException($"Line {lineNumber}: the gate target must look like 'area.gate'.");
        }

        if (!int.TryParse(parts[6], NumberStyles.Integer, CultureInfo.InvariantCulture, out int dx)
            || !int.TryParse(parts[7], NumberStyles.Integer, CultureInfo.InvariantCulture, out int dy))
        {
            throw new FormatException($"Line {lineNumber}: the arrive offset must be two whole numbers.");
        }

        return (lineNumber, parts[1][0], parts[2], target[0], target[1], dx, dy);
    }

    private static Biome ParseBiome(string value, int lineNumber) => value switch
    {
        "forest" => Biome.Forest,
        "caves" => Biome.Caves,
        "lava" => Biome.LavaDeep,
        _ => throw new FormatException($"Line {lineNumber}: unknown biome '{value}'. Use forest, caves or lava."),
    };

    private static CellRect BoundsOf(List<Cell> cells)
    {
        int minX = cells.Min(c => c.X), maxX = cells.Max(c => c.X);
        int minY = cells.Min(c => c.Y), maxY = cells.Max(c => c.Y);
        return new CellRect(minX, minY, maxX - minX + 1, maxY - minY + 1);
    }
}
