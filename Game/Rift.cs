using Godot;

/// <summary>
/// A rift in the hub. Pressing interact nearby shifts the player into the rift level with this
/// <see cref="RiftId"/>. The fade and scene swap are done by <see cref="SceneTransition"/>, and the
/// trip rules live in <see cref="Shift.Core.RiftTravel"/>. This script only shows a placeholder
/// rift and an interact prompt while the player is close, and says where to stand on the way back.
/// </summary>
public partial class Rift : Area2D
{
    /// <summary>Group every rift joins, so the player can find the one in range.</summary>
    public const string GroupName = "rifts";

    private Label _prompt = null!;

    /// <summary>Which registered rift level this rift leads to. See <see cref="SceneTransition"/>.</summary>
    [Export]
    public string RiftId { get; set; } = SceneTransition.TestRiftId;

    /// <summary>
    /// Where the player appears when they come back, measured from the rift. It sits just outside
    /// the interact range so they don't land right back on the prompt.
    /// </summary>
    [Export]
    public Vector2 ReturnOffset { get; set; } = new(-100, -30);

    /// <summary>True while the player is close enough to interact.</summary>
    public bool PlayerInRange { get; private set; }

    /// <summary>The hub position the player is sent back to when they use the rift exit.</summary>
    public Vector2 ReturnPosition => GlobalPosition + ReturnOffset;

    public override void _Ready()
    {
        _prompt = GetNode<Label>("Prompt");

        AddToGroup(GroupName);
        BodyEntered += OnBodyEntered;
        BodyExited += OnBodyExited;
        _prompt.Visible = false;
    }

    /// <summary>Shifts the player into this rift's level.</summary>
    public void Enter()
    {
        GD.Print($"Entering rift '{RiftId}'.");
        SceneTransition.Instance.EnterRift(RiftId, ReturnPosition);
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
