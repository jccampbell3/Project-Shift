using System.Collections.Generic;
using System.Linq;
using Godot;
using Shift.Core;

/// <summary>
/// Placeholder bank screen: an Inventory list and a Bank list side by side, with buttons that move
/// one or all of an item across. All the moving rules are in <see cref="Shift.Core.Bank"/>; this
/// script only draws the lists and calls Deposit and Withdraw. The UI is built in code so there is
/// no layout to keep in sync while it is still a placeholder.
/// While open, the player stands still and ignores input. E, Esc or the Close button closes it.
/// </summary>
public partial class BankPanel : CanvasLayer
{
    private Bank? _bank;
    private Inventory? _inventory;
    private Player? _player;

    private PanelContainer _window = null!;
    private VBoxContainer _inventoryList = null!;
    private VBoxContainer _bankList = null!;
    private Label _inventoryTitle = null!;
    private Label _status = null!;

    /// <summary>True while the bank screen is showing.</summary>
    public bool IsOpen => _window.Visible;

    public override void _Ready()
    {
        BuildLayout();
        _window.Visible = false;
    }

    /// <summary>Shows the bank screen for moving items between <paramref name="inventory"/> and <paramref name="bank"/>.</summary>
    public void Open(Bank bank, Inventory inventory, Player player)
    {
        if (IsOpen)
        {
            return;
        }

        _bank = bank;
        _inventory = inventory;
        _player = player;
        _bank.Changed += QueueRefresh;
        _inventory.Changed += QueueRefresh;

        // Lock right away so the same E press can't also start something else.
        _player.IsBusy = true;
        _status.Text = "";
        _window.Visible = true;
        Refresh();
    }

    /// <summary>Hides the bank screen and gives control back to the player.</summary>
    public void Close()
    {
        if (!IsOpen)
        {
            return;
        }

        _window.Visible = false;
        _bank!.Changed -= QueueRefresh;
        _inventory!.Changed -= QueueRefresh;

        // Unlock after this frame: the player reads input during the physics step, so unlocking now
        // would let the E that closed the bank open it again straight away.
        Player player = _player!;
        Callable.From(() => player.IsBusy = false).CallDeferred();
        _bank = null;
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

    private void Deposit(Item item, int amount)
    {
        if (!_bank!.Deposit(_inventory!, item, amount))
        {
            _status.Text = $"You don't have {amount} {item.Name}.";
            return;
        }

        _status.Text = $"Deposited {amount} {item.Name}.";
    }

    private void Withdraw(Item item, int amount)
    {
        int moved = _bank!.Withdraw(_inventory!, item, amount);
        int stayed = Mathf.Min(amount, moved + _bank.Count(item)) - moved;

        _status.Text = stayed > 0
            ? $"Inventory full. Withdrew {moved} {item.Name}; {stayed} stayed in the bank."
            : $"Withdrew {moved} {item.Name}.";
    }

    // Redraw after the current button press finishes, since the redraw frees the old buttons.
    private void QueueRefresh() => CallDeferred(MethodName.Refresh);

    private void Refresh()
    {
        if (_bank == null || _inventory == null)
        {
            return;
        }

        _inventoryTitle.Text = $"Inventory ({_inventory.SlotCount - _inventory.FreeSlots}/{_inventory.SlotCount} slots)";

        // The inventory can hold one item across several slots, so list each item once with its total.
        var carried = new List<Item>();
        foreach (ItemStack? slot in _inventory.Slots)
        {
            if (slot is { } stack && carried.All(item => item.Id != stack.Item.Id))
            {
                carried.Add(stack.Item);
            }
        }

        FillList(_inventoryList, carried.Select(item => new ItemStack(item, _inventory.Count(item))), "Deposit", Deposit);
        FillList(_bankList, _bank.Items, "Withdraw", Withdraw);
    }

    private static void FillList(VBoxContainer list, IEnumerable<ItemStack> entries, string verb, System.Action<Item, int> move)
    {
        foreach (Node child in list.GetChildren())
        {
            list.RemoveChild(child);
            child.QueueFree();
        }

        foreach (ItemStack entry in entries)
        {
            var row = new HBoxContainer();
            row.AddChild(new Label
            {
                Text = $"{entry.Item.Name} x{entry.Count}",
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            });

            Item item = entry.Item;
            int count = entry.Count;
            row.AddChild(MakeButton($"{verb} 1", () => move(item, 1)));
            row.AddChild(MakeButton("All", () => move(item, count)));
            list.AddChild(row);
        }

        if (list.GetChildCount() == 0)
        {
            list.AddChild(new Label { Text = "(empty)", Modulate = new Color(1, 1, 1, 0.5f) });
        }
    }

    private static Button MakeButton(string text, System.Action onPressed)
    {
        var button = new Button { Text = text, FocusMode = Control.FocusModeEnum.None };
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
            CustomMinimumSize = new Vector2(720, 360),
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

        layout.AddChild(new Label { Text = "Bank", HorizontalAlignment = HorizontalAlignment.Center });

        var columns = new HBoxContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        columns.AddThemeConstantOverride("separation", 24);
        layout.AddChild(columns);

        _inventoryTitle = new Label();
        _inventoryList = AddColumn(columns, _inventoryTitle);
        _bankList = AddColumn(columns, new Label { Text = "Bank (no limit)" });

        _status = new Label { HorizontalAlignment = HorizontalAlignment.Center };
        layout.AddChild(_status);

        var close = MakeButton("Close [E / Esc]", Close);
        close.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
        layout.AddChild(close);
    }

    private static VBoxContainer AddColumn(HBoxContainer columns, Label title)
    {
        var column = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        column.AddChild(title);

        var scroll = new ScrollContainer
        {
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        column.AddChild(scroll);

        var list = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        scroll.AddChild(list);

        columns.AddChild(column);
        return list;
    }
}
