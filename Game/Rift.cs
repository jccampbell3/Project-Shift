using Godot;
using Shift.Core;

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

    private static readonly Color SpecialGlow = new(1f, 0.82f, 0.3f, 0.85f);
    private static readonly Color SpecialTint = new(1.25f, 1.1f, 0.6f);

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

    /// <summary>
    /// When true, this rift rolls each time its scene loads to see if it is a special rift this visit
    /// (see <see cref="SpecialRifts.PickRiftId"/>).
    /// </summary>
    [Export]
    public bool CanBeSpecial { get; set; } = true;

    /// <summary>True once <see cref="MakeSpecial"/> has turned this into a special rift.</summary>
    public bool IsSpecial { get; private set; }

    /// <summary>The hub position the player is sent back to when they use the rift exit.</summary>
    public Vector2 ReturnPosition => GlobalPosition + ReturnOffset;

    public override void _Ready()
    {
        _prompt = GetNode<Label>("Prompt");

        AddToGroup(GroupName);
        BodyEntered += OnBodyEntered;
        BodyExited += OnBodyExited;
        _prompt.Visible = false;

        if (CanBeSpecial && !IsSpecial)
        {
            string picked = SpecialRifts.PickRiftId(RiftId, GameState.Instance.PowerUps, System.Random.Shared);
            if (picked == SpecialRifts.RiftId)
            {
                MakeSpecial(picked);
                GD.Print($"A special rift has opened at {Name}.");
            }
        }
    }

    /// <summary>
    /// Turns this rift into a special rift for this visit: it leads to <paramref name="specialRiftId"/>
    /// and glows gold so the player can tell it apart.
    /// </summary>
    public void MakeSpecial(string specialRiftId)
    {
        RiftId = specialRiftId;
        IsSpecial = true;
        GetNode<ColorRect>("Glow").Color = SpecialGlow;
        GetNode<Sprite2D>("Shrine").Modulate = SpecialTint;
        GetNode<Label>("Label").Text = "Special Rift";
        GetNode<Label>("Label").Modulate = SpecialGlow with { A = 1f };
        GetNode<Label>("Prompt").Text = "[E] Enter Special Rift";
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
