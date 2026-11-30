using System.Linq;
using Godot;
using Shift.Core;

/// <summary>
/// Always-loaded node (autoload) that holds the player's progress, which has to outlive any one
/// scene. Scenes such as the hub and rifts are freed and reloaded as the player travels, so the
/// Player node is rebuilt each time and reads its skills and inventory from here.
/// Dying in a rift empties the inventory and the bank; only the keep slots survive.
/// Upgrades bought in the shop are permanent and are never lost on death.
/// </summary>
public partial class GameState : Node
{
    /// <summary>The single GameState, available from any script.</summary>
    public static GameState Instance { get; private set; } = null!;

    /// <summary>The hub bank. It is emptied if the player dies in a rift.</summary>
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

    /// <summary>
    /// Three protected slots. Items here survive death and stay here until the player moves them out.
    /// </summary>
    public KeepSlots KeepSlots { get; } = new();

    /// <summary>The weapon upgrade track. Its current tier adds flat melee damage. Not lost on death.</summary>
    public UpgradeTrack Weapon { get; } = WeaponTiers.CreateTrack();

    /// <summary>The hub shop. More upgrade tracks (armor, tools, bags) can be added to it later.</summary>
    public Shop Shop { get; }

    /// <summary>
    /// TESTING ONLY: coins put in the inventory when the game starts, so the shop can be tried
    /// without farming first. Set to 0 before release.
    /// </summary>
    public const int TestStartingCoins = 500;

    public GameState()
    {
        Shop = new Shop(Weapon);
        if (TestStartingCoins > 0)
        {
            Inventory.Add(LootTables.Coin, TestStartingCoins);
            GD.Print($"Test start: added {TestStartingCoins} coins to the inventory.");
        }

        Weapon.Changed += () => GD.Print($"Bought {Weapon.CurrentName} (+{Weapon.CurrentBonus} melee damage).");
        Combat = CombatSkill.AddTo(Skills);
        Mining = MiningSkill.AddTo(Skills);
        Agility = AgilitySkill.AddTo(Skills);
        Skills.SkillLeveledUp += (skill, level) => GD.Print($"{skill.Name} leveled up to {level}!");
    }

    public override void _EnterTree()
    {
        Instance = this;
    }

    /// <summary>
    /// Takes the death penalty: empties the inventory and the bank, and takes 30% of each skill's
    /// progress toward its next level. Keep slots aren't passed in, so they're safe.
    /// </summary>
    public DeathResult ApplyDeathPenalty()
    {
        DeathResult result = DeathPenalty.Apply(Inventory, Bank, Skills);

        int itemsLost = result.ItemsLost.Sum(stack => stack.Count);
        int bankItemsLost = result.BankItemsLost.Sum(stack => stack.Count);
        string xpLost = string.Join(", ", result.XpLost.Select(loss => $"{loss.Skill.Name} -{loss.XpLost} XP"));
        GD.Print($"You died. Lost {itemsLost} carried items and {bankItemsLost} banked items. {xpLost}.");

        return result;
    }
}
