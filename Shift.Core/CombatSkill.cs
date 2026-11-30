namespace Shift.Core;

/// <summary>
/// The player's Combat skill. It earns XP from fighting and makes melee hit harder as it levels.
/// Repeatable actions (each hit) give only a little XP; most XP comes from kills and special events,
/// so hitting the same thing over and over is a slow way to level.
/// This class wraps a <see cref="Skill"/> and has no Godot references.
/// </summary>
public sealed class CombatSkill
{
    /// <summary>The name the Combat skill uses in a <see cref="SkillSet"/>.</summary>
    public const string SkillName = "Combat";

    /// <summary>XP for each hit that lands on an enemy. Flat, so damage upgrades don't raise it.</summary>
    public const int XpPerHit = 2;

    /// <summary>XP for defeating an enemy when the enemy doesn't set its own reward.</summary>
    public const int DefaultKillXp = 20;

    /// <summary>Wraps an existing skill, such as one already in the player's <see cref="SkillSet"/>.</summary>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="skill"/> is null.</exception>
    public CombatSkill(Skill skill)
    {
        ArgumentNullException.ThrowIfNull(skill);
        Skill = skill;
    }

    /// <summary>The underlying skill, for level, XP and level-up events.</summary>
    public Skill Skill { get; }

    /// <summary>The current Combat level.</summary>
    public int Level => Skill.Level;

    /// <summary>
    /// Creates a level 1 Combat skill, adds it to <paramref name="skills"/>, and returns it wrapped.
    /// If the set already has a Combat skill, that one is wrapped instead, so this is safe to call twice.
    /// </summary>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="skills"/> is null.</exception>
    public static CombatSkill AddTo(SkillSet skills)
    {
        ArgumentNullException.ThrowIfNull(skills);

        if (skills.TryGet(SkillName, out Skill? existing) && existing is not null)
        {
            return new CombatSkill(existing);
        }

        var skill = new Skill(SkillName);
        skills.Add(skill);
        return new CombatSkill(skill);
    }

    /// <summary>Gives XP for one hit that landed on an enemy.</summary>
    /// <returns>How many levels were gained.</returns>
    public int AwardHit() => Skill.AddXp(XpPerHit);

    /// <summary>Gives XP for defeating an enemy.</summary>
    /// <param name="killXp">The enemy's reward. Leave it out to use <see cref="DefaultKillXp"/>.</param>
    /// <returns>How many levels were gained.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="killXp"/> is negative.</exception>
    public int AwardKill(int killXp = DefaultKillXp) => Skill.AddXp(killXp);

    /// <summary>Gives XP for a special event, such as beating a boss or clearing a rift.</summary>
    /// <returns>How many levels were gained.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="amount"/> is negative.</exception>
    public int AwardEvent(int amount) => Skill.AddXp(amount);

    /// <summary>
    /// Returns a copy of <paramref name="baseStats"/> with damage multiplied by the Combat bonus.
    /// The base stats are not changed, so this can be called again after every level-up.
    /// </summary>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="baseStats"/> is null.</exception>
    public MeleeStats ScaleMelee(MeleeStats baseStats)
    {
        ArgumentNullException.ThrowIfNull(baseStats);
        return baseStats.WithDamageMultiplier((float)Skill.GetBonus());
    }

    /// <summary>
    /// Returns a copy of <paramref name="baseStats"/> with projectile damage multiplied by the Combat bonus,
    /// the same bonus melee gets. The base stats are not changed.
    /// </summary>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="baseStats"/> is null.</exception>
    public RangedStats ScaleRanged(RangedStats baseStats)
    {
        ArgumentNullException.ThrowIfNull(baseStats);
        return baseStats.WithDamageMultiplier((float)Skill.GetBonus());
    }
}
