namespace Shift.Core;

/// <summary>
/// Tunable numbers for the rift mini-boss. Speeds are in pixels per second and times in seconds.
/// The stats can't be changed after they're created; use <c>with</c> to make a variant.
/// </summary>
public sealed record MiniBossStats
{
    public const int DefaultMaxHealth = 300;
    public const int DefaultContactDamage = 15;
    public const int DefaultChargeDamage = 25;
    public const int DefaultSlamDamage = 30;
    /// <summary>420 before the game feel pass, raised 7%.</summary>
    public const float DefaultChargeSpeed = 449f;
    public const float DefaultWindupTime = 0.6f;
    public const float DefaultChargeTime = 1.2f;
    public const float DefaultJumpTime = 2.0f;
    public const float DefaultRecoverTime = 1.0f;

    /// <summary>Bonus Combat XP for defeating the boss. Much more than a normal kill (20).</summary>
    public const int DefaultBonusXp = 150;

    private readonly int _maxHealth = DefaultMaxHealth;
    private readonly int _contactDamage = DefaultContactDamage;
    private readonly int _chargeDamage = DefaultChargeDamage;
    private readonly int _slamDamage = DefaultSlamDamage;
    private readonly float _chargeSpeed = DefaultChargeSpeed;
    private readonly float _windupTime = DefaultWindupTime;
    private readonly float _chargeTime = DefaultChargeTime;
    private readonly float _jumpTime = DefaultJumpTime;
    private readonly float _recoverTime = DefaultRecoverTime;
    private readonly int _bonusXp = DefaultBonusXp;

    /// <summary>Health the boss starts with. Must be greater than 0.</summary>
    public int MaxHealth
    {
        get => _maxHealth;
        init => _maxHealth = value > 0
            ? value
            : throw new ArgumentOutOfRangeException(nameof(MaxHealth), value, "Max health must be greater than 0.");
    }

    /// <summary>Damage for touching the boss when it isn't attacking.</summary>
    public int ContactDamage
    {
        get => _contactDamage;
        init => _contactDamage = NotNegative(value, nameof(ContactDamage));
    }

    /// <summary>Damage for being hit by the charge attack.</summary>
    public int ChargeDamage
    {
        get => _chargeDamage;
        init => _chargeDamage = NotNegative(value, nameof(ChargeDamage));
    }

    /// <summary>Damage for being hit by the jump attack's landing slam.</summary>
    public int SlamDamage
    {
        get => _slamDamage;
        init => _slamDamage = NotNegative(value, nameof(SlamDamage));
    }

    /// <summary>How fast the boss runs during a charge.</summary>
    public float ChargeSpeed
    {
        get => _chargeSpeed;
        init => _chargeSpeed = NotNegative(value, nameof(ChargeSpeed));
    }

    /// <summary>How long the boss telegraphs an attack before it starts. Gives the player time to react.</summary>
    public float WindupTime
    {
        get => _windupTime;
        init => _windupTime = Positive(value, nameof(WindupTime));
    }

    /// <summary>Longest a charge lasts. It can end early when the boss hits a wall.</summary>
    public float ChargeTime
    {
        get => _chargeTime;
        init => _chargeTime = Positive(value, nameof(ChargeTime));
    }

    /// <summary>Safety limit on a jump attack. It normally ends sooner, when the boss lands and slams.</summary>
    public float JumpTime
    {
        get => _jumpTime;
        init => _jumpTime = Positive(value, nameof(JumpTime));
    }

    /// <summary>How long the boss rests after an attack. This is the player's opening to hit back.</summary>
    public float RecoverTime
    {
        get => _recoverTime;
        init => _recoverTime = Positive(value, nameof(RecoverTime));
    }

    /// <summary>Combat XP the player earns for defeating the boss.</summary>
    public int BonusXp
    {
        get => _bonusXp;
        init => _bonusXp = NotNegative(value, nameof(BonusXp));
    }

    private static int NotNegative(int value, string name) => value >= 0
        ? value
        : throw new ArgumentOutOfRangeException(name, value, $"{name} cannot be negative.");

    private static float NotNegative(float value, string name) => !float.IsNaN(value) && value >= 0f
        ? value
        : throw new ArgumentOutOfRangeException(name, value, $"{name} cannot be negative.");

    private static float Positive(float value, string name) => !float.IsNaN(value) && value > 0f
        ? value
        : throw new ArgumentOutOfRangeException(name, value, $"{name} must be greater than 0.");
}
