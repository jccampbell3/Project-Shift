namespace Shift.Core;

/// <summary>What a regular enemy is doing.</summary>
public enum AggroState
{
    /// <summary>Walking back and forth; the player hasn't been noticed.</summary>
    Patrolling,

    /// <summary>Running toward the player.</summary>
    Chasing,

    /// <summary>Standing still and flashing: the warning before a lunge.</summary>
    WindingUp,

    /// <summary>Darting forward. A hit during the lunge deals <see cref="EnemyStats.LungeDamage"/>.</summary>
    Lunging,

    /// <summary>Resting after a lunge; this is the player's chance to hit back.</summary>
    Recovering,
}

/// <summary>
/// The regular enemy's brain. It patrols until the player comes within <see cref="EnemyStats.AggroRange"/>
/// (and roughly the same height), then chases. Close enough, it winds up, lunges in a locked direction and
/// rests, then chases again or goes back to patrolling once the player is past <see cref="EnemyStats.LoseRange"/>.
/// The game passes the player's offset each frame; walls and ledges are still the game's job.
/// This class has no Godot references.
/// </summary>
public sealed class EnemyAggro
{
    private float _timeLeft;

    public EnemyAggro(EnemyStats? stats = null)
    {
        Stats = stats ?? new EnemyStats();
        if (Stats.LoseRange < Stats.AggroRange)
        {
            throw new ArgumentException("LoseRange must be at least AggroRange, or the enemy would give up as soon as it notices the player.", nameof(stats));
        }
    }

    /// <summary>The enemy numbers.</summary>
    public EnemyStats Stats { get; }

    /// <summary>What the enemy is doing now.</summary>
    public AggroState State { get; private set; } = AggroState.Patrolling;

    /// <summary>
    /// The way the enemy faces while it is after the player: 1 right, -1 left. While patrolling the game uses
    /// <see cref="Patrol.Direction"/> instead. It is locked from the start of a wind-up until the lunge ends.
    /// </summary>
    public int Direction { get; private set; } = 1;

    /// <summary>Seconds left in the wind-up, lunge or rest. 0 in the other states.</summary>
    public float TimeLeft => _timeLeft;

    /// <summary>True while the player is being chased or attacked, so the patrol should be ignored.</summary>
    public bool IsAggro => State != AggroState.Patrolling;

    /// <summary>True during the lunge, when touching the player deals <see cref="EnemyStats.LungeDamage"/>.</summary>
    public bool IsLunging => State == AggroState.Lunging;

    /// <summary>Fires when the enemy starts winding up, so the game can flash it.</summary>
    public event Action? WindupStarted;

    /// <summary>Fires when the lunge starts.</summary>
    public event Action? LungeStarted;

    /// <summary>True when the player at offset (<paramref name="dx"/>, <paramref name="dy"/>) is close enough to notice.</summary>
    public bool CanNotice(float dx, float dy) =>
        MathF.Abs(dx) <= Stats.AggroRange && MathF.Abs(dy) <= Stats.AggroHeight;

    /// <summary>
    /// Moves the brain forward by <paramref name="delta"/> seconds. <paramref name="hasTarget"/> is false when
    /// there is no player (or they are dead); <paramref name="dx"/> and <paramref name="dy"/> are the player's
    /// position minus the enemy's (+X right, +Y down). Returns the new state.
    /// </summary>
    public AggroState Update(float delta, bool hasTarget, float dx, float dy)
    {
        if (float.IsNaN(delta) || delta < 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(delta), delta, "Delta cannot be negative.");
        }

        switch (State)
        {
            case AggroState.Patrolling:
                if (hasTarget && CanNotice(dx, dy))
                {
                    State = AggroState.Chasing;
                    FaceToward(dx);
                    TryStartWindup(dx, dy);
                }

                break;

            case AggroState.Chasing:
                if (!hasTarget || LostTarget(dx, dy))
                {
                    State = AggroState.Patrolling;
                    break;
                }

                FaceToward(dx);
                TryStartWindup(dx, dy);
                break;

            case AggroState.WindingUp:
                if (Tick(delta))
                {
                    State = AggroState.Lunging;
                    _timeLeft = Stats.LungeTime;
                    LungeStarted?.Invoke();
                }

                break;

            case AggroState.Lunging:
                if (Tick(delta))
                {
                    State = AggroState.Recovering;
                    _timeLeft = Stats.RecoverTime;
                }

                break;

            case AggroState.Recovering:
                if (Tick(delta))
                {
                    State = hasTarget && !LostTarget(dx, dy) ? AggroState.Chasing : AggroState.Patrolling;
                    if (State == AggroState.Chasing)
                    {
                        FaceToward(dx);
                    }
                }

                break;
        }

        return State;
    }

    /// <summary>
    /// The horizontal speed the enemy wants this frame. <paramref name="patrolDirection"/> is used while patrolling.
    /// Standing still while winding up or recovering.
    /// </summary>
    public float VelocityX(int patrolDirection) => State switch
    {
        AggroState.Patrolling => patrolDirection * Stats.PatrolSpeed,
        AggroState.Chasing => Direction * Stats.ChaseSpeed,
        AggroState.Lunging => Direction * Stats.LungeSpeed,
        _ => 0f,
    };

    /// <summary>The damage touching the player deals right now: lunge damage during a lunge, contact damage otherwise.</summary>
    public int CurrentDamage => IsLunging ? Stats.LungeDamage : Stats.ContactDamage;

    /// <summary>
    /// Call when the enemy runs into a wall or reaches a ledge mid-lunge. The lunge ends early and the rest starts,
    /// so the enemy doesn't throw itself off a platform.
    /// </summary>
    public void StopLunge()
    {
        if (State == AggroState.Lunging)
        {
            State = AggroState.Recovering;
            _timeLeft = Stats.RecoverTime;
        }
    }

    /// <summary>Forgets the player and goes back to patrolling, for example when the enemy is knocked back or reset.</summary>
    public void Reset()
    {
        State = AggroState.Patrolling;
        _timeLeft = 0f;
    }

    private bool LostTarget(float dx, float dy) =>
        MathF.Abs(dx) > Stats.LoseRange || MathF.Abs(dy) > Stats.AggroHeight;

    private void TryStartWindup(float dx, float dy)
    {
        if (MathF.Abs(dx) <= Stats.LungeRange && MathF.Abs(dy) <= Stats.AggroHeight)
        {
            State = AggroState.WindingUp;
            _timeLeft = Stats.WindupTime;
            WindupStarted?.Invoke();
        }
    }

    private void FaceToward(float dx)
    {
        // A small dead zone stops the enemy flipping every frame when the player is right on top of it.
        if (MathF.Abs(dx) > 2f)
        {
            Direction = dx > 0f ? 1 : -1;
        }
    }

    private bool Tick(float delta)
    {
        _timeLeft = Math.Max(_timeLeft - delta, 0f);
        return _timeLeft <= 0f;
    }
}
