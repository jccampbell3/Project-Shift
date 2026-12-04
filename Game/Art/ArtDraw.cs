using Godot;

/// <summary>
/// Small drawing helpers for the custom art, so every drawing gets the same outlines, glows and eyes.
/// Call them from a node's <c>_Draw</c>, passing the node (<c>this</c>).
/// </summary>
public static class ArtDraw
{
    /// <summary>Outline width used around shapes.</summary>
    public const float OutlineWidth = 1.5f;

    /// <summary>A filled polygon with the palette outline around it.</summary>
    public static void Shape(CanvasItem c, Vector2[] points, Color fill, float outline = OutlineWidth)
    {
        c.DrawColoredPolygon(points, fill);
        if (outline > 0f)
        {
            var closed = new Vector2[points.Length + 1];
            points.CopyTo(closed, 0);
            closed[^1] = points[0];
            c.DrawPolyline(closed, ArtPalette.Outline, outline, true);
        }
    }

    /// <summary>A filled circle with the palette outline around it.</summary>
    public static void Circle(CanvasItem c, Vector2 centre, float radius, Color fill, float outline = OutlineWidth)
    {
        if (outline > 0f)
        {
            c.DrawCircle(centre, radius + outline, ArtPalette.Outline);
        }

        c.DrawCircle(centre, radius, fill);
    }

    /// <summary>An outlined ellipse.</summary>
    public static void Ellipse(CanvasItem c, Vector2 centre, Vector2 radii, Color fill, float outline = OutlineWidth) =>
        Shape(c, EllipsePoints(centre, radii), fill, outline);

    /// <summary>An outlined rectangle with rounded corners.</summary>
    public static void RoundRect(CanvasItem c, Rect2 rect, float radius, Color fill, float outline = OutlineWidth) =>
        Shape(c, RoundRectPoints(rect, radius), fill, outline);

    /// <summary>A soft glow: rings of see-through colour fading out from the centre.</summary>
    public static void Glow(CanvasItem c, Vector2 centre, float radius, Color color, float strength = 1f, int rings = 12)
    {
        // Many faint rings stack up towards the centre, so the glow fades smoothly instead of in bands.
        float alpha = 0.03f * strength * (12f / rings);
        for (int i = rings; i >= 1; i--)
        {
            c.DrawCircle(centre, radius * i / rings, new Color(color, alpha));
        }
    }

    /// <summary>A small glowing eye: a halo and a bright dot.</summary>
    public static void Eye(CanvasItem c, Vector2 centre, float size, Color color)
    {
        c.DrawCircle(centre, size * 2.2f, new Color(color, 0.18f));
        c.DrawCircle(centre, size, color);
    }

    /// <summary>A line with rounded ends (limbs, stalks, staffs).</summary>
    public static void Limb(CanvasItem c, Vector2 from, Vector2 to, float width, Color color, bool outlined = true)
    {
        if (outlined)
        {
            c.DrawLine(from, to, ArtPalette.Outline, width + (OutlineWidth * 2f), true);
            c.DrawCircle(from, (width / 2f) + OutlineWidth, ArtPalette.Outline);
            c.DrawCircle(to, (width / 2f) + OutlineWidth, ArtPalette.Outline);
        }

        c.DrawLine(from, to, color, width, true);
        c.DrawCircle(from, width / 2f, color);
        c.DrawCircle(to, width / 2f, color);
    }

    /// <summary>Points around an ellipse.</summary>
    public static Vector2[] EllipsePoints(Vector2 centre, Vector2 radii, int segments = 20)
    {
        var points = new Vector2[segments];
        for (int i = 0; i < segments; i++)
        {
            float a = Mathf.Tau * i / segments;
            points[i] = centre + new Vector2(Mathf.Cos(a) * radii.X, Mathf.Sin(a) * radii.Y);
        }

        return points;
    }

    /// <summary>Points around a rectangle with rounded corners.</summary>
    public static Vector2[] RoundRectPoints(Rect2 rect, float radius, int cornerSegments = 4)
    {
        radius = Mathf.Min(radius, Mathf.Min(rect.Size.X, rect.Size.Y) / 2f);
        var points = new System.Collections.Generic.List<Vector2>();
        Vector2[] centres =
        {
            new(rect.End.X - radius, rect.Position.Y + radius),
            new(rect.End.X - radius, rect.End.Y - radius),
            new(rect.Position.X + radius, rect.End.Y - radius),
            new(rect.Position.X + radius, rect.Position.Y + radius),
        };
        for (int corner = 0; corner < 4; corner++)
        {
            float start = (-Mathf.Pi / 2f) + (corner * Mathf.Pi / 2f);
            for (int i = 0; i <= cornerSegments; i++)
            {
                float a = start + (Mathf.Pi / 2f * i / cornerSegments);
                points.Add(centres[corner] + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius);
            }
        }

        return points.ToArray();
    }

    /// <summary>A colour made lighter (towards white) by <paramref name="amount"/> (0 to 1).</summary>
    public static Color Lighter(Color color, float amount) => color.Lerp(Colors.White, amount) with { A = color.A };

    /// <summary>A colour made darker (towards the outline colour) by <paramref name="amount"/> (0 to 1).</summary>
    public static Color Darker(Color color, float amount) => color.Lerp(ArtPalette.Outline, amount) with { A = color.A };
}

/// <summary>
/// A base for art drawn in code that moves: it keeps a running clock (<see cref="Time"/>) and redraws every frame.
/// Each kind of character or prop subclasses it and draws itself in <c>_Draw</c>.
/// </summary>
public abstract partial class DrawnArt : Node2D
{
    /// <summary>Seconds since this drawing appeared, for idle motion (breathing, flapping, flickering).</summary>
    public float Time { get; private set; }

    /// <summary>A random start so copies of the same drawing don't move in step.</summary>
    protected float Offset { get; private set; }

    public override void _Ready()
    {
        Offset = (float)GD.RandRange(0.0, 10.0);
    }

    public override void _Process(double delta)
    {
        Time += (float)delta;
        QueueRedraw();
    }
}
