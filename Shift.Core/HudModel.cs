namespace Shift.Core;

/// <summary>What the HUD shows for the health bar.</summary>
/// <param name="Current">Health left right now.</param>
/// <param name="Max">The most health the pool can hold.</param>
public readonly record struct HealthDisplay(int Current, int Max)
{
    /// <summary>How full the bar is, from 0 to 1.</summary>
    public double Fraction => Max <= 0 ? 0 : (double)Current / Max;

    /// <summary>Text for the bar, such as "75 / 100".</summary>
    public string Text => $"{Current} / {Max}";

    public static HealthDisplay From(Health health)
    {
        ArgumentNullException.ThrowIfNull(health);
        return new HealthDisplay(health.CurrentHealth, health.MaxHealth);
    }
}

/// <summary>What the HUD shows for one skill: its level and an XP bar toward the next level.</summary>
public readonly record struct SkillDisplay(string Name, int Level, int Xp, int XpToNextLevel, bool IsAtCap)
{
    /// <summary>How full the XP bar is, from 0 to 1. A skill at its cap shows a full bar.</summary>
    public double Fraction => IsAtCap ? 1 : XpToNextLevel <= 0 ? 0 : (double)Xp / XpToNextLevel;

    /// <summary>Text for the skill, such as "Mining 4 (37/195 XP)" or "Mining 15 (max)".</summary>
    public string Text => IsAtCap ? $"{Name} {Level} (max)" : $"{Name} {Level} ({Xp}/{XpToNextLevel} XP)";

    public static SkillDisplay From(Skill skill)
    {
        ArgumentNullException.ThrowIfNull(skill);
        return new SkillDisplay(skill.Name, skill.Level, skill.Xp, skill.XpToNextLevel, skill.IsAtCap);
    }
}

/// <summary>What the HUD shows for one inventory or keep slot.</summary>
/// <param name="ItemId">The item's id, or null for an empty slot.</param>
/// <param name="Name">The item's name, or an empty string for an empty slot.</param>
/// <param name="Count">How many are in the slot. 0 for an empty slot.</param>
public readonly record struct SlotDisplay(string? ItemId, string Name, int Count)
{
    /// <summary>An empty slot.</summary>
    public static SlotDisplay Empty { get; } = new(null, string.Empty, 0);

    public bool IsEmpty => ItemId is null;

    /// <summary>Text for the slot, such as "Copper Ore x12", or an empty string for an empty slot.</summary>
    public string Text => IsEmpty ? string.Empty : $"{Name} x{Count}";

    public static SlotDisplay From(ItemStack? stack) =>
        stack is { } s ? new SlotDisplay(s.Item.Id, s.Item.Name, s.Count) : Empty;

    /// <summary>One display per slot, in slot order, so the HUD always matches the Core slots.</summary>
    public static IReadOnlyList<SlotDisplay> FromSlots(IReadOnlyList<ItemStack?> slots)
    {
        ArgumentNullException.ThrowIfNull(slots);
        return slots.Select(From).ToArray();
    }
}

/// <summary>
/// Turns the player's Core state into values the HUD can draw, and tells the HUD when to redraw.
/// It listens to Core events (<see cref="Health.Changed"/>, <see cref="SkillSet.SkillChanged"/>,
/// <see cref="Inventory.Changed"/> and <see cref="KeepSlots.Changed"/>), so the HUD never has to poll.
/// The Core objects usually outlive the HUD, so call <see cref="Dispose"/> when the HUD goes away;
/// that unsubscribes everything and the model stops raising events.
/// This class has no Godot references.
/// </summary>
public sealed class HudModel : IDisposable
{
    private readonly SkillSet _skills;
    private readonly Inventory _inventory;
    private readonly KeepSlots _keepSlots;
    private Health? _health;
    private bool _disposed;

    /// <param name="health">The player's health. Can be null until the player exists; see <see cref="AttachHealth"/>.</param>
    public HudModel(Health? health, SkillSet skills, Inventory inventory, KeepSlots keepSlots)
    {
        ArgumentNullException.ThrowIfNull(skills);
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(keepSlots);

        _skills = skills;
        _inventory = inventory;
        _keepSlots = keepSlots;

        _skills.SkillChanged += OnSkillChanged;
        _inventory.Changed += OnInventoryChanged;
        _keepSlots.Changed += OnKeepSlotsChanged;

        AttachHealth(health);
    }

    /// <summary>Fires when the health bar should redraw.</summary>
    public event Action<HealthDisplay>? HealthChanged;

    /// <summary>Fires when one skill's level or XP bar should redraw.</summary>
    public event Action<SkillDisplay>? SkillChanged;

    /// <summary>Fires when the inventory slots should redraw. Holds every slot, in order.</summary>
    public event Action<IReadOnlyList<SlotDisplay>>? InventoryChanged;

    /// <summary>Fires when the keep slots should redraw. Holds every keep slot, in order.</summary>
    public event Action<IReadOnlyList<SlotDisplay>>? KeepSlotsChanged;

    /// <summary>The health bar right now. 0 / 0 when no health is attached.</summary>
    public HealthDisplay Health => _health is null ? new HealthDisplay(0, 0) : HealthDisplay.From(_health);

    /// <summary>Every skill right now, in the order the skill set lists them.</summary>
    public IReadOnlyList<SkillDisplay> Skills => _skills.Select(SkillDisplay.From).ToArray();

    /// <summary>Every inventory slot right now.</summary>
    public IReadOnlyList<SlotDisplay> InventorySlots => SlotDisplay.FromSlots(_inventory.Slots);

    /// <summary>Every keep slot right now.</summary>
    public IReadOnlyList<SlotDisplay> KeepSlotDisplays => SlotDisplay.FromSlots(_keepSlots.Slots);

    /// <summary>
    /// Switches to a new health pool, for example when the player respawns with a fresh one,
    /// and raises <see cref="HealthChanged"/> so the bar shows it straight away.
    /// Passing null detaches the old pool.
    /// </summary>
    public void AttachHealth(Health? health)
    {
        if (_disposed)
        {
            return;
        }

        if (_health is not null)
        {
            _health.Changed -= OnHealthChanged;
        }

        _health = health;

        if (_health is not null)
        {
            _health.Changed += OnHealthChanged;
            OnHealthChanged();
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        AttachHealth(null);
        _skills.SkillChanged -= OnSkillChanged;
        _inventory.Changed -= OnInventoryChanged;
        _keepSlots.Changed -= OnKeepSlotsChanged;
        _disposed = true;
    }

    private void OnHealthChanged() => HealthChanged?.Invoke(Health);

    private void OnSkillChanged(Skill skill) => SkillChanged?.Invoke(SkillDisplay.From(skill));

    private void OnInventoryChanged() => InventoryChanged?.Invoke(InventorySlots);

    private void OnKeepSlotsChanged() => KeepSlotsChanged?.Invoke(KeepSlotDisplays);
}
