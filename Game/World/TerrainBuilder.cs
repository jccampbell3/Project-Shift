using Godot;
using Shift.Core.World;

/// <summary>
/// Builds the ground of a grid map (an overworld area or the hub): a <see cref="StaticBody2D"/> with merged rectangles
/// for solid rock and one triangle per slope run, and a <see cref="TerrainArt"/> that draws it as natural rock. One-way
/// platforms, climbable walls and lava are left to the caller.
/// </summary>
public static class TerrainBuilder
{
    /// <summary>
    /// Adds the ground of <paramref name="map"/> to <paramref name="parent"/>, with cell (0, 0) at
    /// <paramref name="origin"/>, drawn in <paramref name="style"/>, with cells of <paramref name="cellSize"/> pixels.
    /// Returns the collision body and the drawing.
    /// <paramref name="outsideSolid"/> says whether the edges of the map count as rock when drawing.
    /// </summary>
    public static (StaticBody2D Body, TerrainArt Art) Build(
        Node2D parent, AreaMap map, Vector2 origin, TerrainStyle style, bool outsideSolid = true, int cellSize = AreaMap.TileSize)
    {
        int tile = cellSize;
        var body = new StaticBody2D { Name = "Terrain", CollisionLayer = 1, CollisionMask = 0, Position = origin };
        var art = new TerrainArt { Name = "TerrainArt", ZIndex = -2, Position = origin };
        parent.AddChild(art);
        parent.AddChild(body);
        art.Show(new TerrainShape(map.Width, map.Height, (x, y) => CellOf(map.TileAt(x, y)), outsideSolid), tile, style);

        foreach (CellRect rect in map.MergeRects(TileKind.Solid))
        {
            body.AddChild(new CollisionShape2D
            {
                Position = new Vector2((rect.X + (rect.Width / 2f)) * tile, (rect.Y + (rect.Height / 2f)) * tile),
                Shape = new RectangleShape2D { Size = new Vector2(rect.Width * tile, rect.Height * tile) },
            });
        }

        // Slopes: one triangle per diagonal run, resting on the rock under (or over) it.
        foreach (SlopeRun run in map.SlopeRuns())
        {
            (float X, float Y)[] corners = AreaMap.SlopeTriangle(run);
            var points = new Vector2[corners.Length];
            float scale = tile / (float)AreaMap.TileSize;
            for (int i = 0; i < corners.Length; i++)
            {
                points[i] = new Vector2(corners[i].X * scale, corners[i].Y * scale);
            }

            body.AddChild(new CollisionShape2D { Shape = new ConvexPolygonShape2D { Points = points } });
        }

        return (body, art);
    }

    /// <summary>How a map tile is drawn as terrain: solid, a slope, or nothing (everything else).</summary>
    public static TerrainCell CellOf(TileKind kind) => kind switch
    {
        TileKind.Solid => TerrainCell.Solid,
        TileKind.SlopeUp => TerrainCell.SlopeUp,
        TileKind.SlopeDown => TerrainCell.SlopeDown,
        TileKind.CeilingLeft => TerrainCell.CeilingLeft,
        TileKind.CeilingRight => TerrainCell.CeilingRight,
        _ => TerrainCell.Air,
    };
}
