namespace Shift.Core;

/// <summary>
/// Tunable numbers for the player's ranged shot. Speed is in pixels per second and times are in seconds.
/// Like <see cref="MeleeStats"/>, the stats can't be changed after they're created; a modifier returns a copy.
/// A shot hits for less than a sword swing, so melee stays worth using up close. Shots have no cooldown
/// by default: every click fires (<see cref="Cooldown"/> is kept so a slower weapon can still set one).
/// </summary>
public sealed record RangedStats
{
    public const int DefaultDamage = 6;
    public const float DefaultSpeed = 700f;
    public const float DefaultLifetime = 0.8f;
    /// <summary>0.5 s before the game feel pass; removed so every click fires.</summary>
    public const float DefaultCooldown = 0f;

    private readonly int _damage = DefaultDamage;
    private readonly float _speed = DefaultSpeed;
    private readonly float _lifetime = DefaultLifetime;
    private readonly float _cooldown = DefaultCooldown;

    /// <summary>Damage the projectile deals to the one target it hits.</summary>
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

    /// <summary>How fast the projectile flies. Must be greater than 0.</summary>
    public float Speed
    {
        get => _speed;
        init => _speed = RequirePositive(value, nameof(Speed));
    }

    /// <summary>How long the projectile flies before it disappears. Must be greater than 0.</summary>
    public float Lifetime
    {
        get => _lifetime;
        init => _lifetime = RequirePositive(value, nameof(Lifetime));
    }

    /// <summary>Time from one shot until the next shot is allowed.</summary>
    public float Cooldown
    {
        get => _cooldown;
        init
        {
            if (float.IsNaN(value) || value < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(Cooldown), value, "Cooldown cannot be negative.");
            }

            _cooldown = value;
        }
    }

    /// <summary>The furthest a projectile can travel before its lifetime runs out, in pixels.</summary>
    public float Range => Speed * Lifetime;

    /// <summary>Returns a copy with flat damage added, for example from a ranged weapon upgrade.</summary>
    public RangedStats WithBonusDamage(int bonus)
    {
        if (bonus < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(bonus), bonus, "Bonus damage cannot be negative.");
        }

        return this with { Damage = Damage + bonus };
    }

    /// <summary>Returns a copy with damage multiplied (for example, 1.5 = 50% more), rounded to the nearest whole number (halves round up).</summary>
    public RangedStats WithDamageMultiplier(float multiplier)
    {
        if (float.IsNaN(multiplier) || multiplier < 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(multiplier), multiplier, "Multiplier cannot be negative.");
        }

        return this with { Damage = (int)MathF.Round(Damage * multiplier, MidpointRounding.AwayFromZero) };
    }

    private static float RequirePositive(float value, string name)
    {
        if (float.IsNaN(value) || value <= 0f)
        {
            throw new ArgumentOutOfRangeException(name, value, $"{name} must be greater than 0.");
        }

        return value;
    }
}

/// <summary>
/// The cooldown between ranged shots. The game calls <see cref="Update"/> every frame and
/// <see cref="TryFire"/> when the ranged button is pressed. This class has no Godot references.
/// </summary>
public sealed class RangedAttack
{
    public RangedAttack(RangedStats stats)
    {
        Stats = stats ?? throw new ArgumentNullException(nameof(stats));
    }

    /// <summary>The stats this attack uses.</summary>
    public RangedStats Stats { get; }

    /// <summary>Seconds until the next shot is allowed. 0 when ready.</summary>
    public float CooldownLeft { get; private set; }

    /// <summary>True when a shot may be fired.</summary>
    public bool IsReady => CooldownLeft <= 0f;

    /// <summary>Fires if the cooldown is over and starts the cooldown again. Returns true if a shot was fired.</summary>
    public bool TryFire()
    {
        if (!IsReady)
        {
            return false;
        }

        CooldownLeft = Stats.Cooldown;
        return true;
    }

    /// <summary>Moves the cooldown forward by <paramref name="delta"/> seconds.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="delta"/> is negative or NaN.</exception>
    public void Update(float delta)
    {
        if (float.IsNaN(delta) || delta < 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(delta), delta, "Delta cannot be negative.");
        }

        CooldownLeft = Math.Max(CooldownLeft - delta, 0f);
    }
}

/// <summary>
/// One projectile in flight: where it is, where it's going, how long it has left, and whether it has
/// already hit something. A projectile hits at most one target and is finished after a hit or when its
/// lifetime runs out. The game moves its node to <see cref="Position"/> each frame and frees it once
/// <see cref="IsFinished"/> is true. This class has no Godot references.
/// </summary>
public sealed class Projectile
{
    /// <summary>
    /// Starts a projectile at <paramref name="start"/> flying toward <paramref name="direction"/>
    /// (any length; it is normalized) with the speed, lifetime and damage from <paramref name="stats"/>.
    /// </summary>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="stats"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="direction"/> has no length or isn't a number.</exception>
    public Projectile(Offset2 start, Offset2 direction, RangedStats stats)
    {
        ArgumentNullException.ThrowIfNull(stats);

        float length = direction.Length;
        if (float.IsNaN(length) || float.IsInfinity(length) || length <= 0f)
        {
            throw new ArgumentException("Direction must have a length.", nameof(direction));
        }

        Position = start;
        Direction = direction * (1f / length);
        Speed = stats.Speed;
        Damage = stats.Damage;
        TimeLeft = stats.Lifetime;
    }

    /// <summary>Where the projectile is now, in pixels.</summary>
    public Offset2 Position { get; private set; }

    /// <summary>The direction of travel, length 1.</summary>
    public Offset2 Direction { get; }

    /// <summary>Speed in pixels per second.</summary>
    public float Speed { get; }

    /// <summary>Damage dealt to the target it hits.</summary>
    public int Damage { get; }

    /// <summary>Seconds of flight left.</summary>
    public float TimeLeft { get; private set; }

    /// <summary>True once the lifetime has run out.</summary>
    public bool IsExpired => TimeLeft <= 0f;

    /// <summary>True once the projectile has hit something (a target or a wall).</summary>
    public bool HasHit { get; private set; }

    /// <summary>True when the projectile should be removed: it hit something or its lifetime ran out.</summary>
    public bool IsFinished => HasHit || IsExpired;

    /// <summary>The flight angle in radians, for rotating the sprite (0 = right, +Y down like Godot).</summary>
    public float Angle => MathF.Atan2(Direction.Y, Direction.X);

    /// <summary>
    /// Moves the projectile forward by <paramref name="delta"/> seconds. A finished projectile doesn't move.
    /// The last step is cut short so it never flies further than its range.
    /// Returns how far it moved this step, so the game can move its node by the same amount.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="delta"/> is negative or NaN.</exception>
    public Offset2 Update(float delta)
    {
        if (float.IsNaN(delta) || delta < 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(delta), delta, "Delta cannot be negative.");
        }

        if (IsFinished)
        {
            return new Offset2(0f, 0f);
        }

        float flight = Math.Min(delta, TimeLeft);
        TimeLeft -= delta;
        Offset2 step = Direction * (Speed * flight);
        Position = new Offset2(Position.X + step.X, Position.Y + step.Y);
        return step;
    }

    /// <summary>
    /// Records a hit on a target. Returns true only for the first hit while the projectile is still flying;
    /// the caller deals <see cref="Damage"/> when it returns true. Either way the projectile is finished after this.
    /// </summary>
    public bool TryHit()
    {
        if (IsFinished)
        {
            return false;
        }

        HasHit = true;
        return true;
    }

    /// <summary>Stops the projectile against a wall without dealing damage.</summary>
    public void HitWall() => HasHit = true;
}

/// <summary>
/// The ranged weapons sold in the hub shop. Each tier's <see cref="UpgradeTier.Bonus"/> is extra
/// projectile damage added before the Combat skill bonus is applied, the same way <see cref="WeaponTiers"/> works for the sword.
/// </summary>
public static class RangedTiers
{
    /// <summary>Shop track id for ranged weapons.</summary>
    public const string TrackId = "ranged";

    /// <summary>Name of the ranged weapon the player starts with.</summary>
    public const string StartingWeapon = "Slingshot";

    /// <summary>Builds a fresh ranged weapon track at level 0.</summary>
    public static UpgradeTrack CreateTrack() => new(
        TrackId,
        StartingWeapon,
        new UpgradeTier("Hunting Bow", 3,
            new ItemCost(LootTables.Coin, 25),
            new ItemCost(ForagingSkill.Wood, 10)),
        new UpgradeTier("Copper Bow", 7,
            new ItemCost(LootTables.Coin, 60),
            new ItemCost(LootTables.CopperOre, 15),
            new ItemCost(ForagingSkill.Wood, 10)),
        new UpgradeTier("Rift Bow", 12,
            new ItemCost(LootTables.Coin, 140),
            new ItemCost(LootTables.RiftShard, 6),
            new ItemCost(LootTables.ShiftCrystal, 1)));
}
