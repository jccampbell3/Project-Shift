using Godot;
using Shift.Core;

/// <summary>
/// Placeholder crafting screen. It lists every recipe the <see cref="Shift.Core.Workbench"/> knows, with what it
/// does, its cost (what you carry / what it needs) and a Craft button. Locked recipes say which skill milestone
/// unlocks them, and gear already crafted says so. All crafting rules are in <see cref="Shift.Core.Workbench.TryCraft"/>;
/// this script only draws and calls it. The UI is built in code, like the shop screen.
/// While open, the player stands still and ignores input. E, Esc or the Close button closes it.
/// </summary>
public partial class CraftingPanel : CanvasLayer
{
    private static readonly Color Affordable = new(0.55f, 0.95f, 0.55f);
    private static readonly Color Missing = new(1f, 0.5f, 0.45f);
    private static readonly Color Dim = new(1f, 1f, 1f, 0.55f);

    private Workbench? _workbench;
    private Inventory? _inventory;
    private Player? _player;

    private PanelContainer _window = null!;
    private GridContainer _recipeList = null!;
    private Label _status = null!;

    /// <summary>True while the crafting screen is showing.</summary>
    public bool IsOpen => _window.Visible;

    public override void _Ready()
    {
        BuildLayout();
        _window.Visible = false;
    }

    /// <summary>Shows the crafting screen for making things from items in <paramref name="inventory"/>.</summary>
    public void Open(Workbench workbench, Inventory inventory, Player player)
    {
        if (IsOpen)
        {
            return;
        }

        _workbench = workbench;
        _inventory = inventory;
        _player = player;
        _inventory.Changed += QueueRefresh;
        _workbench.Gear.Changed += QueueRefresh;

        // Lock right away so the same E press can't also start something else.
        _player.IsBusy = true;
        _status.Text = "";
        _window.Visible = true;
        Refresh();
    }

    /// <summary>Hides the crafting screen and gives control back to the player.</summary>
    public void Close()
    {
        if (!IsOpen)
        {
            return;
        }

        _window.Visible = false;
        _inventory!.Changed -= QueueRefresh;
        _workbench!.Gear.Changed -= QueueRefresh;

        // Unlock after this frame so the E that closed the bench doesn't open it again straight away.
        Player player = _player!;
        Callable.From(() => player.IsBusy = false).CallDeferred();
        _workbench = null;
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

    /// <summary>Crafts a recipe and shows what happened. Public so checks can press it without the mouse.</summary>
    public CraftResult Craft(Recipe recipe)
    {
        CraftResult result = _workbench!.TryCraft(recipe, _inventory!);
        _status.Text = result switch
        {
            CraftResult.Crafted => recipe.IsGear ? $"Crafted {recipe.Name}! It is yours to keep." : $"Crafted 1 {recipe.Name}.",
            CraftResult.Locked => $"{recipe.Name} is still locked.",
            CraftResult.AlreadyOwned => $"You already have {recipe.Name}.",
            CraftResult.InventoryFull => "Your inventory is full.",
            _ => $"You don't have the materials for {recipe.Name} yet.",
        };
        return result;
    }

    // Redraw after the current button press finishes, since the redraw frees the old buttons.
    private void QueueRefresh() => CallDeferred(MethodName.Refresh);

    private void Refresh()
    {
        if (_workbench == null || _inventory == null)
        {
            return;
        }

        foreach (Node child in _recipeList.GetChildren())
        {
            _recipeList.RemoveChild(child);
            child.QueueFree();
        }

        foreach (Recipe recipe in _workbench.Recipes)
        {
            _recipeList.AddChild(BuildRecipeRow(recipe));
        }
    }

    private Control BuildRecipeRow(Recipe recipe)
    {
        var box = new VBoxContainer();
        string kind = recipe.IsGear ? "gear" : "item";
        box.AddChild(new Label { Text = $"{recipe.Name} ({kind})" });
        box.AddChild(new Label { Text = $"    {recipe.Description}", Modulate = Dim });

        if (!_workbench!.IsUnlocked(recipe))
        {
            string requirement = _workbench.RequiredMilestone(recipe)?.Requirement ?? "a milestone";
            box.AddChild(new Label { Text = $"    Locked: reach {requirement} to unlock", Modulate = Missing });
            box.AddChild(MakeButton("Locked", () => Craft(recipe), disabled: true));
            return box;
        }

        if (recipe.IsGear && _workbench.Gear.Has(recipe.GearId!))
        {
            box.AddChild(new Label { Text = "    Crafted. Its bonus is always on.", Modulate = Affordable });
            box.AddChild(MakeButton("Owned", () => Craft(recipe), disabled: true));
            return box;
        }

        foreach (ItemCost cost in recipe.Cost)
        {
            int have = _inventory!.Count(cost.Item);
            box.AddChild(new Label
            {
                Text = $"    {cost.Item.Name}: {have}/{cost.Amount}",
                Modulate = have >= cost.Amount ? Affordable : Missing,
            });
        }

        bool canCraft = recipe.IsAffordable(_inventory!);
        box.AddChild(MakeButton(canCraft ? $"Craft {recipe.Name}" : "Not enough materials", () => Craft(recipe), disabled: !canCraft));
        return box;
    }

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

        layout.AddChild(new Label { Text = "Workbench", HorizontalAlignment = HorizontalAlignment.Center });
        layout.AddChild(new Label
        {
            Text = "Uses items you carry (not the bank). Level a skill to 5 to unlock its recipe. Gear is kept if you die; items are not.",
            HorizontalAlignment = HorizontalAlignment.Center,
            Modulate = Dim,
        });

        _recipeList = new GridContainer { Columns = 3, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        _recipeList.AddThemeConstantOverride("h_separation", 40);
        _recipeList.AddThemeConstantOverride("v_separation", 16);
        layout.AddChild(_recipeList);

        _status = new Label { HorizontalAlignment = HorizontalAlignment.Center };
        layout.AddChild(_status);

        var close = MakeButton("Close [E / Esc]", Close);
        close.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
        layout.AddChild(close);
    }
}
