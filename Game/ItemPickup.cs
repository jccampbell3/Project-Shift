using System.Collections.Generic;
using Godot;
using Shift.Core;

/// <summary>
/// Real loot lying on the ground, such as the mini-boss's loot roll. It bobs in place and shows
/// what it is ("13x Coin"). Walking into it moves as much as fits into the player's inventory,
/// using <see cref="LootPickup"/> from Shift.Core; whatever doesn't fit stays on the ground.
/// Call <see cref="Setup"/> before adding it to the scene.
/// </summary>
public partial class ItemPickup : Area2D
{
    /// <summary>Group every item pickup joins, so a level (or a test) can find them.</summary>
    public const string GroupName = "item_pickups";

    private const float BobHeight = 4f;
    private const float BobSpeed = 3f;

    private static readonly Color DefaultColor = new(1f, 0.85f, 0.25f);
    private static readonly Dictionary<string, Color> ItemColors = new()
    {
        ["coin"] = new Color(1f, 0.85f, 0.25f),
        ["copper_ore"] = new Color(0.85f, 0.5f, 0.25f),
        ["rift_shard"] = new Color(0.45f, 0.85f, 1f),
        ["shift_crystal"] = new Color(0.4f, 1f, 0.6f),
        ["void_blade"] = new Color(0.75f, 0.3f, 1f),
    };

    private Node2D _visual = null!;
    private Label _label = null!;
    private float _time;

    /// <summary>What's on the ground and how much is left.</summary>
    public LootPickup Pickup { get; private set; } = null!;

    /// <summary>Sets what this pickup holds. Call before adding it to the scene.</summary>
    public void Setup(LootPickup pickup) => Pickup = pickup;

    public override void _Ready()
    {
        AddToGroup(GroupName);
        _visual = GetNode<Node2D>("Visual");
        _label = GetNode<Label>("Label");

        if (Pickup == null)
        {
            GD.PushWarning($"{Name} was added without Setup, so it holds nothing.");
            QueueFree();
            return;
        }

        Color color = ItemColors.GetValueOrDefault(Pickup.Item.Id, DefaultColor);
        foreach (Node child in _visual.GetChildren())
        {
            if (child is ColorRect rect)
            {
                rect.Color = rect.Name == "Glow" ? new Color(color, 0.35f) : color;
            }
        }

        UpdateLabel();
        BodyEntered += OnBodyEntered;
    }

    public override void _Process(double delta)
    {
        _time += (float)delta;
        _visual.Position = new Vector2(0, Mathf.Sin(_time * BobSpeed) * BobHeight);
    }

    private void OnBodyEntered(Node2D body)
    {
        if (body is Player player)
        {
            TryCollect(player.Inventory);
        }
    }

    /// <summary>Moves as much as fits into <paramref name="inventory"/>. Removes the pickup once it's empty.</summary>
    /// <returns>How many were picked up.</returns>
    public int TryCollect(Inventory inventory)
    {
        if (Pickup == null || Pickup.IsEmpty)
        {
            return 0;
        }

        int collected = Pickup.Collect(inventory);
        if (collected > 0)
        {
            GD.Print($"Picked up {collected}x {Pickup.Item.Name}.");
        }

        if (Pickup.IsEmpty)
        {
            QueueFree();
        }
        else
        {
            GD.Print($"Inventory full: {Pickup.Remaining}x {Pickup.Item.Name} left on the ground.");
            UpdateLabel();
        }

        return collected;
    }

    private void UpdateLabel() => _label.Text = $"{Pickup.Remaining}x {Pickup.Item.Name}";
}
