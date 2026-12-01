namespace Shift.Core;

/// <summary>A direction or offset in pixels. +X is right and +Y is down, the same as Godot 2D.</summary>
public readonly record struct Offset2(float X, float Y)
{
    /// <summary>The length of the offset.</summary>
    public float Length => MathF.Sqrt((X * X) + (Y * Y));

    public static Offset2 operator *(Offset2 value, float scale) => new(value.X * scale, value.Y * scale);
}

/// <summary>Tunable numbers for the dash. Distance is in pixels, times are in seconds.</summary>
public sealed record DashStats
{
    public const float DefaultDistance = 160f;
    /// <summary>0.8 s before the game feel pass.</summary>
    public const float DefaultCooldown = 0.3f;
    public const int DefaultAirDashes = 1;
    public const float DefaultInvulnerableTime = 0.25f;

    private readonly float _distance = DefaultDistance;
    private readonly float _cooldown = DefaultCooldown;
    private readonly int _airDashes = DefaultAirDashes;
    private readonly float _invulnerableTime = DefaultInvulnerableTime;

    /// <summary>How far one dash moves the player, unless a wall is in the way.</summary>
    public float Distance
    {
        get => _distance;
        init => _distance = value > 0f && !float.IsNaN(value)
            ? value
            : throw new ArgumentOutOfRangeException(nameof(Distance), value, "Dash distance must be greater than 0.");
    }

    /// <summary>How long after a dash before the next one is allowed.</summary>
    public float Cooldown
    {
        get => _cooldown;
        init => _cooldown = value >= 0f && !float.IsNaN(value)
            ? value
            : throw new ArgumentOutOfRangeException(nameof(Cooldown), value, "Dash cooldown cannot be negative.");
    }

    /// <summary>How long the player ignores hits after starting a dash. The dash itself is instant, so this covers the blink.</summary>
    public float InvulnerableTime
    {
        get => _invulnerableTime;
        init => _invulnerableTime = value >= 0f && !float.IsNaN(value)
            ? value
            : throw new ArgumentOutOfRangeException(nameof(InvulnerableTime), value, "Invulnerable time cannot be negative.");
    }

    /// <summary>How many dashes are allowed in the air before the player lands or grabs a climbable wall.</summary>
    public int AirDashes
    {
        get => _airDashes;
        init => _airDashes = value >= 0
            ? value
            : throw new ArgumentOutOfRangeException(nameof(AirDashes), value, "Air dashes cannot be negative.");
    }
}

/// <summary>Why <see cref="Dash.TryStart"/> did or didn't dash.</summary>
public enum DashResult
{
    /// <summary>The dash happened. <see cref="Dash.LastOffset"/> says where to move.</summary>
    Dashed,

    /// <summary>The last dash was too recent.</summary>
    OnCooldown,

    /// <summary>The player is in the air and has used up their air dashes.</summary>
    NoAirDashes,
}

/// <summary>
/// The dash: a short, instant teleport toward the direction keys being held (A/D/W/S, diagonals too).
/// With no direction held it dashes the way the player is facing. It has a cooldown, and only
/// <see cref="DashStats.AirDashes"/> dashes are allowed between landings, so it can't be chained to fly.
/// This class only decides whether a dash may happen and how far it goes; the game moves the body and
/// stops it at walls. It has no Godot references.
/// </summary>
public sealed class Dash
{
    private int _airDashesUsed;

    public Dash(DashStats? stats = null)
    {
        Stats = stats ?? new DashStats();
    }

    /// <summary>The dash numbers.</summary>
    public DashStats Stats { get; }

    /// <summary>Seconds until the next dash is allowed. 0 means ready.</summary>
    public float CooldownLeft { get; private set; }

    /// <summary>True when the cooldown is over. A dash in the air also needs an air dash left.</summary>
    public bool IsReady => CooldownLeft <= 0f;

    /// <summary>Seconds of dash invulnerability left. 0 when hits can land.</summary>
    public float InvulnerableLeft { get; private set; }

    /// <summary>True for <see cref="DashStats.InvulnerableTime"/> seconds after each dash. Hits are ignored then.</summary>
    public bool IsInvulnerable => InvulnerableLeft > 0f;

    private float _cooldownMultiplier = 1f;

    /// <summary>
    /// Scales the cooldown each dash starts, for example 0.75 with the crafted Rift Boots. 1 by default.
    /// </summary>
    public float CooldownMultiplier
    {
        get => _cooldownMultiplier;
        set => _cooldownMultiplier = value >= 0f && float.IsFinite(value)
            ? value
            : throw new ArgumentOutOfRangeException(nameof(CooldownMultiplier), value, "The cooldown multiplier cannot be negative.");
    }

    /// <summary>Air dashes left before the player has to land.</summary>
    public int AirDashesLeft => Math.Max(Stats.AirDashes - _airDashesUsed, 0);

    /// <summary>The full offset of the last dash that happened, before walls are taken into account.</summary>
    public Offset2 LastOffset { get; private set; }

    /// <summary>Fires after every dash.</summary>
    public event Action? Dashed;

    /// <summary>
    /// Works out the dash direction from the held keys. Each input is -1, 0 or +1 (or anything in between
    /// for a gamepad). Diagonals are scaled so the dash is the same length in every direction.
    /// With nothing held, the dash goes the way the player faces (<paramref name="facing"/> is -1 or +1).
    /// </summary>
    public static Offset2 DirectionFrom(float inputX, float inputY, int facing)
    {
        var raw = new Offset2(Clamp(inputX), Clamp(inputY));
        float length = raw.Length;
        if (length < 0.01f)
        {
            return new Offset2(facing < 0 ? -1f : 1f, 0f);
        }

        return raw * (1f / length);
    }

    /// <summary>
    /// Tries to dash. <paramref name="onGround"/> is true while standing on the floor or holding a climbable wall,
    /// since neither uses up an air dash. Returns why it did or didn't dash.
    /// </summary>
    public DashResult TryStart(float inputX, float inputY, int facing, bool onGround)
    {
        if (!IsReady)
        {
            return DashResult.OnCooldown;
        }

        if (!onGround)
        {
            if (AirDashesLeft <= 0)
            {
                return DashResult.NoAirDashes;
            }

            _airDashesUsed++;
        }

        LastOffset = DirectionFrom(inputX, inputY, facing) * Stats.Distance;
        CooldownLeft = Stats.Cooldown * CooldownMultiplier;
        InvulnerableLeft = Stats.InvulnerableTime;
        Dashed?.Invoke();
        return DashResult.Dashed;
    }

    /// <summary>Counts down the cooldown and the invulnerable window.</summary>
    public void Update(float delta)
    {
        if (delta > 0f)
        {
            CooldownLeft = Math.Max(CooldownLeft - delta, 0f);
            InvulnerableLeft = Math.Max(InvulnerableLeft - delta, 0f);
        }
    }

    /// <summary>Call when the player lands or grabs a climbable wall. It gives the air dashes back.</summary>
    public void Refill() => _airDashesUsed = 0;

    private static float Clamp(float value) => float.IsNaN(value) ? 0f : Math.Clamp(value, -1f, 1f);
}
