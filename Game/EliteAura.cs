using Godot;
using Shift.Core;

/// <summary>
/// The marker that makes an elite enemy easy to spot: a soft pulsing glow behind it in its affix's colour,
/// and the affix name (such as "Tough") floating above it. Added by <see cref="Enemy"/> when it is an elite.
/// </summary>
public partial class EliteAura : Node2D
{
    private const float PulseSpeed = 4f;
    private const int GlowRings = 5;

    private float _radius = 24f;
    private float _time;

    /// <summary>The affix colour.</summary>
    public Color GlowColor { get; private set; } = Colors.White;

    /// <summary>The name label above the enemy.</summary>
    public Label NameLabel { get; private set; } = null!;

    /// <summary>The colour that goes with each affix.</summary>
    public static Color ColorFor(EliteAffix affix) => affix switch
    {
        EliteAffix.Swift => new Color(0.35f, 0.9f, 1f),
        EliteAffix.Tough => new Color(1f, 0.6f, 0.2f),
        EliteAffix.Explosive => new Color(1f, 0.9f, 0.2f),
        EliteAffix.Vampiric => new Color(1f, 0.25f, 0.65f),
        _ => Colors.White,
    };

    /// <summary>Sets up the glow and label. <paramref name="radius"/> is about half the enemy's size; <paramref name="top"/> is how far up its head is.</summary>
    public void Setup(EliteModifiers elite, float radius, float top)
    {
        Name = "EliteAura";
        GlowColor = ColorFor(elite.Affix);
        _radius = radius;
        ZIndex = -1;

        NameLabel = new Label
        {
            Name = "EliteName",
            Text = elite.Name,
            HorizontalAlignment = HorizontalAlignment.Center,
            Size = new Vector2(80, 16),
            Position = new Vector2(-40, -top - 22),
            ZIndex = 2,
        };
        NameLabel.AddThemeFontSizeOverride("font_size", 12);
        NameLabel.AddThemeColorOverride("font_color", GlowColor);
        NameLabel.AddThemeColorOverride("font_outline_color", Colors.Black);
        NameLabel.AddThemeConstantOverride("outline_size", 4);
        AddChild(NameLabel);
    }

    public override void _Process(double delta)
    {
        _time += (float)delta;
        QueueRedraw();
    }

    public override void _Draw()
    {
        float pulse = 0.75f + (0.25f * Mathf.Sin(_time * PulseSpeed));
        for (int i = GlowRings; i >= 1; i--)
        {
            float t = i / (float)GlowRings;
            var color = new Color(GlowColor, 0.12f * pulse * (1.2f - t));
            DrawCircle(Vector2.Zero, _radius * (0.6f + (0.7f * t)) * pulse, color);
        }

        DrawArc(Vector2.Zero, _radius * 1.05f * pulse, 0f, Mathf.Tau, 32, new Color(GlowColor, 0.7f * pulse), 2f);
    }
}
