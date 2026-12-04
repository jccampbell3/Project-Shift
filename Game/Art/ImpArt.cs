using Godot;

/// <summary>
/// A small horned imp that scurries on two legs with a whip tail. <see cref="Skin"/> sets its colour: copper for the
/// Lava Imp, violet for the Shade Imp. Body 32 x 32, feet on y = 16.
/// </summary>
public partial class ImpArt : EnemyArt
{
    /// <summary>The imp's skin colour.</summary>
    [Export] public Color Skin { get; set; } = ArtPalette.Copper;

    /// <summary>Its eye colour.</summary>
    [Export] public Color EyeColor { get; set; } = ArtPalette.Gold;

    protected override void DrawFacingRight(float t)
    {
        float run = Moving ? Mathf.Sin(t * 16f) : 0f;
        float bob = Moving ? -Mathf.Abs(Mathf.Cos(t * 16f)) * 2f : Mathf.Sin(t * 3f) * 0.8f;
        var hip = new Vector2(0, 6 + bob);
        var body = hip + new Vector2(2, -8);
        var head = body + new Vector2(5, -9);
        Color dark = ArtDraw.Darker(Skin, 0.35f);

        ArtDraw.Ellipse(this, new Vector2(0, 15.5f), new Vector2(11f, 2.5f), new Color(0, 0, 0, 0.25f), 0f);

        // Tail.
        var tail = new Vector2[6];
        for (int i = 0; i < tail.Length; i++)
        {
            float k = i / (float)(tail.Length - 1);
            tail[i] = hip + new Vector2(-4f - (k * 12f), -2f - (k * 6f) + (Mathf.Sin((t * 8f) + (k * 4f)) * 3f * k));
        }

        DrawPolyline(tail, ArtPalette.Outline, 4.5f, true);
        DrawPolyline(tail, dark, 2.5f, true);
        ArtDraw.Shape(this, new[] { tail[^1] + new Vector2(-4, 0), tail[^1] + new Vector2(0, -4), tail[^1] + new Vector2(2, 2) }, dark, 1f);

        ArtDraw.Limb(this, hip, hip + new Vector2(-run * 6f, 10f - bob), 4f, dark);
        ArtDraw.Ellipse(this, body, new Vector2(8f, 9f), Skin);
        ArtDraw.Limb(this, hip, hip + new Vector2(run * 6f, 10f - bob), 4f, Skin);
        ArtDraw.Limb(this, body + new Vector2(2, -2), body + new Vector2(9 - (run * 3f), 4), 3.5f, Skin);

        // Horned head.
        ArtDraw.Shape(this, new[] { head + new Vector2(-5, -4), head + new Vector2(-9, -13), head + new Vector2(-1, -6) }, ArtPalette.Trim, 1f);
        ArtDraw.Shape(this, new[] { head + new Vector2(2, -6), head + new Vector2(4, -15), head + new Vector2(6, -4) }, ArtPalette.Trim, 1f);
        ArtDraw.Circle(this, head, 6.5f, Skin);
        ArtDraw.Eye(this, head + new Vector2(3, -1), 1.8f, EyeColor);
        DrawLine(head + new Vector2(1, 3), head + new Vector2(6, 2.5f), ArtPalette.Outline, 1.5f);
    }
}
