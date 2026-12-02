namespace Shift.Core;

/// <summary>A button on the main menu.</summary>
public enum MainMenuOption
{
    /// <summary>Loads the existing save. Only shown when there is one.</summary>
    Continue,

    /// <summary>Starts a fresh game (after a confirmation when a save exists).</summary>
    NewGame,

    /// <summary>Shows the controls screen.</summary>
    Controls,

    /// <summary>Closes the game.</summary>
    Quit,
}

/// <summary>
/// What the main menu shows. Continue is only offered when a save exists, and New Game then asks the player to
/// confirm, since it replaces that save.
/// </summary>
public sealed class MainMenuModel
{
    /// <summary>Creates the menu for whether a save file exists.</summary>
    public MainMenuModel(bool saveExists)
    {
        SaveExists = saveExists;
    }

    /// <summary>True when there is a save to continue.</summary>
    public bool SaveExists { get; }

    /// <summary>True when the Continue button is shown.</summary>
    public bool ShowContinue => SaveExists;

    /// <summary>True when New Game must be confirmed first, because it would replace the save.</summary>
    public bool NewGameNeedsConfirmation => SaveExists;

    /// <summary>The buttons, top to bottom.</summary>
    public IReadOnlyList<MainMenuOption> Options => ShowContinue
        ? new[] { MainMenuOption.Continue, MainMenuOption.NewGame, MainMenuOption.Controls, MainMenuOption.Quit }
        : new[] { MainMenuOption.NewGame, MainMenuOption.Controls, MainMenuOption.Quit };

    /// <summary>The text on a button.</summary>
    public static string Label(MainMenuOption option) => option switch
    {
        MainMenuOption.Continue => "Continue",
        MainMenuOption.NewGame => "New Game",
        MainMenuOption.Controls => "Controls",
        MainMenuOption.Quit => "Quit",
        _ => throw new ArgumentOutOfRangeException(nameof(option), option, "Unknown menu option."),
    };
}

/// <summary>Which pause screen is showing.</summary>
public enum PauseScreen
{
    /// <summary>Not paused.</summary>
    Closed,

    /// <summary>The pause menu: Resume, Controls, Quit to Menu.</summary>
    Menu,

    /// <summary>The controls list, opened from the pause menu.</summary>
    Controls,
}

/// <summary>
/// The pause menu's screens and what Esc does. Esc opens the menu (when allowed), closes it from the menu
/// (resume), and goes back to the menu from the controls screen. The game is paused on every screen but
/// <see cref="PauseScreen.Closed"/>.
/// </summary>
public sealed class PauseMenuState
{
    /// <summary>The screen showing now.</summary>
    public PauseScreen Screen { get; private set; } = PauseScreen.Closed;

    /// <summary>True while the game should be paused.</summary>
    public bool IsPaused => Screen != PauseScreen.Closed;

    /// <summary>Fires whenever <see cref="Screen"/> changes.</summary>
    public event Action<PauseScreen>? Changed;

    /// <summary>
    /// Handles Esc. <paramref name="canOpen"/> says whether pausing is allowed right now (see
    /// <see cref="PauseRules.CanPause"/>); it only matters while closed. Returns true if Esc was used.
    /// </summary>
    public bool PressEscape(bool canOpen) => Screen switch
    {
        PauseScreen.Closed => canOpen && Set(PauseScreen.Menu),
        PauseScreen.Menu => Set(PauseScreen.Closed),
        PauseScreen.Controls => Set(PauseScreen.Menu),
        _ => false,
    };

    /// <summary>The Resume button: closes the menu.</summary>
    public void Resume() => Set(PauseScreen.Closed);

    /// <summary>The Controls button: shows the controls list. Only works from the menu.</summary>
    public bool ShowControls() => Screen == PauseScreen.Menu && Set(PauseScreen.Controls);

    /// <summary>The Back button on the controls screen.</summary>
    public bool Back() => Screen == PauseScreen.Controls && Set(PauseScreen.Menu);

    /// <summary>Closes every screen at once, for example when quitting to the main menu.</summary>
    public void Reset() => Set(PauseScreen.Closed);

    private bool Set(PauseScreen screen)
    {
        if (Screen == screen)
        {
            return false;
        }

        Screen = screen;
        Changed?.Invoke(screen);
        return true;
    }
}

/// <summary>When the game can be paused and what quitting to the menu keeps.</summary>
public static class PauseRules
{
    /// <summary>
    /// Esc may only pause while there is a living player who isn't using a panel (bank, shop, workbench,
    /// power-up picker; those use Esc to close themselves) and no scene change is running.
    /// </summary>
    public static bool CanPause(bool hasPlayer, bool playerBusy, bool playerDead, bool transitioning) =>
        hasPlayer && !playerBusy && !playerDead && !transitioning;

    /// <summary>
    /// Quitting to the menu saves first, except in a rift: like closing the game there, what was picked up
    /// in the rift is lost and the last save (from before the rift) is kept.
    /// </summary>
    public static bool SaveBeforeQuitToMenu(bool inRift) => !inRift;
}

/// <summary>One line of the controls list: the key(s) and what they do.</summary>
public readonly record struct ControlBinding(string Keys, string Action);

/// <summary>
/// Every control in the game. The controls screen shows this list, and a unit test checks that the README's
/// Controls table has exactly these rows, so the two can't drift apart.
/// </summary>
public static class ControlsList
{
    /// <summary>All controls, in the order they are shown.</summary>
    public static IReadOnlyList<ControlBinding> All { get; } = new ControlBinding[]
    {
        new("A / D", "Move left / right"),
        new("W / S", "Climb up / down vines and ladders"),
        new("Space", "Jump, and once more in the air (double jump); also lets go of a wall"),
        new("Shift", "Dash toward the keys you hold (A/D/W/S, diagonals too); 0.3 s cooldown, no damage taken for 0.25 s"),
        new("H", "Teleport home to the hub (1.5 s channel, 5 min cooldown, not in rifts); in the hub it is a free unstuck back to the spawn"),
        new("Left mouse click", "Attack (aims at the mouse); each swing also sends a short sword wave for half damage"),
        new("Right mouse click", "Ranged shot (aims at the mouse, no cooldown)"),
        new("E", "Interact (mine ore, open or close the bank, the shop or the workbench, enter or leave a rift, choose a power-up at a special rift shrine)"),
        new("Q", "Use your best healing item (Glowcap Tonic, then Healing Salve)"),
        new("Tab", "Show or hide the skills, inventory and keep slots (health and ability timers always show)"),
        new("Esc", "Pause menu (Resume, Skip Tutorial while the tutorial runs, Controls, Quit to Menu); closes the bank, shop, workbench or power-up picker first if one is open"),
    };

    /// <summary>The list as Markdown table rows, as they appear in the README.</summary>
    public static IEnumerable<string> MarkdownRows() => All.Select(c => $"| {c.Keys} | {c.Action} |");
}
