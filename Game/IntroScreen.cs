using Godot;
using Shift.Core;

/// <summary>
/// The story intro a new game opens with, before the hub (<see cref="StoryText.Intro"/>). It shows one text panel at a
/// time, fading each in; E, Space, Enter or a click goes on and Esc skips the rest. Either way the intro is marked as
/// seen (<see cref="StoryFlags.IntroSeen"/>, saved when the hub loads) and the game goes to the hub, where the mini
/// tutorial starts. Nothing is saved while it shows (<see cref="GameState.InMainMenu"/> stays on). The UI is built in code.
/// </summary>
public partial class IntroScreen : Control
{
    /// <summary>This scene.</summary>
    public const string ScenePath = "res://IntroScreen.tscn";

    private Label _text = null!;
    private Label _progress = null!;
    private Label _hint = null!;
    private Tween? _fade;
    private bool _leaving;

    /// <summary>The intro's panels as a <see cref="Shift.Core.Dialogue"/>.</summary>
    public Dialogue Panels { get; } = new(StoryText.Intro);

    /// <summary>The panel text showing now.</summary>
    public string PanelText => _text.Text;

    /// <summary>The progress text, such as "2 / 6".</summary>
    public string ProgressText => _progress.Text;

    public override void _Ready()
    {
        GameState.Instance.InMainMenu = true;
        GetTree().Paused = false;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        BuildLayout();
        Panels.LineChanged += ShowPanel;
        Panels.Finished += _ => Finish();
        ShowPanel(Panels.Current!);
    }

    /// <summary>Shows the next panel, or leaves for the hub after the last one.</summary>
    public void Next() => Panels.Advance();

    /// <summary>Skips the rest of the intro and leaves for the hub.</summary>
    public void Skip() => Panels.Skip();

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event.IsEcho())
        {
            return;
        }

        // Mark the key as used first: finishing the intro leaves this scene.
        if (@event.IsActionPressed("ui_cancel"))
        {
            GetViewport().SetInputAsHandled();
            Skip();
        }
        else if (@event.IsActionPressed("interact") || @event.IsActionPressed("jump")
                 || @event.IsActionPressed("ui_accept") || @event.IsActionPressed("attack"))
        {
            GetViewport().SetInputAsHandled();
            Next();
        }
    }

    private void ShowPanel(DialogueLine line)
    {
        _text.Text = line.Text;
        _progress.Text = Panels.ProgressText;
        _hint.Text = Panels.IsOnLastLine
            ? "[E / Space / Click] Begin      [Esc] Skip"
            : "[E / Space / Click] Continue      [Esc] Skip intro";
        _fade?.Kill();
        _text.Modulate = Colors.Transparent;
        _fade = CreateTween();
        _fade.TweenProperty(_text, "modulate", Colors.White, 0.6);
    }

    private void Finish()
    {
        if (_leaving)
        {
            return;
        }

        _leaving = true;
        GameState.Instance.Story.MarkIntroSeen();
        GD.Print(Panels.WasSkipped ? "Intro skipped." : "Intro finished.");
        GameState.Instance.InMainMenu = false;

        // Change scene once this frame's input and signals are done.
        Callable.From(() => AreaManager.Instance.GoTo(AreaLoader.HubId)).CallDeferred();
    }

    private void BuildLayout()
    {
        var background = new ColorRect { Color = new Color(0.04f, 0.03f, 0.08f), Name = "Background", MouseFilter = MouseFilterEnum.Ignore };
        AddChild(background);
        background.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var tear = new RiftTear { Name = "RiftTear", MouseFilter = MouseFilterEnum.Ignore };
        AddChild(tear);
        tear.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        _text = new Label
        {
            Name = "PanelText",
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            MouseFilter = MouseFilterEnum.Ignore,
            AnchorLeft = 0.15f,
            AnchorRight = 0.85f,
            AnchorTop = 0.55f,
            AnchorBottom = 0.8f,
        };
        _text.AddThemeFontSizeOverride("font_size", 26);
        _text.AddThemeColorOverride("font_outline_color", Colors.Black);
        _text.AddThemeConstantOverride("outline_size", 6);
        AddChild(_text);

        _progress = Corner("", new Vector2(24, 20), HorizontalAlignment.Left);
        _hint = Corner("", new Vector2(-24, -44), HorizontalAlignment.Right);
        _hint.SetAnchorsPreset(LayoutPreset.BottomRight);
        _hint.GrowHorizontal = GrowDirection.Begin;
        _hint.OffsetLeft = -520;
        _hint.OffsetRight = -24;
        _hint.OffsetTop = -44;
        _hint.OffsetBottom = -20;
    }

    private Label Corner(string text, Vector2 position, HorizontalAlignment align)
    {
        var label = new Label { Text = text, Position = position, HorizontalAlignment = align, MouseFilter = MouseFilterEnum.Ignore };
        label.AddThemeFontSizeOverride("font_size", 14);
        label.AddThemeColorOverride("font_color", new Color(1f, 1f, 1f, 0.55f));
        AddChild(label);
        return label;
    }

    /// <summary>A jagged violet tear of light in the upper half of the screen that slowly pulses.</summary>
    private sealed partial class RiftTear : Control
    {
        private float _time;

        public override void _Process(double delta)
        {
            _time += (float)delta;
            QueueRedraw();
        }

        public override void _Draw()
        {
            var centre = new Vector2(Size.X / 2f, Size.Y * 0.3f);
            float pulse = 0.85f + (0.15f * Mathf.Sin(_time * 1.8f));
            for (int i = 5; i >= 1; i--)
            {
                DrawCircle(centre, 30f + (i * 22f * pulse), new Color(0.5f, 0.25f, 0.85f, 0.05f));
            }

            // A jagged vertical crack: zig-zag points, drawn as a glowing line twice.
            var points = new Vector2[9];
            for (int i = 0; i < points.Length; i++)
            {
                float t = i / (float)(points.Length - 1);
                float x = (i % 2 == 0 ? -1f : 1f) * (8f + (6f * Mathf.Sin((_time * 2f) + i)));
                points[i] = centre + new Vector2(x, (t - 0.5f) * 150f);
            }

            DrawPolyline(points, new Color(0.65f, 0.4f, 1f, 0.5f), 10f);
            DrawPolyline(points, new Color(0.95f, 0.85f, 1f, 0.95f), 3f);
        }
    }
}
