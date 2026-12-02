using Godot;
using Shift.Core;

/// <summary>
/// The pause menu (autoload). Esc opens it whenever there is a player who isn't using a panel (the bank, shop,
/// workbench and power-up picker take Esc first to close themselves) and no scene change is running
/// (<see cref="PauseRules.CanPause"/>). While it is open the game is paused. It offers Resume, Skip Tutorial (only
/// while the mini tutorial runs), Controls and Quit to Menu; the screens and what Esc does live in
/// <see cref="PauseMenuState"/>.
/// Quit to Menu saves first, except in a rift (<see cref="PauseRules.SaveBeforeQuitToMenu"/>), then reloads the save
/// so the menu's Continue picks up exactly what is on disk.
/// </summary>
public partial class PauseMenu : CanvasLayer
{
    /// <summary>The main menu scene.</summary>
    public const string MainMenuScenePath = "res://MainMenu.tscn";

    private ColorRect _dim = null!;
    private PanelContainer _menuWindow = null!;
    private PanelContainer _controlsWindow = null!;
    private Button _resume = null!;
    private Button _skipTutorial = null!;
    private Label _hint = null!;
    private Button _back = null!;

    /// <summary>The single pause menu, available from any script.</summary>
    public static PauseMenu Instance { get; private set; } = null!;

    /// <summary>Which screen is showing and whether the game is paused.</summary>
    public PauseMenuState State { get; } = new();

    public override void _EnterTree() => Instance = this;

    public override void _Ready()
    {
        Layer = 50;
        ProcessMode = ProcessModeEnum.Always;
        BuildLayout();
        State.Changed += OnScreenChanged;
        OnScreenChanged(State.Screen);
    }

    /// <summary>True when Esc may open the pause menu right now.</summary>
    public bool CanPause()
    {
        var player = GetTree().GetFirstNodeInGroup(Player.GroupName) as Player;
        bool hasPlayer = player != null && IsInstanceValid(player) && player.IsInsideTree();
        bool dead = hasPlayer && player!.Health != null && player.Health.Health.IsDead;
        bool transitioning = SceneTransition.Instance?.IsTransitioning ?? false;
        return PauseRules.CanPause(hasPlayer, hasPlayer && player!.IsBusy, dead, transitioning);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event.IsActionPressed("ui_cancel") && !@event.IsEcho() && State.PressEscape(State.IsPaused || CanPause()))
        {
            GetViewport().SetInputAsHandled();
        }
    }

    /// <summary>True when the Skip Tutorial button is showing (the menu is open and the tutorial is running).</summary>
    public bool SkipTutorialShown => _skipTutorial.IsVisibleInTree();

    /// <summary>The Skip Tutorial button: ends the tutorial for good (it is saved) and goes back to the game.</summary>
    public void SkipTutorial()
    {
        GameState.Instance.Tutorial.Skip();
        State.Resume();
    }

    /// <summary>Opens the pause menu if pausing is allowed. Returns true if it opened.</summary>
    public bool Open() => !State.IsPaused && CanPause() && State.PressEscape(true);

    /// <summary>
    /// Leaves the game for the main menu: unpauses, saves unless in a rift (a rift run is dropped, the same as closing
    /// the game there), puts the progress back to what the save holds, and loads the main menu.
    /// </summary>
    public void QuitToMenu()
    {
        State.Reset();

        RiftTravel travel = SceneTransition.Instance.Travel;
        bool inRift = travel.IsInRift;
        if (PauseRules.SaveBeforeQuitToMenu(inRift))
        {
            GameState.Instance.Save();
        }
        else
        {
            travel.Exit();
            travel.ForgetPendingSpawn();
            GD.Print("Quit to the menu from a rift: what was carried in the rift is lost, as when closing the game there.");
        }

        GameState.Instance.ReloadFromSave();
        GameState.Instance.InMainMenu = true;
        GetTree().ChangeSceneToFile(MainMenuScenePath);
    }

    private void OnScreenChanged(PauseScreen screen)
    {
        GetTree().Paused = State.IsPaused;
        _dim.Visible = State.IsPaused;
        _menuWindow.Visible = screen == PauseScreen.Menu;
        _controlsWindow.Visible = screen == PauseScreen.Controls;
        if (screen == PauseScreen.Controls)
        {
            _back.GrabFocus();
        }

        if (screen == PauseScreen.Menu)
        {
            _hint.Text = SceneTransition.Instance?.Travel.IsInRift == true
                ? "Quitting inside a rift loses what you picked up in it."
                : "Your progress is saved when you quit to the menu.";
            _skipTutorial.Visible = GameState.Instance.Tutorial.IsRunning;
            _resume.GrabFocus();
        }
    }

    private void BuildLayout()
    {
        _dim = new ColorRect { Color = new Color(0, 0, 0, 0.55f), MouseFilter = Control.MouseFilterEnum.Stop, Name = "Dim" };
        _dim.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_dim);

        VBoxContainer layout = MenuUi.CenteredWindow(this, new Vector2(340, 0), out _menuWindow);
        _menuWindow.Name = "PauseWindow";
        layout.AddChild(MenuUi.Title("Paused"));
        _resume = MenuUi.Button("Resume", () => State.Resume());
        layout.AddChild(_resume);
        _skipTutorial = MenuUi.Button("Skip Tutorial", SkipTutorial, "SkipTutorial");
        layout.AddChild(_skipTutorial);
        layout.AddChild(MenuUi.Button("Controls", () => State.ShowControls()));
        layout.AddChild(MenuUi.Button("Quit to Menu", QuitToMenu, "QuitToMenu"));
        _hint = MenuUi.Hint("");
        layout.AddChild(_hint);

        _controlsWindow = MenuUi.ControlsWindow(this, () => State.Back(), out _back);
    }
}
