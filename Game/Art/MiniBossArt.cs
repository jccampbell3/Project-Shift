using Godot;

/// <summary>
/// The rift guardian (Mini Demon): a hulking horned demon of dark purple hide split by glowing rift cracks, with gold
/// horns, claws and burning red eyes. It leans forward and drops low while <see cref="Charging"/>.
/// Body 64 x 64, so its feet stand on y = 32; it is drawn taller than the box, like the old art.
/// </summary>
public partial class MiniBossArt : EnemyArt
{
    /// <summary>True while it charges at the player.</summary>
    public bool Charging { get; set; }

    protected override void DrawFacingRight(float t)
    {
        float breathe = Mathf.Sin(t * 1.8f) * 1.5f;
        float lean = Charging ? 0.35f : 0.05f * Mathf.Sin(t * 1.2f);
        float stomp = Charging ? Mathf.Sin(t * 18f) : 0f;
        var hip = new Vector2(0, 8 + (Charging ? 6f : 0f));
        Vector2 up = new(Mathf.Sin(lean), -Mathf.Cos(lean));
        Vector2 chest = hip + (up * (26f + breathe));
        Vector2 head = chest + (up * 18f) + new Vector2(6, 0);

        ArtDraw.Ellipse(this, new Vector2(0, 31f), new Vector2(30f, 4f), new Color(0, 0, 0, 0.3f), 0f);
        ArtDraw.Glow(this, chest, 44f, ArtPalette.RiftGlow, 1.2f, 10);

        // Legs.
        ArtDraw.Limb(this, hip + new Vector2(-8, 0), new Vector2(-12 - (stomp * 6f), 28), 11f, ArtDraw.Darker(ArtPalette.PurpleDark, 0.3f));
        ArtDraw.Limb(this, hip + new Vector2(8, 0), new Vector2(12 + (stomp * 6f), 28), 11f, ArtPalette.PurpleDark);
        ArtDraw.Ellipse(this, new Vector2(-12 - (stomp * 6f), 30), new Vector2(8, 3.5f), ArtPalette.Outline, 0f);
        ArtDraw.Ellipse(this, new Vector2(13 + (stomp * 6f), 30), new Vector2(8, 3.5f), ArtPalette.Outline, 0f);

        // Back arm.
        ArtDraw.Limb(this, chest + new Vector2(-14, 2), chest + new Vector2(-20, Charging ? 6 : 20), 9f, ArtDraw.Darker(ArtPalette.Purple, 0.3f));

        // Torso: a broad shape from the shoulders tapering to the hips.
        Vector2 across = new(-up.Y, up.X);
        ArtDraw.Shape(this, new[]
        {
            chest - (across * 22f) + (up * 6f), chest + (across * 20f) + (up * 6f),
            hip + (across * 13f), hip - (across * 13f),
        }, ArtPalette.Purple);

        // Rift cracks across the chest.
        float flicker = 0.7f + (0.3f * Mathf.Sin(t * 6f));
        Vector2[] crack = { chest + (across * -10f) + (up * 2f), chest + (across * -3f) - (up * 6f), chest + (across * 2f) + (up * 1f), chest + (across * 9f) - (up * 10f) };
        DrawPolyline(crack, new Color(ArtPalette.Rift, 0.6f * flicker), 6f, true);
        DrawPolyline(crack, new Color(ArtPalette.RiftCore, flicker), 2f, true);

        // Front arm with claws.
        Vector2 hand = chest + (Charging ? new Vector2(26, 4) : new Vector2(22, 18));
        ArtDraw.Limb(this, chest + new Vector2(14, 2), hand, 10f, ArtPalette.PurpleLight);
        for (int i = -1; i <= 1; i++)
        {
            ArtDraw.Shape(this, new[] { hand + new Vector2(2, (i * 4f) - 2f), hand + new Vector2(10, i * 5f), hand + new Vector2(2, (i * 4f) + 2f) }, ArtPalette.Trim, 1f);
        }

        // Head with big swept-back horns.
        ArtDraw.Shape(this, new[] { head + new Vector2(-8, -6), head + new Vector2(-24, -26), head + new Vector2(-14, -8), head + new Vector2(-4, -2) }, ArtPalette.Gold);
        ArtDraw.Shape(this, new[] { head + new Vector2(2, -9), head + new Vector2(4, -30), head + new Vector2(10, -10) }, ArtPalette.Trim);
        ArtDraw.Circle(this, head, 13f, ArtPalette.Purple);
        ArtDraw.Shape(this, new[] { head + new Vector2(4, 4), head + new Vector2(16, 6), head + new Vector2(6, 11) }, ArtPalette.PurpleDark, 1f);
        ArtDraw.Glow(this, head + new Vector2(7, -2), 10f, ArtPalette.EnemyEye, 2f, 6);
        ArtDraw.Eye(this, head + new Vector2(5, -3), 2.6f, ArtPalette.EnemyEye);
        ArtDraw.Eye(this, head + new Vector2(11, -2), 2.2f, ArtPalette.EnemyEye);
    }
}
