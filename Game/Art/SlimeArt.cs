using Godot;

/// <summary>
/// The basic rift enemy: a teal jelly blob with a glowing violet core and red eyes. It squashes and stretches as it
/// hops along and wobbles when it stands. Body 32 x 32, so its base sits on y = 16.
/// </summary>
public partial class SlimeArt : EnemyArt
{
    /// <summary>The jelly colour: teal for the forest slime, set per variant (Thorn, Cave, Fire).</summary>
    [Export] public Color Jelly { get; set; } = new(0.3f, 0.7f, 0.78f, 0.95f);

    /// <summary>The glowing core's colour.</summary>
    [Export] public Color Core { get; set; } = new(0.65f, 0.4f, 1f);

    protected override void DrawFacingRight(float t)
    {
        float hop = Moving ? Mathf.Abs(Mathf.Sin(t * 7f)) : 0f;
        float squash = Moving ? Mathf.Cos(t * 14f) * 0.12f : Mathf.Sin(t * 2.5f) * 0.05f;
        float w = 16f * (1f + squash);
        float h = 12f * (1f - squash);
        var centre = new Vector2(0, 16f - h - (hop * 5f));

        DrawSetShadow(new Vector2(0, 15.5f), 14f - (hop * 4f));
        ArtDraw.Shape(this, BlobPoints(centre, w, h, t), Jelly);
        ArtDraw.Glow(this, centre + new Vector2(-2, 2), 10f, Core, 2.5f, 8);
        DrawCircle(centre + new Vector2(-2, 2), 3.5f, new Color(Core, 0.85f));
        DrawArc(centre + new Vector2(-4, -3), h * 0.6f, Mathf.Pi * 1.1f, Mathf.Pi * 1.5f, 8, new Color(1, 1, 1, 0.45f), 2f);
        ArtDraw.Eye(this, centre + new Vector2(5, -3), 2f, ArtPalette.EnemyEye);
        ArtDraw.Eye(this, centre + new Vector2(10, -2), 2f, ArtPalette.EnemyEye);
    }

    private void DrawSetShadow(Vector2 at, float radius) =>
        ArtDraw.Ellipse(this, at, new Vector2(radius, 2.5f), new Color(0, 0, 0, 0.25f), 0f);

    /// <summary>A dome with a flat-ish base and a slightly rippling top.</summary>
    private static Vector2[] BlobPoints(Vector2 centre, float w, float h, float t)
    {
        const int n = 22;
        var points = new Vector2[n];
        for (int i = 0; i < n; i++)
        {
            float a = Mathf.Tau * i / n;
            float x = Mathf.Cos(a) * w;
            float y = Mathf.Sin(a);
            y = y > 0f ? y * h * 0.95f : y * h * (1.15f + (0.05f * Mathf.Sin((t * 6f) + (i * 0.9f))));
            points[i] = centre + new Vector2(x, y);
        }

        return points;
    }
}
