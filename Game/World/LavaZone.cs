using Godot;

/// <summary>
/// A pool of lava. It isn't solid: touching it hurts the player and bounces them up and out, and it keeps hurting
/// each time their invulnerability runs out. Enemies ignore it (their patrol turns around at the edge, because
/// there's no floor). Built in code by <see cref="OverworldArea"/>.
/// </summary>
public partial class LavaZone : Area2D
{
    /// <summary>Damage per touch.</summary>
    public const int Damage = 20;

    /// <summary>The upward speed the bounce gives, in pixels per second. Enough to clear a pool's edge.</summary>
    public const float BounceSpeed = 560f;

    private float _time;

    /// <summary>Size of the pool in pixels. Its top-left corner is at the node's position.</summary>
    [Export] public Vector2 Size { get; set; } = new(96, 32);

    public override void _Ready()
    {
        CollisionLayer = 0;
        CollisionMask = 2; // the player
        AddChild(new CollisionShape2D
        {
            // A little shorter than the cells, so standing on the floor beside a pool doesn't count.
            Position = new Vector2(Size.X / 2, (Size.Y / 2) + 4),
            Shape = new RectangleShape2D { Size = new Vector2(Size.X - 4, Size.Y - 8) },
        });
    }

    public override void _PhysicsProcess(double delta)
    {
        foreach (Node2D body in GetOverlappingBodies())
        {
            (body as Player)?.TouchLava(Damage, BounceSpeed);
        }
    }

    public override void _Process(double delta)
    {
        _time += (float)delta;
        QueueRedraw();
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), new Color(0.85f, 0.25f, 0.05f));
        DrawRect(new Rect2(0, 6, Size.X, Size.Y - 6), new Color(0.95f, 0.4f, 0.08f));

        // A bright, slowly moving surface.
        float glow = 0.75f + (0.25f * Mathf.Sin(_time * 2.5f));
        DrawRect(new Rect2(0, 0, Size.X, 4), new Color(1f, 0.85f * glow, 0.3f));
        for (float x = 0; x < Size.X; x += 24)
        {
            float bubble = Mathf.PosMod((_time * 0.7f) + (x * 0.37f), 1f);
            DrawCircle(new Vector2(x + 12, Size.Y - (bubble * (Size.Y - 6))), 2.5f * (1 - bubble), new Color(1f, 0.9f, 0.4f, 0.8f));
        }
    }
}
