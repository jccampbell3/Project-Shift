using System;
using Godot;
using Shift.Core;

/// <summary>
/// The crafting workbench in the hub. The crafting rules live in <see cref="Shift.Core.Workbench"/>, kept in
/// <see cref="GameState"/> so unlocks and crafted gear outlive the hub scene. This script only shows a placeholder
/// bench and an interact prompt while the player is close. The player opens it with <see cref="Open"/> when they
/// press interact nearby. (The Godot class can't be called Workbench, since that name is taken by the Core class.)
/// </summary>
public partial class WorkbenchStation : Area2D
{
    /// <summary>Group every workbench joins, so the player can find the one in range.</summary>
    public const string GroupName = "workbenches";

    private Label _prompt = null!;

    /// <summary>True while the player is close enough to interact.</summary>
    public bool PlayerInRange { get; private set; }

    /// <summary>The crafting rules this bench uses.</summary>
    public Workbench Workbench => GameState.Instance.Workbench;

    /// <summary>Fires when the player opens the bench, with the player's inventory.</summary>
    public event Action<Inventory>? Opened;

    public override void _Ready()
    {
        _prompt = GetNode<Label>("Prompt");

        AddToGroup(GroupName);
        BodyEntered += OnBodyEntered;
        BodyExited += OnBodyExited;
        _prompt.Visible = false;
    }

    /// <summary>Opens the crafting screen for making items from <paramref name="inventory"/>.</summary>
    public void Open(Inventory inventory)
    {
        GD.Print($"Workbench opened with {Workbench.Recipes.Count} recipe(s).");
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
