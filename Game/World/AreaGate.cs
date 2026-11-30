using Godot;
using Shift.Core.World;

/// <summary>
/// A way into another overworld area. Walking into it fades out and loads <see cref="TargetArea"/>, where the player
/// comes out of the gate named <see cref="TargetGate"/>. The node's position is the bottom centre of the gate
/// (on the floor for a side gate). It draws a soft glow and a sign with the name of the place it leads to.
/// The hub places these by hand; <see cref="OverworldArea"/> builds them from the map.
/// </summary>
public partial class AreaGate : Area2D
{
    /// <summary>Group every gate joins, so an area can find the gate a player arrives through.</summary>
    public const string GroupName = "area_gates";

    // Gates ignore the player for this long after an area loads, so nothing can bounce them straight back.
    private const double ArmDelaySeconds = 0.4;

    private double _armIn = ArmDelaySeconds;

    /// <summary>This gate's name in its own area, such as "west".</summary>
    [Export] public string GateName { get; set; } = "";

    /// <summary>The area this gate leads to.</summary>
    [Export] public string TargetArea { get; set; } = "";

    /// <summary>The gate in the target area the player comes out of.</summary>
    [Export] public string TargetGate { get; set; } = "";

    /// <summary>Size of the trigger in pixels.</summary>
    [Export] public Vector2 Size { get; set; } = new(64, 160);

    /// <summary>Where a player coming in through this gate appears, measured from the gate's position.</summary>
    [Export] public Vector2 ArrivalOffset { get; set; } = new(200, -30);

    /// <summary>The colour of the glow.</summary>
    [Export] public Color GlowColor { get; set; } = new(0.6f, 0.9f, 1f, 0.35f);

    /// <summary>Where a player coming in through this gate is placed.</summary>
    public Vector2 ArrivalPosition => GlobalPosition + ArrivalOffset;

    public override void _Ready()
    {
        AddToGroup(GroupName);
        CollisionLayer = 0;
        CollisionMask = 2; // the player
        AddChild(new CollisionShape2D
        {
            Position = new Vector2(0, -Size.Y / 2),
            Shape = new RectangleShape2D { Size = Size },
        });

        var sign = new Label
        {
            Text = SignText(),
            HorizontalAlignment = HorizontalAlignment.Center,
            Size = new Vector2(220, 24),
            // Near head height, even for a tall gate, so the sign is on screen as the player walks up.
            Position = new Vector2(-110, -Mathf.Min(Size.Y, 128) - 28),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        sign.AddThemeColorOverride("font_outline_color", Colors.Black);
        sign.AddThemeConstantOverride("outline_size", 4);
        AddChild(sign);

        BodyEntered += OnBodyEntered;
    }

    public override void _Process(double delta)
    {
        if (_armIn > 0)
        {
            _armIn -= delta;
        }

        QueueRedraw();
    }

    public override void _Draw()
    {
        // A soft column of light that pulses a little.
        float pulse = 0.8f + (0.2f * Mathf.Sin((float)Time.GetTicksMsec() / 300f));
        var rect = new Rect2(-Size.X / 2, -Size.Y, Size.X, Size.Y);
        Color glow = GlowColor with { A = GlowColor.A * pulse };
        DrawRect(rect, glow);
        DrawRect(rect.Grow(-Size.X / 4), glow with { A = glow.A * 1.4f });
    }

    private void OnBodyEntered(Node2D body)
    {
        if (body is not Player player || _armIn > 0 || player.IsBusy)
        {
            return;
        }

        GD.Print($"Through gate '{GateName}' to {TargetArea}.{TargetGate}.");
        SceneTransition.Instance.TravelThroughGate(TargetArea, TargetGate);
    }

    private string SignText()
    {
        string name = TargetArea == WorldAtlas.HubId
            ? "The Hub"
            : WorldAtlas.Default.TryGet(TargetArea, out AreaMap? map) ? map!.Name : TargetArea;
        return $"To {name}";
    }
}
