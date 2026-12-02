namespace Shift.Core;

/// <summary>
/// Tunable numbers for the Spitter, a ranged enemy that keeps its distance and lobs arcing shots.
/// Speeds are in pixels per second, times in seconds, distances in pixels (sideways unless noted).
/// The stats can't be changed after they're created; use <c>with</c> to make a variant.
/// </summary>
public sealed record SpitterStats
{
    public const int DefaultMaxHealth = 40;
    public const int DefaultContactDamage = 8;
    public const float DefaultPatrolSpeed = 55f;
    public const int DefaultKillXp = 25;
    public const float DefaultAggroRange = 340f;
    public const float DefaultAggroHeight = 200f;
    public const float DefaultLoseRange = 460f;
    public const float DefaultTooCloseRange = 160f;
    public const float DefaultFireRange = 300f;
    public const float DefaultRetreatSpeed = 90f;
    public const float DefaultFirstShotDelay = 0.6f;
    public const float DefaultWindupTime = 0.35f;
    public const float DefaultFireCooldown = 1.8f;
    public const int DefaultShotDamage = 12;
    public const float DefaultShotSpeed = 320f;
    public const float DefaultShotGravity = 900f;
    public const float DefaultShotLifetime = 3f;

    private readonly int _maxHealth = DefaultMaxHealth;
    private readonly int _contactDamage = DefaultContactDamage;
    private readonly float _patrolSpeed = DefaultPatrolSpeed;
    private readonly int _killXp = DefaultKillXp;
    private readonly float _aggroRange = DefaultAggroRange;
    private readonly float _aggroHeight = DefaultAggroHeight;
    private readonly float _loseRange = DefaultLoseRange;
    private readonly float _tooCloseRange = DefaultTooCloseRange;
    private readonly float _fireRange = DefaultFireRange;
    private readonly float _retreatSpeed = DefaultRetreatSpeed;
    private readonly float _firstShotDelay = DefaultFirstShotDelay;
    private readonly float _windupTime = DefaultWindupTime;
    private readonly float _fireCooldown = DefaultFireCooldown;
    private readonly int _shotDamage = DefaultShotDamage;
    private readonly float _shotSpeed = DefaultShotSpeed;
    private readonly float _shotGravity = DefaultShotGravity;
    private readonly float _shotLifetime = DefaultShotLifetime;

    /// <summary>Health the Spitter starts with. Must be greater than 0.</summary>
    public int MaxHealth { get => _maxHealth; init => _maxHealth = value > 0 ? value : throw Bad(nameof(MaxHealth), value, "must be greater than 0"); }

    /// <summary>Damage dealt to the player when they touch the Spitter.</summary>
    public int ContactDamage { get => _contactDamage; init => _contactDamage = value >= 0 ? value : throw Bad(nameof(ContactDamage), value, "cannot be negative"); }

    /// <summary>Walking speed while patrolling, and while stepping closer to get in range.</summary>
    public float PatrolSpeed { get => _patrolSpeed; init => _patrolSpeed = NotNegative(value, nameof(PatrolSpeed)); }

    /// <summary>Combat XP the player earns for defeating the Spitter.</summary>
    public int KillXp { get => _killXp; init => _killXp = value >= 0 ? value : throw Bad(nameof(KillXp), value, "cannot be negative"); }

    /// <summary>How close (sideways) the player must be before the Spitter notices them.</summary>
    public float AggroRange { get => _aggroRange; init => _aggroRange = Positive(value, nameof(AggroRange)); }

    /// <summary>How far above or below the player can be and still be noticed (and shot at).</summary>
    public float AggroHeight { get => _aggroHeight; init => _aggroHeight = Positive(value, nameof(AggroHeight)); }

    /// <summary>How far away the player must get before the Spitter gives up. Must be at least AggroRange.</summary>
    public float LoseRange { get => _loseRange; init => _loseRange = Positive(value, nameof(LoseRange)); }

    /// <summary>Closer than this and the Spitter backs away between shots.</summary>
    public float TooCloseRange { get => _tooCloseRange; init => _tooCloseRange = NotNegative(value, nameof(TooCloseRange)); }

    /// <summary>The Spitter only fires when the player is within this range; further away it steps closer.</summary>
    public float FireRange { get => _fireRange; init => _fireRange = Positive(value, nameof(FireRange)); }

    /// <summary>How fast the Spitter backs away.</summary>
    public float RetreatSpeed { get => _retreatSpeed; init => _retreatSpeed = NotNegative(value, nameof(RetreatSpeed)); }

    /// <summary>Wait after noticing the player before the first shot can start, so it doesn't fire instantly.</summary>
    public float FirstShotDelay { get => _firstShotDelay; init => _firstShotDelay = NotNegative(value, nameof(FirstShotDelay)); }

    /// <summary>How long the Spitter stands still and glows before a shot. It is the player's warning.</summary>
    public float WindupTime { get => _windupTime; init => _windupTime = NotNegative(value, nameof(WindupTime)); }

    /// <summary>Time from one shot until the next wind-up may start.</summary>
    public float FireCooldown { get => _fireCooldown; init => _fireCooldown = NotNegative(value, nameof(FireCooldown)); }

    /// <summary>Damage one shot deals to the player.</summary>
    public int ShotDamage { get => _shotDamage; init => _shotDamage = value >= 0 ? value : throw Bad(nameof(ShotDamage), value, "cannot be negative"); }

    /// <summary>The shot's sideways speed. The upward speed is worked out so the shot lands on the target.</summary>
    public float ShotSpeed { get => _shotSpeed; init => _shotSpeed = Positive(value, nameof(ShotSpeed)); }

    /// <summary>How hard gravity pulls the shot down, in pixels per second squared.</summary>
    public float ShotGravity { get => _shotGravity; init => _shotGravity = NotNegative(value, nameof(ShotGravity)); }

    /// <summary>How long a shot flies before it disappears.</summary>
    public float ShotLifetime { get => _shotLifetime; init => _shotLifetime = Positive(value, nameof(ShotLifetime)); }

    private static float Positive(float value, string name) =>
        value > 0f && float.IsFinite(value) ? value : throw Bad(name, value, "must be greater than 0");

    private static float NotNegative(float value, string name) =>
        value >= 0f && float.IsFinite(value) ? value : throw Bad(name, value, "cannot be negative");

    private static ArgumentOutOfRangeException Bad(string name, object value, string rule) =>
        new(name, value, $"{name} {rule}.");
}

/// <summary>What the Spitter is doing.</summary>
public enum SpitterState
{
    /// <summary>Walking back and forth; the player hasn't been noticed.</summary>
    Patrolling,

    /// <summary>The player is noticed: the Spitter backs away, steps closer or holds still between shots.</summary>
    Engaged,

    /// <summary>Standing still and glowing: the warning before a shot.</summary>
    WindingUp,
}

/// <summary>
/// The Spitter's brain. It patrols until the player comes within <see cref="SpitterStats.AggroRange"/>, then keeps
/// its distance: it backs away when the player is closer than <see cref="SpitterStats.TooCloseRange"/>, steps closer
/// when they are past <see cref="SpitterStats.FireRange"/>, and otherwise holds still. Whenever the cooldown is ready and
/// the player is in range it winds up and fires at where the player is at the end of the wind-up.
/// It fires even when the player is too close, so pinning it against a wall doesn't make it harmless.
/// The game passes the player's offset each frame; walls and ledges are the game's job. No Godot references.
/// </summary>
public sealed class SpitterBrain
{
    private float _timeLeft;

    public SpitterBrain(SpitterStats? stats = null)
    {
        Stats = stats ?? new SpitterStats();
        if (Stats.LoseRange < Stats.AggroRange)
        {
            throw new ArgumentException("LoseRange must be at least AggroRange.", nameof(stats));
        }

        if (Stats.TooCloseRange >= Stats.FireRange)
        {
            throw new ArgumentException("TooCloseRange must be less than FireRange, or the Spitter could never settle.", nameof(stats));
        }
    }

    /// <summary>The Spitter numbers.</summary>
    public SpitterStats Stats { get; }

    /// <summary>What the Spitter is doing now.</summary>
    public SpitterState State { get; private set; } = SpitterState.Patrolling;

    /// <summary>The way the Spitter faces while it is after the player: 1 right, -1 left. It always faces the player.</summary>
    public int Facing { get; private set; } = 1;

    /// <summary>Seconds until the next wind-up may start.</summary>
    public float CooldownLeft { get; private set; }

    /// <summary>Seconds left in the wind-up. 0 in the other states.</summary>
    public float WindupLeft => State == SpitterState.WindingUp ? _timeLeft : 0f;

    /// <summary>True while the player is noticed, so the patrol should be ignored.</summary>
    public bool IsAggro => State != SpitterState.Patrolling;

    /// <summary>Fires when a wind-up starts, so the game can make the Spitter glow.</summary>
    public event Action? WindupStarted;

    /// <summary>Fires when the Spitter shoots, with the player's offset to aim at.</summary>
    public event Action<Offset2>? Fired;

    /// <summary>True when the player at this offset is close enough to notice.</summary>
    public bool CanNotice(float dx, float dy) =>
        MathF.Abs(dx) <= Stats.AggroRange && MathF.Abs(dy) <= Stats.AggroHeight;

    /// <summary>True when the player at this offset can be shot at.</summary>
    public bool InFireRange(float dx, float dy) =>
        MathF.Abs(dx) <= Stats.FireRange && MathF.Abs(dy) <= Stats.AggroHeight;

    /// <summary>
    /// Moves the brain forward by <paramref name="delta"/> seconds. <paramref name="hasTarget"/> is false when
    /// there is no live player; <paramref name="dx"/> and <paramref name="dy"/> are the player's position minus the
    /// Spitter's (+X right, +Y down). Returns the new state.
    /// </summary>
    public SpitterState Update(float delta, bool hasTarget, float dx, float dy)
    {
        if (float.IsNaN(delta) || delta < 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(delta), delta, "Delta cannot be negative.");
        }

        CooldownLeft = Math.Max(CooldownLeft - delta, 0f);

        switch (State)
        {
            case SpitterState.Patrolling:
                if (hasTarget && CanNotice(dx, dy))
                {
                    State = SpitterState.Engaged;
                    CooldownLeft = Stats.FirstShotDelay;
                    FaceToward(dx);
                }

                break;

            case SpitterState.Engaged:
                if (!hasTarget || LostTarget(dx, dy))
                {
                    State = SpitterState.Patrolling;
                    break;
                }

                FaceToward(dx);
                if (CooldownLeft <= 0f && InFireRange(dx, dy))
                {
                    State = SpitterState.WindingUp;
                    _timeLeft = Stats.WindupTime;
                    WindupStarted?.Invoke();
                    if (_timeLeft <= 0f)
                    {
                        Fire(dx, dy);
                    }
                }

                break;

            case SpitterState.WindingUp:
                if (hasTarget)
                {
                    FaceToward(dx);
                }

                _timeLeft = Math.Max(_timeLeft - delta, 0f);
                if (_timeLeft <= 0f)
                {
                    if (hasTarget)
                    {
                        Fire(dx, dy);
                    }
                    else
                    {
                        State = SpitterState.Patrolling;
                    }
                }

                break;
        }

        return State;
    }

    /// <summary>
    /// The horizontal speed the Spitter wants this frame. <paramref name="patrolDirection"/> is used while patrolling.
    /// <paramref name="dx"/> is the player's sideways offset.
    /// </summary>
    public float VelocityX(int patrolDirection, float dx) => State switch
    {
        SpitterState.Patrolling => patrolDirection * Stats.PatrolSpeed,
        SpitterState.Engaged when MathF.Abs(dx) < Stats.TooCloseRange => -Facing * Stats.RetreatSpeed,
        SpitterState.Engaged when MathF.Abs(dx) > Stats.FireRange => Facing * Stats.PatrolSpeed,
        _ => 0f,
    };

    /// <summary>Forgets the player and goes back to patrolling.</summary>
    public void Reset()
    {
        State = SpitterState.Patrolling;
        _timeLeft = 0f;
        CooldownLeft = 0f;
    }

    private void Fire(float dx, float dy)
    {
        State = SpitterState.Engaged;
        _timeLeft = 0f;
        CooldownLeft = Stats.FireCooldown;
        Fired?.Invoke(new Offset2(dx, dy));
    }

    private bool LostTarget(float dx, float dy) =>
        MathF.Abs(dx) > Stats.LoseRange || MathF.Abs(dy) > Stats.AggroHeight;

    private void FaceToward(float dx)
    {
        if (MathF.Abs(dx) > 2f)
        {
            Facing = dx > 0f ? 1 : -1;
        }
    }
}

/// <summary>
/// An enemy shot that flies in an arc: it starts with a velocity and gravity pulls it down. It hurts the player
/// once and is finished after a hit, a wall, or when its lifetime runs out. The game moves its node by the step
/// <see cref="Update"/> returns. This class has no Godot references.
/// </summary>
public sealed class ArcShot
{
    /// <summary>The shortest flight time <see cref="AimVelocity"/> plans for, so a shot at a very close target still arcs.</summary>
    public const float MinFlightTime = 0.35f;

    /// <summary>Starts a shot at <paramref name="start"/> with <paramref name="velocity"/> (pixels per second).</summary>
    public ArcShot(Offset2 start, Offset2 velocity, float gravity, int damage, float lifetime)
    {
        if (!float.IsFinite(velocity.X) || !float.IsFinite(velocity.Y))
        {
            throw new ArgumentException("Velocity must be a number.", nameof(velocity));
        }

        if (!float.IsFinite(gravity) || gravity < 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(gravity), gravity, "Gravity cannot be negative.");
        }

        if (damage < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(damage), damage, "Damage cannot be negative.");
        }

        if (!float.IsFinite(lifetime) || lifetime <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(lifetime), lifetime, "Lifetime must be greater than 0.");
        }

        Position = start;
        Velocity = velocity;
        Gravity = gravity;
        Damage = damage;
        TimeLeft = lifetime;
    }

    /// <summary>Makes a shot from the Spitter's numbers, aimed to land on a target <paramref name="toTarget"/> away.</summary>
    public static ArcShot Aimed(Offset2 start, Offset2 toTarget, SpitterStats stats)
    {
        ArgumentNullException.ThrowIfNull(stats);
        Offset2 velocity = AimVelocity(toTarget, stats.ShotSpeed, stats.ShotGravity);
        return new ArcShot(start, velocity, stats.ShotGravity, stats.ShotDamage, stats.ShotLifetime);
    }

    /// <summary>
    /// The launch velocity that makes a shot pulled down by <paramref name="gravity"/> pass through the point
    /// <paramref name="toTarget"/> away. The sideways speed is <paramref name="horizontalSpeed"/>, except that the
    /// flight takes at least <see cref="MinFlightTime"/>, so close targets get a slower, higher lob.
    /// </summary>
    public static Offset2 AimVelocity(Offset2 toTarget, float horizontalSpeed, float gravity)
    {
        if (!float.IsFinite(horizontalSpeed) || horizontalSpeed <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(horizontalSpeed), horizontalSpeed, "Speed must be greater than 0.");
        }

        if (!float.IsFinite(gravity) || gravity < 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(gravity), gravity, "Gravity cannot be negative.");
        }

        float time = MathF.Max(MathF.Abs(toTarget.X) / horizontalSpeed, MinFlightTime);
        float vx = toTarget.X / time;
        float vy = (toTarget.Y - (0.5f * gravity * time * time)) / time;
        return new Offset2(vx, vy);
    }

    /// <summary>Where the shot is now, in pixels.</summary>
    public Offset2 Position { get; private set; }

    /// <summary>The current velocity, in pixels per second (+Y down).</summary>
    public Offset2 Velocity { get; private set; }

    /// <summary>The downward pull, in pixels per second squared.</summary>
    public float Gravity { get; }

    /// <summary>Damage dealt to the player it hits.</summary>
    public int Damage { get; }

    /// <summary>Seconds of flight left.</summary>
    public float TimeLeft { get; private set; }

    /// <summary>True once the lifetime has run out.</summary>
    public bool IsExpired => TimeLeft <= 0f;

    /// <summary>True once the shot has hit the player or a wall.</summary>
    public bool HasHit { get; private set; }

    /// <summary>True when the shot should be removed.</summary>
    public bool IsFinished => HasHit || IsExpired;

    /// <summary>The flight angle in radians, for rotating the sprite (0 = right, +Y down).</summary>
    public float Angle => MathF.Atan2(Velocity.Y, Velocity.X);

    /// <summary>
    /// Moves the shot forward by <paramref name="delta"/> seconds (cut short at the end of its lifetime) and
    /// returns how far it moved. A finished shot doesn't move.
    /// </summary>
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

        // Exact for constant gravity, so the path doesn't depend on the frame rate.
        var step = new Offset2(
            Velocity.X * flight,
            (Velocity.Y * flight) + (0.5f * Gravity * flight * flight));
        Position = new Offset2(Position.X + step.X, Position.Y + step.Y);
        Velocity = new Offset2(Velocity.X, Velocity.Y + (Gravity * flight));
        return step;
    }

    /// <summary>
    /// Records a hit on the player. Returns true only for the first hit while still flying; the caller deals
    /// <see cref="Damage"/> when it returns true. The shot is finished afterwards.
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

    /// <summary>Stops the shot against a wall without dealing damage.</summary>
    public void HitWall() => HasHit = true;
}
