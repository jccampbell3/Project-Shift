using Godot;
using Shift.Core;

/// <summary>
/// Always-loaded node (autoload) that holds the player's progress, which has to outlive any one
/// scene. Scenes such as the hub and rifts are freed and reloaded as the player travels, so the
/// Player node is rebuilt each time and reads its skills and inventory from here.
/// The bank is never touched by death or rifts.
/// </summary>
public partial class GameState : Node
{
    /// <summary>The single GameState, available from any script.</summary>
    public static GameState Instance { get; private set; } = null!;

    /// <summary>The hub bank. Items stored here are safe from death and rifts.</summary>
    public Bank Bank { get; } = new();

    /// <summary>All of the player's skills. They carry over between the hub and rifts.</summary>
    public SkillSet Skills { get; } = new();

    /// <summary>The Combat skill. It earns XP by hitting and defeating enemies and scales melee damage.</summary>
    public CombatSkill Combat { get; }

    /// <summary>The Mining skill. It earns XP from ore nodes and makes mining faster.</summary>
    public MiningSkill Mining { get; }

    /// <summary>The Agility skill. It earns XP from moving and jumping and makes the player run faster.</summary>
    public AgilitySkill Agility { get; }

    /// <summary>What the player is carrying. It carries over between the hub and rifts.</summary>
    public Inventory Inventory { get; } = new();

    public GameState()
    {
        Combat = CombatSkill.AddTo(Skills);
        Mining = MiningSkill.AddTo(Skills);
        Agility = AgilitySkill.AddTo(Skills);
        Skills.SkillLeveledUp += (skill, level) => GD.Print($"{skill.Name} leveled up to {level}!");
    }

    public override void _EnterTree()
    {
        Instance = this;
    }
}
