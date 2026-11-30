using System;
using Godot;
using Shift.Core;

/// <summary>
/// The shrine at the end of a special rift. Pressing interact nearby opens a <see cref="PowerUpPanel"/>
/// where the player picks one permanent power-up. It can be claimed once; after that it goes dark.
/// The power-up rules live in <see cref="Shift.Core.PowerUps"/> and <see cref="SpecialRifts"/>.
/// </summary>
public partial class RewardShrine : Area2D
{
    /// <summary>Group every reward shrine joins, so the player can find the one in range.</summary>
    public const string GroupName = "reward_shrines";

    private static readonly Color UsedTint = new(0.45f, 0.45f, 0.5f, 0.8f);

    private Label _prompt = null!;
    private PowerUpPanel _panel = null!;

    /// <summary>The power-ups a claim is added to. Set by the rift level from <see cref="GameState"/>.</summary>
    public PowerUps? PowerUps { get; set; }

    /// <summary>True while the player is close enough to interact.</summary>
    public bool PlayerInRange { get; private set; }

    /// <summary>True once a power-up has been taken from this shrine.</summary>
    public bool IsClaimed { get; private set; }

    /// <summary>The power-up picker this shrine opens.</summary>
    public PowerUpPanel Panel => _panel;

    /// <summary>Fires once, after the player claims a power-up here.</summary>
    public event Action<PowerUpKind>? Claimed;

    public override void _Ready()
    {
        _prompt = GetNode<Label>("Prompt");
        _panel = new PowerUpPanel { Name = "PowerUpPanel" };
        _panel.Chosen += kind => TryClaim(kind);
        AddChild(_panel);

        AddToGroup(GroupName);
        BodyEntered += OnBodyEntered;
        BodyExited += OnBodyExited;
        _prompt.Visible = false;

        // With every power-up maxed there is nothing to give, so the shrine starts used.
        if (PowerUps is { AllMaxed: true })
        {
            MarkUsed();
        }
    }

    /// <summary>Opens the power-up picker for <paramref name="player"/>. Does nothing once claimed.</summary>
    public void Open(Player player)
    {
        if (IsClaimed || PowerUps is null)
        {
            GD.Print(IsClaimed ? "The shrine is quiet. Its power has been taken." : "The shrine has no power-ups to give.");
            return;
        }

        _panel.Open(PowerUps, player);
    }

    /// <summary>
    /// Grants one power-up of this kind and uses up the shrine. Returns false, and changes nothing,
    /// if the shrine was already claimed or the power-up can't be granted (for example it is maxed).
    /// </summary>
    public bool TryClaim(PowerUpKind kind)
    {
        if (IsClaimed || PowerUps is null || !PowerUps.TryGrant(kind))
        {
            return false;
        }

        GD.Print($"Power-up claimed: {PowerUps.Describe(kind)} ({PowerUps.Count(kind)}/{Shift.Core.PowerUps.MaxStacks}).");
        _panel.Close();
        MarkUsed();
        Claimed?.Invoke(kind);
        return true;
    }

    private void MarkUsed()
    {
        IsClaimed = true;
        GetNode<Sprite2D>("Sprite").Modulate = UsedTint;
        GetNode<ColorRect>("Glow").Visible = false;
        _prompt.Text = "The shrine is quiet";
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
