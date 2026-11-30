namespace Shift.Core;

/// <summary>
/// The player's Foraging skill. It earns XP from gathering plants and trees and makes foraging faster as it levels.
/// Each finished gather gives only a little XP, following the same rule as Mining and Combat hits.
/// This class wraps a <see cref="Skill"/> and has no Godot references.
/// </summary>
public sealed class ForagingSkill
{
    /// <summary>The name the Foraging skill uses in a <see cref="SkillSet"/>.</summary>
    public const string SkillName = "Foraging";

    /// <summary>XP for picking one plant node when the node doesn't set its own reward.</summary>
    public const int DefaultPlantXp = 3;

    /// <summary>Seconds to pick a plant node at level 1.</summary>
    public const float DefaultPlantGatherTime = 2f;

    /// <summary>Seconds a plant node stays depleted.</summary>
    public const float DefaultPlantRespawnTime = 8f;

    /// <summary>How many herbs one plant gives.</summary>
    public const int DefaultPlantYield = 1;

    /// <summary>XP for chopping one tree node when the node doesn't set its own reward.</summary>
    public const int DefaultTreeXp = 6;

    /// <summary>Seconds to chop a tree node at level 1. Trees are slower than plants but give more.</summary>
    public const float DefaultTreeGatherTime = 4f;

    /// <summary>Seconds a tree node stays depleted.</summary>
    public const float DefaultTreeRespawnTime = 15f;

    /// <summary>How much wood one tree gives.</summary>
    public const int DefaultTreeYield = 2;

    /// <summary>The item plant nodes give.</summary>
    public static readonly Item Herb = new("herb", "Herb");

    /// <summary>The item tree nodes give.</summary>
    public static readonly Item Wood = new("wood", "Wood");

    /// <summary>A glowing mushroom picked in the caves.</summary>
    public static readonly Item Glowcap = new("glowcap", "Glowcap");

    /// <summary>A heat-loving flower picked in the Lava Deep.</summary>
    public static readonly Item EmberBloom = new("ember_bloom", "Ember Bloom");

    /// <summary>Wraps an existing skill, such as one already in the player's <see cref="SkillSet"/>.</summary>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="skill"/> is null.</exception>
    public ForagingSkill(Skill skill)
    {
        ArgumentNullException.ThrowIfNull(skill);
        Skill = skill;
    }

    /// <summary>The underlying skill, for level, XP and level-up events.</summary>
    public Skill Skill { get; }

    /// <summary>The current Foraging level.</summary>
    public int Level => Skill.Level;

    /// <summary>
    /// Creates a level 1 Foraging skill, adds it to <paramref name="skills"/>, and returns it wrapped.
    /// If the set already has a Foraging skill, that one is wrapped instead, so this is safe to call twice.
    /// </summary>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="skills"/> is null.</exception>
    public static ForagingSkill AddTo(SkillSet skills)
    {
        ArgumentNullException.ThrowIfNull(skills);

        if (skills.TryGet(SkillName, out Skill? existing) && existing is not null)
        {
            return new ForagingSkill(existing);
        }

        var skill = new Skill(SkillName);
        skills.Add(skill);
        return new ForagingSkill(skill);
    }

    /// <summary>Creates a plant node: quick to pick, gives <see cref="Herb"/>.</summary>
    public static ResourceNode CreatePlantNode(
        float baseGatherTime = DefaultPlantGatherTime,
        float respawnTime = DefaultPlantRespawnTime,
        int xpReward = DefaultPlantXp) =>
        new(Herb, DefaultPlantYield, baseGatherTime, respawnTime, xpReward);

    /// <summary>Creates a tree node: slower to chop, gives more <see cref="Wood"/> and XP.</summary>
    public static ResourceNode CreateTreeNode(
        float baseGatherTime = DefaultTreeGatherTime,
        float respawnTime = DefaultTreeRespawnTime,
        int xpReward = DefaultTreeXp) =>
        new(Wood, DefaultTreeYield, baseGatherTime, respawnTime, xpReward);

    /// <summary>Seconds foraging <paramref name="node"/> takes at the current Foraging level.</summary>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="node"/> is null.</exception>
    public float GatherTimeFor(ResourceNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        return node.GatherTimeFor(Skill);
    }

    /// <summary>Starts foraging <paramref name="node"/>, with the item going into <paramref name="inventory"/>.</summary>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="node"/> or <paramref name="inventory"/> is null.</exception>
    public GatherStartResult StartForaging(ResourceNode node, Inventory inventory)
    {
        ArgumentNullException.ThrowIfNull(node);
        return node.StartGather(Skill, inventory);
    }
}
