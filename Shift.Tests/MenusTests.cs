using Shift.Core;

namespace Shift.Tests;

public class MainMenuModelTests
{
    [Fact]
    public void WithSave_ShowsContinue_AndNewGameNeedsConfirmation()
    {
        var menu = new MainMenuModel(saveExists: true);

        Assert.True(menu.ShowContinue);
        Assert.True(menu.NewGameNeedsConfirmation);
        Assert.Equal(
            new[] { MainMenuOption.Continue, MainMenuOption.NewGame, MainMenuOption.Controls, MainMenuOption.Quit },
            menu.Options);
    }

    [Fact]
    public void WithoutSave_HidesContinue_AndNewGameStartsStraightAway()
    {
        var menu = new MainMenuModel(saveExists: false);

        Assert.False(menu.ShowContinue);
        Assert.False(menu.NewGameNeedsConfirmation);
        Assert.DoesNotContain(MainMenuOption.Continue, menu.Options);
        Assert.Equal(MainMenuOption.NewGame, menu.Options[0]);
    }

    [Fact]
    public void Labels_AreReadable()
    {
        Assert.Equal("Continue", MainMenuModel.Label(MainMenuOption.Continue));
        Assert.Equal("New Game", MainMenuModel.Label(MainMenuOption.NewGame));
        Assert.Equal("Controls", MainMenuModel.Label(MainMenuOption.Controls));
        Assert.Equal("Quit", MainMenuModel.Label(MainMenuOption.Quit));
        Assert.Throws<ArgumentOutOfRangeException>(() => MainMenuModel.Label((MainMenuOption)99));
    }
}

public class PauseMenuStateTests
{
    [Fact]
    public void StartsClosed_AndNotPaused()
    {
        var pause = new PauseMenuState();

        Assert.Equal(PauseScreen.Closed, pause.Screen);
        Assert.False(pause.IsPaused);
    }

    [Fact]
    public void Escape_OpensWhenAllowed_ThenResumes()
    {
        var pause = new PauseMenuState();

        Assert.True(pause.PressEscape(canOpen: true));
        Assert.Equal(PauseScreen.Menu, pause.Screen);
        Assert.True(pause.IsPaused);

        Assert.True(pause.PressEscape(canOpen: true));
        Assert.Equal(PauseScreen.Closed, pause.Screen);
        Assert.False(pause.IsPaused);
    }

    [Fact]
    public void Escape_DoesNothing_WhenPausingIsNotAllowed()
    {
        var pause = new PauseMenuState();

        Assert.False(pause.PressEscape(canOpen: false));
        Assert.Equal(PauseScreen.Closed, pause.Screen);
    }

    [Fact]
    public void Escape_ClosesTheMenu_EvenIfPausingIsNotAllowedAnyMore()
    {
        var pause = new PauseMenuState();
        pause.PressEscape(canOpen: true);

        Assert.True(pause.PressEscape(canOpen: false));
        Assert.False(pause.IsPaused);
    }

    [Fact]
    public void Resume_ClosesTheMenu()
    {
        var pause = new PauseMenuState();
        pause.PressEscape(canOpen: true);

        pause.Resume();

        Assert.Equal(PauseScreen.Closed, pause.Screen);
    }

    [Fact]
    public void Controls_OpensFromMenu_AndEscapeOrBackReturnsToMenu()
    {
        var pause = new PauseMenuState();
        Assert.False(pause.ShowControls());

        pause.PressEscape(canOpen: true);
        Assert.True(pause.ShowControls());
        Assert.Equal(PauseScreen.Controls, pause.Screen);
        Assert.True(pause.IsPaused);

        Assert.True(pause.PressEscape(canOpen: true));
        Assert.Equal(PauseScreen.Menu, pause.Screen);

        pause.ShowControls();
        Assert.True(pause.Back());
        Assert.Equal(PauseScreen.Menu, pause.Screen);
        Assert.False(pause.Back());
    }

    [Fact]
    public void Changed_FiresOnEveryScreenChange_Only()
    {
        var pause = new PauseMenuState();
        var seen = new List<PauseScreen>();
        pause.Changed += seen.Add;

        pause.PressEscape(canOpen: true);
        pause.ShowControls();
        pause.Back();
        pause.Resume();
        pause.Resume();
        pause.Reset();

        Assert.Equal(new[] { PauseScreen.Menu, PauseScreen.Controls, PauseScreen.Menu, PauseScreen.Closed }, seen);
    }

    [Fact]
    public void Reset_ClosesFromAnyScreen()
    {
        var pause = new PauseMenuState();
        pause.PressEscape(canOpen: true);
        pause.ShowControls();

        pause.Reset();

        Assert.False(pause.IsPaused);
    }
}

public class PauseRulesTests
{
    [Theory]
    [InlineData(true, false, false, false, true)]
    [InlineData(false, false, false, false, false)] // main menu: no player
    [InlineData(true, true, false, false, false)]   // bank, shop, workbench or picker open
    [InlineData(true, false, true, false, false)]   // dead
    [InlineData(true, false, false, true, false)]   // fading between scenes
    public void CanPause_OnlyWithAFreeLivingPlayer(bool hasPlayer, bool busy, bool dead, bool transitioning, bool expected)
    {
        Assert.Equal(expected, PauseRules.CanPause(hasPlayer, busy, dead, transitioning));
    }

    [Fact]
    public void QuitToMenu_SavesOutsideRifts_Only()
    {
        Assert.True(PauseRules.SaveBeforeQuitToMenu(inRift: false));
        Assert.False(PauseRules.SaveBeforeQuitToMenu(inRift: true));
    }
}

public class ControlsListTests
{
    [Fact]
    public void EveryControl_HasKeysAndAction_AndKeysAreUnique()
    {
        Assert.NotEmpty(ControlsList.All);
        Assert.All(ControlsList.All, c =>
        {
            Assert.False(string.IsNullOrWhiteSpace(c.Keys));
            Assert.False(string.IsNullOrWhiteSpace(c.Action));
        });
        Assert.Equal(ControlsList.All.Count, ControlsList.All.Select(c => c.Keys).Distinct().Count());
    }

    [Fact]
    public void Includes_EscForThePauseMenu()
    {
        Assert.Contains(ControlsList.All, c => c.Keys == "Esc" && c.Action.Contains("Pause menu"));
    }

    [Fact]
    public void ReadmeControlsTable_MatchesTheControlsScreenExactly()
    {
        string[] lines = File.ReadAllLines(FindReadme());
        int start = Array.FindIndex(lines, l => l.Trim() == "## Controls");
        Assert.True(start >= 0, "README has no ## Controls section.");

        // The table rows after the header and divider, up to the next blank line.
        var rows = lines.Skip(start + 1)
            .SkipWhile(l => !l.StartsWith('|'))
            .TakeWhile(l => l.StartsWith('|'))
            .Skip(2)
            .Select(l => l.Trim())
            .ToList();

        Assert.Equal(ControlsList.MarkdownRows().ToList(), rows);
    }

    private static string FindReadme()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
        {
            string path = Path.Combine(dir.FullName, "README.md");
            if (File.Exists(path) && Directory.Exists(Path.Combine(dir.FullName, "Shift.Core")))
            {
                return path;
            }
        }

        throw new FileNotFoundException("Couldn't find the repository README.md.");
    }
}

public class NewGameResetTests
{
    private sealed class World
    {
        public SkillSet Skills { get; } = new();
        public Inventory Inventory { get; } = new();
        public Bank Bank { get; } = new();
        public KeepSlots KeepSlots { get; } = new();
        public UpgradeTrack Weapon { get; } = WeaponTiers.CreateTrack();
        public UpgradeTrack Bag { get; } = BagTiers.CreateTrack();
        public PowerUps PowerUps { get; } = new();
        public Milestones Milestones { get; } = Milestones.CreateDefault();
        public CraftedGear Gear { get; } = new();
        public Shop Shop { get; }

        public World()
        {
            Shop = new Shop(Weapon, Bag);
            CombatSkill.AddTo(Skills);
            MiningSkill.AddTo(Skills);
            AgilitySkill.AddTo(Skills);
        }

        public SaveApplyReport Load(SaveData data) =>
            data.ApplyTo(Skills, Inventory, Bank, KeepSlots, Shop, ItemCatalog.CreateDefault(), PowerUps, Milestones, Gear);
    }

    /// <summary>A world with progress everywhere, made by loading a save that has it.</summary>
    private static World PlayedWorld()
    {
        var world = new World();
        world.Skills.AddXp(CombatSkill.SkillName, XpCurve.TotalXpForLevel(6) + 10);
        world.Inventory.AddSlots(8);
        world.Inventory.Add(LootTables.Coin, 300);
        world.Inventory.Add(LootTables.CopperOre, 30);
        Assert.Equal(PurchaseResult.Purchased, world.Shop.TryPurchase(WeaponTiers.TrackId, world.Inventory));
        world.Inventory.Add(LootTables.CopperOre, 20);
        Assert.True(world.Bank.Deposit(world.Inventory, LootTables.CopperOre, 20));
        world.Inventory.Add(LootTables.RiftShard, 2);
        Assert.True(world.KeepSlots.StoreFrom(world.Inventory, IndexOf(world.Inventory, LootTables.RiftShard)));
        Assert.True(world.PowerUps.TryGrant(PowerUpKind.Health));
        Assert.True(world.Gear.TryGrant(CraftedGear.Whetstone));
        world.Milestones.Check(world.Skills);
        Assert.NotEmpty(world.Milestones.UnlockedIds);
        return world;
    }

    private static int IndexOf(Inventory inventory, Item item)
    {
        for (int i = 0; i < inventory.SlotCount; i++)
        {
            if (inventory.Slots[i]?.Item.Id == item.Id)
            {
                return i;
            }
        }

        return -1;
    }

    [Fact]
    public void Blank_AppliedAfterResetSlots_WipesEveryKindOfProgress()
    {
        World world = PlayedWorld();

        world.Inventory.ResetSlots();
        SaveApplyReport report = world.Load(SaveData.Blank(world.Skills, world.Shop));

        Assert.Empty(report.Warnings);
        Assert.All(world.Skills, s =>
        {
            Assert.Equal(XpCurve.MinLevel, s.Level);
            Assert.Equal(0, s.Xp);
            Assert.Equal(XpCurve.DefaultLevelCap, s.LevelCap);
        });
        Assert.Equal(Inventory.DefaultSlotCount, world.Inventory.SlotCount);
        Assert.All(world.Inventory.Slots, Assert.Null);
        Assert.Empty(world.Bank.Items);
        Assert.All(world.KeepSlots.Slots, Assert.Null);
        Assert.Equal(0, world.Weapon.Level);
        Assert.Equal(0, world.Bag.Level);
        Assert.Equal(0, world.PowerUps.Count(PowerUpKind.Health));
        Assert.Empty(world.Milestones.UnlockedIds);
        Assert.Empty(world.Gear.OwnedIds);
    }

    [Fact]
    public void Blank_StartsInTheHub_WithNoCooldown_AndSurvivesJson()
    {
        var world = new World();
        SaveData blank = SaveData.Blank(world.Skills, world.Shop);

        Assert.Equal(AreaLoader.HubId, blank.CurrentArea);
        Assert.Equal(0f, blank.HubTeleportCooldown);
        Assert.Equal(world.Skills.Count(), blank.Skills.Count);

        SaveLoadResult result = SaveSerializer.FromJson(SaveSerializer.ToJson(blank));
        Assert.Equal(SaveLoadStatus.Loaded, result.Status);
        Assert.Empty(new World().Load(result.Data!).Warnings);
    }

    [Fact]
    public void ResetSlots_EmptiesAndShrinks_AndFiresChanged()
    {
        var inventory = new Inventory();
        inventory.AddSlots(6);
        inventory.Add(LootTables.Coin, 50);
        int changes = 0;
        inventory.Changed += () => changes++;

        inventory.ResetSlots();

        Assert.Equal(Inventory.DefaultSlotCount, inventory.SlotCount);
        Assert.All(inventory.Slots, Assert.Null);
        Assert.Equal(1, changes);

        inventory.ResetSlots(5);
        Assert.Equal(5, inventory.SlotCount);
        Assert.Throws<ArgumentOutOfRangeException>(() => inventory.ResetSlots(0));
    }
}
