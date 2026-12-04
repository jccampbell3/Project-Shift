using Godot;

/// <summary>
/// The Spitter: a spore bulb on stubby roots with leafy frills and a tube mouth that points at the player and puffs
/// open before it spits. Body 32 x 32 (base on y = 16), drawn a little taller than the box like the old art.
/// </summary>
public partial class SpitterArt : EnemyArt
{
    protected override void DrawFacingRight(float t)
    {
        float sway = Mathf.Sin(t * 2f) * 1.5f;
        float step = Moving ? Mathf.Sin(t * 10f) : 0f;
        var body = new Vector2(sway * 0.5f, -2f);

        ArtDraw.Ellipse(this, new Vector2(0, 15.5f), new Vector2(13f, 2.5f), new Color(0, 0, 0, 0.25f), 0f);

        // Roots for feet.
        for (int i = -1; i <= 1; i++)
        {
            float lift = i == 0 ? 0f : step * i * 2f;
            ArtDraw.Limb(this, body + new Vector2(i * 6f, 10f), new Vector2((i * 10f) + (step * 2f * i), 15f - Mathf.Abs(lift)), 3.5f, ArtPalette.LeafDark);
        }

        // Leafy frills behind the bulb.
        for (int i = 0; i < 5; i++)
        {
            float a = -2.6f + (i * 0.55f) + (Mathf.Sin(t * 3f + i) * 0.06f);
            var tip = body + (new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 21f);
            ArtDraw.Shape(this, new[] { body + new Vector2(-5, 0), tip, body + new Vector2(5, -2) }, ArtPalette.LeafDark);
        }

        ArtDraw.Ellipse(this, body, new Vector2(13f, 14f), ArtPalette.Leaf);
        DrawArc(body + new Vector2(-3, -4), 8f, Mathf.Pi * 1.1f, Mathf.Pi * 1.55f, 8, ArtDraw.Lighter(ArtPalette.Leaf, 0.4f), 2f);

        // Spots that glow faintly like spores.
        float glow = 0.6f + (0.4f * Mathf.Sin(t * 4f));
        DrawCircle(body + new Vector2(-6, 4), 2f, new Color(ArtPalette.Gold, glow));
        DrawCircle(body + new Vector2(-2, 8), 1.5f, new Color(ArtPalette.Gold, glow));

        // The spitting tube, puffing open and shut.
        float puff = 1f + (0.25f * Mathf.Max(0f, Mathf.Sin(t * 3f)));
        var mouth = body + new Vector2(15f, -3f);
        ArtDraw.Limb(this, body + new Vector2(8, -2), mouth, 7f * puff, ArtPalette.Leaf);
        ArtDraw.Ellipse(this, mouth + new Vector2(1, 0), new Vector2(2.5f, 3.5f * puff), ArtPalette.Outline, 0f);

        ArtDraw.Eye(this, body + new Vector2(3, -7), 2.2f, ArtPalette.EnemyEye);
        ArtDraw.Eye(this, body + new Vector2(8, -6), 1.8f, ArtPalette.EnemyEye);
    }
}
