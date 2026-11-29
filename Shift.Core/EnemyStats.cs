namespace Shift.Core;

/// <summary>
/// Tunable numbers for a basic enemy. Speed is in pixels per second.
/// The stats can't be changed after they're created; use <c>with</c> to make a variant.
/// </summary>
public sealed record EnemyStats
{
    public const int DefaultMaxHealth = 30;
    public const int DefaultContactDamage = 10;
    public const float DefaultPatrolSpeed = 60f;
    public const int DefaultKillXp = CombatSkill.DefaultKillXp;

    private readonly int _maxHealth = DefaultMaxHealth;
    private readonly int _contactDamage = DefaultContactDamage;
    private readonly float _patrolSpeed = DefaultPatrolSpeed;
    private readonly int _killXp = DefaultKillXp;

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
