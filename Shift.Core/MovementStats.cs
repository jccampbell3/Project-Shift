namespace Shift.Core;

/// <summary>
/// Tunable movement numbers for the player. Speeds are in pixels per second,
/// and gravity is in pixels per second squared.
/// The stats can't be changed after they're created. A modifier (such as a
/// speed upgrade) returns a new copy, so the base stats are never lost.
/// </summary>
public sealed record MovementStats
{
    /// <summary>300 before the game feel pass, raised 7%.</summary>
    public const float DefaultRunSpeed = 321f;
    public const float DefaultJumpForce = 450f;
    public const float DefaultGravity = 1200f;
    public const int DefaultAirJumps = 1;

    private readonly float _runSpeed = DefaultRunSpeed;
    private readonly float _jumpForce = DefaultJumpForce;
    private readonly float _gravity = DefaultGravity;
    private readonly int _airJumps = DefaultAirJumps;

    /// <summary>How fast the player runs left or right.</summary>
    public float RunSpeed
    {
        get => _runSpeed;
        init => _runSpeed = RequireNonNegative(value, nameof(RunSpeed));
    }

    /// <summary>The upward speed applied at the moment the player jumps.</summary>
    public float JumpForce
    {
        get => _jumpForce;
        init => _jumpForce = RequireNonNegative(value, nameof(JumpForce));
    }

    /// <summary>How quickly the player's downward speed increases while in the air.</summary>
    public float Gravity
    {
        get => _gravity;
        init => _gravity = RequireNonNegative(value, nameof(Gravity));
    }

    /// <summary>Extra jumps allowed in the air before landing. 1 gives a double jump.</summary>
    public int AirJumps
    {
        get => _airJumps;
        init => _airJumps = value >= 0
            ? value
            : throw new ArgumentOutOfRangeException(nameof(AirJumps), value, "Air jumps cannot be negative.");
    }

    /// <summary>Returns a copy with run speed multiplied (for example, 1.2 = 20% faster).</summary>
    public MovementStats WithRunSpeedMultiplier(float multiplier) =>
        this with { RunSpeed = RunSpeed * RequireNonNegative(multiplier, nameof(multiplier)) };

    /// <summary>Returns a copy with jump force multiplied.</summary>
    public MovementStats WithJumpForceMultiplier(float multiplier) =>
        this with { JumpForce = JumpForce * RequireNonNegative(multiplier, nameof(multiplier)) };

    /// <summary>Returns a copy with gravity multiplied.</summary>
    public MovementStats WithGravityMultiplier(float multiplier) =>
        this with { Gravity = Gravity * RequireNonNegative(multiplier, nameof(multiplier)) };

    private static float RequireNonNegative(float value, string name)
    {
        if (float.IsNaN(value) || value < 0f)
        {
            throw new ArgumentOutOfRangeException(name, value, $"{name} cannot be negative.");
        }

        return value;
    }
}
