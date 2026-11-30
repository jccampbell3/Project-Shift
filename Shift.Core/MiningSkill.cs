namespace Shift.Core;

/// <summary>
/// The player's Mining skill. It earns XP from mining ore nodes and makes mining faster as it levels.
/// Each finished gather gives only a little XP, following the same rule as Combat hits.
/// This class wraps a <see cref="Skill"/> and has no Godot references.
/// </summary>
public sealed class MiningSkill
{
    /// <summary>The name the Mining skill uses in a <see cref="SkillSet"/>.</summary>
    public const string SkillName = "Mining";

    /// <summary>XP for mining one ore node when the node doesn't set its own reward.</summary>
    public const int DefaultOreXp = 5;

    /// <summary>Seconds to mine an ore node at level 1.</summary>
    public const float DefaultOreGatherTime = 3f;

    /// <summary>Seconds an ore node stays depleted.</summary>
    public const float DefaultOreRespawnTime = 10f;

    /// <summary>The ore the basic ore node gives.</summary>
    public static readonly Item CopperOre = new("copper_ore", "Copper Ore");

    /// <summary>Ore mined in the Echo Caves and the Crystal Hollows. Slower to mine than copper and worth more XP.</summary>
    public static readonly Item IronOre = new("iron_ore", "Iron Ore");

    /// <summary>Volcanic glass mined in the Lava Deep. The slowest ore, with the most XP.</summary>
    public static readonly Item Obsidian = new("obsidian", "Obsidian");

    /// <summary>Wraps an existing skill, such as one already in the player's <see cref="SkillSet"/>.</summary>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="skill"/> is null.</exception>
    public MiningSkill(Skill skill)
    {
        ArgumentNullException.ThrowIfNull(skill);
        Skill = skill;
    }

    /// <summary>The underlying skill, for level, XP and level-up events.</summary>
    public Skill Skill { get; }

    /// <summary>The current Mining level.</summary>
    public int Level => Skill.Level;

    /// <summary>
    /// Creates a level 1 Mining skill, adds it to <paramref name="skills"/>, and returns it wrapped.
    /// If the set already has a Mining skill, that one is wrapped instead, so this is safe to call twice.
    /// </summary>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="skills"/> is null.</exception>
    public static MiningSkill AddTo(SkillSet skills)
    {
        ArgumentNullException.ThrowIfNull(skills);

        if (skills.TryGet(SkillName, out Skill? existing) && existing is not null)
        {
            return new MiningSkill(existing);
        }

        var skill = new Skill(SkillName);
        skills.Add(skill);
        return new MiningSkill(skill);
    }

    /// <summary>Creates a basic ore node that gives one <see cref="CopperOre"/> per gather.</summary>
    public static ResourceNode CreateOreNode(
        float baseGatherTime = DefaultOreGatherTime,
        float respawnTime = DefaultOreRespawnTime,
        int xpReward = DefaultOreXp) =>
        new(CopperOre, 1, baseGatherTime, respawnTime, xpReward);

    /// <summary>Seconds mining <paramref name="node"/> takes at the current Mining level.</summary>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="node"/> is null.</exception>
    public float GatherTimeFor(ResourceNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        return node.GatherTimeFor(Skill);
    }

    /// <summary>Starts mining <paramref name="node"/>, with the ore going into <paramref name="inventory"/>.</summary>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="node"/> or <paramref name="inventory"/> is null.</exception>
    public GatherStartResult StartMining(ResourceNode node, Inventory inventory)
    {
        ArgumentNullException.ThrowIfNull(node);
        return node.StartGather(Skill, inventory);
    }
}
