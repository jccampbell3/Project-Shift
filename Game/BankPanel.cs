using System.Collections.Generic;
using System.Linq;
using Godot;
using Shift.Core;

/// <summary>
/// Placeholder bank screen: Inventory, Bank and Keep slot lists side by side, with buttons that move
/// one or all of an item across. All the moving rules are in <see cref="Shift.Core.Bank"/> and
/// <see cref="Shift.Core.KeepSlots"/>; this script only draws the lists and calls them. Dying in a
/// rift empties the inventory and the bank; keep slots protect up to three stacks. The UI is built in code so there is no layout
/// to keep in sync while it is still a placeholder.
/// While open, the player stands still and ignores input. E, Esc or the Close button closes it.
/// </summary>
public partial class BankPanel : CanvasLayer
{
    private Bank? _bank;
    private Inventory? _inventory;
    private KeepSlots? _keepSlots;
    private Player? _player;

    private PanelContainer _window = null!;
    private VBoxContainer _inventoryList = null!;
    private VBoxContainer _bankList = null!;
    private VBoxContainer _keepList = null!;
    private Label _inventoryTitle = null!;
    private Label _keepTitle = null!;
    private Label _status = null!;

    /// <summary>True while the bank screen is showing.</summary>
    public bool IsOpen => _window.Visible;

    public override void _Ready()
    {
        BuildLayout();
        _window.Visible = false;
    }

    /// <summary>
    /// Shows the bank screen for moving items between <paramref name="inventory"/>,
    /// <paramref name="bank"/> and <paramref name="keepSlots"/>.
    /// </summary>
    public void Open(Bank bank, Inventory inventory, KeepSlots keepSlots, Player player)
    {
        if (IsOpen)
        {
            return;
        }

        _bank = bank;
        _inventory = inventory;
        _keepSlots = keepSlots;
        _player = player;
        _bank.Changed += QueueRefresh;
        _inventory.Changed += QueueRefresh;
        _keepSlots.Changed += QueueRefresh;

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
        _keepSlots!.Changed -= QueueRefresh;

        // Unlock after this frame: the player reads input during the physics step, so unlocking now
        // would let the E that closed the bank open it again straight away.
        Player player = _player!;
        Callable.From(() => player.IsBusy = false).CallDeferred();
        _bank = null;
        _inventory = null;
        _keepSlots = null;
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

    /// <summary>Moves one stack of the item from the inventory into a free keep slot.</summary>
    private void Keep(Item item)
    {
        int slot = -1;
        for (int i = 0; i < _inventory!.SlotCount; i++)
        {
            if (_inventory.Slots[i] is { } stack && stack.Item.Id == item.Id)
            {
                slot = i;
                break;
            }
        }

        if (slot < 0)
        {
            return;
        }

        int count = _inventory.Slots[slot]!.Value.Count;
        _status.Text = _keepSlots!.StoreFrom(_inventory, slot)
            ? $"Moved {count} {item.Name} to a keep slot. It is safe if you die."
            : "All keep slots are full. Take something out first.";
    }

    /// <summary>Moves a keep slot's stack back into the inventory.</summary>
    private void Take(int keepSlot)
    {
        if (_keepSlots!.Slots[keepSlot] is not { } stack)
        {
            return;
        }

        int moved = _keepSlots.RetrieveTo(_inventory!, keepSlot);
        int stayed = stack.Count - moved;
        _status.Text = stayed > 0
            ? $"Inventory full. Took {moved} {stack.Item.Name}; {stayed} stayed in the keep slot."
            : $"Took {moved} {stack.Item.Name} out of the keep slot.";
    }

    // Redraw after the current button press finishes, since the redraw frees the old buttons.
    private void QueueRefresh() => CallDeferred(MethodName.Refresh);

    private void Refresh()
    {
        if (_bank == null || _inventory == null || _keepSlots == null)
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

        FillList(_inventoryList, carried.Select(item => new ItemStack(item, _inventory.Count(item))), "Deposit", Deposit, Keep);
        FillList(_bankList, _bank.Items, "Withdraw", Withdraw);
        FillKeepList();
    }

    private void FillKeepList()
    {
        ClearList(_keepList);
        _keepTitle.Text = $"Keep slots ({_keepSlots!.SlotCount - _keepSlots.FreeSlots}/{_keepSlots.SlotCount}, safe on death)";

        for (int i = 0; i < _keepSlots.SlotCount; i++)
        {
            var row = new HBoxContainer();
            if (_keepSlots.Slots[i] is { } stack)
            {
                row.AddChild(new Label
                {
                    Text = $"{i + 1}. {stack.Item.Name} x{stack.Count}",
                    SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                });
                int slot = i;
                row.AddChild(MakeButton("Take", () => Take(slot)));
            }
            else
            {
                row.AddChild(new Label
                {
                    Text = $"{i + 1}. (empty)",
                    Modulate = new Color(1, 1, 1, 0.5f),
                    SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                });
            }

            _keepList.AddChild(row);
        }
    }

    private static void ClearList(VBoxContainer list)
    {
        foreach (Node child in list.GetChildren())
        {
            list.RemoveChild(child);
            child.QueueFree();
        }
    }

    private static void FillList(
        VBoxContainer list,
        IEnumerable<ItemStack> entries,
        string verb,
        System.Action<Item, int> move,
        System.Action<Item>? keep = null)
    {
        ClearList(list);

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
            if (keep != null)
            {
                row.AddChild(MakeButton("Keep", () => keep(item)));
            }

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
            CustomMinimumSize = new Vector2(1040, 360),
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
        _bankList = AddColumn(columns, new Label { Text = "Bank (no limit, lost on death)" });
        _keepTitle = new Label();
        _keepList = AddColumn(columns, _keepTitle);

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
