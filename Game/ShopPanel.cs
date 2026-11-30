using System.Collections.Generic;
using Godot;
using Shift.Core;

/// <summary>
/// Placeholder shop screen. It lists every upgrade track the <see cref="Shift.Core.Shop"/> sells,
/// with the current tier, the next tier's bonus and cost (what you carry / what it needs), and a Buy
/// button. All buying rules are in <see cref="Shift.Core.Shop.TryPurchase"/>; this script only draws
/// and calls it. New tracks (armor, tools, bags) show up here without changes.
/// The UI is built in code so there is no layout to keep in sync while it is still a placeholder.
/// While open, the player stands still and ignores input. E, Esc or the Close button closes it.
/// </summary>
public partial class ShopPanel : CanvasLayer
{
    /// <summary>What each track's bonus means, for the labels. Tracks not listed just say "bonus".</summary>
    private static readonly Dictionary<string, string> BonusLabels = new()
    {
        [WeaponTiers.TrackId] = "melee damage",
        [RangedTiers.TrackId] = "ranged damage",
        [ArmorTiers.TrackId] = "max health",
        [ToolTiers.TrackId] = "% gather speed",
        [BagTiers.TrackId] = "inventory slots",
    };

    private static readonly Color Affordable = new(0.55f, 0.95f, 0.55f);
    private static readonly Color Missing = new(1f, 0.5f, 0.45f);

    private Shop? _shop;
    private Inventory? _inventory;
    private Player? _player;

    private PanelContainer _window = null!;
    private GridContainer _trackList = null!;
    private Label _damage = null!;
    private Label _status = null!;

    /// <summary>True while the shop screen is showing.</summary>
    public bool IsOpen => _window.Visible;

    public override void _Ready()
    {
        BuildLayout();
        _window.Visible = false;
    }

    /// <summary>Shows the shop screen for buying upgrades with items from <paramref name="inventory"/>.</summary>
    public void Open(Shop shop, Inventory inventory, Player player)
    {
        if (IsOpen)
        {
            return;
        }

        _shop = shop;
        _inventory = inventory;
        _player = player;
        _inventory.Changed += QueueRefresh;
        foreach (UpgradeTrack track in _shop.Tracks)
        {
            track.Changed += QueueRefresh;
        }

        // Lock right away so the same E press can't also start something else.
        _player.IsBusy = true;
        _status.Text = "";
        _window.Visible = true;
        Refresh();
    }

    /// <summary>Hides the shop screen and gives control back to the player.</summary>
    public void Close()
    {
        if (!IsOpen)
        {
            return;
        }

        _window.Visible = false;
        _inventory!.Changed -= QueueRefresh;
        foreach (UpgradeTrack track in _shop!.Tracks)
        {
            track.Changed -= QueueRefresh;
        }

        // Unlock after this frame so the E that closed the shop doesn't open it again straight away.
        Player player = _player!;
        Callable.From(() => player.IsBusy = false).CallDeferred();
        _shop = null;
        _inventory = null;
        _player = null;
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (IsOpen && (@event.IsActionPressed("interact") || @event.IsActionPressed("ui_cancel")))
        {
            Close();
            GetViewport().SetInputAsHandled();
        }
    }

    private void Buy(UpgradeTrack track)
    {
        UpgradeTier? tier = track.NextTier;
        PurchaseResult result = _shop!.TryPurchase(track.Id, _inventory!);

        _status.Text = result switch
        {
            PurchaseResult.Purchased => $"Bought {tier!.Name}!",
            PurchaseResult.NotEnoughResources => $"You can't afford {tier!.Name} yet.",
            PurchaseResult.MaxTier => $"{track.CurrentName} is already the best there is.",
            _ => "That upgrade isn't sold here.",
        };
    }

    // Redraw after the current button press finishes, since the redraw frees the old buttons.
    private void QueueRefresh() => CallDeferred(MethodName.Refresh);

    private void Refresh()
    {
        if (_shop == null || _inventory == null || _player == null)
        {
            return;
        }

        _damage.Text =
            $"Sword hit: {_player.MeleeDamage} damage    Shot hit: {_player.RangedDamage} damage (weapon bonus, then Combat level)\n" +
            $"Max health: {_player.Health.Health.MaxHealth}    " +
            $"Gather speed: x{_player.ToolSpeed:0.##} (on top of skill level)    " +
            $"Inventory slots: {_inventory.SlotCount}";

        foreach (Node child in _trackList.GetChildren())
        {
            _trackList.RemoveChild(child);
            child.QueueFree();
        }

        foreach (UpgradeTrack track in _shop.Tracks)
        {
            _trackList.AddChild(BuildTrackRow(track));
        }
    }

    private Control BuildTrackRow(UpgradeTrack track)
    {
        string bonusLabel = BonusLabels.GetValueOrDefault(track.Id, "bonus");
        var box = new VBoxContainer();

        box.AddChild(new Label
        {
            Text = $"{Capitalize(track.Id)}: {track.CurrentName} (+{track.CurrentBonus}{Spaced(bonusLabel)}) - tier {track.Level}/{track.MaxLevel}",
        });

        if (track.NextTier is not { } next)
        {
            box.AddChild(new Label { Text = "Final tier reached. It cannot be upgraded further.", Modulate = Affordable });
            box.AddChild(MakeButton("Max tier", () => Buy(track), disabled: true));
            return box;
        }

        box.AddChild(new Label { Text = $"Next: {next.Name} (+{next.Bonus}{Spaced(bonusLabel)})" });

        foreach (ItemCost cost in next.Cost)
        {
            int have = _inventory!.Count(cost.Item);
            box.AddChild(new Label
            {
                Text = $"    {cost.Item.Name}: {have}/{cost.Amount}",
                Modulate = have >= cost.Amount ? Affordable : Missing,
            });
        }

        bool canBuy = next.IsAffordable(_inventory!);
        box.AddChild(MakeButton(canBuy ? $"Buy {next.Name}" : "Not enough resources", () => Buy(track), disabled: !canBuy));
        return box;
    }

    // "+20% gather speed" reads better than "+20 % gather speed".
    private static string Spaced(string label) => label.StartsWith('%') ? label : " " + label;

    private static string Capitalize(string text) =>
        text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];

    private static Button MakeButton(string text, System.Action onPressed, bool disabled = false)
    {
        var button = new Button
        {
            Text = text,
            Disabled = disabled,
            FocusMode = Control.FocusModeEnum.None,
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin,
        };
        button.Pressed += onPressed;
        return button;
    }

    private void BuildLayout()
    {
        _window = new PanelContainer
        {
            AnchorLeft = 0.5f,
            AnchorTop = 0.5f,
            AnchorRight = 0.5f,
            AnchorBottom = 0.5f,
            GrowHorizontal = Control.GrowDirection.Both,
            GrowVertical = Control.GrowDirection.Both,
            CustomMinimumSize = new Vector2(900, 320),
        };
        AddChild(_window);

        var margin = new MarginContainer();
        foreach (string side in new[] { "left", "top", "right", "bottom" })
        {
            margin.AddThemeConstantOverride($"margin_{side}", 16);
        }
        _window.AddChild(margin);

        var layout = new VBoxContainer();
        layout.AddThemeConstantOverride("separation", 12);
        margin.AddChild(layout);

        layout.AddChild(new Label { Text = "Shop", HorizontalAlignment = HorizontalAlignment.Center });
        layout.AddChild(new Label
        {
            Text = "Pays with items you carry (not the bank). Upgrades are kept if you die.",
            HorizontalAlignment = HorizontalAlignment.Center,
            Modulate = new Color(1, 1, 1, 0.6f),
        });

        // Two columns so four tracks fit on screen.
        _trackList = new GridContainer { Columns = 2, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        _trackList.AddThemeConstantOverride("h_separation", 48);
        _trackList.AddThemeConstantOverride("v_separation", 16);
        layout.AddChild(_trackList);

        _damage = new Label { HorizontalAlignment = HorizontalAlignment.Center };
        layout.AddChild(_damage);

        _status = new Label { HorizontalAlignment = HorizontalAlignment.Center };
        layout.AddChild(_status);

        var close = MakeButton("Close [E / Esc]", Close);
        close.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
        layout.AddChild(close);
    }
}
