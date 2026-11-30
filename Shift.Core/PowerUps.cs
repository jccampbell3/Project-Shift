namespace Shift.Core;

/// <summary>The three kinds of permanent power-up a special rift can give.</summary>
public enum PowerUpKind
{
    /// <summary>More max health.</summary>
    Health,

    /// <summary>Faster running.</summary>
    Movement,

    /// <summary>More melee damage.</summary>
    Damage,
}

/// <summary>
/// The permanent power-ups the player has earned from special rifts. Each kind stacks up to
/// <see cref="MaxStacks"/> times. Power-ups are never lost, not even on death.
/// This class has no Godot references.
/// </summary>
public sealed class PowerUps
{
    /// <summary>How many times each kind can be earned.</summary>
    public const int MaxStacks = 10;

    /// <summary>Extra max health for each Health power-up.</summary>
    public const int HealthPerStack = 10;

    /// <summary>Extra run speed, in percent, for each Movement power-up.</summary>
    public const int MovementPercentPerStack = 3;

    /// <summary>Extra melee damage for each Damage power-up.</summary>
    public const int DamagePerStack = 2;

    /// <summary>Every kind, in the order they are shown to the player.</summary>
    public static IReadOnlyList<PowerUpKind> AllKinds { get; } =
        new[] { PowerUpKind.Health, PowerUpKind.Movement, PowerUpKind.Damage };

    private readonly Dictionary<PowerUpKind, int> _counts = AllKinds.ToDictionary(k => k, _ => 0);

    /// <summary>Fires after a power-up is granted or the counts are restored from a save.</summary>
    public event Action? Changed;

    /// <summary>How many of this kind the player has.</summary>
    public int Count(PowerUpKind kind) => _counts.TryGetValue(kind, out int count) ? count : 0;

    /// <summary>True when this kind is at <see cref="MaxStacks"/>.</summary>
    public bool IsMaxed(PowerUpKind kind) => Count(kind) >= MaxStacks;

    /// <summary>True when every kind is at <see cref="MaxStacks"/>.</summary>
    public bool AllMaxed => AllKinds.All(IsMaxed);

    /// <summary>The kinds that can still be earned, in <see cref="AllKinds"/> order.</summary>
    public IReadOnlyList<PowerUpKind> AvailableKinds => AllKinds.Where(k => !IsMaxed(k)).ToList();

    /// <summary>Extra max health from Health power-ups.</summary>
    public int BonusMaxHealth => Count(PowerUpKind.Health) * HealthPerStack;

    /// <summary>Run speed multiplier from Movement power-ups: 1 with none, 1.03 with one, and so on.</summary>
    public float SpeedMultiplier => 1f + Count(PowerUpKind.Movement) * MovementPercentPerStack / 100f;

    /// <summary>Extra melee damage from Damage power-ups.</summary>
    public int BonusDamage => Count(PowerUpKind.Damage) * DamagePerStack;

    /// <summary>Adds one power-up of this kind. Returns false, and changes nothing, if it is maxed or unknown.</summary>
    public bool TryGrant(PowerUpKind kind)
    {
        if (!_counts.ContainsKey(kind) || IsMaxed(kind))
        {
            return false;
        }

        _counts[kind]++;
        Changed?.Invoke();
        return true;
    }

    /// <summary>A short line for the player, such as "+10 max health".</summary>
    public static string Describe(PowerUpKind kind) => kind switch
    {
        PowerUpKind.Health => $"+{HealthPerStack} max health",
        PowerUpKind.Movement => $"+{MovementPercentPerStack}% move speed",
        PowerUpKind.Damage => $"+{DamagePerStack} melee damage",
        _ => kind.ToString(),
    };

    /// <summary>The kind's name, such as "Health".</summary>
    public static string NameOf(PowerUpKind kind) => kind.ToString();

    /// <summary>Reads a kind from its name, ignoring case. Returns false for an unknown name.</summary>
    public static bool TryParse(string? name, out PowerUpKind kind)
    {
        kind = default;
        return !string.IsNullOrWhiteSpace(name)
            && Enum.TryParse(name, ignoreCase: true, out kind)
            && Enum.IsDefined(kind)
            && !int.TryParse(name, out _);
    }

    /// <summary>
    /// Sets a count straight from a save, without firing <see cref="Changed"/>. A count outside
    /// 0 to <see cref="MaxStacks"/> is clamped and the method returns false.
    /// </summary>
    internal bool Restore(PowerUpKind kind, int count)
    {
        int clamped = Math.Clamp(count, 0, MaxStacks);
        _counts[kind] = clamped;
        return clamped == count;
    }

    /// <summary>Sets every count back to 0, without firing <see cref="Changed"/>. Used before loading a save.</summary>
    internal void Reset()
    {
        foreach (PowerUpKind kind in AllKinds)
        {
            _counts[kind] = 0;
        }
    }
}

/// <summary>
/// Rules for special rifts: how often a rift spot turns special, which rift it leads to, and
/// which power-ups the reward shrine offers.
/// </summary>
public static class SpecialRifts
{
    /// <summary>The rift id special rifts are registered under.</summary>
    public const string RiftId = "special_rift";

    /// <summary>The chance that a rift spot is special each time its area loads.</summary>
    public const double DefaultChance = 0.10;

    /// <summary>Fewest middle rooms in a special rift.</summary>
    public const int MinMiddleRooms = 2;

    /// <summary>Most middle rooms in a special rift.</summary>
    public const int MaxMiddleRooms = 3;

    /// <summary>
    /// True if a rift spot turns special this time. <paramref name="chance"/> must be from 0 to 1.
    /// </summary>
    public static bool RollIsSpecial(Random random, double chance = DefaultChance)
    {
        ArgumentNullException.ThrowIfNull(random);
        if (double.IsNaN(chance) || chance < 0 || chance > 1)
        {
            throw new ArgumentOutOfRangeException(nameof(chance), "The chance must be from 0 to 1.");
        }

        return random.NextDouble() < chance;
    }

    /// <summary>
    /// The rift a spot leads to this time: <see cref="RiftId"/> if the roll is special, otherwise
    /// <paramref name="normalRiftId"/>. Once every power-up is maxed, spots stay normal.
    /// </summary>
    public static string PickRiftId(string normalRiftId, PowerUps powerUps, Random random, double chance = DefaultChance)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(normalRiftId);
        ArgumentNullException.ThrowIfNull(powerUps);

        if (powerUps.AllMaxed)
        {
            return normalRiftId;
        }

        return RollIsSpecial(random, chance) ? RiftId : normalRiftId;
    }

    /// <summary>The power-ups the reward shrine offers: every kind that is not maxed.</summary>
    public static IReadOnlyList<PowerUpKind> RewardChoices(PowerUps powerUps)
    {
        ArgumentNullException.ThrowIfNull(powerUps);
        return powerUps.AvailableKinds;
    }
}
