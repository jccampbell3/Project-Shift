using System;
using Godot;
using Shift.Core;

/// <summary>
/// A dialogue panel along the bottom of the screen: the speaker's name, the line, how far along it is, and what the
/// keys do. E or a left click shows the next line (and closes it after the last), Esc skips the rest. The line logic
/// lives in the Core <see cref="Dialogue"/>; this only draws it. While it is open the player stands still
/// (<see cref="Player.IsBusy"/>), like the bank and shop screens. The UI is built in code.
/// </summary>
public partial class DialogueBox : CanvasLayer
{
    private PanelContainer _window = null!;
    private Label _speaker = null!;
    private Label _text = null!;
    private Label _hint = null!;
    private Dialogue? _dialogue;
    private Player? _player;
    private ulong _openedFrame;

    /// <summary>True while a dialogue is showing.</summary>
    public bool IsOpen => _window.Visible;

    /// <summary>The dialogue showing now, or null.</summary>
    public Dialogue? Dialogue => _dialogue;

    /// <summary>The speaker name shown, such as "The Warden".</summary>
    public string SpeakerText => _speaker.Text;

    /// <summary>The line shown.</summary>
    public string LineText => _text.Text;

    /// <summary>The key hint, such as "2 / 5   [E / Click] Next   [Esc] Skip".</summary>
    public string HintText => _hint.Text;

    /// <summary>Fires when a dialogue closes (read to the end or skipped), with true when skipped.</summary>
    public event Action<bool>? Closed;

    public override void _Ready()
    {
        Layer = 20;
        BuildLayout();
    }

    /// <summary>Shows <paramref name="dialogue"/> from its current line and locks <paramref name="player"/> until it closes.</summary>
    public void Open(Dialogue dialogue, Player player)
    {
        if (IsOpen || dialogue.IsFinished)
        {
            return;
        }

        _dialogue = dialogue;
        _player = player;
        _dialogue.LineChanged += ShowLine;
        _dialogue.Finished += OnFinished;

        // Lock right away so the same E press can't also start something else.
        _player.IsBusy = true;
        _openedFrame = Engine.GetProcessFrames();
        _window.Visible = true;
        ShowLine(_dialogue.Current!);
    }

    /// <summary>Shows the next line, or closes after the last one.</summary>
    public void Next() => _dialogue?.Advance();

    /// <summary>Skips the rest of the dialogue and closes.</summary>
    public void SkipAll() => _dialogue?.Skip();

    public override void _UnhandledInput(InputEvent @event)
    {
        // Ignore the frame it opened on, so the E that opened it doesn't also skip the first line.
        if (!IsOpen || @event.IsEcho() || Engine.GetProcessFrames() == _openedFrame)
        {
            return;
        }

        if (@event.IsActionPressed("interact") || @event.IsActionPressed("attack"))
        {
            Next();
            GetViewport().SetInputAsHandled();
        }
        else if (@event.IsActionPressed("ui_cancel"))
        {
            SkipAll();
            GetViewport().SetInputAsHandled();
        }
    }

    public override void _ExitTree()
    {
        if (_dialogue != null)
        {
            _dialogue.LineChanged -= ShowLine;
            _dialogue.Finished -= OnFinished;
        }
    }

    private void ShowLine(DialogueLine line)
    {
        _speaker.Text = line.Speaker;
        _speaker.Visible = !line.IsNarration;
        _text.Text = line.Text;
        string next = _dialogue!.IsOnLastLine ? "Close" : "Next";
        _hint.Text = $"{_dialogue.ProgressText}   [E / Click] {next}   [Esc] Skip";
    }

    private void OnFinished(bool skipped)
    {
        _dialogue!.LineChanged -= ShowLine;
        _dialogue.Finished -= OnFinished;
        _dialogue = null;
        _window.Visible = false;

        // Unlock after this frame so the E or click that closed it doesn't also interact or swing.
        if (_player != null && IsInstanceValid(_player))
        {
            Player player = _player;
            Callable.From(() => player.IsBusy = false).CallDeferred();
        }

        _player = null;
        Closed?.Invoke(skipped);
    }

    private void BuildLayout()
    {
        _window = new PanelContainer { Name = "DialogueWindow", Visible = false, MouseFilter = Control.MouseFilterEnum.Stop };
        _window.SetAnchorsPreset(Control.LayoutPreset.CenterBottom);
        _window.GrowHorizontal = Control.GrowDirection.Both;
        _window.GrowVertical = Control.GrowDirection.Begin;
        _window.OffsetLeft = -340;
        _window.OffsetRight = 340;
        _window.OffsetBottom = -24;
        _window.CustomMinimumSize = new Vector2(680, 130);
        var style = new StyleBoxFlat
        {
            BgColor = new Color(0.07f, 0.06f, 0.12f, 0.94f),
            BorderColor = new Color(0.65f, 0.4f, 1f, 0.9f),
        };
        style.SetBorderWidthAll(2);
        style.SetCornerRadiusAll(8);
        style.SetContentMarginAll(14);
        _window.AddThemeStyleboxOverride("panel", style);
        AddChild(_window);

        // A click anywhere on the box also moves on.
        _window.GuiInput += @event =>
        {
            if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } && Engine.GetProcessFrames() != _openedFrame)
            {
                Next();
                _window.AcceptEvent();
            }
        };

        var layout = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        layout.AddThemeConstantOverride("separation", 8);
        _window.AddChild(layout);

        _speaker = MakeLabel(18, new Color(1f, 0.85f, 0.35f));
        layout.AddChild(_speaker);

        _text = MakeLabel(17, Colors.White);
        _text.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _text.CustomMinimumSize = new Vector2(650, 0);
        _text.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        layout.AddChild(_text);

        _hint = MakeLabel(12, new Color(1f, 1f, 1f, 0.55f));
        _hint.HorizontalAlignment = HorizontalAlignment.Right;
        layout.AddChild(_hint);
    }

    private static Label MakeLabel(int size, Color color)
    {
        var label = new Label { MouseFilter = Control.MouseFilterEnum.Ignore };
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color);
        label.AddThemeColorOverride("font_outline_color", Colors.Black);
        label.AddThemeConstantOverride("outline_size", 3);
        return label;
    }
}
