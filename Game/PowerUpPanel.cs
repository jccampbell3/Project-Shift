using System;
using Godot;
using Shift.Core;

/// <summary>
/// The power-up picker a <see cref="RewardShrine"/> opens. It shows one button per power-up the shrine
/// offers (<see cref="SpecialRifts.RewardChoices"/>) with what it gives and how many the player already has.
/// Pressing one fires <see cref="Chosen"/>; the shrine does the granting. The UI is built in code.
/// While open, the player stands still and ignores input. Esc or Close shuts it without choosing.
/// </summary>
public partial class PowerUpPanel : CanvasLayer
{
    private Player? _player;
    private PanelContainer _window = null!;
    private VBoxContainer _choices = null!;

    /// <summary>True while the picker is showing.</summary>
    public bool IsOpen => _window.Visible;

    /// <summary>Fires when the player presses a power-up button.</summary>
    public event Action<PowerUpKind>? Chosen;

    public override void _Ready()
    {
        Layer = 10;
        BuildLayout();
        _window.Visible = false;
    }

    /// <summary>Shows the choices for <paramref name="powerUps"/> and locks <paramref name="player"/>.</summary>
    public void Open(PowerUps powerUps, Player player)
    {
        if (IsOpen)
        {
            return;
        }

        _player = player;
        _player.IsBusy = true;

        foreach (Node child in _choices.GetChildren())
        {
            _choices.RemoveChild(child);
            child.QueueFree();
        }

        foreach (PowerUpKind kind in SpecialRifts.RewardChoices(powerUps))
        {
            int count = powerUps.Count(kind);
            _choices.AddChild(MakeButton(
                $"{PowerUps.NameOf(kind)}: {PowerUps.Describe(kind)}   (have {count}/{PowerUps.MaxStacks})",
                () => Chosen?.Invoke(kind)));
        }

        _window.Visible = true;
    }

    /// <summary>Hides the picker and gives control back to the player.</summary>
    public void Close()
    {
        if (!IsOpen)
        {
            return;
        }

        _window.Visible = false;
        // Unlock after this frame so the key that closed the picker doesn't also start something else.
        Player player = _player!;
        Callable.From(() => player.IsBusy = false).CallDeferred();
        _player = null;
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (IsOpen && @event.IsActionPressed("ui_cancel"))
        {
            Close();
            GetViewport().SetInputAsHandled();
        }
    }

    private static Button MakeButton(string text, Action onPressed)
    {
        var button = new Button { Text = text, FocusMode = Control.FocusModeEnum.None };
        button.Pressed += onPressed;
        return button;
    }

    private void BuildLayout()
    {
        _window = new PanelContainer
        {
            AnchorLeft = 0.5f,
            AnchorTop = 0.5f,
            AnchorRight = 0.5f,
            AnchorBottom = 0.5f,
            GrowHorizontal = Control.GrowDirection.Both,
            GrowVertical = Control.GrowDirection.Both,
            CustomMinimumSize = new Vector2(520, 260),
        };
        AddChild(_window);

        var margin = new MarginContainer();
        foreach (string side in new[] { "left", "top", "right", "bottom" })
        {
            margin.AddThemeConstantOverride($"margin_{side}", 16);
        }
        _window.AddChild(margin);

        var layout = new VBoxContainer();
        layout.AddThemeConstantOverride("separation", 12);
        margin.AddChild(layout);

        layout.AddChild(new Label
        {
            Text = "Choose a power-up",
            HorizontalAlignment = HorizontalAlignment.Center,
            Modulate = new Color(1f, 0.85f, 0.4f),
        });
        layout.AddChild(new Label
        {
            Text = "It is permanent and is kept even if you die.",
            HorizontalAlignment = HorizontalAlignment.Center,
            Modulate = new Color(1, 1, 1, 0.6f),
        });

        _choices = new VBoxContainer();
        _choices.AddThemeConstantOverride("separation", 8);
        layout.AddChild(_choices);

        var close = MakeButton("Not yet [Esc]", Close);
        close.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
        layout.AddChild(close);
    }
}
