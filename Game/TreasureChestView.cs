using System;
using System.Collections.Generic;
using Godot;
using Shift.Core;
using CoreLootDrop = Shift.Core.LootDrop;

/// <summary>
/// A treasure chest in a rift dead end. Stand near it and press E (<see cref="Player.TryInteract"/>) to open it once:
/// the Core <see cref="TreasureChest"/> rolls the treasure table and each item pops out as an <see cref="ItemPickup"/>
/// to walk over. The rift sets <see cref="Seed"/> from its own seed, so the same rift always holds the same treasure.
/// The Godot class is not called TreasureChest because that name is the Core class.
/// </summary>
public partial class TreasureChestView : Area2D
{
    public const string GroupName = "treasure_chests";

    // How far apart the dropped piles land, and how high they start above the floor.
    private const float PileSpacing = 36f;
    private const float PileHeight = 20f;

    private static readonly Color OpenTint = new(0.55f, 0.5f, 0.45f);

    private Label _prompt = null!;
    private Label _label = null!;
    private CanvasItem _visual = null!;

    /// <summary>The pickup scene each item drops as (ItemPickup.tscn).</summary>
    [Export] public PackedScene? PickupScene { get; set; }

    /// <summary>The seed the loot is rolled from. Set by the rift before the chest is opened.</summary>
    public int Seed { get; set; }

    /// <summary>The Core chest: whether it is open, and the loot rules.</summary>
    public TreasureChest Chest { get; } = new();

    /// <summary>True while the player is close enough to open it.</summary>
    public bool PlayerInRange { get; private set; }

    /// <summary>The pickups the chest dropped when opened.</summary>
    public IReadOnlyList<ItemPickup> DroppedPickups => _dropped;

    private readonly List<ItemPickup> _dropped = new();

    /// <summary>Fires when the chest opens, with what it gave.</summary>
    public event Action<IReadOnlyList<CoreLootDrop>>? Opened;

    public override void _Ready()
    {
        AddToGroup(GroupName);
        _prompt = GetNode<Label>("Prompt");
        _label = GetNode<Label>("Label");
        _visual = GetNode<CanvasItem>("Visual");
        _prompt.Visible = false;
        BodyEntered += body =>
        {
            if (body is Player)
            {
                PlayerInRange = true;
                _prompt.Visible = !Chest.IsOpen;
            }
        };
        BodyExited += body =>
        {
            if (body is Player)
            {
                PlayerInRange = false;
                _prompt.Visible = false;
            }
        };
    }

    /// <summary>Opens the chest and drops its loot. Returns what it gave, or an empty list if it was already open.</summary>
    public IReadOnlyList<CoreLootDrop> Open()
    {
        IReadOnlyList<CoreLootDrop> loot = Chest.TryOpen(new Random(Seed));
        if (loot.Count == 0)
        {
            return loot;
        }

        _prompt.Visible = false;
        _label.Text = "Opened";
        _visual.Modulate = OpenTint;
        if (_visual is PropArt art)
        {
            art.Open = true;
        }
        DropLoot(loot);
        GD.Print($"Treasure chest opened: {string.Join(", ", System.Linq.Enumerable.Select(loot, d => $"{d.Quantity} {d.Item.Name}"))}");
        Opened?.Invoke(loot);
        return loot;
    }

    // Spreads the piles out in front of the chest, centred on it.
    private void DropLoot(IReadOnlyList<CoreLootDrop> loot)
    {
        if (PickupScene == null || GetParent() is not Node parent)
        {
            GD.PushWarning("TreasureChestView has no PickupScene, so its loot was lost.");
            return;
        }

        float start = -((loot.Count - 1) * PileSpacing) / 2;
        for (int i = 0; i < loot.Count; i++)
        {
            ItemPickup pickup = PickupScene.Instantiate<ItemPickup>();
            pickup.Setup(new LootPickup(loot[i]));
            pickup.Name = $"ChestLoot{i}";
            Vector2 at = GlobalPosition + new Vector2(start + (i * PileSpacing), -PileHeight);
            pickup.Position = parent is Node2D parent2D ? parent2D.ToLocal(at) : at;
            parent.CallDeferred(Node.MethodName.AddChild, pickup);
            _dropped.Add(pickup);
        }
    }
}
