using System;
using Godot;
using Shift.Core;

/// <summary>
/// The bank chest in the hub. The storage rules live in <see cref="Shift.Core.Bank"/>, and the bank
/// itself is kept in <see cref="GameState"/> so it outlives the hub scene. This script only shows a
/// placeholder chest and an interact prompt while the player is close.
/// The player opens it with <see cref="Open"/> when they press interact nearby.
/// </summary>
public partial class BankChest : Area2D
{
    /// <summary>Group every bank chest joins, so the player can find the one in range.</summary>
    public const string GroupName = "bank_chests";

    private Label _prompt = null!;

    /// <summary>True while the player is close enough to interact.</summary>
    public bool PlayerInRange { get; private set; }

    /// <summary>The bank this chest opens.</summary>
    public Bank Bank => GameState.Instance.Bank;

    /// <summary>Fires when the player opens the chest, with the player's inventory.</summary>
    public event Action<Inventory>? Opened;

    public override void _Ready()
    {
        _prompt = GetNode<Label>("Prompt");

        AddToGroup(GroupName);
        BodyEntered += OnBodyEntered;
        BodyExited += OnBodyExited;
        _prompt.Visible = false;
    }

    /// <summary>Opens the bank for moving items to and from <paramref name="inventory"/>.</summary>
    public void Open(Inventory inventory)
    {
        GD.Print($"Bank opened. It holds {Bank.Items.Count} kinds of item.");
        Opened?.Invoke(inventory);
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
