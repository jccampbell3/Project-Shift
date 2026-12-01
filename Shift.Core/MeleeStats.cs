namespace Shift.Core;

/// <summary>
/// Tunable numbers for the player's melee swing. Times are in seconds.
/// The stats can't be changed after they're created. A modifier (such as a
/// damage upgrade) returns a new copy, so the base stats are never lost.
/// </summary>
public sealed record MeleeStats
{
    public const int DefaultDamage = 10;
    public const float DefaultCooldown = 0.4f;
    public const float DefaultActiveTime = 0.15f;

    /// <summary>48 px before the game feel pass.</summary>
    public const float DefaultReach = 80f;

    private readonly int _damage = DefaultDamage;
    private readonly float _cooldown = DefaultCooldown;
    private readonly float _activeTime = DefaultActiveTime;
    private readonly float _reach = DefaultReach;

    /// <summary>Damage dealt to each target the swing hits.</summary>
    public int Damage
    {
        get => _damage;
        init
        {
            if (value < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(Damage), value, "Damage cannot be negative.");
            }

            _damage = value;
        }
    }

    /// <summary>Time from the start of one swing until the next swing is allowed.</summary>
    public float Cooldown
    {
        get => _cooldown;
        init => _cooldown = RequireNonNegative(value, nameof(Cooldown));
    }

    /// <summary>How long the hitbox stays on during a swing. Must be greater than 0.</summary>
    public float ActiveTime
    {
        get => _activeTime;
        init
        {
            if (float.IsNaN(value) || value <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(ActiveTime), value, "Active time must be greater than 0.");
            }

            _activeTime = value;
        }
    }

    /// <summary>How far the blade reaches from the player's sword pivot, in pixels. Must be greater than 0.</summary>
    public float Reach
    {
        get => _reach;
        init
        {
            if (float.IsNaN(value) || value <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(Reach), value, "Reach must be greater than 0.");
            }

            _reach = value;
        }
    }

    /// <summary>Returns a copy with damage multiplied (for example, 1.5 = 50% more), rounded to the nearest whole number (halves round up).</summary>
    public MeleeStats WithDamageMultiplier(float multiplier) =>
        this with { Damage = (int)MathF.Round(Damage * RequireNonNegative(multiplier, nameof(multiplier)), MidpointRounding.AwayFromZero) };

    /// <summary>Returns a copy with flat damage added, for example from a weapon upgrade.</summary>
    public MeleeStats WithBonusDamage(int bonus)
    {
        if (bonus < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(bonus), bonus, "Bonus damage cannot be negative.");
        }

        return this with { Damage = Damage + bonus };
    }

    /// <summary>Returns a copy with the cooldown multiplied (for example, 0.8 = 20% faster attacks).</summary>
    public MeleeStats WithCooldownMultiplier(float multiplier) =>
        this with { Cooldown = Cooldown * RequireNonNegative(multiplier, nameof(multiplier)) };

    private static float RequireNonNegative(float value, string name)
    {
        if (float.IsNaN(value) || value < 0f)
        {
            throw new ArgumentOutOfRangeException(name, value, $"{name} cannot be negative.");
        }

        return value;
    }
}
