namespace Shift.Core;

/// <summary>
/// The player's Agility skill. It earns XP from moving and jumping and makes the player run faster as it levels.
/// Moving and jumping are repeatable, so each gives only a little XP, following the same rule as Combat hits.
/// Run speed has a hard cap (<see cref="MaxSpeedMultiplier"/>), so high levels can't make movement uncontrollable.
/// This class wraps a <see cref="Skill"/> and has no Godot references.
/// </summary>
public sealed class AgilitySkill
{
    /// <summary>The name the Agility skill uses in a <see cref="SkillSet"/>.</summary>
    public const string SkillName = "Agility";

    /// <summary>Pixels of movement needed for 1 XP. At the base run speed this is about 1 XP per second.</summary>
    /// <remarks>300 before the game feel pass; raised with the run speed so XP per second stays the same.</remarks>
    public const float DistancePerXp = MovementStats.DefaultRunSpeed;

    /// <summary>XP for each jump.</summary>
    public const int XpPerJump = 1;

    /// <summary>XP for each dash. Small, like a jump, because dashing can be repeated.</summary>
    public const int XpPerDash = 1;

    /// <summary>Run speed added per level after level 1 (0.03 = +3%).</summary>
    public const double SpeedBonusPerLevel = 0.03;

    /// <summary>The fastest Agility can make the player run, as a multiplier of base run speed.</summary>
    public const double MaxSpeedMultiplier = 1.5;

    // Distance moved that hasn't added up to a full XP yet, so short moves still count.
    private float _distanceCarry;

    /// <summary>Wraps an existing skill, such as one already in the player's <see cref="SkillSet"/>.</summary>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="skill"/> is null.</exception>
    public AgilitySkill(Skill skill)
    {
        ArgumentNullException.ThrowIfNull(skill);
        Skill = skill;
    }

    /// <summary>The underlying skill, for level, XP and level-up events.</summary>
    public Skill Skill { get; }

    /// <summary>The current Agility level.</summary>
    public int Level => Skill.Level;

    /// <summary>Distance moved toward the next distance XP, from 0 up to <see cref="DistancePerXp"/>.</summary>
    public float DistanceTowardNextXp => _distanceCarry;

    /// <summary>
    /// How much faster the player runs at the current level: +3% per level, never more than
    /// <see cref="MaxSpeedMultiplier"/>. Level 1 is 1.0, level 15 is 1.42, and level 20 is capped at 1.5.
    /// </summary>
    public double SpeedMultiplier => Math.Min(Skill.GetBonus(), MaxSpeedMultiplier);

    /// <summary>
    /// Creates a level 1 Agility skill (with a +3% per level bonus), adds it to <paramref name="skills"/>,
    /// and returns it wrapped. If the set already has an Agility skill, that one is wrapped instead,
    /// so this is safe to call twice.
    /// </summary>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="skills"/> is null.</exception>
    public static AgilitySkill AddTo(SkillSet skills)
    {
        ArgumentNullException.ThrowIfNull(skills);

        if (skills.TryGet(SkillName, out Skill? existing) && existing is not null)
        {
            return new AgilitySkill(existing);
        }

        var skill = new Skill(SkillName, Skill.LinearBonus(SpeedBonusPerLevel));
        skills.Add(skill);
        return new AgilitySkill(skill);
    }

    /// <summary>
    /// Records distance the player actually moved and gives 1 XP for every <see cref="DistancePerXp"/> pixels.
    /// Leftover distance carries over to the next call.
    /// </summary>
    /// <returns>How many levels were gained.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="distance"/> is negative or NaN.</exception>
    public int AddDistance(float distance)
    {
        if (float.IsNaN(distance) || distance < 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(distance), distance, "Distance cannot be negative.");
        }

        _distanceCarry += distance;
        int xp = (int)(_distanceCarry / DistancePerXp);
        if (xp == 0)
        {
            return 0;
        }

        _distanceCarry -= xp * DistancePerXp;
        return Skill.AddXp(xp);
    }

    /// <summary>Gives XP for one jump.</summary>
    /// <returns>How many levels were gained.</returns>
    public int AwardJump() => Skill.AddXp(XpPerJump);

    /// <summary>Gives XP for one dash.</summary>
    /// <returns>How many levels were gained.</returns>
    public int AwardDash() => Skill.AddXp(XpPerDash);

    /// <summary>Gives XP for a special event, such as finishing a parkour section.</summary>
    /// <returns>How many levels were gained.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="amount"/> is negative.</exception>
    public int AwardEvent(int amount) => Skill.AddXp(amount);

    /// <summary>
    /// Returns a copy of <paramref name="baseStats"/> with run speed multiplied by <see cref="SpeedMultiplier"/>.
    /// The base stats are not changed, so this can be called again after every level-up.
    /// </summary>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="baseStats"/> is null.</exception>
    public MovementStats ScaleMovement(MovementStats baseStats)
    {
        ArgumentNullException.ThrowIfNull(baseStats);
        return baseStats.WithRunSpeedMultiplier((float)SpeedMultiplier);
    }
}
