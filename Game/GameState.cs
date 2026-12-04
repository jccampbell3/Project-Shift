using System;
using System.Linq;
using Godot;
using Shift.Core;

/// <summary>
/// Always-loaded node (autoload) that holds the player's progress, which has to outlive any one
/// scene. Scenes such as the hub and rifts are freed and reloaded as the player travels, so the
/// Player node is rebuilt each time and reads its skills and inventory from here.
/// Dying anywhere outside the hub (in a rift or out in the world) empties the inventory and the bank;
/// only the keep slots survive.
/// Upgrades bought in the shop, power-ups from special rifts, skill milestones and gear crafted at the workbench
/// are permanent and are never lost on death.
/// Progress is loaded from the save file when the game starts (see <see cref="SaveSystem"/>);
/// a missing or damaged save starts a new game. It auto-saves when the player arrives in the hub or any
/// overworld area, after bank, keep slot and shop actions, after a death, and when the window is closed
/// outside a rift. The save remembers which area the player was in and the hub teleport's cooldown.
/// Nothing is saved while the player is in a rift, so quitting mid-run loses what was carried there.
/// Nothing is saved from the main menu either: there the progress in memory is always the save on disk.
/// <see cref="StartNewGame"/> wipes progress for a fresh game and <see cref="ReloadFromSave"/> puts the save back.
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

    /// <summary>The ranged weapon track. Its current tier adds flat projectile damage. Not lost on death.</summary>
    public UpgradeTrack RangedWeapon { get; } = RangedTiers.CreateTrack();

    /// <summary>The armor upgrade track. Its current tier adds max health. Not lost on death.</summary>
    public UpgradeTrack Armor { get; } = ArmorTiers.CreateTrack();

    /// <summary>The tool upgrade track. Its current tier makes Mining and Foraging faster. Not lost on death.</summary>
    public UpgradeTrack Tools { get; } = ToolTiers.CreateTrack();

    /// <summary>The bag upgrade track. Its current tier adds inventory slots. Not lost on death.</summary>
    public UpgradeTrack Bag { get; } = BagTiers.CreateTrack();

    /// <summary>
    /// Permanent power-ups claimed at special rift shrines (max health, move speed, melee damage).
    /// Never lost on death. A claim is saved when the player leaves the rift or dies in it.
    /// </summary>
    public PowerUps PowerUps { get; } = new();

    /// <summary>
    /// Skill milestones (level 5 in each skill). Each unlocks a workbench recipe once and is never lost.
    /// </summary>
    public Milestones Milestones { get; } = Milestones.CreateDefault();

    /// <summary>Permanent gear crafted at the workbench (Iron Pickaxe, Whetstone, Rift Boots). Never lost on death.</summary>
    public CraftedGear CraftedGear { get; } = new();

    /// <summary>The hub workbench's crafting rules, using <see cref="Milestones"/> and <see cref="CraftedGear"/>.</summary>
    public Workbench Workbench { get; }

    /// <summary>Fires when a skill milestone unlocks, so the player's HUD can show it.</summary>
    public event Action<Milestone>? MilestoneUnlocked;

    /// <summary>The hub shop. It sells the weapon, ranged weapon, armor, tool and bag tracks.</summary>
    public Shop Shop { get; }

    /// <summary>
    /// The hub teleport (H). Its 5 minute cooldown lives here so it keeps counting through every scene, and is saved.
    /// </summary>
    public HubTeleport HubTeleport { get; } = new();

    /// <summary>Whether the HUD details (skills, inventory, keep slots) are shown. Kept here so Tab's choice
    /// survives scene changes. Not saved: a new session starts with them hidden.</summary>
    public HudToggle HudToggle { get; } = new();

    /// <summary>
    /// The mini tutorial. A new game starts it from the first step; a save says whether it was finished or skipped,
    /// so once it is over it never shows again. Ending it (finished or skipped) saves.
    /// </summary>
    public Tutorial Tutorial { get; } = new(done: true);

    /// <summary>
    /// The story so far: whether the intro was seen and whether a rift guardian was beaten (the Warden's lines change
    /// after it). Saved; a change asks for a save (ignored in a rift, so a guardian win is saved on the way out).
    /// </summary>
    public StoryFlags Story { get; } = new();

    /// <summary>The area the game starts in: the one in the save, or the hub.</summary>
    public string StartAreaId { get; private set; } = AreaLoader.HubId;

    /// <summary>Every item the game knows, used to turn item ids in the save back into items.</summary>
    public ItemCatalog Items { get; } = ItemCatalog.CreateDefault();

    /// <summary>True when this session's progress came from a save file, false for a new game.</summary>
    public bool LoadedFromSave { get; private set; }

    /// <summary>How many times the game has been saved this session. Handy for checks and tests.</summary>
    public int SaveCount { get; private set; }

    private bool _savePending;
    private int _saveBlocks;

    /// <summary>
    /// True while the main menu is showing. Nothing is saved then, so the menu (or closing the game from it)
    /// can never change the save.
    /// </summary>
    public bool InMainMenu { get; set; }

    public GameState()
    {
        Shop = new Shop(Weapon, RangedWeapon, Armor, Tools, Bag);
        Weapon.Changed += () => GD.Print($"Bought {Weapon.CurrentName} (+{Weapon.CurrentBonus} melee damage).");
        RangedWeapon.Changed += () => GD.Print($"Bought {RangedWeapon.CurrentName} (+{RangedWeapon.CurrentBonus} ranged damage).");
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
        PowerUps.Changed += () => GD.Print(
            $"Power-ups: +{PowerUps.BonusMaxHealth} max health, x{PowerUps.SpeedMultiplier:0.00} move speed, +{PowerUps.BonusDamage} melee damage.");
        HubTeleport.Completed += () => SceneTransition.Instance.TeleportToHub();
        Workbench = new Workbench(Milestones, CraftedGear);
        Milestones.Watch(Skills);
        Milestones.Unlocked += milestone =>
        {
            GD.Print($"Milestone reached: {milestone.Requirement}! New recipe: {RecipeName(milestone.RecipeId)}.");
            MilestoneUnlocked?.Invoke(milestone);
            RequestSave();
        };
        Workbench.Crafted += recipe => GD.Print($"Crafted {recipe.Name}.");
        HudToggle.Changed += _ => Tutorial.Report(TutorialAction.ToggleDetails);
        Tutorial.StepCompleted += step => GD.Print($"Tutorial step done: {step.Name}.");
        Tutorial.Ended += skipped => GD.Print(skipped ? "Tutorial skipped." : "Tutorial finished.");
    }

    /// <summary>The name of the recipe with this id, such as "Iron Pickaxe".</summary>
    public static string RecipeName(string recipeId) =>
        Recipes.All.FirstOrDefault(r => r.Id == recipeId)?.Name ?? recipeId;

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
        RangedWeapon.Changed += RequestSave;
        Armor.Changed += RequestSave;
        Tools.Changed += RequestSave;
        Bag.Changed += RequestSave;
        PowerUps.Changed += RequestSave;
        CraftedGear.Changed += RequestSave;
        Tutorial.Ended += _ => RequestSave();
        Story.Changed += RequestSave;
    }

    public override void _Process(double delta)
    {
        // The cooldown counts down everywhere, and a running channel finishes here.
        HubTeleport.Update((float)delta);
    }

    public override void _ExitTree()
    {
        // Every area and rift builds lots of shapes and styles in code. After a long session some of their C#
        // wrappers can still be waiting for the garbage collector when the game quits, and Godot then reports them
        // as leaked and can crash while shutting C# down. Collecting here, before that happens, avoids it.
        GC.Collect();
        GC.WaitForPendingFinalizers();
    }

    public override void _Notification(int what)
    {
        // Closing the window outside a rift keeps anything gathered since the last save.
        if (what == NotificationWMCloseRequest && !IsInRift && !InMainMenu)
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
        if (_savePending || IsInRift || InMainMenu || _saveBlocks > 0)
        {
            return;
        }

        _savePending = true;
        CallDeferred(MethodName.FlushPendingSave);
    }

    private void FlushPendingSave()
    {
        _savePending = false;
        if (!IsInRift && !InMainMenu)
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
                SaveApplyReport report = result.Data!.ApplyTo(
                    Skills, Inventory, Bank, KeepSlots, Shop, Items, PowerUps, Milestones, CraftedGear, Tutorial, Story);
                foreach (string warning in report.Warnings)
                {
                    GD.PushWarning($"Save: {warning}");
                }

                // The save stores the slot count, but make sure a loaded bag always gives its slots.
                BagTiers.ApplyTo(Bag, Inventory);
                HubTeleport.RestoreCooldown(result.Data.HubTeleportCooldown);
                StartAreaId = ValidStartArea(result.Data.CurrentArea);
                LoadedFromSave = true;
                GD.Print($"Loaded save from {SaveSystem.GlobalSavePath}.");

                // A save from before milestones existed may already have skills at a milestone level.
                Milestones.Check(Skills);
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
            string? area = AreaManager.Instance?.CurrentAreaId;
            SaveData data = SaveData.Capture(
                Skills, Inventory, Bank, KeepSlots, Shop, area, HubTeleport.CooldownLeft, PowerUps, Milestones, CraftedGear, Tutorial, Story);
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

    /// <summary>The saved area if the game still has it, otherwise the hub.</summary>
    private static string ValidStartArea(string? saved)
    {
        if (string.IsNullOrWhiteSpace(saved))
        {
            return AreaLoader.HubId;
        }

        if (AreaManager.Instance?.Loader.Contains(saved) == true)
        {
            return saved;
        }

        GD.PushWarning($"Save: unknown area '{saved}'. Starting in the hub.");
        return AreaLoader.HubId;
    }

    /// <summary>
    /// Wipes all progress in memory and starts a fresh game in the hub: skills, inventory (and bag slots), bank,
    /// keep slots, upgrades, power-ups, milestones, crafted gear and the hub teleport cooldown, clears the story flags
    /// (so the intro shows again) and starts the mini tutorial from its first step. The save file is not
    /// touched here; it is replaced by the next save (arriving in the hub saves).
    /// </summary>
    public void StartNewGame()
    {
        WithoutSaves(() =>
        {
            ResetToBlank();
            LoadedFromSave = false;
            NewGame.Apply(Inventory);
        });
    }

    /// <summary>
    /// Throws away the progress in memory and loads the save file again (or starts fresh if there is none).
    /// Used when quitting to the main menu, so a run in a rift that was never saved is dropped, the same as
    /// closing the game in a rift.
    /// </summary>
    public void ReloadFromSave()
    {
        WithoutSaves(() =>
        {
            ResetToBlank();
            LoadOrStartNew();
        });
    }

    /// <summary>Puts every part of the progress back to a brand-new game, without the starting items.</summary>
    private void ResetToBlank()
    {
        Inventory.ResetSlots();
        SaveData.Blank(Skills, Shop).ApplyTo(Skills, Inventory, Bank, KeepSlots, Shop, Items, PowerUps, Milestones, CraftedGear, Tutorial, Story);
        BagTiers.ApplyTo(Bag, Inventory);
        HubTeleport.Cancel();
        HubTeleport.RestoreCooldown(0f);
        StartAreaId = AreaLoader.HubId;
    }

    /// <summary>Runs <paramref name="action"/> without letting the changes it makes ask for a save.</summary>
    private void WithoutSaves(Action action)
    {
        _saveBlocks++;
        try
        {
            action();
        }
        finally
        {
            _saveBlocks--;
            _savePending = false;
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
