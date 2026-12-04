using System.Linq;
using Godot;

/// <summary>What a resource node looks like.</summary>
public enum ResourceLook
{
    /// <summary>A rock with veins or crystals of <see cref="ResourceArt.Accent"/>.</summary>
    Ore,

    /// <summary>A leafy tree.</summary>
    Tree,

    /// <summary>A leafy herb with small flowers.</summary>
    Herb,

    /// <summary>A cluster of glowing mushrooms.</summary>
    Mushroom,

    /// <summary>A fiery flower.</summary>
    Flower,
}

/// <summary>
/// A resource node drawn in code (ore rock, tree, herb, Glowcap, Ember Bloom) in the game's palette. The origin is the
/// ground the node stands on. When <see cref="Depleted"/> it shows what is left (rubble, a stump, cut stems) until it
/// grows back. <see cref="ResourceNodeView"/> sets it; the node's light tint for depleted still applies through
/// <c>Modulate</c>.
/// </summary>
public partial class ResourceArt : DrawnArt
{
    /// <summary>Which kind of node this is.</summary>
    [Export] public ResourceLook Look { get; set; } = ResourceLook.Ore;

    /// <summary>The main colour: the rock, the leaves or the caps.</summary>
    [Export] public Color Main { get; set; } = ArtPalette.Stone;

    /// <summary>The highlight colour: ore veins, flowers or glow.</summary>
    [Export] public Color Accent { get; set; } = ArtPalette.Copper;

    /// <summary>True while the node is used up and growing back.</summary>
    public bool Depleted { get; set; }

    public override void _Draw()
    {
        float t = Time + Offset;
        ArtDraw.Ellipse(this, new Vector2(0, -1), new Vector2(Look == ResourceLook.Tree ? 22f : 16f, 3f), new Color(0, 0, 0, 0.25f), 0f);
        switch (Look)
        {
            case ResourceLook.Tree:
                DrawTree(t);
                break;
            case ResourceLook.Herb:
                DrawHerb(t);
                break;
            case ResourceLook.Mushroom:
                DrawMushrooms(t);
                break;
            case ResourceLook.Flower:
                DrawFlower(t);
                break;
            default:
                DrawOre(t);
                break;
        }
    }

    private void DrawOre(float t)
    {
        if (Depleted)
        {
            // Rubble: a few small stones.
            ArtDraw.Ellipse(this, new Vector2(-7, -4), new Vector2(6, 4), Main);
            ArtDraw.Ellipse(this, new Vector2(5, -3), new Vector2(7, 3.5f), ArtDraw.Darker(Main, 0.2f));
            ArtDraw.Ellipse(this, new Vector2(0, -8), new Vector2(4, 3), ArtDraw.Lighter(Main, 0.1f));
            return;
        }

        Vector2[] rock =
        {
            new(-17, 0), new(-16, -10), new(-9, -20), new(1, -23), new(10, -18), new(17, -9), new(17, 0),
        };
        ArtDraw.Shape(this, rock, Main);
        ArtDraw.Shape(this, new[] { new Vector2(-9, -20), new Vector2(1, -23), new Vector2(3, -12), new Vector2(-6, -10) }, ArtDraw.Lighter(Main, 0.15f), 0f);
        DrawLine(new Vector2(3, -12), new Vector2(10, -4), ArtDraw.Darker(Main, 0.4f), 1.5f);

        // Veins and nuggets of the ore, with a gentle glint.
        float glint = 0.65f + (0.35f * Mathf.Sin(t * 2.5f));
        DrawPolyline(new[] { new Vector2(-12, -6), new Vector2(-6, -11), new Vector2(0, -8), new Vector2(6, -14) }, Accent, 2.5f, true);
        foreach (Vector2 p in new[] { new Vector2(-6, -11), new Vector2(6, -14), new Vector2(11, -6), new Vector2(-10, -15) })
        {
            ArtDraw.Shape(this, new[] { p + new Vector2(-3, 1), p + new Vector2(0, -3), p + new Vector2(3, 1), p + new Vector2(0, 3) }, Accent, 1f);
        }

        DrawCircle(new Vector2(6, -15), 1.2f, new Color(1, 1, 1, glint));
    }

    private void DrawTree(float t)
    {
        float sway = Mathf.Sin(t * 1.2f) * 2f;
        Color trunk = ArtPalette.Wood;
        if (Depleted)
        {
            // A stump with rings.
            ArtDraw.RoundRect(this, new Rect2(-9, -14, 18, 14), 3f, trunk);
            ArtDraw.Ellipse(this, new Vector2(0, -14), new Vector2(9, 3), ArtPalette.WoodLight);
            DrawArc(new Vector2(0, -14), 4f, 0f, Mathf.Tau, 12, ArtDraw.Darker(ArtPalette.WoodLight, 0.3f), 1f);
            ArtDraw.Shape(this, new[] { new Vector2(6, -6), new Vector2(14, -10), new Vector2(9, -2) }, Main, 1f);
            return;
        }

        // Trunk with roots, a little bend, and a branch.
        ArtDraw.Shape(this, new[] { new Vector2(-12, 0), new Vector2(-5, -6), new Vector2(-4, -60), new Vector2(sway + 4, -62), new Vector2(5, -6), new Vector2(12, 0) }, trunk);
        DrawLine(new Vector2(-1, -10), new Vector2(0, -50), ArtDraw.Darker(trunk, 0.3f), 1.5f);
        ArtDraw.Limb(this, new Vector2(2, -40), new Vector2(14 + sway, -54), 3f, trunk);

        // A layered, blobby crown.
        Vector2 c = new(sway, -78);
        Color dark = ArtDraw.Darker(Main, 0.35f);
        foreach ((Vector2 o, float r) in new[] { (new Vector2(-18, 6), 15f), (new Vector2(18, 6), 15f), (new Vector2(0, 10), 16f) })
        {
            ArtDraw.Circle(this, c + o, r, dark);
        }

        foreach ((Vector2 o, float r) in new[] { (new Vector2(-12, -6), 16f), (new Vector2(12, -6), 16f), (new Vector2(0, -16), 15f), (new Vector2(0, 0), 17f) })
        {
            ArtDraw.Circle(this, c + o, r, Main);
        }

        DrawCircle(c + new Vector2(-6, -18), 6f, ArtDraw.Lighter(Main, 0.25f));
        DrawCircle(c + new Vector2(8, -8), 4f, ArtDraw.Lighter(Main, 0.2f));
        foreach (Vector2 p in new[] { new Vector2(-14, 2), new Vector2(10, 6), new Vector2(2, -12) })
        {
            DrawCircle(c + p, 2.2f, Accent);
        }
    }

    private void DrawHerb(float t)
    {
        float sway = Mathf.Sin(t * 2f) * 1.5f;
        if (Depleted)
        {
            for (int i = -1; i <= 1; i++)
            {
                ArtDraw.Limb(this, new Vector2(i * 5, 0), new Vector2(i * 5, -5), 2.5f, ArtDraw.Darker(Main, 0.3f));
            }

            return;
        }

        for (int i = -2; i <= 2; i++)
        {
            Vector2 tip = new((i * 7) + sway, -16 - (Mathf.Abs(2 - Mathf.Abs(i)) * 5));
            ArtDraw.Limb(this, new Vector2(i * 2, 0), tip, 2f, ArtDraw.Darker(Main, 0.25f), false);
            ArtDraw.Shape(this, new[] { tip + new Vector2(-5, 3), tip + new Vector2(0, -5), tip + new Vector2(5, 3), tip + new Vector2(0, 6) }, Main, 1f);
        }

        foreach (Vector2 p in new[] { new Vector2(-6 + sway, -24), new Vector2(7 + sway, -22), new Vector2(sway, -30) })
        {
            for (int k = 0; k < 4; k++)
            {
                float a = (Mathf.Tau * k / 4f) + 0.4f;
                DrawCircle(p + (new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 2.5f), 2f, Accent);
            }

            DrawCircle(p, 1.4f, ArtPalette.Gold);
        }
    }

    private void DrawMushrooms(float t)
    {
        float glow = 0.75f + (0.25f * Mathf.Sin(t * 2.2f));
        if (Depleted)
        {
            ArtDraw.Limb(this, new Vector2(-4, 0), new Vector2(-4, -4), 3f, ArtPalette.RiftCore);
            ArtDraw.Limb(this, new Vector2(5, 0), new Vector2(5, -3), 3f, ArtPalette.RiftCore);
            return;
        }

        foreach ((float x, float h, float r) in new[] { (-9f, 12f, 7f), (8f, 9f, 6f), (0f, 19f, 9f) })
        {
            Vector2 cap = new(x, -h);
            ArtDraw.Glow(this, cap, r * 2.4f, Main, 1.4f * glow, 8);
            ArtDraw.Limb(this, new Vector2(x, 0), cap, 3.5f, ArtPalette.RiftCore);
            ArtDraw.Shape(this, ArtDraw.EllipsePoints(cap, new Vector2(r, r * 0.7f), 16).Where(p => p.Y <= cap.Y + 1).ToArray(), Main, 1.5f);
            DrawCircle(cap + new Vector2(-r * 0.3f, -r * 0.3f), r * 0.2f, new Color(1, 1, 1, 0.8f * glow));
            DrawCircle(cap + new Vector2(r * 0.35f, -r * 0.15f), r * 0.14f, new Color(1, 1, 1, 0.6f * glow));
        }
    }

    private void DrawFlower(float t)
    {
        float flicker = 0.75f + (0.25f * Mathf.Sin(t * 5f));
        float sway = Mathf.Sin(t * 1.8f) * 1.5f;
        if (Depleted)
        {
            ArtDraw.Limb(this, Vector2.Zero, new Vector2(1, -7), 2.5f, ArtPalette.LeafDark);
            DrawCircle(new Vector2(1, -8), 2f, ArtDraw.Darker(Main, 0.5f));
            return;
        }

        Vector2 head = new(sway, -24);
        ArtDraw.Limb(this, Vector2.Zero, head, 2.5f, ArtPalette.LeafDark);
        ArtDraw.Shape(this, new[] { new Vector2(0, -6), new Vector2(-9, -12), new Vector2(-2, -10) }, ArtPalette.LeafDark, 1f);
        ArtDraw.Shape(this, new[] { new Vector2(1, -10), new Vector2(9, -15), new Vector2(3, -13) }, ArtPalette.LeafDark, 1f);
        ArtDraw.Glow(this, head, 20f, Main, 2f * flicker, 8);
        for (int k = 0; k < 6; k++)
        {
            float a = (Mathf.Tau * k / 6f) + (t * 0.3f);
            Vector2 dir = new(Mathf.Cos(a), Mathf.Sin(a));
            ArtDraw.Shape(this, new[] { head + (dir * 2f) + new Vector2(-dir.Y, dir.X) * 3f, head + (dir * 10f), head + (dir * 2f) - new Vector2(-dir.Y, dir.X) * 3f }, Main, 1f);
        }

        DrawCircle(head, 3.5f, Accent);
        DrawCircle(head + new Vector2(1, -6 - (flicker * 3f)), 1.2f, new Color(Accent, flicker));
    }
}
