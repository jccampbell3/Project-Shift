using System;
using System.Linq;
using Godot;
using Shift.Core;

/// <summary>
/// Always-loaded node (autoload) that holds the player's progress, which has to outlive any one
/// scene. Scenes such as the hub and rifts are freed and reloaded as the player travels, so the
/// Player node is rebuilt each time and reads its skills and inventory from here.
/// Dying in a rift empties the inventory and the bank; only the keep slots survive.
/// Upgrades bought in the shop are permanent and are never lost on death.
/// Progress is loaded from the save file when the game starts (see <see cref="SaveSystem"/>);
/// a missing or damaged save starts a new game. It auto-saves when the player arrives in the hub,
/// after bank, keep slot and shop actions, after a death, and when the window is closed in the hub.
/// Nothing is saved while the player is in a rift, so quitting mid-run loses what was carried there.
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

    /// <summary>The Foraging skill. It earns XP from plant and tree nodes and makes foraging faster.</summary>
    public ForagingSkill Foraging { get; }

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

    /// <summary>The armor upgrade track. Its current tier adds max health. Not lost on death.</summary>
    public UpgradeTrack Armor { get; } = ArmorTiers.CreateTrack();

    /// <summary>The tool upgrade track. Its current tier makes Mining and Foraging faster. Not lost on death.</summary>
    public UpgradeTrack Tools { get; } = ToolTiers.CreateTrack();

    /// <summary>The bag upgrade track. Its current tier adds inventory slots. Not lost on death.</summary>
    public UpgradeTrack Bag { get; } = BagTiers.CreateTrack();

    /// <summary>The hub shop. It sells the weapon, armor, tool and bag tracks.</summary>
    public Shop Shop { get; }

    /// <summary>Every item the game knows, used to turn item ids in the save back into items.</summary>
    public ItemCatalog Items { get; } = ItemCatalog.CreateDefault();

    /// <summary>True when this session's progress came from a save file, false for a new game.</summary>
    public bool LoadedFromSave { get; private set; }

    /// <summary>How many times the game has been saved this session. Handy for checks and tests.</summary>
    public int SaveCount { get; private set; }

    private bool _savePending;

    /// <summary>
    /// TESTING ONLY: coins put in the inventory when a new game starts (not when a save loads), so the
    /// shop can be tried without farming first. Set to 0 before release.
    /// </summary>
    public const int TestStartingCoins = 500;

    public GameState()
    {
        Shop = new Shop(Weapon, Armor, Tools, Bag);
        Weapon.Changed += () => GD.Print($"Bought {Weapon.CurrentName} (+{Weapon.CurrentBonus} melee damage).");
        Armor.Changed += () => GD.Print($"Bought {Armor.CurrentName} (+{Armor.CurrentBonus} max health).");
        Tools.Changed += () => GD.Print($"Bought {Tools.CurrentName} (+{Tools.CurrentBonus}% gather speed).");
        Bag.Changed += () =>
        {
            // A new bag gives its extra slots straight away.
            BagTiers.ApplyTo(Bag, Inventory);
            GD.Print($"Bought {Bag.CurrentName} ({Inventory.SlotCount} inventory slots).");
        };
        Combat = CombatSkill.AddTo(Skills);
        Mining = MiningSkill.AddTo(Skills);
        Foraging = ForagingSkill.AddTo(Skills);
        Agility = AgilitySkill.AddTo(Skills);
        Skills.SkillLeveledUp += (skill, level) => GD.Print($"{skill.Name} leveled up to {level}!");
    }

    public override void _EnterTree()
    {
        Instance = this;
    }

    public override void _Ready()
    {
        // Autoloads are ready before the hub scene, so the player always sees the loaded progress.
        LoadOrStartNew();

        // Subscribe after loading so the load itself doesn't trigger a save.
        Bank.Changed += RequestSave;
        KeepSlots.Changed += RequestSave;
        Weapon.Changed += RequestSave;
        Armor.Changed += RequestSave;
        Tools.Changed += RequestSave;
        Bag.Changed += RequestSave;
    }

    public override void _Notification(int what)
    {
        // Closing the window in the hub keeps anything gathered there since the last save.
        if (what == NotificationWMCloseRequest && !IsInRift)
        {
            Save();
        }
    }

    private static bool IsInRift => SceneTransition.Instance?.Travel.IsInRift ?? false;

    /// <summary>
    /// Asks for a save at the end of this frame. Several changes in one frame (for example a deposit that
    /// changes both the inventory and the bank) become one save. Ignored while in a rift.
    /// </summary>
    public void RequestSave()
    {
        if (_savePending || IsInRift)
        {
            return;
        }

        _savePending = true;
        CallDeferred(MethodName.FlushPendingSave);
    }

    private void FlushPendingSave()
    {
        _savePending = false;
        if (!IsInRift)
        {
            Save();
        }
    }

    /// <summary>
    /// Loads the save file into the game, or starts a new game when there is no save or it is damaged.
    /// It never throws, so a bad save can't stop the game from starting.
    /// </summary>
    public void LoadOrStartNew()
    {
        SaveLoadResult result = SaveSystem.Read();
        switch (result.Status)
        {
            case SaveLoadStatus.Loaded:
                SaveApplyReport report = result.Data!.ApplyTo(Skills, Inventory, Bank, KeepSlots, Shop, Items);
                foreach (string warning in report.Warnings)
                {
                    GD.PushWarning($"Save: {warning}");
                }

                // The save stores the slot count, but make sure a loaded bag always gives its slots.
                BagTiers.ApplyTo(Bag, Inventory);
                LoadedFromSave = true;
                GD.Print($"Loaded save from {SaveSystem.GlobalSavePath}.");
                break;

            case SaveLoadStatus.Corrupted:
                GD.PushWarning($"The save couldn't be loaded ({result.Error}). Starting a new game; the bad file was kept as {SaveSystem.GlobalSavePath}.corrupted.");
                StartNewGame();
                break;

            default:
                GD.Print("No save found. Starting a new game.");
                StartNewGame();
                break;
        }
    }

    /// <summary>
    /// Writes the current progress to the save file.
    /// </summary>
    /// <returns>True when the save was written. A failed save is logged and the game carries on.</returns>
    public bool Save()
    {
        try
        {
            SaveData data = SaveData.Capture(Skills, Inventory, Bank, KeepSlots, Shop);
            SaveSystem.Write(SaveSerializer.ToJson(data));
            SaveCount++;
            GD.Print("Game saved.");
            return true;
        }
        catch (Exception e)
        {
            GD.PushError($"Couldn't save the game to {SaveSystem.GlobalSavePath}: {e.Message}");
            return false;
        }
    }

    private void StartNewGame()
    {
        LoadedFromSave = false;
        if (TestStartingCoins > 0)
        {
            Inventory.Add(LootTables.Coin, TestStartingCoins);
            GD.Print($"Test start: added {TestStartingCoins} coins to the inventory.");
        }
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
