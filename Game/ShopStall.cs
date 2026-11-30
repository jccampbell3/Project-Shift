using System;
using Godot;
using Shift.Core;

/// <summary>
/// The shop stall in the hub. The buying rules live in <see cref="Shift.Core.Shop"/>, and the shop
/// itself is kept in <see cref="GameState"/> so bought upgrades outlive the hub scene. This script
/// only shows a placeholder stall and an interact prompt while the player is close.
/// The player opens it with <see cref="Open"/> when they press interact nearby.
/// </summary>
public partial class ShopStall : Area2D
{
    /// <summary>Group every shop stall joins, so the player can find the one in range.</summary>
    public const string GroupName = "shop_stalls";

    private Label _prompt = null!;

    /// <summary>True while the player is close enough to interact.</summary>
    public bool PlayerInRange { get; private set; }

    /// <summary>The shop this stall opens.</summary>
    public Shop Shop => GameState.Instance.Shop;

    /// <summary>Fires when the player opens the stall, with the player's inventory.</summary>
    public event Action<Inventory>? Opened;

    public override void _Ready()
    {
        _prompt = GetNode<Label>("Prompt");

        AddToGroup(GroupName);
        BodyEntered += OnBodyEntered;
        BodyExited += OnBodyExited;
        _prompt.Visible = false;
    }

    /// <summary>Opens the shop for buying upgrades with items from <paramref name="inventory"/>.</summary>
    public void Open(Inventory inventory)
    {
        GD.Print($"Shop opened with {Shop.Tracks.Count} upgrade track(s).");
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
