using Godot;
using Shift.Core;

/// <summary>
/// The Warden, who keeps the hub and starts the story. Pressing E nearby opens a <see cref="DialogueBox"/> with her
/// lines: the first goal (enter a rift and beat its guardian) until a guardian has been beaten, then new lines
/// (<see cref="StoryText.WardenLines"/>, from the <see cref="StoryFlags"/> in <see cref="GameState"/>).
/// She is a placeholder drawn in code: a hooded robe with a swinging lantern. A "!" floats above her until the player
/// has talked to her this visit.
/// </summary>
public partial class Warden : Area2D
{
    /// <summary>Group every Warden joins, so the player can find the one in range.</summary>
    public const string GroupName = "wardens";

    private Label _prompt = null!;
    private Label _alert = null!;
    private DialogueBox _box = null!;
    private float _time;

    /// <summary>True while the player is close enough to talk.</summary>
    public bool PlayerInRange { get; private set; }

    /// <summary>The dialogue box she talks through (made by her, drawn above the game).</summary>
    public DialogueBox Box => _box;

    /// <summary>How many conversations were started this visit.</summary>
    public int TalkCount { get; private set; }

    public override void _Ready()
    {
        AddToGroup(GroupName);
        CollisionLayer = 0;
        CollisionMask = 2;
        var range = new CollisionShape2D
        {
            Name = "InteractRange",
            Position = new Vector2(0, -48),
            Shape = new RectangleShape2D { Size = new Vector2(120, 96) },
        };
        AddChild(range);

        var name = MakeLabel("The Warden", 14, new Color(0.85f, 0.75f, 1f), -104);
        AddChild(name);
        _prompt = MakeLabel("[E] Talk", 14, Colors.White, -126);
        _prompt.Visible = false;
        AddChild(_prompt);
        _alert = MakeLabel("!", 24, new Color(1f, 0.85f, 0.35f), -150);
        AddChild(_alert);

        _box = new DialogueBox { Name = "DialogueBox" };
        AddChild(_box);

        BodyEntered += body =>
        {
            if (body is Player)
            {
                PlayerInRange = true;
                _prompt.Visible = true;
            }
        };
        BodyExited += body =>
        {
            if (body is Player)
            {
                PlayerInRange = false;
                _prompt.Visible = false;
            }
        };
    }

    /// <summary>Starts her dialogue for where the story is now. Returns the dialogue, or null if one is already open.</summary>
    public Dialogue? Talk(Player player)
    {
        if (_box.IsOpen)
        {
            return null;
        }

        var dialogue = new Dialogue(StoryText.WardenLines(GameState.Instance.Story));
        _box.Open(dialogue, player);
        TalkCount++;
        _alert.Visible = false;
        GD.Print($"Talking to the Warden ({(GameState.Instance.Story.FirstBossBeaten ? "after a guardian" : "first goal")}).");
        return dialogue;
    }

    public override void _Process(double delta)
    {
        _time += (float)delta;
        _alert.Position = new Vector2(_alert.Position.X, -150 + (Mathf.Sin(_time * 3f) * 3f));
        QueueRedraw();
    }

    public override void _Draw()
    {
        var robe = new Color(0.28f, 0.2f, 0.42f);
        var robeDark = new Color(0.19f, 0.13f, 0.3f);
        var trim = new Color(0.75f, 0.6f, 0.3f);

        // Robe: a tall trapezoid down to the ground (y = 0 is the floor).
        DrawColoredPolygon(new[] { new Vector2(-16, -52), new Vector2(16, -52), new Vector2(22, 0), new Vector2(-22, 0) }, robe);
        DrawColoredPolygon(new[] { new Vector2(-3, -52), new Vector2(3, -52), new Vector2(5, 0), new Vector2(-5, 0) }, robeDark);
        DrawRect(new Rect2(-22, -4, 44, 4), trim);

        // Hood with a shadowed face and two glowing eyes.
        DrawCircle(new Vector2(0, -62), 14, robe);
        DrawCircle(new Vector2(0, -60), 9, new Color(0.06f, 0.05f, 0.09f));
        var eye = new Color(0.7f, 0.9f, 1f);
        DrawCircle(new Vector2(-3.5f, -61), 1.6f, eye);
        DrawCircle(new Vector2(3.5f, -61), 1.6f, eye);

        // Staff and a lantern that sways and glows.
        DrawLine(new Vector2(-24, 0), new Vector2(-24, -84), new Color(0.45f, 0.3f, 0.15f), 3f);
        float sway = Mathf.Sin(_time * 1.6f) * 3f;
        var lantern = new Vector2(-24 + sway, -74);
        DrawLine(new Vector2(-24, -84), lantern + new Vector2(0, -5), trim, 1.5f);
        float glow = 0.18f + (0.06f * Mathf.Sin(_time * 4f));
        DrawCircle(lantern, 16, new Color(1f, 0.75f, 0.35f, glow));
        DrawRect(new Rect2(lantern + new Vector2(-4, -5), new Vector2(8, 10)), new Color(1f, 0.85f, 0.45f));
        DrawRect(new Rect2(lantern + new Vector2(-4, -5), new Vector2(8, 10)), trim, false, 1.5f);
    }

    private static Label MakeLabel(string text, int size, Color color, float top)
    {
        var label = new Label
        {
            Text = text,
            HorizontalAlignment = HorizontalAlignment.Center,
            Position = new Vector2(-80, top),
            Size = new Vector2(160, 24),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color);
        label.AddThemeColorOverride("font_outline_color", Colors.Black);
        label.AddThemeConstantOverride("outline_size", 4);
        return label;
    }
}
