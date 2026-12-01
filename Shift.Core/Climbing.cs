namespace Shift.Core;

/// <summary>Tunable numbers for climbing. Speeds are in pixels per second.</summary>
public sealed record ClimbStats
{
    /// <summary>170 before the game feel pass, raised 7%.</summary>
    public const float DefaultClimbSpeed = 182f;

    /// <summary>120 before the game feel pass, raised 7%.</summary>
    public const float DefaultSideSpeed = 128f;
    public const float DefaultTopHop = 260f;

    private readonly float _climbSpeed = DefaultClimbSpeed;
    private readonly float _sideSpeed = DefaultSideSpeed;
    private readonly float _topHop = DefaultTopHop;

    /// <summary>How fast the player moves up or down a climbable wall.</summary>
    public float ClimbSpeed
    {
        get => _climbSpeed;
        init => _climbSpeed = RequireNonNegative(value, nameof(ClimbSpeed));
    }

    /// <summary>How fast the player moves sideways while holding the wall.</summary>
    public float SideSpeed
    {
        get => _sideSpeed;
        init => _sideSpeed = RequireNonNegative(value, nameof(SideSpeed));
    }

    /// <summary>The small upward push given when the player climbs off the top, so they can step onto the ledge.</summary>
    public float TopHop
    {
        get => _topHop;
        init => _topHop = RequireNonNegative(value, nameof(TopHop));
    }

    private static float RequireNonNegative(float value, string name) =>
        float.IsNaN(value) || value < 0f
            ? throw new ArgumentOutOfRangeException(name, value, $"{name} cannot be negative.")
            : value;
}

/// <summary>What changed in one <see cref="Climbing.Update"/>.</summary>
public enum ClimbEvent
{
    /// <summary>Nothing changed: still climbing, or still not climbing.</summary>
    None,

    /// <summary>The player grabbed the wall.</summary>
    Grabbed,

    /// <summary>The player climbed off the top. <see cref="ClimbStep.VelocityY"/> holds the hop.</summary>
    ClimbedOffTop,

    /// <summary>The player let go: they moved off the wall sideways or climbed down onto the floor.</summary>
    LetGo,

    /// <summary>The player jumped off the wall. The caller applies the jump.</summary>
    JumpedOff,
}

/// <summary>
/// The result of one climbing update. While <see cref="IsClimbing"/> is true, the caller uses these velocities
/// and skips gravity. When climbing ends, <see cref="VelocityY"/> is only meaningful for <see cref="ClimbEvent.ClimbedOffTop"/>.
/// </summary>
public readonly record struct ClimbStep(bool IsClimbing, float VelocityX, float VelocityY, ClimbEvent Event);

/// <summary>
/// Climbing marked walls (vines and ladders). The player grabs a wall by pressing up (W) while touching it, or
/// down (S) while touching it in the air. While climbing, W/S move up and down, A/D move sideways, and jump lets go
/// with a jump. Climbing off the top gives a small hop so the player can step onto the ledge.
/// Only walls that are marked climbable can be climbed; this class is told whether the player is touching one.
/// It has no Godot references.
/// </summary>
public sealed class Climbing
{
    private bool _wasMovingUp;

    public Climbing(ClimbStats? stats = null)
    {
        Stats = stats ?? new ClimbStats();
    }

    /// <summary>The climbing numbers.</summary>
    public ClimbStats Stats { get; }

    /// <summary>True while the player is holding a climbable wall.</summary>
    public bool IsClimbing { get; private set; }

    /// <summary>
    /// Updates climbing for one physics step.
    /// </summary>
    /// <param name="touchingClimbable">True while the player's body overlaps a climbable wall.</param>
    /// <param name="inputX">-1 for left (A), +1 for right (D).</param>
    /// <param name="inputY">-1 for up (W), +1 for down (S).</param>
    /// <param name="jumpPressed">True on the step the jump key was pressed.</param>
    /// <param name="onFloor">True while standing on the floor.</param>
    public ClimbStep Update(bool touchingClimbable, float inputX, float inputY, bool jumpPressed, bool onFloor)
    {
        inputX = Clamp(inputX);
        inputY = Clamp(inputY);

        if (!IsClimbing)
        {
            // Up grabs from anywhere on the wall. Down only grabs in the air, so standing at the bottom of a
            // wall and pressing S does nothing.
            bool grab = touchingClimbable && (inputY < 0f || (inputY > 0f && !onFloor));
            if (!grab)
            {
                return new ClimbStep(false, 0f, 0f, ClimbEvent.None);
            }

            IsClimbing = true;
            return Climb(inputX, inputY, ClimbEvent.Grabbed);
        }

        if (jumpPressed)
        {
            return Release(ClimbEvent.JumpedOff, 0f);
        }

        if (!touchingClimbable)
        {
            // Leaving the wall while moving up means the player reached the top.
            return _wasMovingUp
                ? Release(ClimbEvent.ClimbedOffTop, -Stats.TopHop)
                : Release(ClimbEvent.LetGo, 0f);
        }

        if (onFloor && inputY > 0f)
        {
            return Release(ClimbEvent.LetGo, 0f);
        }

        return Climb(inputX, inputY, ClimbEvent.None);
    }

    /// <summary>
    /// Takes hold of the wall without a key press, for example when the player arrives in an area halfway up a
    /// climbable shaft. The caller should only do this while the player is touching a climbable wall.
    /// </summary>
    public void Grab()
    {
        IsClimbing = true;
        _wasMovingUp = false;
    }

    /// <summary>Lets go straight away, for example when the player dashes or gets hurt.</summary>
    public void Release()
    {
        IsClimbing = false;
        _wasMovingUp = false;
    }

    private ClimbStep Climb(float inputX, float inputY, ClimbEvent climbEvent)
    {
        _wasMovingUp = inputY < 0f;
        return new ClimbStep(true, inputX * Stats.SideSpeed, inputY * Stats.ClimbSpeed, climbEvent);
    }

    private ClimbStep Release(ClimbEvent climbEvent, float velocityY)
    {
        Release();
        return new ClimbStep(false, 0f, velocityY, climbEvent);
    }

    private static float Clamp(float value) => float.IsNaN(value) ? 0f : Math.Clamp(value, -1f, 1f);
}
