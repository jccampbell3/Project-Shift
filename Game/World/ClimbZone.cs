using Godot;

/// <summary>
/// A climbable wall: vines, a rope ladder or chains, depending on the biome. It isn't solid. While the player's body
/// overlaps it they can grab it with W (or S in the air) and climb; the rules are in <see cref="Shift.Core.Climbing"/>.
/// The zone tells the player when they start and stop touching it. Built in code by <see cref="OverworldArea"/>.
/// </summary>
public partial class ClimbZone : Area2D
{
    /// <summary>Size of the zone in pixels. Its top-left corner is at the node's position.</summary>
    public Vector2 Size { get; set; } = new(32, 128);

    /// <summary>The colour of the backing behind the vines or rungs.</summary>
    public Color BackColor { get; set; } = new(0.1f, 0.2f, 0.1f, 0.55f);

    /// <summary>The colour of the vines or rungs.</summary>
    public Color LineColor { get; set; } = new(0.35f, 0.75f, 0.3f);

    /// <summary>True to draw rungs across (a ladder), false to draw hanging vines.</summary>
    public bool Rungs { get; set; }

    public override void _Ready()
    {
        CollisionLayer = 0;
        CollisionMask = 2; // the player
        AddChild(new CollisionShape2D
        {
            Position = Size / 2,
            // A little narrower than the wall, so standing next to it doesn't count as touching it.
            Shape = new RectangleShape2D { Size = new Vector2(Mathf.Max(Size.X - 8, 8), Size.Y) },
        });

        BodyEntered += body => (body as Player)?.EnterClimbZone();
        BodyExited += body => (body as Player)?.ExitClimbZone();
        ZIndex = -1;
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), BackColor);

        if (Rungs)
        {
            DrawLine(new Vector2(5, 0), new Vector2(5, Size.Y), LineColor, 3);
            DrawLine(new Vector2(Size.X - 5, 0), new Vector2(Size.X - 5, Size.Y), LineColor, 3);
            for (float y = 8; y < Size.Y; y += 16)
            {
                DrawLine(new Vector2(5, y), new Vector2(Size.X - 5, y), LineColor, 2);
            }

            return;
        }

        // Vines: wavy stems with a leaf now and then.
        for (float x = 8; x < Size.X; x += 16)
        {
            Vector2 previous = new(x, 0);
            for (float y = 8; y <= Size.Y; y += 8)
            {
                var next = new Vector2(x + (Mathf.Sin((y + (x * 3)) * 0.15f) * 3), y);
                DrawLine(previous, next, LineColor, 2);
                if ((int)(y / 8) % 3 == 0)
                {
                    DrawCircle(next + new Vector2(3, 0), 2.5f, LineColor.Lightened(0.2f));
                }

                previous = next;
            }
        }
    }
}
