namespace Shift.Core;

/// <summary>
/// Tunable numbers for a basic enemy. Speeds are in pixels per second and times in seconds.
/// The aggro numbers drive <see cref="EnemyAggro"/>: notice the player, chase, wind up, lunge, recover.
/// The stats can't be changed after they're created; use <c>with</c> to make a variant.
/// </summary>
public sealed record EnemyStats
{
    public const int DefaultMaxHealth = 30;
    public const int DefaultContactDamage = 10;
    /// <summary>60 before the game feel pass, raised 7%.</summary>
    public const float DefaultPatrolSpeed = 64f;
    public const int DefaultKillXp = CombatSkill.DefaultKillXp;
    public const float DefaultAggroRange = 250f;
    public const float DefaultAggroHeight = 96f;
    public const float DefaultLoseRange = 375f;
    public const float DefaultChaseSpeedMultiplier = 1.6f;
    public const float DefaultLungeRange = 110f;
    public const float DefaultWindupTime = 0.4f;
    public const float DefaultLungeSpeed = 340f;
    public const float DefaultLungeTime = 0.3f;
    public const float DefaultRecoverTime = 0.8f;
    public const int DefaultLungeDamage = 15;

    private readonly int _maxHealth = DefaultMaxHealth;
    private readonly int _contactDamage = DefaultContactDamage;
    private readonly float _patrolSpeed = DefaultPatrolSpeed;
    private readonly int _killXp = DefaultKillXp;
    private readonly float _aggroRange = DefaultAggroRange;
    private readonly float _aggroHeight = DefaultAggroHeight;
    private readonly float _loseRange = DefaultLoseRange;
    private readonly float _chaseSpeedMultiplier = DefaultChaseSpeedMultiplier;
    private readonly float _lungeRange = DefaultLungeRange;
    private readonly float _windupTime = DefaultWindupTime;
    private readonly float _lungeSpeed = DefaultLungeSpeed;
    private readonly float _lungeTime = DefaultLungeTime;
    private readonly float _recoverTime = DefaultRecoverTime;
    private readonly int _lungeDamage = DefaultLungeDamage;

    /// <summary>Health the enemy starts with. Must be greater than 0.</summary>
    public int MaxHealth
    {
        get => _maxHealth;
        init
        {
            if (value <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(MaxHealth), value, "Max health must be greater than 0.");
            }

            _maxHealth = value;
        }
    }

    /// <summary>Damage dealt to the player when they touch the enemy.</summary>
    public int ContactDamage
    {
        get => _contactDamage;
        init
        {
            if (value < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(ContactDamage), value, "Contact damage cannot be negative.");
            }

            _contactDamage = value;
        }
    }

    /// <summary>How fast the enemy walks while patrolling.</summary>
    public float PatrolSpeed
    {
        get => _patrolSpeed;
        init
        {
            if (float.IsNaN(value) || value < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(PatrolSpeed), value, "Patrol speed cannot be negative.");
            }

            _patrolSpeed = value;
        }
    }

    /// <summary>How close (sideways) the player must be before the enemy notices them, in pixels.</summary>
    public float AggroRange
    {
        get => _aggroRange;
        init => _aggroRange = value > 0f && float.IsFinite(value)
            ? value
            : throw new ArgumentOutOfRangeException(nameof(AggroRange), value, "AggroRange must be greater than 0.");
    }

    /// <summary>How far above or below the player can be and still be noticed, in pixels (1.5 room height steps).</summary>
    public float AggroHeight
    {
        get => _aggroHeight;
        init => _aggroHeight = value > 0f && float.IsFinite(value)
            ? value
            : throw new ArgumentOutOfRangeException(nameof(AggroHeight), value, "AggroHeight must be greater than 0.");
    }

    /// <summary>How far away the player must get before a chasing enemy gives up, in pixels. Must be at least AggroRange.</summary>
    public float LoseRange
    {
        get => _loseRange;
        init => _loseRange = value > 0f && float.IsFinite(value)
            ? value
            : throw new ArgumentOutOfRangeException(nameof(LoseRange), value, "LoseRange must be greater than 0.");
    }

    /// <summary>Chase speed as a multiple of the patrol speed.</summary>
    public float ChaseSpeedMultiplier
    {
        get => _chaseSpeedMultiplier;
        init => _chaseSpeedMultiplier = value >= 0f && float.IsFinite(value)
            ? value
            : throw new ArgumentOutOfRangeException(nameof(ChaseSpeedMultiplier), value, "ChaseSpeedMultiplier cannot be negative.");
    }

    /// <summary>How close (sideways) the player must be before the enemy winds up a lunge, in pixels.</summary>
    public float LungeRange
    {
        get => _lungeRange;
        init => _lungeRange = value > 0f && float.IsFinite(value)
            ? value
            : throw new ArgumentOutOfRangeException(nameof(LungeRange), value, "LungeRange must be greater than 0.");
    }

    /// <summary>How long the enemy stands still and flashes before lunging, in seconds. It is the player's warning.</summary>
    public float WindupTime
    {
        get => _windupTime;
        init => _windupTime = value >= 0f && float.IsFinite(value)
            ? value
            : throw new ArgumentOutOfRangeException(nameof(WindupTime), value, "WindupTime cannot be negative.");
    }

    /// <summary>How fast the lunge moves, in pixels per second.</summary>
    public float LungeSpeed
    {
        get => _lungeSpeed;
        init => _lungeSpeed = value >= 0f && float.IsFinite(value)
            ? value
            : throw new ArgumentOutOfRangeException(nameof(LungeSpeed), value, "LungeSpeed cannot be negative.");
    }

    /// <summary>How long the lunge lasts, in seconds (about 100 px at the default speed).</summary>
    public float LungeTime
    {
        get => _lungeTime;
        init => _lungeTime = value > 0f && float.IsFinite(value)
            ? value
            : throw new ArgumentOutOfRangeException(nameof(LungeTime), value, "LungeTime must be greater than 0.");
    }

    /// <summary>How long the enemy rests after a lunge before it can chase again, in seconds.</summary>
    public float RecoverTime
    {
        get => _recoverTime;
        init => _recoverTime = value >= 0f && float.IsFinite(value)
            ? value
            : throw new ArgumentOutOfRangeException(nameof(RecoverTime), value, "RecoverTime cannot be negative.");
    }

    /// <summary>Damage dealt when the lunge hits the player. Touching the enemy otherwise deals ContactDamage.</summary>
    public int LungeDamage
    {
        get => _lungeDamage;
        init => _lungeDamage = value >= 0
            ? value
            : throw new ArgumentOutOfRangeException(nameof(LungeDamage), value, "LungeDamage cannot be negative.");
    }

    /// <summary>Chase speed in pixels per second: patrol speed times <see cref="ChaseSpeedMultiplier"/>.</summary>
    public float ChaseSpeed => PatrolSpeed * ChaseSpeedMultiplier;

    /// <summary>Combat XP the player earns for defeating this enemy.</summary>
    public int KillXp
    {
        get => _killXp;
        init
        {
            if (value < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(KillXp), value, "Kill XP cannot be negative.");
            }

            _killXp = value;
        }
    }
}
