namespace Shift.Core;

/// <summary>Something the player does that a tutorial step waits for.</summary>
public enum TutorialAction
{
    /// <summary>Walking with A / D (held for <see cref="Tutorial.MoveSecondsNeeded"/>).</summary>
    Move,

    /// <summary>Jumping with Space.</summary>
    Jump,

    /// <summary>Swinging the sword with the left mouse button.</summary>
    Attack,

    /// <summary>Dashing with Shift.</summary>
    Dash,

    /// <summary>Using something with E (the Warden, bank, shop, workbench, a rift or a resource node).</summary>
    Interact,

    /// <summary>Showing or hiding the details (skills, inventory, keep slots) with Tab.</summary>
    ToggleDetails,
}

/// <summary>One tutorial prompt: the action it waits for, a short name for the checklist and the prompt text.</summary>
public sealed record TutorialStep(TutorialAction Action, string Name, string Prompt);

/// <summary>
/// The mini tutorial a new game starts with. It shows one step at a time; a step completes when the player does
/// its action (<see cref="Report"/>), and the tutorial finishes after the last one. It can be skipped at any time.
/// Once finished or skipped it is <see cref="IsDone"/>, which is saved so it never shows again.
/// This class has no Godot references.
/// </summary>
public sealed class Tutorial
{
    /// <summary>Seconds of walking (A / D held) that complete the move step, so a tap doesn't count.</summary>
    public const float MoveSecondsNeeded = 0.5f;

    /// <summary>The steps every new game goes through, in order.</summary>
    public static IReadOnlyList<TutorialStep> DefaultSteps { get; } = new TutorialStep[]
    {
        new(TutorialAction.Move, "Move", "Walk left and right with A and D."),
        new(TutorialAction.Jump, "Jump", "Jump with Space. Press it again in the air to double jump."),
        new(TutorialAction.Attack, "Attack", "Swing your sword with the left mouse button. It aims at the mouse."),
        new(TutorialAction.Dash, "Dash", "Dash with Shift. Hold A, D, W or S to choose the direction."),
        new(TutorialAction.Interact, "Interact", "Walk up to the Warden and press E to talk. E also opens the shop, the bank and rifts."),
        new(TutorialAction.ToggleDetails, "Details", "Press Tab to show your skills and inventory. Press it again to hide them."),
    };

    private float _moveSeconds;

    /// <summary>
    /// A tutorial with <paramref name="steps"/> (the <see cref="DefaultSteps"/> when null). It starts
    /// <see cref="IsDone"/> when <paramref name="done"/> is true, otherwise running from the first step.
    /// </summary>
    public Tutorial(bool done = false, IReadOnlyList<TutorialStep>? steps = null)
    {
        Steps = steps ?? DefaultSteps;
        if (Steps.Count == 0)
        {
            throw new ArgumentException("A tutorial needs at least one step.", nameof(steps));
        }

        IsDone = done;
    }

    /// <summary>All the steps, in order.</summary>
    public IReadOnlyList<TutorialStep> Steps { get; }

    /// <summary>How many steps are complete. Equals the step count once every step is done.</summary>
    public int CompletedCount { get; private set; }

    /// <summary>True once the tutorial was finished or skipped. It then shows nothing and ignores actions.</summary>
    public bool IsDone { get; private set; }

    /// <summary>True when the tutorial ended by being skipped rather than finished.</summary>
    public bool WasSkipped { get; private set; }

    /// <summary>True while a prompt should be on screen.</summary>
    public bool IsRunning => !IsDone;

    /// <summary>The step to show now, or null when the tutorial is done.</summary>
    public TutorialStep? CurrentStep => IsDone ? null : Steps[CompletedCount];

    /// <summary>The header for the prompt, such as "Tutorial 2 / 6".</summary>
    public string ProgressText => $"Tutorial {Math.Min(CompletedCount + 1, Steps.Count)} / {Steps.Count}";

    /// <summary>Fires with a step when the player completes it (before the next one shows).</summary>
    public event Action<TutorialStep>? StepCompleted;

    /// <summary>Fires once when the tutorial ends: true when it was skipped, false when every step was done.</summary>
    public event Action<bool>? Ended;

    /// <summary>Fires whenever what should be shown changes (a step done, skipped, finished or restarted).</summary>
    public event Action? Changed;

    /// <summary>True when the step at <paramref name="index"/> has been completed.</summary>
    public bool IsStepComplete(int index) => index >= 0 && index < CompletedCount;

    /// <summary>
    /// Tells the tutorial the player did <paramref name="action"/>. It completes the current step only when the
    /// action matches it (and isn't <see cref="TutorialAction.Move"/>, which needs <see cref="ReportMove"/>).
    /// Returns true if a step was completed.
    /// </summary>
    public bool Report(TutorialAction action)
    {
        if (CurrentStep is not { } step || step.Action != action || action == TutorialAction.Move)
        {
            return false;
        }

        CompleteCurrent();
        return true;
    }

    /// <summary>
    /// Adds <paramref name="seconds"/> of walking. Once <see cref="MoveSecondsNeeded"/> have been walked while the
    /// move step is showing, it completes. Returns true if it completed the step.
    /// </summary>
    public bool ReportMove(float seconds)
    {
        if (CurrentStep is not { Action: TutorialAction.Move } || seconds <= 0f)
        {
            return false;
        }

        _moveSeconds += seconds;
        if (_moveSeconds < MoveSecondsNeeded)
        {
            return false;
        }

        CompleteCurrent();
        return true;
    }

    /// <summary>Ends the tutorial straight away. Returns false if it was already done.</summary>
    public bool Skip()
    {
        if (IsDone)
        {
            return false;
        }

        WasSkipped = true;
        End(skipped: true);
        return true;
    }

    /// <summary>Starts the tutorial again from the first step, for a new game.</summary>
    public void Restart()
    {
        CompletedCount = 0;
        _moveSeconds = 0f;
        IsDone = false;
        WasSkipped = false;
        Changed?.Invoke();
    }

    /// <summary>
    /// Marks the tutorial done without firing <see cref="Ended"/>, for a loaded save whose tutorial was already
    /// finished or skipped.
    /// </summary>
    public void Restore(bool done)
    {
        if (!done)
        {
            Restart();
            return;
        }

        CompletedCount = Steps.Count;
        _moveSeconds = 0f;
        IsDone = true;
        WasSkipped = false;
        Changed?.Invoke();
    }

    private void CompleteCurrent()
    {
        TutorialStep step = Steps[CompletedCount];
        CompletedCount++;
        _moveSeconds = 0f;
        StepCompleted?.Invoke(step);
        if (CompletedCount == Steps.Count)
        {
            End(skipped: false);
        }
        else
        {
            Changed?.Invoke();
        }
    }

    private void End(bool skipped)
    {
        IsDone = true;
        Changed?.Invoke();
        Ended?.Invoke(skipped);
    }
}
