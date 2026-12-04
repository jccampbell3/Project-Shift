using System.Collections.Generic;
using Godot;
using Shift.Core;

/// <summary>
/// The title screen, and the first scene the game opens on. It shows Continue (only when a save exists), New Game,
/// Controls and Quit (<see cref="MainMenuModel"/>). Continue goes to the area the save was made in. New Game asks
/// for confirmation when a save exists, backs that save up as <c>save.json.old</c>, wipes progress and plays the story
/// intro (<see cref="IntroScreen"/>) before the hub. While the menu shows, nothing is saved (<see cref="GameState.InMainMenu"/>). The UI is built in code.
/// </summary>
public partial class MainMenu : Control
{
    private readonly Dictionary<MainMenuOption, Button> _buttons = new();
    private VBoxContainer _menu = null!;
    private PanelContainer _confirmWindow = null!;
    private PanelContainer _controlsWindow = null!;
    private Button _cancel = null!;
    private Button _back = null!;
    private bool _leaving;

    /// <summary>What the menu shows, decided when it opens.</summary>
    public MainMenuModel Model { get; private set; } = new(false);

    /// <summary>The button for an option, or null if it isn't shown.</summary>
    public Button? ButtonFor(MainMenuOption option) => _buttons.GetValueOrDefault(option);

    /// <summary>True while the "start a new game?" question is showing.</summary>
    public bool IsConfirming => _confirmWindow.Visible;

    /// <summary>True while the controls screen is showing.</summary>
    public bool IsShowingControls => _controlsWindow.Visible;

    public override void _Ready()
    {
        GameState.Instance.InMainMenu = true;
        GetTree().Paused = false;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Model = new MainMenuModel(SaveSystem.Exists());
        BuildLayout();
        _buttons[Model.Options[0]].GrabFocus();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!@event.IsActionPressed("ui_cancel"))
        {
            return;
        }

        if (IsConfirming)
        {
            CloseConfirm();
            GetViewport().SetInputAsHandled();
        }
        else if (IsShowingControls)
        {
            CloseControls();
            GetViewport().SetInputAsHandled();
        }
    }

    /// <summary>Carries on from the save, in the area it was made in.</summary>
    public void Continue()
    {
        if (!Model.ShowContinue)
        {
            return;
        }

        Leave(GameState.Instance.StartAreaId);
    }

    /// <summary>The New Game button: asks first when a save would be replaced, otherwise starts straight away.</summary>
    public void PressNewGame()
    {
        if (Model.NewGameNeedsConfirmation)
        {
            _menu.Visible = false;
            _confirmWindow.Visible = true;
            _cancel.GrabFocus();
            return;
        }

        StartNewGame();
    }

    /// <summary>
    /// Backs up any save, wipes progress, and starts a fresh game: the story intro first (nothing is saved while it
    /// shows), then the hub, which saves on arrival.
    /// </summary>
    public void StartNewGame()
    {
        if (_leaving)
        {
            return;
        }

        SaveSystem.BackUp();
        GameState.Instance.StartNewGame();
        GD.Print("Started a new game.");
        if (GameState.Instance.Story.IntroSeen)
        {
            Leave(AreaLoader.HubId);
            return;
        }

        _leaving = true;
        GetTree().ChangeSceneToFile(IntroScreen.ScenePath);
    }

    private void Leave(string areaId)
    {
        if (_leaving)
        {
            return;
        }

        _leaving = true;
        GameState.Instance.InMainMenu = false;
        AreaManager.Instance.GoTo(areaId);
    }

    private void OpenControls()
    {
        _menu.Visible = false;
        _controlsWindow.Visible = true;
        _back.GrabFocus();
    }

    private void CloseControls()
    {
        _controlsWindow.Visible = false;
        _menu.Visible = true;
        _buttons[MainMenuOption.Controls].GrabFocus();
    }

    private void CloseConfirm()
    {
        _confirmWindow.Visible = false;
        _menu.Visible = true;
        _buttons[MainMenuOption.NewGame].GrabFocus();
    }

    private void BuildLayout()
    {
        var background = new ColorRect { Color = new Color(0.07f, 0.06f, 0.12f), Name = "Background" };
        AddChild(background);
        background.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var glow = new RiftGlow { Name = "RiftGlow", MouseFilter = MouseFilterEnum.Ignore };
        AddChild(glow);
        glow.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        _menu = new VBoxContainer
        {
            Name = "Menu",
            AnchorLeft = 0.5f,
            AnchorTop = 0.5f,
            AnchorRight = 0.5f,
            AnchorBottom = 0.5f,
            GrowHorizontal = GrowDirection.Both,
            GrowVertical = GrowDirection.Both,
            Alignment = BoxContainer.AlignmentMode.Center,
        };
        _menu.AddThemeConstantOverride("separation", 14);
        AddChild(_menu);

        _menu.AddChild(MenuUi.Title("PROJECT SHIFT", 64));
        Label tagline = MenuUi.Hint("Gather, grow stronger, and step through the rifts.");
        tagline.CustomMinimumSize = new Vector2(480, 0);
        _menu.AddChild(tagline);
        _menu.AddChild(new Control { CustomMinimumSize = new Vector2(0, 16) });

        foreach (MainMenuOption option in Model.Options)
        {
            Button button = MenuUi.Button(MainMenuModel.Label(option), () => Choose(option));
            _buttons[option] = button;
            _menu.AddChild(button);
        }

        _menu.AddChild(new Control { CustomMinimumSize = new Vector2(0, 8) });
        _menu.AddChild(MenuUi.Hint(Model.SaveExists ? "Press Esc in game to pause." : "No save yet. New Game starts in the hub."));

        BuildConfirm();
        _controlsWindow = MenuUi.ControlsWindow(this, CloseControls, out _back);
    }

    private void BuildConfirm()
    {
        VBoxContainer layout = MenuUi.CenteredWindow(this, new Vector2(460, 0), out _confirmWindow);
        _confirmWindow.Name = "ConfirmNewGame";
        layout.AddChild(MenuUi.Title("Start a new game?", 24));
        layout.AddChild(MenuUi.Hint(
            "Your current save (skills, items, bank, upgrades and power-ups) will be replaced. A backup is kept as save.json.old."));

        var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        row.AddThemeConstantOverride("separation", 16);
        layout.AddChild(row);

        Button start = MenuUi.Button("Start New Game", StartNewGame, "ConfirmStart");
        start.CustomMinimumSize = new Vector2(190, 40);
        row.AddChild(start);
        _cancel = MenuUi.Button("Cancel [Esc]", CloseConfirm, "Cancel");
        _cancel.CustomMinimumSize = new Vector2(190, 40);
        row.AddChild(_cancel);

        _confirmWindow.Visible = false;
    }

    private void Choose(MainMenuOption option)
    {
        switch (option)
        {
            case MainMenuOption.Continue:
                Continue();
                break;
            case MainMenuOption.NewGame:
                PressNewGame();
                break;
            case MainMenuOption.Controls:
                OpenControls();
                break;
            case MainMenuOption.Quit:
                GetTree().Quit();
                break;
        }
    }

    /// <summary>A slowly turning purple rift ring behind the title, so the screen isn't flat.</summary>
    private sealed partial class RiftGlow : Control
    {
        private float _time;

        public override void _Process(double delta)
        {
            _time += (float)delta;
            QueueRedraw();
        }

        public override void _Draw()
        {
            Vector2 centre = Size / 2f;
            float pulse = 0.85f + (0.15f * Mathf.Sin(_time * 1.5f));
            for (int i = 6; i >= 1; i--)
            {
                float r = 90f + (i * 38f * pulse);
                DrawCircle(centre, r, new Color(0.45f, 0.2f, 0.75f, 0.035f));
            }

            for (int i = 0; i < 3; i++)
            {
                float start = (_time * (0.4f + (i * 0.15f))) + (i * 2.1f);
                DrawArc(centre, 230f + (i * 26f), start, start + 2.4f, 48, new Color(0.65f, 0.4f, 1f, 0.25f), 3f);
            }
        }
    }
}
