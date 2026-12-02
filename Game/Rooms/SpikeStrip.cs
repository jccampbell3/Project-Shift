using Godot;
using Shift.Core;

/// <summary>
/// A strip of spikes on a rift room floor. Touching it hurts the player (<see cref="RoomHazards.SpikeDamage"/>) and bounces
/// them up and off, the same way lava does, unless they are still invulnerable. Enemies walk over it safely.
/// Its top-left corner is at the node's position; set <see cref="Size"/> in the room scene.
/// </summary>
public partial class SpikeStrip : Area2D
{
    /// <summary>Size of the strip in pixels. The spikes point up and fill it.</summary>
    [Export] public Vector2 Size { get; set; } = new(160, 16);

    public override void _Ready()
    {
        CollisionLayer = 0;
        CollisionMask = 2; // the player
        AddChild(new CollisionShape2D
        {
            // Slightly smaller than the drawing, so brushing the very tip of a spike doesn't count.
            Position = new Vector2(Size.X / 2, (Size.Y / 2) + 3),
            Shape = new RectangleShape2D { Size = new Vector2(Mathf.Max(Size.X - 8, 4), Mathf.Max(Size.Y - 6, 4)) },
        });
    }

    public override void _PhysicsProcess(double delta)
    {
        foreach (Node2D body in GetOverlappingBodies())
        {
            (body as Player)?.TouchLava(RoomHazards.SpikeDamage, RoomHazards.SpikeBounceSpeed);
        }
    }

    public override void _Draw()
    {
        var metal = new Color(0.72f, 0.74f, 0.8f);
        var shade = new Color(0.42f, 0.44f, 0.52f);
        DrawRect(new Rect2(0, Size.Y - 3, Size.X, 3), shade);
        for (float x = 0; x + 16 <= Size.X + 0.1f; x += 16)
        {
            DrawColoredPolygon(new[] { new Vector2(x, Size.Y), new Vector2(x + 8, 0), new Vector2(x + 16, Size.Y) }, metal);
            DrawLine(new Vector2(x + 8, 0), new Vector2(x + 16, Size.Y), shade, 1);
            DrawCircle(new Vector2(x + 8, 1), 1.5f, new Color(0.85f, 0.2f, 0.2f));
        }
    }
}
