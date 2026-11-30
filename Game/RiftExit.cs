using Godot;

/// <summary>
/// The way out of a rift level. Pressing interact nearby sends the player back to the hub, next to
/// the rift they came in through. The fade and scene swap are done by <see cref="SceneTransition"/>.
/// This script only shows a placeholder exit and an interact prompt while the player is close.
/// An exit can be <see cref="Locked"/>, for example the one after a mini-boss, which stays shut
/// until the boss is defeated.
/// </summary>
public partial class RiftExit : Area2D
{
    /// <summary>Group every rift exit joins, so the player can find the one in range.</summary>
    public const string GroupName = "rift_exits";

    private const string OpenPrompt = "[E] Leave Rift";
    private const string LockedPrompt = "Defeat the boss to unlock";
    private static readonly Color LockedTint = new(1f, 0.35f, 0.35f, 0.6f);

    private Label _prompt = null!;
    private bool _locked;

    /// <summary>True while the player is close enough to interact.</summary>
    public bool PlayerInRange { get; private set; }

    /// <summary>True while the exit is shut. A locked exit can't be used and is tinted red.</summary>
    [Export]
    public bool Locked
    {
        get => _locked;
        set
        {
            _locked = value;
            if (IsInsideTree())
            {
                UpdateLook();
            }
        }
    }

    public override void _Ready()
    {
        _prompt = GetNode<Label>("Prompt");

        AddToGroup(GroupName);
        BodyEntered += OnBodyEntered;
        BodyExited += OnBodyExited;
        _prompt.Visible = false;
        UpdateLook();
    }

    /// <summary>
    /// Sends the player back to where they entered the rift. Does nothing while the exit is locked.
    /// Returns true if the player left.
    /// </summary>
    public bool Leave()
    {
        if (Locked)
        {
            GD.Print("The exit is locked. Defeat the boss first.");
            return false;
        }

        GD.Print("Leaving the rift.");
        SceneTransition.Instance.ExitRift();
        return true;
    }

    /// <summary>Opens a locked exit.</summary>
    public void Unlock()
    {
        Locked = false;
        GD.Print("The boss is defeated. The exit is open.");
    }

    private void UpdateLook()
    {
        Modulate = Locked ? LockedTint : Colors.White;
        _prompt.Text = Locked ? LockedPrompt : OpenPrompt;
    }

    private void OnBodyEntered(Node2D body)
    {
        if (body is Player)
        {
            PlayerInRange = true;
            _prompt.Visible = true;
        }
    }

    private void OnBodyExited(Node2D body)
    {
        if (body is Player)
        {
            PlayerInRange = false;
            _prompt.Visible = false;
        }
    }
}
