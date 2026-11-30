using Godot;

/// <summary>
/// The way out of a rift level. Pressing interact nearby sends the player back to the hub, next to
/// the rift they came in through. The fade and scene swap are done by <see cref="SceneTransition"/>.
/// This script only shows a placeholder exit and an interact prompt while the player is close.
/// </summary>
public partial class RiftExit : Area2D
{
    /// <summary>Group every rift exit joins, so the player can find the one in range.</summary>
    public const string GroupName = "rift_exits";

    private Label _prompt = null!;

    /// <summary>True while the player is close enough to interact.</summary>
    public bool PlayerInRange { get; private set; }

    public override void _Ready()
    {
        _prompt = GetNode<Label>("Prompt");

        AddToGroup(GroupName);
        BodyEntered += OnBodyEntered;
        BodyExited += OnBodyExited;
        _prompt.Visible = false;
    }

    /// <summary>Sends the player back to where they entered the rift.</summary>
    public void Leave()
    {
        GD.Print("Leaving the rift.");
        SceneTransition.Instance.ExitRift();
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
