using System.Collections.Generic;
using Godot;
using Shift.Core.World;

/// <summary>What grows or glows along the open tops of the ground.</summary>
public enum TerrainLip
{
    /// <summary>Grass with blades (forest, hub).</summary>
    Grass,

    /// <summary>Soft moss that droops over edges, with a few glowing crystals (caves).</summary>
    Moss,

    /// <summary>A cracked glowing crust with embers (lava).</summary>
    Crust,

    /// <summary>Violet rift crystals (inside rifts).</summary>
    Rift,
}

/// <summary>The colours and decorations for one kind of ground.</summary>
public sealed record TerrainStyle(
    Color Rock, Color RockDeep, Color RockLight, Color Lip, Color LipDark, TerrainLip LipKind, Color Accent, bool Stalactites)
{
    /// <summary>Warm earth and stone under grass.</summary>
    public static readonly TerrainStyle Forest = new(
        new Color(0.42f, 0.33f, 0.3f), new Color(0.22f, 0.17f, 0.2f), new Color(0.58f, 0.47f, 0.4f),
        ArtPalette.Leaf, ArtPalette.LeafDark, TerrainLip.Grass, ArtPalette.Gold, false);

    /// <summary>Cool slate with moss and crystals.</summary>
    public static readonly TerrainStyle Caves = new(
        ArtPalette.Stone, ArtPalette.StoneDark, ArtPalette.StoneLight,
        new Color(0.32f, 0.6f, 0.58f), new Color(0.18f, 0.38f, 0.4f), TerrainLip.Moss, ArtPalette.Crystal, true);

    /// <summary>Dark basalt with a glowing crust.</summary>
    public static readonly TerrainStyle Lava = new(
        new Color(0.27f, 0.19f, 0.22f), new Color(0.13f, 0.08f, 0.1f), new Color(0.4f, 0.28f, 0.28f),
        new Color(1f, 0.5f, 0.15f), new Color(0.6f, 0.2f, 0.08f), TerrainLip.Crust, ArtPalette.Lantern, true);

    /// <summary>The hub: purple-grey stone with soft grass, the safe ground.</summary>
    public static readonly TerrainStyle Hub = new(
        new Color(0.33f, 0.28f, 0.42f), new Color(0.16f, 0.13f, 0.24f), new Color(0.48f, 0.42f, 0.6f),
        new Color(0.36f, 0.7f, 0.55f), ArtPalette.LeafDark, TerrainLip.Grass, ArtPalette.Gold, false);

    /// <summary>Inside a rift: dark violet rock with rift crystals.</summary>
    public static readonly TerrainStyle RiftRock = new(
        new Color(0.25f, 0.17f, 0.36f), new Color(0.11f, 0.07f, 0.18f), new Color(0.4f, 0.28f, 0.55f),
        ArtPalette.Rift, ArtPalette.RiftGlow, TerrainLip.Rift, ArtPalette.RiftCore, true);
}

/// <summary>
/// Draws solid ground as natural rock from a <see cref="TerrainShape"/>: rock that darkens with depth, strata and
/// pebbles inside, corners that stick out rounded off and bends filled in smoothly, a dark outline along every open
/// face, and the style's lip along open tops (grass, moss, glowing crust or rift crystals), with stalactites hanging
/// from ceilings in caves, lava and rifts. It only draws, once; collision is made separately and is unchanged.
/// </summary>
public partial class TerrainArt : Node2D
{
    private TerrainShape? _shape;
    private TerrainStyle _style = TerrainStyle.Forest;
    private float _cell = 32f;

    /// <summary>The shape being drawn.</summary>
    public TerrainShape? Shape => _shape;

    /// <summary>
    /// Draws <paramref name="shape"/> with cells of <paramref name="cellSize"/> pixels, its cell (0, 0) at this node's
    /// origin, in <paramref name="style"/>.
    /// </summary>
    public void Show(TerrainShape shape, float cellSize, TerrainStyle style)
    {
        _shape = shape;
        _cell = cellSize;
        _style = style;
        QueueRedraw();
    }

    /// <summary>
    /// Makes a terrain drawing for the solid (non one-way) rectangle shapes of every <see cref="StaticBody2D"/> under
    /// <paramref name="root"/>, and hides their old box visuals. Used by the hub and rift rooms, whose ground is made
    /// of rectangles. The grid is <paramref name="cellSize"/> pixels, lined up with <paramref name="gridOffset"/>.
    /// One-way platforms are drawn as wooden planks instead.
    /// </summary>
    public static TerrainArt? FromBodies(Node2D root, float cellSize, Vector2 gridOffset, TerrainStyle style, IEnumerable<string>? skipNames = null)
    {
        var skip = new HashSet<string>(skipNames ?? System.Array.Empty<string>());
        var rects = new List<(float X, float Y, float Width, float Height)>();
        var planks = new List<Rect2>();
        Transform2D toRoot = root.GlobalTransform.AffineInverse();
        foreach (Node node in root.FindChildren("*", nameof(StaticBody2D), recursive: true, owned: false))
        {
            if (node is not StaticBody2D body || skip.Contains(body.Name) || body.IsQueuedForDeletion())
            {
                continue;
            }

            foreach (Node child in body.GetChildren())
            {
                if (child is CollisionShape2D { Disabled: false, Shape: RectangleShape2D box } shape)
                {
                    Vector2 size = box.Size * shape.GlobalScale.Abs();
                    Vector2 centre = toRoot * shape.GlobalPosition;
                    var rect = new Rect2(centre - (size / 2f), size);
                    if (shape.OneWayCollision)
                    {
                        planks.Add(rect);
                    }
                    else
                    {
                        rects.Add((rect.Position.X, rect.Position.Y, rect.Size.X, rect.Size.Y));
                    }
                }
                else if (child is TextureRect or ColorRect && child.Name == "Visual")
                {
                    ((CanvasItem)child).Visible = false;
                }
            }
        }

        if (rects.Count == 0 && planks.Count == 0)
        {
            return null;
        }

        float minX = float.MaxValue, minY = float.MaxValue;
        foreach (var r in rects)
        {
            minX = Mathf.Min(minX, r.X);
            minY = Mathf.Min(minY, r.Y);
        }

        if (rects.Count == 0)
        {
            minX = 0f;
            minY = 0f;
        }

        // Start the grid on a line of the requested offset, at or before the top-left of the ground.
        float originX = gridOffset.X + (Mathf.Floor((minX - gridOffset.X) / cellSize) * cellSize);
        float originY = gridOffset.Y + (Mathf.Floor((minY - gridOffset.Y) / cellSize) * cellSize);
        var art = new TerrainArt { Name = "TerrainArt", Position = new Vector2(originX, originY), ZIndex = -1 };
        if (rects.Count > 0)
        {
            art.Show(TerrainShape.FromRects(rects, cellSize, originX, originY), cellSize, style);
        }

        art._planks = planks.ConvertAll(p => new Rect2(p.Position - art.Position, p.Size));
        return art;
    }

    private List<Rect2> _planks = new();

    /// <summary>Adds one-way planks to draw (in this node's coordinates), for areas built from maps.</summary>
    public void AddPlank(Rect2 plank)
    {
        _planks.Add(plank);
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_shape != null)
        {
            DrawFill(_shape);
            DrawInnerCorners(_shape);
            DrawSurfaceShading(_shape);
            DrawSlopes(_shape);
            DrawOutline(_shape);
            DrawLips(_shape);
            if (_style.Stalactites)
            {
                DrawStalactites(_shape);
            }
        }

        foreach (Rect2 plank in _planks)
        {
            DrawPlank(plank);
        }
    }

    private Color DepthColor(int depth) => depth switch
    {
        <= 1 => _style.Rock,
        2 => _style.Rock.Lerp(_style.RockDeep, 0.18f),
        3 => _style.Rock.Lerp(_style.RockDeep, 0.36f),
        _ => _style.Rock.Lerp(_style.RockDeep, 0.52f),
    };

    private Rect2 CellRect(int x, int y) => new(x * _cell, y * _cell, _cell, _cell);

    /// <summary>
    /// The radius stuck-out corners are rounded to: just under half a cell, so two rounded corners on the same side of a
    /// cell never overlap.
    /// </summary>
    private float Round => _cell * 0.48f;

    /// <summary>
    /// Rock fill: runs of cells of the same depth in each row, with stuck-out corners rounded. Soft round blotches of
    /// lighter and darker stone are scattered over it afterwards, which hides the cell grid and blends the depth bands.
    /// </summary>
    private void DrawFill(TerrainShape s)
    {
        for (int y = 0; y < s.Height; y++)
        {
            int start = -1;
            int key = -1;
            for (int x = 0; x <= s.Width; x++)
            {
                bool plain = x < s.Width && s.IsSolid(x, y) && s.OuterCorners(x, y) == CellCorners.None;
                int k = plain ? s.Depth(x, y) : -1;
                if (start >= 0 && k != key)
                {
                    DrawRect(new Rect2(start * _cell, y * _cell, (x - start) * _cell, _cell), DepthColor(key));
                    start = -1;
                }

                if (plain && start < 0)
                {
                    start = x;
                    key = k;
                }

                if (x < s.Width && s.IsSolid(x, y) && !plain)
                {
                    DrawColoredPolygon(RoundedCell(x, y, s.OuterCorners(x, y)), DepthColor(s.Depth(x, y)));
                }
            }
        }

        // Soft blotches: round patches that cross cell lines, kept far enough inside to never reach the air.
        for (int y = 0; y < s.Height; y++)
        {
            for (int x = 0; x < s.Width; x++)
            {
                int d = s.Depth(x, y);
                int n = TerrainShape.Noise(x, y, 31);
                if (d < 2 || n >= 260)
                {
                    continue;
                }

                float room = (d - 1) * _cell;
                float radius = Mathf.Min(_cell * (0.9f + (n % 7 * 0.2f)), room);
                Vector2 centre = CellRect(x, y).GetCenter() + new Vector2(((n % 11) - 5) * _cell * 0.06f, ((n / 11 % 9) - 4) * _cell * 0.06f);
                bool dark = n % 3 != 0;
                Color tone = dark ? new Color(_style.RockDeep, 0.06f + (d * 0.012f)) : new Color(_style.RockLight, 0.045f);
                DrawCircle(centre, radius, tone);
                DrawCircle(centre + new Vector2(radius * 0.35f, -radius * 0.2f), radius * 0.6f, tone);
            }
        }

        // Strata and pebbles inside the rock.
        for (int y = 0; y < s.Height; y++)
        {
            for (int x = 0; x < s.Width; x++)
            {
                int d = s.Depth(x, y);
                if (d < 2)
                {
                    continue;
                }

                int n = TerrainShape.Noise(x, y);
                Rect2 c = CellRect(x, y);
                if (n < 90)
                {
                    var at = c.Position + new Vector2(4 + (n % 23) * (_cell - 8) / 23f, 4 + (n / 23 % 19) * (_cell - 8) / 19f);
                    DrawCircle(at, _cell * (0.07f + (n % 5 * 0.015f)), new Color(_style.RockLight, d >= 3 ? 0.25f : 0.4f));
                }
                else if (n < 150)
                {
                    float y0 = c.Position.Y + (_cell * (0.3f + (n % 4 * 0.12f)));
                    DrawLine(new Vector2(c.Position.X, y0), new Vector2(c.End.X, y0 + ((n % 3) - 1) * 2f), new Color(_style.RockDeep, 0.5f), 1.5f);
                }
            }
        }
    }

    /// <summary>A cell square with the given corners replaced by quarter-circle curves.</summary>
    private Vector2[] RoundedCell(int x, int y, CellCorners corners)
    {
        Rect2 c = CellRect(x, y);
        float r = Round;
        var points = new List<Vector2>();
        void Corner(bool round, Vector2 corner, Vector2 centre, float startAngle)
        {
            if (!round)
            {
                points.Add(corner);
                return;
            }

            for (int i = 0; i <= 5; i++)
            {
                float a = startAngle + (Mathf.Pi / 2f * i / 5f);
                points.Add(centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r);
            }
        }

        Corner(corners.HasFlag(CellCorners.TopLeft), c.Position, c.Position + new Vector2(r, r), Mathf.Pi);
        Corner(corners.HasFlag(CellCorners.TopRight), new Vector2(c.End.X, c.Position.Y), new Vector2(c.End.X - r, c.Position.Y + r), -Mathf.Pi / 2f);
        Corner(corners.HasFlag(CellCorners.BottomRight), c.End, c.End - new Vector2(r, r), 0f);
        Corner(corners.HasFlag(CellCorners.BottomLeft), new Vector2(c.Position.X, c.End.Y), new Vector2(c.Position.X + r, c.End.Y - r), Mathf.Pi / 2f);
        return points.ToArray();
    }

    /// <summary>Small curved fills in the air corners of bends, so floors meet walls smoothly.</summary>
    private void DrawInnerCorners(TerrainShape s)
    {
        float r = _cell * 0.35f;
        for (int y = 0; y < s.Height; y++)
        {
            for (int x = 0; x < s.Width; x++)
            {
                CellCorners corners = s.InnerCorners(x, y);
                if (corners == CellCorners.None)
                {
                    continue;
                }

                Rect2 c = CellRect(x, y);
                Color fill = _style.Rock;
                if (corners.HasFlag(CellCorners.TopLeft)) DrawFillet(c.Position, new Vector2(1, 1), r, fill);
                if (corners.HasFlag(CellCorners.TopRight)) DrawFillet(new Vector2(c.End.X, c.Position.Y), new Vector2(-1, 1), r, fill);
                if (corners.HasFlag(CellCorners.BottomLeft)) DrawFillet(new Vector2(c.Position.X, c.End.Y), new Vector2(1, -1), r, fill);
                if (corners.HasFlag(CellCorners.BottomRight)) DrawFillet(c.End, new Vector2(-1, -1), r, fill);
            }
        }
    }

    /// <summary>The wedge between a corner and a quarter circle bulging away from it.</summary>
    private void DrawFillet(Vector2 corner, Vector2 into, float r, Color fill)
    {
        var points = new List<Vector2> { corner };
        Vector2 centre = corner + (into * r);
        for (int i = 0; i <= 6; i++)
        {
            float t = i / 6f;
            // From the point on one wall round to the point on the other, curving in towards the corner.
            float a = Mathf.Pi / 2f * t;
            points.Add(centre - new Vector2(into.X * Mathf.Cos(a), into.Y * Mathf.Sin(a)) * r);
        }

        points[1] = corner + new Vector2(0, into.Y * r);
        points[^1] = corner + new Vector2(into.X * r, 0);
        DrawColoredPolygon(points.ToArray(), fill);
    }

    /// <summary>A lighter band just inside open tops, darker bands inside sides and ceilings.</summary>
    private void DrawSurfaceShading(TerrainShape s)
    {
        float band = Mathf.Min(6f, _cell * 0.25f);
        foreach (FaceRun run in s.Runs(CellSides.Top))
        {
            DrawRect(new Rect2(run.X * _cell, run.Y * _cell, run.Length * _cell, band), new Color(_style.RockLight, 0.55f));
        }

        foreach (FaceRun run in s.Runs(CellSides.Bottom))
        {
            DrawRect(new Rect2(run.X * _cell, ((run.Y + 1) * _cell) - band, run.Length * _cell, band), new Color(_style.RockDeep, 0.5f));
        }

        foreach (CellSides side in new[] { CellSides.Left, CellSides.Right })
        {
            foreach (FaceRun run in s.Runs(side))
            {
                float x = side == CellSides.Left ? run.X * _cell : ((run.X + 1) * _cell) - band;
                DrawRect(new Rect2(x, run.Y * _cell, band, run.Length * _cell), new Color(_style.RockDeep, 0.35f));
            }
        }
    }

    /// <summary>The dark outline along every open face, curving round rounded corners.</summary>
    private void DrawOutline(TerrainShape s)
    {
        float r = Round;
        Color line = ArtPalette.Outline;
        for (int y = 0; y < s.Height; y++)
        {
            for (int x = 0; x < s.Width; x++)
            {
                CellSides open = s.OpenSides(x, y);
                if (open == CellSides.None)
                {
                    continue;
                }

                CellCorners round = s.OuterCorners(x, y);
                Rect2 c = CellRect(x, y);
                float tl = round.HasFlag(CellCorners.TopLeft) ? r : 0f, tr = round.HasFlag(CellCorners.TopRight) ? r : 0f;
                float bl = round.HasFlag(CellCorners.BottomLeft) ? r : 0f, br = round.HasFlag(CellCorners.BottomRight) ? r : 0f;
                if (open.HasFlag(CellSides.Top)) DrawLine(c.Position + new Vector2(tl, 0), new Vector2(c.End.X - tr, c.Position.Y), line, 2f);
                if (open.HasFlag(CellSides.Bottom)) DrawLine(new Vector2(c.Position.X + bl, c.End.Y), c.End - new Vector2(br, 0), line, 2f);
                if (open.HasFlag(CellSides.Left)) DrawLine(c.Position + new Vector2(0, tl), new Vector2(c.Position.X, c.End.Y - bl), line, 2f);
                if (open.HasFlag(CellSides.Right)) DrawLine(new Vector2(c.End.X, c.Position.Y + tr), c.End - new Vector2(0, br), line, 2f);
                if (tl > 0) DrawArc(c.Position + new Vector2(r, r), r, Mathf.Pi, Mathf.Pi * 1.5f, 6, line, 2f);
                if (tr > 0) DrawArc(new Vector2(c.End.X - r, c.Position.Y + r), r, Mathf.Pi * 1.5f, Mathf.Tau, 6, line, 2f);
                if (br > 0) DrawArc(c.End - new Vector2(r, r), r, 0f, Mathf.Pi / 2f, 6, line, 2f);
                if (bl > 0) DrawArc(new Vector2(c.Position.X + r, c.End.Y - r), r, Mathf.Pi / 2f, Mathf.Pi, 6, line, 2f);
            }
        }
    }

    /// <summary>
    /// Slope cells: a rock triangle with a light band and an outline along the diagonal, and the style's lip along
    /// floor slopes so grass, moss or crust follows the ground up and down hills.
    /// </summary>
    private void DrawSlopes(TerrainShape s)
    {
        foreach (var (x, y, cell) in s.Slopes())
        {
            Rect2 c = CellRect(x, y);
            Vector2 tl = c.Position, tr = new(c.End.X, c.Position.Y), bl = new(c.Position.X, c.End.Y), br = c.End;
            (Vector2[] tri, Vector2 a, Vector2 b, bool floor) = cell switch
            {
                TerrainCell.SlopeUp => (new[] { bl, tr, br }, bl, tr, true),
                TerrainCell.SlopeDown => (new[] { tl, br, bl }, tl, br, true),
                TerrainCell.CeilingLeft => (new[] { tl, tr, bl }, bl, tr, false),
                _ => (new[] { tl, tr, br }, tl, br, false),
            };

            DrawColoredPolygon(tri, _style.Rock);

            // Shading band just inside the diagonal: light on floors, dark on ceilings.
            Vector2 inward = (tri[0] + tri[1] + tri[2]) / 3f - ((a + b) / 2f);
            inward = inward.Normalized() * 3f;
            DrawLine(a + inward, b + inward, floor ? new Color(_style.RockLight, 0.55f) : new Color(_style.RockDeep, 0.5f), 5f);
            DrawLine(a, b, ArtPalette.Outline, 2f, true);
            if (floor)
            {
                DrawLipAlong(a, b, x, y);
            }
        }
    }

    /// <summary>The style's lip along a sloping floor from <paramref name="a"/> to <paramref name="b"/>.</summary>
    private void DrawLipAlong(Vector2 a, Vector2 b, int cellX, int cellY)
    {
        Vector2 along = b - a;
        float length = along.Length();
        switch (_style.LipKind)
        {
            case TerrainLip.Grass:
                DrawLine(a, b, _style.Lip, 5f, true);
                for (float d = 3f; d < length - 2f; d += 5f)
                {
                    Vector2 p = a + (along * (d / length));
                    int n = TerrainShape.Noise(cellX * 13 + (int)d, cellY, 7);
                    float h = 3f + (n % 6);
                    float lean = ((n / 6 % 5) - 2) * 0.8f;
                    DrawColoredPolygon(new[] { p + new Vector2(-1.6f, 1), p + new Vector2(lean, -h), p + new Vector2(1.6f, 1) }, n % 3 == 0 ? _style.LipDark : _style.Lip);
                }

                break;
            case TerrainLip.Moss:
                DrawLine(a, b, _style.Lip, 6f, true);
                for (float d = 4f; d < length - 3f; d += 7f)
                {
                    int n = TerrainShape.Noise(cellX * 17 + (int)d, cellY, 11);
                    DrawCircle(a + (along * (d / length)) + new Vector2(0, -1), 3f + (n % 3), _style.Lip);
                }

                break;
            case TerrainLip.Crust:
                DrawLine(a + new Vector2(0, 2), b + new Vector2(0, 2), _style.LipDark, 5f, true);
                DrawLine(a, b, _style.Lip, 2f, true);
                if (TerrainShape.Noise(cellX, cellY, 13) % 3 == 0)
                {
                    ArtDraw.Glow(this, (a + b) / 2f, 9f, _style.Lip, 1.2f, 5);
                }

                break;
            default:
                DrawLine(a, b, new Color(_style.Lip, 0.7f), 3f, true);
                if (TerrainShape.Noise(cellX, cellY, 17) % 3 == 0)
                {
                    Vector2 p = (a + b) / 2f;
                    ArtDraw.Glow(this, p + new Vector2(0, -5), 9f, _style.LipDark, 1f, 5);
                    DrawColoredPolygon(new[] { p + new Vector2(-3, 1), p + new Vector2(-1, -10), p + new Vector2(1, -8), p + new Vector2(3, 1) }, _style.Lip);
                }

                break;
        }
    }

    /// <summary>Grass, moss, crust or crystals along every open top.</summary>
    private void DrawLips(TerrainShape s)
    {
        float r = Round;
        foreach (FaceRun run in s.Runs(CellSides.Top))
        {
            // Pull the lip in where the ends are rounded off, so it follows the curve.
            float x0 = run.X * _cell, x1 = (run.X + run.Length) * _cell, y = run.Y * _cell;
            if (s.OuterCorners(run.X, run.Y).HasFlag(CellCorners.TopLeft)) x0 += r * 0.55f;
            if (s.OuterCorners(run.X + run.Length - 1, run.Y).HasFlag(CellCorners.TopRight)) x1 -= r * 0.55f;
            if (x1 - x0 < 4f)
            {
                continue;
            }

            switch (_style.LipKind)
            {
                case TerrainLip.Grass:
                    DrawGrass(x0, x1, y, run);
                    break;
                case TerrainLip.Moss:
                    DrawMoss(x0, x1, y, run);
                    break;
                case TerrainLip.Crust:
                    DrawCrust(x0, x1, y, run);
                    break;
                default:
                    DrawRiftLip(x0, x1, y, run);
                    break;
            }
        }
    }

    private void DrawGrass(float x0, float x1, float y, FaceRun run)
    {
        DrawRect(new Rect2(x0, y - 1, x1 - x0, 5), _style.Lip);
        DrawLine(new Vector2(x0, y + 4), new Vector2(x1, y + 4), _style.LipDark, 1.5f);
        for (float x = x0 + 2; x < x1 - 2; x += 5f)
        {
            int n = TerrainShape.Noise((int)x, run.Y, 7);
            float h = 3f + (n % 6);
            float lean = ((n / 6 % 5) - 2) * 0.8f;
            Color blade = n % 3 == 0 ? _style.LipDark : _style.Lip;
            DrawColoredPolygon(new[] { new Vector2(x - 1.6f, y + 1), new Vector2(x + lean, y - h), new Vector2(x + 1.6f, y + 1) }, blade);
            if (n % 41 == 0)
            {
                DrawCircle(new Vector2(x + lean, y - h - 1), 1.8f, _style.Accent);
            }
        }
    }

    private void DrawMoss(float x0, float x1, float y, FaceRun run)
    {
        DrawRect(new Rect2(x0, y - 2, x1 - x0, 6), _style.Lip);
        for (float x = x0 + 4; x < x1 - 3; x += 7f)
        {
            int n = TerrainShape.Noise((int)x, run.Y, 11);
            DrawCircle(new Vector2(x, y - 1), 3f + (n % 3), _style.Lip);
            if (n % 4 == 0)
            {
                DrawCircle(new Vector2(x + 1, y + 5 + (n % 4)), 2f, _style.LipDark);
            }

            if (n % 37 == 0)
            {
                ArtDraw.Glow(this, new Vector2(x, y - 6), 9f, _style.Accent, 1.2f, 6);
                DrawColoredPolygon(new[] { new Vector2(x - 3, y - 1), new Vector2(x, y - 12), new Vector2(x + 3, y - 1) }, _style.Accent);
            }
        }
    }

    private void DrawCrust(float x0, float x1, float y, FaceRun run)
    {
        DrawRect(new Rect2(x0, y, x1 - x0, 5), _style.LipDark);
        DrawLine(new Vector2(x0, y + 1), new Vector2(x1, y + 1), _style.Lip, 2f);
        for (float x = x0 + 6; x < x1 - 4; x += 11f)
        {
            int n = TerrainShape.Noise((int)x, run.Y, 13);
            DrawLine(new Vector2(x, y + 1), new Vector2(x + ((n % 5) - 2), y + 5 + (n % 5)), _style.Lip, 1.5f);
            if (n % 9 == 0)
            {
                ArtDraw.Glow(this, new Vector2(x, y), 8f, _style.Lip, 1.2f, 5);
                DrawCircle(new Vector2(x + 2, y - 3 - (n % 4)), 1.2f, _style.Accent);
            }
        }
    }

    private void DrawRiftLip(float x0, float x1, float y, FaceRun run)
    {
        DrawRect(new Rect2(x0, y, x1 - x0, 3), new Color(_style.Lip, 0.7f));
        for (float x = x0 + 6; x < x1 - 6; x += 9f)
        {
            int n = TerrainShape.Noise((int)x, run.Y, 17);
            if (n % 4 != 0)
            {
                continue;
            }

            float h = 6f + (n % 8);
            ArtDraw.Glow(this, new Vector2(x, y - (h / 2f)), h, _style.LipDark, 1f, 5);
            DrawColoredPolygon(new[] { new Vector2(x - 3, y + 1), new Vector2(x - 1, y - h), new Vector2(x + 1, y - h + 2), new Vector2(x + 3, y + 1) }, _style.Lip);
            DrawLine(new Vector2(x - 0.5f, y), new Vector2(x - 0.5f, y - h + 2), _style.Accent, 1f);
        }
    }

    /// <summary>Rock spikes hanging under ceilings, at stable random spots.</summary>
    private void DrawStalactites(TerrainShape s)
    {
        foreach (FaceRun run in s.Runs(CellSides.Bottom))
        {
            for (int i = 0; i < run.Length; i++)
            {
                int x = run.X + i;
                int n = TerrainShape.Noise(x, run.Y, 23);
                if (n % 3 != 0 || s.OuterCorners(x, run.Y) != CellCorners.None)
                {
                    continue;
                }

                float cx = (x * _cell) + (_cell * (0.25f + (n % 50 / 100f)));
                float top = (run.Y + 1) * _cell;
                float len = _cell * (0.25f + (n % 7 * 0.08f));
                float w = _cell * 0.13f;
                ArtDraw.Shape(this, new[] { new Vector2(cx - w, top - 1), new Vector2(cx + w, top - 1), new Vector2(cx + 1, top + len) }, _style.Rock, 1.5f);
                if (n % 5 == 0)
                {
                    DrawCircle(new Vector2(cx + 1, top + len + 3), 1.5f, new Color(_style.Accent, 0.8f));
                }
            }
        }
    }

    private void DrawPlank(Rect2 plank)
    {
        ArtDraw.RoundRect(this, plank, 3f, ArtPalette.Wood, 1.5f);
        DrawLine(plank.Position + new Vector2(3, 3), new Vector2(plank.End.X - 3, plank.Position.Y + 3), ArtPalette.WoodLight, 2f);
        for (float x = plank.Position.X + 24f; x < plank.End.X - 8f; x += 32f)
        {
            DrawLine(new Vector2(x, plank.Position.Y + 2), new Vector2(x, plank.End.Y - 2), ArtDraw.Darker(ArtPalette.Wood, 0.3f), 1f);
        }
    }
}
