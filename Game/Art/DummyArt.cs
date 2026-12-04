using Godot;

/// <summary>
/// The hub's training dummy: a straw sack on a wooden post with a crossbar for arms, a gold and red target on its
/// chest and stitched eyes. It wobbles on its post when hit (<see cref="EnemyArt.Jolt"/>). Body 32 x 48, base on y = 24.
/// </summary>
public partial class DummyArt : EnemyArt
{
    private static readonly Color Sack = new(0.78f, 0.64f, 0.42f);

    protected override void DrawFacingRight(float t)
    {
        float wobble = Kick * Mathf.Sin(t * 22f) * 0.18f;
        var foot = new Vector2(0, 24);
        Vector2 up = new(Mathf.Sin(wobble), -Mathf.Cos(wobble));
        Vector2 across = new(-up.Y, up.X);

        ArtDraw.Ellipse(this, foot, new Vector2(14f, 3f), new Color(0, 0, 0, 0.25f), 0f);
        ArtDraw.RoundRect(this, new Rect2(foot + new Vector2(-12, -5), new Vector2(24, 5)), 2f, ArtPalette.Wood);
        ArtDraw.Limb(this, foot, foot + (up * 40f), 4.5f, ArtPalette.Wood);

        Vector2 shoulders = foot + (up * 30f);
        ArtDraw.Limb(this, shoulders - (across * 15f), shoulders + (across * 15f), 4f, ArtPalette.WoodLight);

        Vector2 chest = foot + (up * 20f);
        ArtDraw.Shape(this, new[]
        {
            chest - (across * 10f) + (up * 11f), chest + (across * 10f) + (up * 11f),
            chest + (across * 9f) - (up * 10f), chest - (across * 9f) - (up * 10f),
        }, Sack);
        DrawLine(chest - (up * 10f), chest + (up * 11f), ArtDraw.Darker(Sack, 0.3f), 1f);
        DrawCircle(chest, 6f, ArtPalette.Hurt);
        DrawCircle(chest, 4f, ArtPalette.Gold);
        DrawCircle(chest, 1.8f, ArtPalette.Hurt);

        Vector2 head = foot + (up * 44f);
        ArtDraw.Circle(this, head, 7f, Sack);
        DrawLine(head + new Vector2(-1, -3), head + new Vector2(2, 0), ArtPalette.Outline, 1.5f);
        DrawLine(head + new Vector2(2, -3), head + new Vector2(-1, 0), ArtPalette.Outline, 1.5f);
        DrawLine(head + new Vector2(4, -3), head + new Vector2(6, -1), ArtPalette.Outline, 1.2f);
        DrawLine(head + new Vector2(6, -3), head + new Vector2(4, -1), ArtPalette.Outline, 1.2f);
        DrawLine(head + new Vector2(-6, -5), head + new Vector2(6, -6), ArtDraw.Darker(Sack, 0.4f), 2f);
    }
}
