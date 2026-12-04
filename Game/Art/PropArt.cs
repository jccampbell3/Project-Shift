using Godot;

/// <summary>Which prop a <see cref="PropArt"/> draws.</summary>
public enum PropKind
{
    /// <summary>A rift: a stone arch around a swirling portal.</summary>
    RiftDoor,

    /// <summary>A rift exit: two posts with a crackling energy field between them.</summary>
    RiftExit,

    /// <summary>A special rift's power-up shrine: a gold altar with a floating crystal.</summary>
    Shrine,

    /// <summary>The hub bank: a sturdy wooden chest with gold bands and a lock.</summary>
    BankChest,

    /// <summary>A rift treasure chest: an ornate gold and violet chest.</summary>
    TreasureChest,

    /// <summary>The hub shop: a counter with a glowing terminal under a striped awning.</summary>
    ShopStall,

    /// <summary>The hub workbench: a table with an anvil, tools and a glowing jar.</summary>
    Workbench,
}

/// <summary>
/// The game's props drawn in code in the shared palette: rifts, rift exits, the power-up shrine, the bank, treasure
/// chests, the shop and the workbench. The origin is the ground the prop stands on. The owning script sets the state
/// flags (<see cref="Special"/>, <see cref="Locked"/>, <see cref="Used"/>, <see cref="Open"/>) and the drawing follows.
/// </summary>
public partial class PropArt : DrawnArt
{
    /// <summary>The prop to draw.</summary>
    [Export] public PropKind Kind { get; set; } = PropKind.RiftDoor;

    /// <summary>A special (gold) rift.</summary>
    public bool Special { get; set; }

    /// <summary>A locked rift exit: barred and red.</summary>
    public bool Locked { get; set; }

    /// <summary>A shrine whose power-up was taken: dimmed.</summary>
    public bool Used { get; set; }

    /// <summary>An opened chest: lid up, empty.</summary>
    public bool Open { get; set; }

    public override void _Draw()
    {
        float t = Time + Offset;
        switch (Kind)
        {
            case PropKind.RiftDoor:
                DrawRiftDoor(t);
                break;
            case PropKind.RiftExit:
                DrawRiftExit(t);
                break;
            case PropKind.Shrine:
                DrawShrine(t);
                break;
            case PropKind.BankChest:
                DrawChest(t, ArtPalette.Wood, ArtPalette.Trim, false);
                break;
            case PropKind.TreasureChest:
                DrawChest(t, ArtPalette.PurpleLight, ArtPalette.Gold, true);
                break;
            case PropKind.ShopStall:
                DrawShopStall(t);
                break;
            default:
                DrawWorkbench(t);
                break;
        }
    }

    private void Shadow(float halfWidth) =>
        ArtDraw.Ellipse(this, new Vector2(0, -1), new Vector2(halfWidth, 3f), new Color(0, 0, 0, 0.25f), 0f);

    private void DrawRiftDoor(float t)
    {
        Color light = Special ? ArtPalette.Gold : ArtPalette.Rift;
        Color glow = Special ? ArtPalette.Lantern : ArtPalette.RiftGlow;
        Color stone = Special ? ArtPalette.Trim : ArtPalette.StoneLight;
        Shadow(30f);

        // The portal: a pulsing oval with turning spiral arms.
        var centre = new Vector2(0, -38);
        float pulse = 0.85f + (0.15f * Mathf.Sin(t * 2.5f));
        ArtDraw.Glow(this, centre, 46f * pulse, glow, 2f, 10);
        ArtDraw.Ellipse(this, centre, new Vector2(15, 30), ArtDraw.Darker(glow, 0.45f), 0f);
        for (int arm = 0; arm < 3; arm++)
        {
            var points = new Vector2[9];
            for (int i = 0; i < points.Length; i++)
            {
                float k = i / (float)(points.Length - 1);
                float a = (t * 2.2f) + (arm * Mathf.Tau / 3f) + (k * 3.2f);
                points[i] = centre + new Vector2(Mathf.Cos(a) * 13f * (1f - (k * 0.8f)), Mathf.Sin(a) * 27f * (1f - (k * 0.8f)));
            }

            DrawPolyline(points, new Color(light, 0.85f), 2.5f, true);
        }

        DrawCircle(centre, 4f * pulse, ArtPalette.RiftCore);

        // The stone arch: two pillars and a curved top with a keystone.
        ArtDraw.RoundRect(this, new Rect2(-26, -66, 9, 66), 2f, stone);
        ArtDraw.RoundRect(this, new Rect2(17, -66, 9, 66), 2f, stone);
        DrawArc(new Vector2(0, -66), 21.5f, Mathf.Pi, Mathf.Tau, 16, ArtPalette.Outline, 11f, true);
        DrawArc(new Vector2(0, -66), 21.5f, Mathf.Pi, Mathf.Tau, 16, stone, 8f, true);
        ArtDraw.Shape(this, new[] { new Vector2(-5, -92), new Vector2(5, -92), new Vector2(4, -82), new Vector2(-4, -82) }, light, 1.5f);
        ArtDraw.RoundRect(this, new Rect2(-30, -6, 60, 6), 2f, ArtDraw.Darker(stone, 0.25f));
        foreach (float x in new[] { -21.5f, 21.5f })
        {
            DrawCircle(new Vector2(x, -50), 2f, new Color(light, 0.6f + (0.4f * pulse)));
        }
    }

    private void DrawRiftExit(float t)
    {
        Color field = Locked ? ArtPalette.Hurt : ArtPalette.Crystal;
        Shadow(22f);

        // The field: wavy vertical lines that flicker between the posts.
        ArtDraw.Glow(this, new Vector2(0, -32), 30f, field, Locked ? 1f : 1.6f, 8);
        DrawRect(new Rect2(-13, -58, 26, 56), new Color(field, 0.18f));
        for (int i = 0; i < 4; i++)
        {
            var points = new Vector2[8];
            for (int j = 0; j < points.Length; j++)
            {
                float y = -58 + (j * 8f);
                points[j] = new Vector2(-9 + (i * 6) + (Mathf.Sin((t * 9f) + j + (i * 1.7f)) * 2f), y);
            }

            DrawPolyline(points, new Color(field, 0.55f + (0.3f * Mathf.Sin((t * 6f) + i))), 1.5f, true);
        }

        foreach (float x in new[] { -17f, 17f })
        {
            ArtDraw.RoundRect(this, new Rect2(x - 4, -64, 8, 64), 2f, ArtPalette.Stone);
            DrawCircle(new Vector2(x, -64), 4f, ArtPalette.Outline);
            DrawCircle(new Vector2(x, -64), 3f, field);
        }

        if (Locked)
        {
            // Bars and a padlock.
            for (int i = 0; i < 3; i++)
            {
                DrawLine(new Vector2(-10 + (i * 10), -58), new Vector2(-10 + (i * 10), -2), ArtPalette.Outline, 3f);
            }

            ArtDraw.RoundRect(this, new Rect2(-6, -34, 12, 10), 2f, ArtPalette.Trim);
            DrawArc(new Vector2(0, -34), 4f, Mathf.Pi, Mathf.Tau, 8, ArtPalette.Trim, 2f);
            DrawCircle(new Vector2(0, -29), 1.5f, ArtPalette.Outline);
        }
    }

    private void DrawShrine(float t)
    {
        Color stone = Used ? ArtPalette.StoneDark : ArtPalette.Trim;
        Shadow(26f);
        ArtDraw.Shape(this, new[] { new Vector2(-24, 0), new Vector2(-16, -10), new Vector2(16, -10), new Vector2(24, 0) }, ArtDraw.Darker(stone, 0.2f));
        ArtDraw.RoundRect(this, new Rect2(-12, -34, 24, 25), 2f, stone);
        ArtDraw.RoundRect(this, new Rect2(-17, -40, 34, 7), 2f, ArtDraw.Lighter(stone, 0.15f));
        DrawLine(new Vector2(-6, -30), new Vector2(6, -30), ArtDraw.Darker(stone, 0.35f), 1.5f);
        DrawLine(new Vector2(-6, -16), new Vector2(6, -16), ArtDraw.Darker(stone, 0.35f), 1.5f);

        // The floating crystal (dull once used).
        float bob = Mathf.Sin(t * 2f) * 3f;
        var c = new Vector2(0, -62 + bob);
        Color crystal = Used ? ArtPalette.Stone : ArtPalette.Gold;
        if (!Used)
        {
            ArtDraw.Glow(this, c, 32f, ArtPalette.Lantern, 2.2f, 10);
        }

        ArtDraw.Shape(this, new[] { c + new Vector2(0, -15), c + new Vector2(9, -2), c + new Vector2(0, 14), c + new Vector2(-9, -2) }, crystal);
        DrawLine(c + new Vector2(0, -15), c + new Vector2(0, 14), new Color(1, 1, 1, Used ? 0.15f : 0.5f), 1.5f);
        if (!Used)
        {
            for (int i = 0; i < 3; i++)
            {
                float a = (t * 1.5f) + (i * Mathf.Tau / 3f);
                DrawCircle(c + new Vector2(Mathf.Cos(a) * 16f, Mathf.Sin(a) * 6f), 1.6f, ArtPalette.RiftCore);
            }
        }
    }

    private void DrawChest(float t, Color body, Color trim, bool fancy)
    {
        Shadow(19f);
        var box = new Rect2(-17, -20, 34, 20);
        if (fancy && !Open)
        {
            ArtDraw.Glow(this, new Vector2(0, -14), 26f, ArtPalette.Gold, 1.2f + (0.4f * Mathf.Sin(t * 3f)), 8);
        }

        ArtDraw.RoundRect(this, box, 2f, body);
        DrawLine(new Vector2(-17, -10), new Vector2(17, -10), ArtDraw.Darker(body, 0.3f), 1.5f);
        foreach (float x in new[] { -12f, 12f })
        {
            DrawRect(new Rect2(x - 2, -20, 4, 20), trim);
        }

        if (Open)
        {
            // Lid swung back, dark inside.
            ArtDraw.Shape(this, new[] { new Vector2(-17, -20), new Vector2(17, -20), new Vector2(14, -36), new Vector2(-14, -36) }, ArtDraw.Darker(body, 0.15f));
            DrawRect(new Rect2(-15, -20, 30, 3), ArtPalette.Outline);
            return;
        }

        // Rounded lid, gold bands, and a lock.
        var lid = new Rect2(-17, -31, 34, 12);
        ArtDraw.RoundRect(this, lid, 6f, ArtDraw.Lighter(body, 0.1f));
        foreach (float x in new[] { -12f, 12f })
        {
            DrawRect(new Rect2(x - 2, -30, 4, 11), trim);
        }

        ArtDraw.RoundRect(this, new Rect2(-4, -23, 8, 8), 1.5f, trim, 1f);
        DrawCircle(new Vector2(0, -19), 1.3f, ArtPalette.Outline);
        if (fancy)
        {
            float sparkle = Mathf.Max(0f, Mathf.Sin(t * 2.3f));
            DrawCircle(new Vector2(10, -28), 1.5f * sparkle, Colors.White);
            DrawCircle(new Vector2(-8, -12), 1.2f * Mathf.Max(0f, Mathf.Sin((t * 2.3f) + 2f)), Colors.White);
        }
    }

    private void DrawShopStall(float t)
    {
        Shadow(46f);

        // Posts and a striped awning in purple and gold with a scalloped edge.
        ArtDraw.RoundRect(this, new Rect2(-42, -82, 6, 82), 2f, ArtPalette.Wood);
        ArtDraw.RoundRect(this, new Rect2(36, -82, 6, 82), 2f, ArtPalette.Wood);
        var awning = new Rect2(-50, -98, 100, 16);
        ArtDraw.RoundRect(this, awning, 3f, ArtPalette.Purple);
        for (int i = 0; i < 5; i++)
        {
            DrawRect(new Rect2(-50 + (i * 20) + 10, -97, 10, 14), ArtPalette.Gold);
        }

        for (int i = 0; i < 10; i++)
        {
            DrawCircle(new Vector2(-45 + (i * 10), -82), 5f, i % 2 == 0 ? ArtPalette.Purple : ArtPalette.Gold);
        }

        // Hanging lantern.
        float sway = Mathf.Sin(t * 1.6f) * 2f;
        DrawLine(new Vector2(-30, -77), new Vector2(-30 + sway, -66), ArtPalette.Trim, 1.5f);
        ArtDraw.Glow(this, new Vector2(-30 + sway, -62), 12f, ArtPalette.Lantern, 1.5f, 6);
        ArtDraw.RoundRect(this, new Rect2(-33 + sway, -66, 6, 8), 1.5f, ArtPalette.Lantern, 1f);

        // Counter with the shop terminal and its glowing coin screen.
        ArtDraw.RoundRect(this, new Rect2(-34, -26, 68, 26), 3f, ArtPalette.WoodLight);
        DrawLine(new Vector2(-34, -20), new Vector2(34, -20), ArtDraw.Darker(ArtPalette.WoodLight, 0.3f), 2f);
        ArtDraw.RoundRect(this, new Rect2(-12, -48, 24, 22), 3f, ArtPalette.StoneDark);
        float flicker = 0.8f + (0.2f * Mathf.Sin(t * 4f));
        ArtDraw.Glow(this, new Vector2(0, -38), 16f, ArtPalette.Crystal, 1.2f * flicker, 6);
        ArtDraw.RoundRect(this, new Rect2(-9, -45, 18, 14), 2f, new Color(ArtPalette.Crystal, flicker), 0f);
        DrawCircle(new Vector2(0, -38), 4f, ArtPalette.Gold);
        DrawLine(new Vector2(0, -41), new Vector2(0, -35), ArtDraw.Darker(ArtPalette.Gold, 0.4f), 1.5f);
        foreach (float x in new[] { -24f, 20f })
        {
            DrawCircle(new Vector2(x, -29), 3f, ArtPalette.Gold);
            DrawCircle(new Vector2(x + 4, -29), 3f, ArtDraw.Darker(ArtPalette.Gold, 0.15f));
        }
    }

    private void DrawWorkbench(float t)
    {
        Shadow(40f);
        foreach (float x in new[] { -34f, 28f })
        {
            ArtDraw.RoundRect(this, new Rect2(x, -26, 6, 26), 1.5f, ArtPalette.Wood);
        }

        ArtDraw.RoundRect(this, new Rect2(-40, -32, 80, 8), 2f, ArtPalette.WoodLight);
        DrawLine(new Vector2(-34, -12), new Vector2(34, -12), ArtPalette.Wood, 3f);

        // Anvil.
        ArtDraw.Shape(this, new[] { new Vector2(-30, -32), new Vector2(-12, -32), new Vector2(-14, -38), new Vector2(-10, -44), new Vector2(-34, -44), new Vector2(-36, -40), new Vector2(-28, -38) }, ArtPalette.StoneLight);

        // Hammer leaning on it.
        ArtDraw.Limb(this, new Vector2(-6, -33), new Vector2(4, -50), 2.5f, ArtPalette.Wood);
        ArtDraw.RoundRect(this, new Rect2(0, -55, 10, 6), 1.5f, ArtPalette.Stone);

        // A jar of something glowing.
        float glow = 0.8f + (0.2f * Mathf.Sin(t * 2.5f));
        ArtDraw.Glow(this, new Vector2(24, -42), 16f, ArtPalette.Leaf, 1.5f * glow, 6);
        ArtDraw.RoundRect(this, new Rect2(16, -52, 16, 20), 4f, new Color(ArtPalette.Leaf, 0.85f));
        ArtDraw.RoundRect(this, new Rect2(18, -56, 12, 5), 1.5f, ArtPalette.Trim);
        DrawCircle(new Vector2(21, -44), 2f, new Color(1, 1, 1, 0.6f * glow));
    }
}
