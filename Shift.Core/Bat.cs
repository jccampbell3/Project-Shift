namespace Shift.Core;

/// <summary>
/// Tunable numbers for the Bat, a flying enemy that hovers and swoops at the player.
/// Speeds are in pixels per second, times in seconds, distances in pixels.
/// The stats can't be changed after they're created; use <c>with</c> to make a variant.
/// </summary>
public sealed record BatStats
{
    public const int DefaultMaxHealth = 25;
    public const int DefaultContactDamage = 8;
    public const int DefaultSwoopDamage = 14;
    public const int DefaultKillXp = 20;
    public const float DefaultHoverHeight = 140f;
    public const float DefaultHoverSpeed = 80f;
    public const float DefaultPatrolRange = 120f;
    public const float DefaultLeashRange = 300f;
    public const float DefaultAggroRange = 300f;
    public const float DefaultAggroAbove = 80f;
    public const float DefaultAggroBelow = 320f;
    public const float DefaultLoseRange = 420f;
    public const float DefaultSwoopRange = 240f;
    public const float DefaultWindupTime = 0.45f;
    public const float DefaultSwoopSpeed = 420f;
    public const float DefaultMaxSwoopTime = 1f;
    public const float DefaultReturnSpeed = 160f;
    public const float DefaultMaxReturnTime = 2.5f;
    public const float DefaultSwoopCooldown = 1.5f;
    public const float DefaultFirstSwoopDelay = 0.5f;

    private readonly int _maxHealth = DefaultMaxHealth;
    private readonly int _contactDamage = DefaultContactDamage;
    private readonly int _swoopDamage = DefaultSwoopDamage;
    private readonly int _killXp = DefaultKillXp;
    private readonly float _hoverHeight = DefaultHoverHeight;
    private readonly float _hoverSpeed = DefaultHoverSpeed;
    private readonly float _patrolRange = DefaultPatrolRange;
    private readonly float _leashRange = DefaultLeashRange;
    private readonly float _aggroRange = DefaultAggroRange;
    private readonly float _aggroAbove = DefaultAggroAbove;
    private readonly float _aggroBelow = DefaultAggroBelow;
    private readonly float _loseRange = DefaultLoseRange;
    private readonly float _swoopRange = DefaultSwoopRange;
    private readonly float _windupTime = DefaultWindupTime;
    private readonly float _swoopSpeed = DefaultSwoopSpeed;
    private readonly float _maxSwoopTime = DefaultMaxSwoopTime;
    private readonly float _returnSpeed = DefaultReturnSpeed;
    private readonly float _maxReturnTime = DefaultMaxReturnTime;
    private readonly float _swoopCooldown = DefaultSwoopCooldown;
    private readonly float _firstSwoopDelay = DefaultFirstSwoopDelay;

    /// <summary>Health the Bat starts with. Must be greater than 0.</summary>
    public int MaxHealth { get => _maxHealth; init => _maxHealth = value > 0 ? value : throw Bad(nameof(MaxHealth), value, "must be greater than 0"); }

    /// <summary>Damage dealt when the player touches the Bat outside a swoop.</summary>
    public int ContactDamage { get => _contactDamage; init => _contactDamage = value >= 0 ? value : throw Bad(nameof(ContactDamage), value, "cannot be negative"); }

    /// <summary>Damage dealt when the Bat hits the player during a swoop.</summary>
    public int SwoopDamage { get => _swoopDamage; init => _swoopDamage = value >= 0 ? value : throw Bad(nameof(SwoopDamage), value, "cannot be negative"); }

    /// <summary>Combat XP the player earns for defeating the Bat.</summary>
    public int KillXp { get => _killXp; init => _killXp = value >= 0 ? value : throw Bad(nameof(KillXp), value, "cannot be negative"); }

    /// <summary>How far above its ground marker the Bat starts and hovers, if the ceiling allows.</summary>
    public float HoverHeight { get => _hoverHeight; init => _hoverHeight = NotNegative(value, nameof(HoverHeight)); }

    /// <summary>Flying speed while hovering (drifting back and forth or following the player).</summary>
    public float HoverSpeed { get => _hoverSpeed; init => _hoverSpeed = NotNegative(value, nameof(HoverSpeed)); }

    /// <summary>How far either side of home the Bat drifts before the player is noticed.</summary>
    public float PatrolRange { get => _patrolRange; init => _patrolRange = Positive(value, nameof(PatrolRange)); }

    /// <summary>How far either side of home the Bat will follow the player.</summary>
    public float LeashRange { get => _leashRange; init => _leashRange = NotNegative(value, nameof(LeashRange)); }

    /// <summary>How close (sideways) the player must be before the Bat notices them.</summary>
    public float AggroRange { get => _aggroRange; init => _aggroRange = Positive(value, nameof(AggroRange)); }

    /// <summary>How far above the Bat the player can be and still be noticed.</summary>
    public float AggroAbove { get => _aggroAbove; init => _aggroAbove = NotNegative(value, nameof(AggroAbove)); }

    /// <summary>How far below the Bat the player can be and still be noticed.</summary>
    public float AggroBelow { get => _aggroBelow; init => _aggroBelow = Positive(value, nameof(AggroBelow)); }

    /// <summary>How far away (sideways) the player must get before the Bat gives up. Must be at least AggroRange.</summary>
    public float LoseRange { get => _loseRange; init => _loseRange = Positive(value, nameof(LoseRange)); }

    /// <summary>The Bat only starts a swoop when the player is within this distance (sideways).</summary>
    public float SwoopRange { get => _swoopRange; init => _swoopRange = Positive(value, nameof(SwoopRange)); }

    /// <summary>How long the Bat stops and glows before a swoop. The target is locked when it starts.</summary>
    public float WindupTime { get => _windupTime; init => _windupTime = NotNegative(value, nameof(WindupTime)); }

    /// <summary>How fast the swoop flies.</summary>
    public float SwoopSpeed { get => _swoopSpeed; init => _swoopSpeed = Positive(value, nameof(SwoopSpeed)); }

    /// <summary>The longest a swoop can last before the Bat gives up and flies back up.</summary>
    public float MaxSwoopTime { get => _maxSwoopTime; init => _maxSwoopTime = Positive(value, nameof(MaxSwoopTime)); }

    /// <summary>How fast the Bat climbs back to hover height after a swoop.</summary>
    public float ReturnSpeed { get => _returnSpeed; init => _returnSpeed = Positive(value, nameof(ReturnSpeed)); }

    /// <summary>The longest the climb back can last (for example under a low ceiling) before it hovers again.</summary>
    public float MaxReturnTime { get => _maxReturnTime; init => _maxReturnTime = Positive(value, nameof(MaxReturnTime)); }

    /// <summary>Time after getting back to hover height before the next wind-up may start.</summary>
    public float SwoopCooldown { get => _swoopCooldown; init => _swoopCooldown = NotNegative(value, nameof(SwoopCooldown)); }

    /// <summary>Wait after noticing the player before the first wind-up may start.</summary>
    public float FirstSwoopDelay { get => _firstSwoopDelay; init => _firstSwoopDelay = NotNegative(value, nameof(FirstSwoopDelay)); }

    private static float Positive(float value, string name) =>
        value > 0f && float.IsFinite(value) ? value : throw Bad(name, value, "must be greater than 0");

    private static float NotNegative(float value, string name) =>
        value >= 0f && float.IsFinite(value) ? value : throw Bad(name, value, "cannot be negative");

    private static ArgumentOutOfRangeException Bad(string name, object value, string rule) =>
        new(name, value, $"{name} {rule}.");
}

/// <summary>What the Bat is doing.</summary>
public enum BatState
{
    /// <summary>Flying at hover height: drifting around home, or following the player once noticed.</summary>
    Hovering,

    /// <summary>Stopped and glowing: the warning before a swoop. The target is already locked.</summary>
    WindingUp,

    /// <summary>Diving at the locked target. A hit now deals <see cref="BatStats.SwoopDamage"/>.</summary>
    Swooping,

    /// <summary>Climbing back to hover height after a swoop.</summary>
    Returning,
}

/// <summary>
/// The Bat's brain. Positions are relative to the Bat's home point (where it spawned, at hover height), with
/// +X right and +Y down, so hover height is Y = 0. It drifts back and forth around home until it notices the
/// player, then follows them sideways (within <see cref="BatStats.LeashRange"/> of home). When the cooldown is ready
/// and the player is close, it stops and glows, locking the player's position at the start of the glow, then
/// swoops at that point. The swoop ends when it arrives, after <see cref="BatStats.MaxSwoopTime"/>, or when the game
/// calls <see cref="StopSwoop"/> (wall or floor); then it climbs back to hover height. No Godot references.
/// </summary>
public sealed class BatBrain
{
    private const float ArriveDistance = 10f;
    private const float HeightTolerance = 6f;
    private const float FollowDeadZone = 4f;

    private float _timeLeft;

    public BatBrain(BatStats? stats = null, int startDirection = 1)
    {
        Stats = stats ?? new BatStats();
        if (Stats.LoseRange < Stats.AggroRange)
        {
            throw new ArgumentException("LoseRange must be at least AggroRange.", nameof(stats));
        }

        if (startDirection is not (1 or -1))
        {
            throw new ArgumentOutOfRangeException(nameof(startDirection), startDirection, "Direction must be 1 or -1.");
        }

        PatrolDirection = startDirection;
        Facing = startDirection;
    }

    /// <summary>The Bat numbers.</summary>
    public BatStats Stats { get; }

    /// <summary>What the Bat is doing now.</summary>
    public BatState State { get; private set; } = BatState.Hovering;

    /// <summary>True once the player has been noticed (until they get away).</summary>
    public bool HasNoticed { get; private set; }

    /// <summary>True while the player is noticed or a swoop is under way, so the game treats the Bat as aggressive.</summary>
    public bool IsAggro => HasNoticed || State != BatState.Hovering;

    /// <summary>The way the Bat drifts while it hasn't noticed the player: 1 right, -1 left.</summary>
    public int PatrolDirection { get; private set; }

    /// <summary>The way the Bat faces: toward the player once noticed, else the way it drifts.</summary>
    public int Facing { get; private set; }

    /// <summary>The locked swoop target, relative to home. Set when a wind-up starts.</summary>
    public Offset2 SwoopTarget { get; private set; }

    /// <summary>Seconds until the next wind-up may start.</summary>
    public float CooldownLeft { get; private set; }

    /// <summary>True during the swoop, when touching the player deals <see cref="BatStats.SwoopDamage"/>.</summary>
    public bool IsSwooping => State == BatState.Swooping;

    /// <summary>Damage touching the player deals right now.</summary>
    public int CurrentDamage => IsSwooping ? Stats.SwoopDamage : Stats.ContactDamage;

    /// <summary>Fires when a wind-up starts, so the game can make the Bat glow.</summary>
    public event Action? WindupStarted;

    /// <summary>Fires when the swoop starts.</summary>
    public event Action? SwoopStarted;

    /// <summary>True when the player at <paramref name="toPlayer"/> (player minus Bat) is close enough to notice.</summary>
    public bool CanNotice(Offset2 toPlayer) =>
        MathF.Abs(toPlayer.X) <= Stats.AggroRange && toPlayer.Y >= -Stats.AggroAbove && toPlayer.Y <= Stats.AggroBelow;

    /// <summary>
    /// Moves the brain forward by <paramref name="delta"/> seconds. <paramref name="player"/> and <paramref name="bat"/>
    /// are positions relative to home; <paramref name="hasTarget"/> is false when there is no live player.
    /// </summary>
    public BatState Update(float delta, bool hasTarget, Offset2 player, Offset2 bat)
    {
        if (float.IsNaN(delta) || delta < 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(delta), delta, "Delta cannot be negative.");
        }

        CooldownLeft = Math.Max(CooldownLeft - delta, 0f);
        var toPlayer = new Offset2(player.X - bat.X, player.Y - bat.Y);
        UpdateNotice(hasTarget, toPlayer);

        switch (State)
        {
            case BatState.Hovering:
                if (!HasNoticed)
                {
                    // Turn at the ends of the patrol range, only when heading outward.
                    if (bat.X * PatrolDirection >= Stats.PatrolRange)
                    {
                        PatrolDirection = -PatrolDirection;
                    }

                    Facing = PatrolDirection;
                    break;
                }

                FaceToward(toPlayer.X);
                if (CooldownLeft <= 0f && MathF.Abs(toPlayer.X) <= Stats.SwoopRange && toPlayer.Y > -Stats.AggroAbove)
                {
                    State = BatState.WindingUp;
                    _timeLeft = Stats.WindupTime;
                    SwoopTarget = player;
                    WindupStarted?.Invoke();
                }

                break;

            case BatState.WindingUp:
                if (Tick(delta))
                {
                    State = BatState.Swooping;
                    _timeLeft = Stats.MaxSwoopTime;
                    SwoopStarted?.Invoke();
                }

                break;

            case BatState.Swooping:
                bool arrived = Distance(bat, SwoopTarget) <= ArriveDistance;
                if (Tick(delta) || arrived)
                {
                    StartReturn();
                }

                break;

            case BatState.Returning:
                if (Tick(delta) || MathF.Abs(bat.Y) <= HeightTolerance)
                {
                    State = BatState.Hovering;
                    _timeLeft = 0f;
                    CooldownLeft = Stats.SwoopCooldown;
                }

                break;
        }

        return State;
    }

    /// <summary>The velocity the Bat wants this frame, from its position and the player's (both relative to home).</summary>
    public Offset2 Velocity(Offset2 player, Offset2 bat)
    {
        switch (State)
        {
            case BatState.Hovering:
            {
                float vy = HoldHeight(bat.Y);
                if (!HasNoticed)
                {
                    return new Offset2(PatrolDirection * Stats.HoverSpeed, vy);
                }

                float wantX = Math.Clamp(player.X, -Stats.LeashRange, Stats.LeashRange);
                float gap = wantX - bat.X;
                float vx = MathF.Abs(gap) > FollowDeadZone ? MathF.Sign(gap) * Stats.HoverSpeed : 0f;
                return new Offset2(vx, vy);
            }

            case BatState.Swooping:
            {
                var toTarget = new Offset2(SwoopTarget.X - bat.X, SwoopTarget.Y - bat.Y);
                float length = toTarget.Length;
                return length <= 0.001f ? new Offset2(0f, 0f) : toTarget * (Stats.SwoopSpeed / length);
            }

            case BatState.Returning:
                return new Offset2(0f, bat.Y > 0f ? -Stats.ReturnSpeed : Stats.ReturnSpeed);

            default:
                return new Offset2(0f, 0f);
        }
    }

    /// <summary>
    /// Call when the Bat hits a wall, floor or ceiling. A swoop ends and the Bat climbs back; while hovering it
    /// turns around instead.
    /// </summary>
    public void Blocked()
    {
        if (State == BatState.Swooping)
        {
            StartReturn();
        }
        else if (State == BatState.Hovering && !HasNoticed)
        {
            PatrolDirection = -PatrolDirection;
            Facing = PatrolDirection;
        }
    }

    /// <summary>Ends a swoop early and starts the climb back to hover height.</summary>
    public void StopSwoop()
    {
        if (State == BatState.Swooping)
        {
            StartReturn();
        }
    }

    private void StartReturn()
    {
        State = BatState.Returning;
        _timeLeft = Stats.MaxReturnTime;
    }

    private void UpdateNotice(bool hasTarget, Offset2 toPlayer)
    {
        if (!hasTarget)
        {
            HasNoticed = false;
            if (State == BatState.WindingUp)
            {
                StartReturn();
            }

            return;
        }

        if (!HasNoticed && CanNotice(toPlayer))
        {
            HasNoticed = true;
            CooldownLeft = Math.Max(CooldownLeft, Stats.FirstSwoopDelay);
        }
        else if (HasNoticed && (MathF.Abs(toPlayer.X) > Stats.LoseRange || toPlayer.Y < -Stats.AggroAbove - Stats.HoverHeight || toPlayer.Y > Stats.AggroBelow + Stats.HoverHeight))
        {
            HasNoticed = false;
        }
    }

    // Eases back to hover height (Y = 0) while hovering, never faster than the hover speed.
    private float HoldHeight(float y) => Math.Clamp(-y * 4f, -Stats.HoverSpeed, Stats.HoverSpeed);

    private void FaceToward(float dx)
    {
        if (MathF.Abs(dx) > 2f)
        {
            Facing = dx > 0f ? 1 : -1;
        }
    }

    private bool Tick(float delta)
    {
        _timeLeft = Math.Max(_timeLeft - delta, 0f);
        return _timeLeft <= 0f;
    }

    private static float Distance(Offset2 a, Offset2 b) => new Offset2(a.X - b.X, a.Y - b.Y).Length;
}

/// <summary>Where a Bat starts: lifted above a ground enemy marker, but never into the ceiling.</summary>
public static class BatSpawn
{
    /// <summary>Space kept between the Bat and the ceiling, in pixels.</summary>
    public const float DefaultHeadroom = 24f;

    /// <summary>
    /// How far above the marker to put the Bat. <paramref name="ceilingDistance"/> is how far up the first ceiling is
    /// (<see cref="float.PositiveInfinity"/> if none). The answer is <paramref name="hoverHeight"/>, or less under a
    /// low ceiling (keeping <paramref name="headroom"/>), and never below 0.
    /// </summary>
    public static float Lift(float ceilingDistance, float hoverHeight, float headroom = DefaultHeadroom)
    {
        if (float.IsNaN(ceilingDistance) || ceilingDistance < 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(ceilingDistance), ceilingDistance, "Cannot be negative.");
        }

        if (!float.IsFinite(hoverHeight) || hoverHeight < 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(hoverHeight), hoverHeight, "Cannot be negative.");
        }

        if (!float.IsFinite(headroom) || headroom < 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(headroom), headroom, "Cannot be negative.");
        }

        return MathF.Max(0f, MathF.Min(hoverHeight, ceilingDistance - headroom));
    }
}
