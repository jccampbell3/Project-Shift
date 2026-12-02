using System.Collections.Generic;
using Godot;
using Shift.Core;

/// <summary>
/// Placeholder heads-up display: a health bar and one level + XP bar per skill at the top left, the
/// keep slots at the top right, and the inventory slots along the bottom. Only health and the ability
/// timers are always on screen; Tab (<c>toggle_hud</c>) shows or hides the skills, keep slots and inventory
/// through a Core <see cref="HudToggle"/>. All the numbers and text
/// come from the Core <see cref="HudModel"/>, which listens to Core events, so this script never
/// polls for them; it only redraws the part that changed. The one exception is the ability line
/// (dash and hub teleport cooldowns), which is a countdown and so is refreshed each frame. It also
/// shows the area name when the player arrives somewhere, short messages ("toasts"), and the mini tutorial's prompt
/// at the top centre (one step at a time, with a checklist of the steps). The UI is built in code like the bank and shop
/// screens, so there is no layout to keep in sync while it is still a placeholder.
/// Call <see cref="Bind"/> once the player exists. Leaving the scene unbinds everything, because the
/// skills and inventory live in <see cref="GameState"/> and outlive this node.
/// </summary>
public partial class Hud : CanvasLayer
{
    /// <summary>Inventory slots shown per row along the bottom of the screen.</summary>
    [Export] public int InventoryColumns { get; set; } = 10;

    private const int FontSize = 12;
    private static readonly Vector2 SlotSize = new(96, 30);
    private static readonly Color HealthColor = new(0.85f, 0.2f, 0.2f);
    private static readonly Color XpColor = new(0.3f, 0.65f, 1f);
    private static readonly Color MaxedColor = new(1f, 0.8f, 0.25f);
    private static readonly Color StepDoneColor = new(0.45f, 0.95f, 0.5f);
    private static readonly Color StepTodoColor = new(1f, 1f, 1f, 0.45f);
    private static readonly Color StepCurrentColor = new(1f, 0.85f, 0.35f);

    /// <summary>How far down the area banner sits, and how far while the tutorial prompt is above it.</summary>
    private const float BannerTop = 70f;
    private const float BannerTopUnderTutorial = 150f;

    private HudModel? _model;
    private HealthComponent? _healthComponent;

    private ProgressBar _healthBar = null!;
    private Label _healthLabel = null!;
    private VBoxContainer _skillList = null!;
    private GridContainer _inventoryGrid = null!;
    private VBoxContainer _keepList = null!;

    private Label _abilityLabel = null!;
    private Label _bannerTitle = null!;
    private Label _bannerSubtitle = null!;
    private Control _banner = null!;
    private Label _toast = null!;
    private Tween? _bannerTween;
    private Tween? _toastTween;
    private Dash? _dash;
    private HudToggle _toggle = new();
    private readonly List<Control> _details = new();
    private RangedAttack? _ranged;
    private HubTeleport? _hubTeleport;
    private Tutorial? _tutorial;
    private PanelContainer _tutorialPanel = null!;
    private Label _tutorialHeader = null!;
    private Label _tutorialPrompt = null!;
    private HBoxContainer _tutorialChecklist = null!;
    private Tween? _tutorialTween;

    private readonly Dictionary<string, (ProgressBar Bar, Label Label)> _skillRows = new();
    private readonly List<Label> _inventoryLabels = new();
    private readonly List<Label> _keepLabels = new();

    /// <summary>The health bar's text, such as "75 / 100". Used by headless checks.</summary>
    public string HealthText => _healthLabel.Text;

    /// <summary>The health bar's value right now.</summary>
    public double HealthValue => _healthBar.Value;

    /// <summary>The text shown for a skill, such as "Mining 4 (37/195 XP)", or null if it has no row.</summary>
    public string? SkillText(string skillName) =>
        _skillRows.TryGetValue(skillName, out var row) ? row.Label.Text : null;

    /// <summary>The XP bar value for a skill, from 0 to 1, or -1 if it has no row.</summary>
    public double SkillBarValue(string skillName) =>
        _skillRows.TryGetValue(skillName, out var row) ? row.Bar.Value : -1;

    /// <summary>The text in each inventory slot, in slot order. An empty slot shows an empty string.</summary>
    public IReadOnlyList<string> InventoryTexts => TextsOf(_inventoryLabels);

    /// <summary>The text in each keep slot, in slot order. An empty slot shows an empty string.</summary>
    public IReadOnlyList<string> KeepSlotTexts => TextsOf(_keepLabels);

    /// <summary>The ability line's text, such as "Dash [Shift]: Ready   Hub teleport [H]: 4:59".</summary>
    public string AbilityText => _abilityLabel.Text;

    /// <summary>True while the skills, keep slots and inventory are on screen.</summary>
    public bool DetailsVisible => _details.Count > 0 && _details[0].Visible;

    /// <summary>True while the health bar is on screen. It never hides with Tab.</summary>
    public bool HealthVisible => _healthBar.IsVisibleInTree();

    /// <summary>True while the ability timers are on screen. They never hide with Tab.</summary>
    public bool AbilitiesVisible => _abilityLabel.IsVisibleInTree();

    /// <summary>The area name the banner shows (it may have faded out).</summary>
    public string BannerText => _bannerTitle.Text;

    /// <summary>The last toast message.</summary>
    public string ToastText => _toast.Text;

    /// <summary>True while the tutorial prompt is on screen.</summary>
    public bool TutorialVisible => _tutorialPanel.Visible;

    /// <summary>The tutorial prompt's text, such as "Jump with Space. ...".</summary>
    public string TutorialPromptText => _tutorialPrompt.Text;

    /// <summary>The tutorial header, such as "Tutorial 2 / 6".</summary>
    public string TutorialHeaderText => _tutorialHeader.Text;

    /// <summary>The checklist entries, in step order, such as "[x] Move" for a done step.</summary>
    public IReadOnlyList<string> TutorialChecklistTexts
    {
        get
        {
            var labels = new List<Label>();
            foreach (Node child in _tutorialChecklist.GetChildren())
            {
                if (child is Label label && !label.IsQueuedForDeletion())
                {
                    labels.Add(label);
                }
            }

            return TextsOf(labels);
        }
    }

    public override void _Ready() => BuildLayout();

    public override void _Process(double delta)
    {
        // Only while the HUD is up; a menu (bank, shop) hides it and may use Tab itself.
        if (Visible && Input.IsActionJustPressed("toggle_hud"))
        {
            _toggle.Toggle();
        }

        RefreshAbilities();
    }

    /// <summary>Rewrites the ability line (cooldowns and the Tab hint).</summary>
    private void RefreshAbilities()
    {
        if (_dash == null || _hubTeleport == null)
        {
            return;
        }

        string dash = _dash.IsReady ? "Ready" : $"{_dash.CooldownLeft:0.0}s";
        string home = _hubTeleport.IsChanneling
            ? $"Channelling {_hubTeleport.ChannelProgress:P0}"
            : HubTeleport.FormatCooldown(_hubTeleport.CooldownLeft);

        // Shots have no cooldown by default, so the shot only shows while a slower weapon is recharging.
        string shot = _ranged == null || _ranged.IsReady ? "" : $"   Shot [Right click]: {_ranged.CooldownLeft:0.0}s";
        string details = _toggle.DetailsShown ? "Hide details [Tab]" : "Details [Tab]";
        _abilityLabel.Text = $"Dash [Shift]: {dash}   Hub teleport [H]: {home}{shot}   {details}";
    }

    /// <summary>Shows the dash, hub teleport and (when given) ranged shot cooldowns under the skills.</summary>
    public void BindAbilities(Dash dash, HubTeleport hubTeleport, RangedAttack? ranged = null)
    {
        _dash = dash;
        _hubTeleport = hubTeleport;
        _ranged = ranged;
        RefreshAbilities();
    }

    /// <summary>
    /// Uses <paramref name="toggle"/> (kept in <see cref="GameState"/>) for whether the details are shown, so the
    /// choice carries over when the scene changes. Without one, the HUD keeps its own, hidden at first.
    /// </summary>
    public void BindToggle(HudToggle toggle)
    {
        _toggle.Changed -= ShowDetails;
        _toggle = toggle;
        _toggle.Changed += ShowDetails;
        ShowDetails(_toggle.DetailsShown);
    }

    /// <summary>Shows or hides the skills, keep slots and inventory. Health and the ability timers stay.</summary>
    private void ShowDetails(bool shown)
    {
        foreach (Control panel in _details)
        {
            panel.Visible = shown;
        }

        RefreshAbilities();
    }

    /// <summary>
    /// Shows <paramref name="tutorial"/>'s current prompt while it runs and follows it as steps complete, the tutorial
    /// is skipped or it finishes. Binding again replaces the old tutorial.
    /// </summary>
    public void BindTutorial(Tutorial tutorial)
    {
        UnbindTutorial();
        _tutorial = tutorial;
        _tutorial.Changed += ShowTutorial;
        _tutorial.StepCompleted += OnTutorialStepCompleted;
        _tutorial.Ended += OnTutorialEnded;
        ShowTutorial();
    }

    private void UnbindTutorial()
    {
        if (_tutorial == null)
        {
            return;
        }

        _tutorial.Changed -= ShowTutorial;
        _tutorial.StepCompleted -= OnTutorialStepCompleted;
        _tutorial.Ended -= OnTutorialEnded;
        _tutorial = null;
    }

    /// <summary>Rewrites the tutorial prompt and checklist, or hides them when the tutorial is over.</summary>
    private void ShowTutorial()
    {
        TutorialStep? step = _tutorial?.CurrentStep;
        _tutorialPanel.Visible = step != null;
        _banner.OffsetTop = step != null ? BannerTopUnderTutorial : BannerTop;
        if (step == null || _tutorial == null)
        {
            return;
        }

        _tutorialHeader.Text = _tutorial.ProgressText;
        _tutorialPrompt.Text = step.Prompt;

        foreach (Node child in _tutorialChecklist.GetChildren())
        {
            _tutorialChecklist.RemoveChild(child);
            child.QueueFree();
        }

        for (int i = 0; i < _tutorial.Steps.Count; i++)
        {
            bool done = _tutorial.IsStepComplete(i);
            bool current = i == _tutorial.CompletedCount;
            Label entry = MakeLabel($"{(done ? "[x]" : "[  ]")} {_tutorial.Steps[i].Name}", FontSize);
            entry.AddThemeColorOverride("font_color", done ? StepDoneColor : current ? StepCurrentColor : StepTodoColor);
            _tutorialChecklist.AddChild(entry);
        }
    }

    /// <summary>A quick green flash on the prompt so the player sees the step tick off.</summary>
    private void OnTutorialStepCompleted(TutorialStep step)
    {
        _tutorialTween?.Kill();
        _tutorialPanel.Modulate = StepDoneColor;
        _tutorialTween = CreateTween();
        _tutorialTween.TweenProperty(_tutorialPanel, "modulate", Colors.White, 0.4);
    }

    private void OnTutorialEnded(bool skipped) =>
        ShowToast(skipped
            ? "Tutorial skipped. The controls are in the pause menu (Esc) any time."
            : "Tutorial complete! Step into a rift when you are ready.");

    /// <summary>Shows a big area name in the middle of the screen that fades out after a moment.</summary>
    public void ShowBanner(string title, string subtitle)
    {
        _bannerTitle.Text = title;
        _bannerSubtitle.Text = subtitle;
        _bannerTween?.Kill();
        _banner.Modulate = Colors.White;
        _bannerTween = CreateTween();
        _bannerTween.TweenInterval(2.0);
        _bannerTween.TweenProperty(_banner, "modulate:a", 0f, 1.0);
    }

    /// <summary>Shows a short message above the inventory that fades out.</summary>
    public void ShowToast(string message)
    {
        _toast.Text = message;
        _toastTween?.Kill();
        _toast.Modulate = Colors.White;
        _toastTween = CreateTween();
        _toastTween.TweenInterval(1.8);
        _toastTween.TweenProperty(_toast, "modulate:a", 0f, 0.6);
    }

    public override void _ExitTree()
    {
        // The toggle lives in GameState and outlives this HUD.
        _toggle.Changed -= ShowDetails;
        UnbindTutorial();
        Unbind();
    }

    /// <summary>
    /// Starts showing the player's health, skills, inventory and keep slots, and keeps them up to date.
    /// Binding again replaces the old binding.
    /// </summary>
    public void Bind(HealthComponent health, SkillSet skills, Inventory inventory, KeepSlots keepSlots)
    {
        Unbind();

        _healthComponent = health;
        _healthComponent.HealthReplaced += OnHealthReplaced;

        _model = new HudModel(health.Health, skills, inventory, keepSlots);
        _model.HealthChanged += ShowHealth;
        _model.SkillChanged += ShowSkill;
        _model.InventoryChanged += ShowInventory;
        _model.KeepSlotsChanged += ShowKeepSlots;

        ShowHealth(_model.Health);
        BuildSkillRows(_model.Skills);
        ShowInventory(_model.InventorySlots);
        ShowKeepSlots(_model.KeepSlotDisplays);
    }

    /// <summary>Stops listening to the player and the Core objects.</summary>
    public void Unbind()
    {
        if (_healthComponent != null)
        {
            _healthComponent.HealthReplaced -= OnHealthReplaced;
            _healthComponent = null;
        }

        _model?.Dispose();
        _model = null;
    }

    // The player gets a fresh Health object when it respawns, so follow it.
    private void OnHealthReplaced(Health health) => _model?.AttachHealth(health);

    private void ShowHealth(HealthDisplay display)
    {
        _healthBar.Value = display.Fraction;
        _healthLabel.Text = display.Text;
    }

    private void ShowSkill(SkillDisplay display)
    {
        if (!_skillRows.TryGetValue(display.Name, out var row))
        {
            row = AddSkillRow(display.Name);
        }

        row.Bar.Value = display.Fraction;
        row.Label.Text = display.Text;
        row.Bar.AddThemeStyleboxOverride("fill", Fill(display.IsAtCap ? MaxedColor : XpColor));
    }

    private void ShowInventory(IReadOnlyList<SlotDisplay> slots) =>
        ShowSlots(slots, _inventoryGrid, _inventoryLabels);

    private void ShowKeepSlots(IReadOnlyList<SlotDisplay> slots) =>
        ShowSlots(slots, _keepList, _keepLabels);

    /// <summary>Writes each slot's text, adding or removing slot boxes if the slot count changed.</summary>
    private static void ShowSlots(IReadOnlyList<SlotDisplay> slots, Container parent, List<Label> labels)
    {
        while (labels.Count < slots.Count)
        {
            labels.Add(AddSlotBox(parent));
        }

        while (labels.Count > slots.Count)
        {
            Node box = labels[^1].GetParent();
            labels.RemoveAt(labels.Count - 1);
            parent.RemoveChild(box);
            box.QueueFree();
        }

        for (int i = 0; i < slots.Count; i++)
        {
            labels[i].Text = slots[i].Text;
            labels[i].TooltipText = slots[i].Text;
        }
    }

    private void BuildSkillRows(IReadOnlyList<SkillDisplay> skills)
    {
        foreach (SkillDisplay skill in skills)
        {
            ShowSkill(skill);
        }
    }

    private (ProgressBar Bar, Label Label) AddSkillRow(string name)
    {
        var (bar, label) = MakeBar(new Vector2(220, 18), XpColor);
        _skillList.AddChild(bar);
        _skillRows[name] = (bar, label);
        return (bar, label);
    }

    private void BuildLayout()
    {
        var root = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(root);

        // Top left: health bar, then the skills.
        var stats = new VBoxContainer { Position = new Vector2(12, 12), MouseFilter = Control.MouseFilterEnum.Ignore };
        stats.AddThemeConstantOverride("separation", 4);
        root.AddChild(stats);

        (_healthBar, _healthLabel) = MakeBar(new Vector2(220, 24), HealthColor);
        stats.AddChild(_healthBar);

        _skillList = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        _skillList.AddThemeConstantOverride("separation", 3);
        stats.AddChild(_skillList);

        // The ability timers sit under the health bar and always show; the skill list can hide.
        _abilityLabel = MakeLabel("", FontSize);
        stats.AddChild(_abilityLabel);
        stats.MoveChild(_abilityLabel, _skillList.GetIndex());
        _details.Add(_skillList);

        // Centre: the area banner.
        _banner = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore, Modulate = Colors.Transparent };
        _banner.SetAnchorsPreset(Control.LayoutPreset.CenterTop);
        _banner.GrowHorizontal = Control.GrowDirection.Both;
        _banner.OffsetTop = BannerTop;
        _bannerTitle = MakeLabel("", 36);
        _bannerTitle.HorizontalAlignment = HorizontalAlignment.Center;
        _bannerSubtitle = MakeLabel("", 16);
        _bannerSubtitle.HorizontalAlignment = HorizontalAlignment.Center;
        _banner.AddChild(_bannerTitle);
        _banner.AddChild(_bannerSubtitle);
        root.AddChild(_banner);

        // Top centre: the tutorial prompt, hidden unless a tutorial is bound and running.
        BuildTutorialPanel(root);

        // Above the inventory: toasts.
        _toast = MakeLabel("", 15);
        _toast.SetAnchorsPreset(Control.LayoutPreset.CenterBottom);
        _toast.GrowHorizontal = Control.GrowDirection.Both;
        _toast.GrowVertical = Control.GrowDirection.Begin;
        _toast.OffsetBottom = -110;
        _toast.HorizontalAlignment = HorizontalAlignment.Center;
        _toast.Modulate = Colors.Transparent;
        root.AddChild(_toast);

        // Top right: keep slots.
        var keepPanel = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        keepPanel.SetAnchorsPreset(Control.LayoutPreset.TopRight);
        keepPanel.GrowHorizontal = Control.GrowDirection.Begin;
        keepPanel.OffsetLeft = -(SlotSize.X + 12);
        keepPanel.OffsetRight = -12;
        keepPanel.OffsetTop = 12;
        keepPanel.AddChild(MakeLabel("Keep slots", FontSize));
        _keepList = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        _keepList.AddThemeConstantOverride("separation", 3);
        keepPanel.AddChild(_keepList);
        root.AddChild(keepPanel);
        _details.Add(keepPanel);

        // Bottom centre: inventory grid.
        var bottom = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        bottom.SetAnchorsPreset(Control.LayoutPreset.CenterBottom);
        bottom.GrowHorizontal = Control.GrowDirection.Both;
        bottom.GrowVertical = Control.GrowDirection.Begin;
        bottom.OffsetBottom = -12;
        bottom.Alignment = BoxContainer.AlignmentMode.End;
        bottom.AddChild(MakeLabel("Inventory", FontSize));
        _inventoryGrid = new GridContainer { Columns = InventoryColumns, MouseFilter = Control.MouseFilterEnum.Ignore };
        _inventoryGrid.AddThemeConstantOverride("h_separation", 3);
        _inventoryGrid.AddThemeConstantOverride("v_separation", 3);
        bottom.AddChild(_inventoryGrid);
        root.AddChild(bottom);
        _details.Add(bottom);

        _toggle.Changed += ShowDetails;
        ShowDetails(_toggle.DetailsShown);
    }

    private void BuildTutorialPanel(Control root)
    {
        _tutorialPanel = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore, Name = "TutorialPanel", Visible = false };
        _tutorialPanel.SetAnchorsPreset(Control.LayoutPreset.CenterTop);
        _tutorialPanel.GrowHorizontal = Control.GrowDirection.Both;
        // Narrow and a little right of centre, so it clears the health bar, ability line and skills on the left.
        _tutorialPanel.OffsetLeft = -160;
        _tutorialPanel.OffsetRight = 280;
        _tutorialPanel.OffsetTop = 12;
        _tutorialPanel.CustomMinimumSize = new Vector2(440, 0);
        StyleBoxFlat style = Fill(new Color(0.08f, 0.06f, 0.14f, 0.82f), new Color(0.65f, 0.4f, 1f, 0.8f));
        style.SetCornerRadiusAll(6);
        style.SetContentMarginAll(10);
        _tutorialPanel.AddThemeStyleboxOverride("panel", style);
        root.AddChild(_tutorialPanel);

        var layout = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        layout.AddThemeConstantOverride("separation", 6);
        _tutorialPanel.AddChild(layout);

        var top = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        _tutorialHeader = MakeLabel("", FontSize + 1);
        _tutorialHeader.AddThemeColorOverride("font_color", StepCurrentColor);
        _tutorialHeader.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        top.AddChild(_tutorialHeader);
        Label skip = MakeLabel("Skip: Esc > Skip Tutorial", FontSize - 1);
        skip.AddThemeColorOverride("font_color", StepTodoColor);
        top.AddChild(skip);
        layout.AddChild(top);

        _tutorialPrompt = MakeLabel("", 17);
        _tutorialPrompt.HorizontalAlignment = HorizontalAlignment.Center;
        _tutorialPrompt.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _tutorialPrompt.CustomMinimumSize = new Vector2(420, 0);
        layout.AddChild(_tutorialPrompt);

        _tutorialChecklist = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.Center };
        _tutorialChecklist.AddThemeConstantOverride("separation", 14);
        layout.AddChild(_tutorialChecklist);
    }

    private static (ProgressBar Bar, Label Label) MakeBar(Vector2 size, Color fill)
    {
        var bar = new ProgressBar
        {
            MinValue = 0,
            MaxValue = 1,
            Step = 0,
            ShowPercentage = false,
            CustomMinimumSize = size,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        bar.AddThemeStyleboxOverride("background", Fill(new Color(0, 0, 0, 0.55f)));
        bar.AddThemeStyleboxOverride("fill", Fill(fill));

        Label label = MakeLabel("", FontSize);
        label.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        label.HorizontalAlignment = HorizontalAlignment.Center;
        label.VerticalAlignment = VerticalAlignment.Center;
        bar.AddChild(label);
        return (bar, label);
    }

    private static Label AddSlotBox(Container parent)
    {
        var box = new Panel { CustomMinimumSize = SlotSize, MouseFilter = Control.MouseFilterEnum.Ignore };
        box.AddThemeStyleboxOverride("panel", Fill(new Color(0, 0, 0, 0.5f), new Color(1, 1, 1, 0.25f)));

        Label label = MakeLabel("", FontSize - 1);
        label.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        label.HorizontalAlignment = HorizontalAlignment.Center;
        label.VerticalAlignment = VerticalAlignment.Center;
        label.ClipText = true;
        box.AddChild(label);

        parent.AddChild(box);
        return label;
    }

    private static Label MakeLabel(string text, int fontSize)
    {
        var label = new Label { Text = text, MouseFilter = Control.MouseFilterEnum.Ignore };
        label.AddThemeFontSizeOverride("font_size", fontSize);
        label.AddThemeColorOverride("font_outline_color", Colors.Black);
        label.AddThemeConstantOverride("outline_size", 4);
        return label;
    }

    private static StyleBoxFlat Fill(Color color, Color? border = null)
    {
        var style = new StyleBoxFlat { BgColor = color };
        if (border is { } b)
        {
            style.BorderColor = b;
            style.SetBorderWidthAll(1);
        }

        return style;
    }

    private static IReadOnlyList<string> TextsOf(List<Label> labels)
    {
        var texts = new string[labels.Count];
        for (int i = 0; i < labels.Count; i++)
        {
            texts[i] = labels[i].Text;
        }

        return texts;
    }
}
