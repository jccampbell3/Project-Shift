using Shift.Core;

namespace Shift.Tests;

public class SaveDataTests
{
    /// <summary>A fresh copy of everything the game saves, set up the same way GameState does.</summary>
    private sealed class World
    {
        public SkillSet Skills { get; } = new();
        public Inventory Inventory { get; } = new();
        public Bank Bank { get; } = new();
        public KeepSlots KeepSlots { get; } = new();
        public UpgradeTrack Weapon { get; } = WeaponTiers.CreateTrack();
        public Shop Shop { get; }

        public World()
        {
            Shop = new Shop(Weapon);
            CombatSkill.AddTo(Skills);
            MiningSkill.AddTo(Skills);
            AgilitySkill.AddTo(Skills);
        }

        public SaveData Capture() => SaveData.Capture(Skills, Inventory, Bank, KeepSlots, Shop);

        public SaveApplyReport Load(SaveData data) =>
            data.ApplyTo(Skills, Inventory, Bank, KeepSlots, Shop, ItemCatalog.CreateDefault());
    }

    /// <summary>A world with progress in every part: skills, inventory, bank, keep slots and a weapon tier.</summary>
    private static World PlayedWorld()
    {
        var world = new World();
        world.Skills.AddXp(CombatSkill.SkillName, XpCurve.TotalXpForLevel(4) + 37);
        world.Skills.AddXp(MiningSkill.SkillName, 55);

        world.Inventory.Add(LootTables.Coin, 200);
        world.Inventory.Add(LootTables.CopperOre, 30);
        Assert.Equal(PurchaseResult.Purchased, world.Shop.TryPurchase(WeaponTiers.TrackId, world.Inventory));

        world.Inventory.Add(LootTables.RiftShard, 4);
        world.Inventory.Add(LootTables.VoidBlade, 1);
        Assert.Equal(0, world.Inventory.Add(LootTables.CopperOre, 12));
        Assert.True(world.Bank.Deposit(world.Inventory, LootTables.CopperOre, 12));

        int bladeSlot = IndexOf(world.Inventory, LootTables.VoidBlade);
        Assert.True(world.KeepSlots.StoreFrom(world.Inventory, bladeSlot));
        return world;
    }

    private static int IndexOf(Inventory inventory, Item item)
    {
        for (int i = 0; i < inventory.SlotCount; i++)
        {
            if (inventory.Slots[i] is { } stack && stack.Item.Id == item.Id)
            {
                return i;
            }
        }

        return -1;
    }

    private static void AssertSameProgress(World expected, World actual)
    {
        foreach (var skill in expected.Skills)
        {
            var loaded = actual.Skills.Get(skill.Name);
            Assert.Equal(skill.Level, loaded.Level);
            Assert.Equal(skill.Xp, loaded.Xp);
            Assert.Equal(skill.LevelCap, loaded.LevelCap);
        }

        Assert.Equal(expected.Inventory.Slots, actual.Inventory.Slots);
        Assert.Equal(expected.Bank.Items, actual.Bank.Items);
        Assert.Equal(expected.KeepSlots.Slots, actual.KeepSlots.Slots);
        Assert.Equal(expected.Weapon.Level, actual.Weapon.Level);
    }

    // --- Round trip ---

    [Fact]
    public void RoundTrip_ThroughJson_RestoresEverything()
    {
        var original = PlayedWorld();

        string json = SaveSerializer.ToJson(original.Capture());
        var result = SaveSerializer.FromJson(json);
        var reloaded = new World();
        var report = reloaded.Load(result.Data!);

        Assert.Equal(SaveLoadStatus.Loaded, result.Status);
        Assert.Empty(report.Warnings);
        AssertSameProgress(original, reloaded);
    }

    [Fact]
    public void RoundTrip_RestoresTheExactValues()
    {
        var original = PlayedWorld();
        var reloaded = new World();

        reloaded.Load(SaveSerializer.FromJson(SaveSerializer.ToJson(original.Capture())).Data!);

        Assert.Equal(original.Skills.Get(CombatSkill.SkillName).Level, reloaded.Skills.Get(CombatSkill.SkillName).Level);
        Assert.True(reloaded.Skills.Get(CombatSkill.SkillName).Level > 1);
        Assert.Equal(1, reloaded.Weapon.Level);
        Assert.Equal("Copper Sword", reloaded.Weapon.CurrentName);
        Assert.Equal(12, reloaded.Bank.Count(LootTables.CopperOre));
        Assert.Equal(1, reloaded.KeepSlots.Count(LootTables.VoidBlade));
        Assert.Equal(4, reloaded.Inventory.Count(LootTables.RiftShard));
        Assert.Equal(180, reloaded.Inventory.Count(LootTables.Coin));
    }

    [Fact]
    public void RoundTrip_KeepsInventorySlotPositions()
    {
        var original = new World();
        original.Inventory.Add(LootTables.Coin, 5);
        original.Inventory.Add(LootTables.RiftShard, 2);
        original.Inventory.Add(LootTables.CopperOre, 3);
        original.Inventory.TakeSlot(1);
        var reloaded = new World();

        reloaded.Load(original.Capture());

        Assert.Equal(original.Inventory.Slots, reloaded.Inventory.Slots);
        Assert.Null(reloaded.Inventory.Slots[1]);
        Assert.Equal(LootTables.CopperOre, reloaded.Inventory.Slots[2]!.Value.Item);
    }

    [Fact]
    public void RoundTrip_KeepsExtraInventorySlots()
    {
        var original = new World();
        original.Inventory.AddSlots(5);
        original.Inventory.Add(LootTables.Coin, 1);
        var reloaded = new World();

        reloaded.Load(original.Capture());

        Assert.Equal(Inventory.DefaultSlotCount + 5, reloaded.Inventory.SlotCount);
    }

    [Fact]
    public void RoundTrip_KeepsAnUnlockedLevelCap()
    {
        var original = new World();
        original.Skills.Get(CombatSkill.SkillName).UnlockCap(XpCurve.MaxLevel);
        var reloaded = new World();

        reloaded.Load(original.Capture());

        Assert.Equal(XpCurve.MaxLevel, reloaded.Skills.Get(CombatSkill.SkillName).LevelCap);
    }

    [Fact]
    public void RoundTrip_OfANewGame_StaysANewGame()
    {
        var original = new World();
        var reloaded = new World();

        var report = reloaded.Load(SaveSerializer.FromJson(SaveSerializer.ToJson(original.Capture())).Data!);

        Assert.Empty(report.Warnings);
        AssertSameProgress(original, reloaded);
        Assert.All(reloaded.Skills, skill => Assert.Equal(1, skill.Level));
    }

    // --- Applying replaces what was there ---

    [Fact]
    public void Apply_ReplacesExistingInventoryBankAndKeepSlots()
    {
        var empty = new World().Capture();
        var played = PlayedWorld();

        played.Load(empty);

        Assert.All(played.Inventory.Slots, slot => Assert.Null(slot));
        Assert.True(played.Bank.IsEmpty);
        Assert.Equal(KeepSlots.DefaultSlotCount, played.KeepSlots.FreeSlots);
        Assert.Equal(0, played.Weapon.Level);
    }

    [Fact]
    public void Apply_DoesNotFireLevelUpOrPurchaseEvents()
    {
        var save = PlayedWorld().Capture();
        var reloaded = new World();
        int levelUps = 0;
        int weaponChanges = 0;
        reloaded.Skills.SkillLeveledUp += (_, _) => levelUps++;
        reloaded.Weapon.Changed += () => weaponChanges++;

        reloaded.Load(save);

        Assert.Equal(0, levelUps);
        Assert.Equal(0, weaponChanges);
    }

    [Fact]
    public void Apply_FiresChangedSoScreensRefresh()
    {
        var save = PlayedWorld().Capture();
        var reloaded = new World();
        int inventoryChanges = 0;
        int bankChanges = 0;
        int keepChanges = 0;
        reloaded.Inventory.Changed += () => inventoryChanges++;
        reloaded.Bank.Changed += () => bankChanges++;
        reloaded.KeepSlots.Changed += () => keepChanges++;

        reloaded.Load(save);

        Assert.True(inventoryChanges > 0);
        Assert.True(bankChanges > 0);
        Assert.True(keepChanges > 0);
    }

    // --- Bad values in a readable save ---

    [Fact]
    public void Apply_SkipsUnknownItems_AndKeepsTheRest()
    {
        var save = new World().Capture();
        save.Inventory.Add(new SlotSave { Slot = 0, ItemId = "dragon_egg", Count = 1 });
        save.Inventory.Add(new SlotSave { Slot = 1, ItemId = "coin", Count = 7 });
        save.Bank.Add(new StackSave { ItemId = "dragon_egg", Count = 3 });
        var world = new World();

        var report = world.Load(save);

        Assert.Null(world.Inventory.Slots[0]);
        Assert.Equal(7, world.Inventory.Count(LootTables.Coin));
        Assert.True(world.Bank.IsEmpty);
        Assert.Equal(2, report.Warnings.Count);
    }

    [Fact]
    public void Apply_SkipsBadSlotNumbers()
    {
        var save = new World().Capture();
        save.Inventory.Add(new SlotSave { Slot = -1, ItemId = "coin", Count = 1 });
        save.Inventory.Add(new SlotSave { Slot = 999, ItemId = "coin", Count = 1 });
        save.KeepSlots.Add(new SlotSave { Slot = KeepSlots.DefaultSlotCount, ItemId = "coin", Count = 1 });
        var world = new World();

        var report = world.Load(save);

        Assert.Equal(0, world.Inventory.Count(LootTables.Coin));
        Assert.Equal(0, world.KeepSlots.Count(LootTables.Coin));
        Assert.Equal(3, report.Warnings.Count);
    }

    [Fact]
    public void Apply_SkipsASecondStackInTheSameSlot()
    {
        var save = new World().Capture();
        save.Inventory.Add(new SlotSave { Slot = 0, ItemId = "coin", Count = 5 });
        save.Inventory.Add(new SlotSave { Slot = 0, ItemId = "rift_shard", Count = 5 });
        var world = new World();

        var report = world.Load(save);

        Assert.Equal(5, world.Inventory.Count(LootTables.Coin));
        Assert.Equal(0, world.Inventory.Count(LootTables.RiftShard));
        Assert.Single(report.Warnings);
    }

    [Fact]
    public void Apply_SkipsZeroAndNegativeCounts()
    {
        var save = new World().Capture();
        save.Inventory.Add(new SlotSave { Slot = 0, ItemId = "coin", Count = 0 });
        save.Bank.Add(new StackSave { ItemId = "coin", Count = -50 });
        var world = new World();

        var report = world.Load(save);

        Assert.Equal(0, world.Inventory.Count(LootTables.Coin));
        Assert.True(world.Bank.IsEmpty);
        Assert.Equal(2, report.Warnings.Count);
    }

    [Fact]
    public void Apply_ClampsAStackAboveItsMaxSize()
    {
        var save = new World().Capture();
        save.Inventory.Add(new SlotSave { Slot = 0, ItemId = "void_blade", Count = 5 });
        var world = new World();

        var report = world.Load(save);

        Assert.Equal(1, world.Inventory.Count(LootTables.VoidBlade));
        Assert.Single(report.Warnings);
    }

    [Fact]
    public void Apply_MergesDuplicateBankEntries()
    {
        var save = new World().Capture();
        save.Bank.Add(new StackSave { ItemId = "coin", Count = 10 });
        save.Bank.Add(new StackSave { ItemId = "coin", Count = 15 });
        var world = new World();

        world.Load(save);

        Assert.Single(world.Bank.Items);
        Assert.Equal(25, world.Bank.Count(LootTables.Coin));
    }

    [Fact]
    public void Apply_ClampsSkillValuesOutOfRange()
    {
        var save = new World().Capture();
        var combat = save.Skills.First(s => s!.Name == CombatSkill.SkillName)!;
        combat.Level = 99;
        combat.Xp = -5;
        combat.LevelCap = 0;
        var mining = save.Skills.First(s => s!.Name == MiningSkill.SkillName)!;
        mining.Level = 2;
        mining.Xp = 1_000_000;
        var world = new World();

        var report = world.Load(save);

        var loadedCombat = world.Skills.Get(CombatSkill.SkillName);
        Assert.Equal(XpCurve.DefaultLevelCap, loadedCombat.LevelCap);
        Assert.Equal(XpCurve.DefaultLevelCap, loadedCombat.Level);
        Assert.Equal(0, loadedCombat.Xp);
        var loadedMining = world.Skills.Get(MiningSkill.SkillName);
        Assert.Equal(2, loadedMining.Level);
        Assert.Equal(XpCurve.XpToNextLevel(2) - 1, loadedMining.Xp);
        Assert.Equal(2, report.Warnings.Count);
    }

    [Fact]
    public void Apply_ClampsUpgradeLevelOutOfRange()
    {
        var save = new World().Capture();
        save.Upgrades[0]!.Level = 50;
        var world = new World();

        var report = world.Load(save);

        Assert.Equal(world.Weapon.MaxLevel, world.Weapon.Level);
        Assert.Single(report.Warnings);
    }

    [Fact]
    public void Apply_SkipsUnknownSkillsAndUpgrades()
    {
        var save = new World().Capture();
        save.Skills.Add(new SkillSave { Name = "Fishing", Level = 5, LevelCap = 15 });
        save.Upgrades.Add(new UpgradeSave { TrackId = "armor", Level = 2 });
        var world = new World();

        var report = world.Load(save);

        Assert.False(world.Skills.Contains("Fishing"));
        Assert.Equal(2, report.Warnings.Count);
    }

    [Fact]
    public void Apply_HandlesNullListsAndNullEntries()
    {
        var save = new SaveData
        {
            Skills = null!,
            Inventory = new List<SlotSave?> { null },
            Bank = new List<StackSave?> { null },
            KeepSlots = null!,
            Upgrades = new List<UpgradeSave?> { null },
        };
        var world = PlayedWorld();

        var report = world.Load(save);

        Assert.All(world.Inventory.Slots, slot => Assert.Null(slot));
        Assert.True(world.Bank.IsEmpty);
        Assert.Equal(3, report.Warnings.Count);
    }

    [Fact]
    public void Apply_LeavesSkillsTheSaveDoesNotMention()
    {
        var world = PlayedWorld();
        int combatLevel = world.Skills.Get(CombatSkill.SkillName).Level;
        var save = new World().Capture();
        save.Skills.RemoveAll(s => s!.Name == CombatSkill.SkillName);

        world.Load(save);

        Assert.Equal(combatLevel, world.Skills.Get(CombatSkill.SkillName).Level);
    }

    // --- Item catalog ---

    [Fact]
    public void DefaultCatalog_KnowsEveryGameItem()
    {
        var catalog = ItemCatalog.CreateDefault();

        foreach (var item in new[] { LootTables.Coin, LootTables.CopperOre, LootTables.RiftShard, LootTables.ShiftCrystal, LootTables.VoidBlade, MiningSkill.CopperOre, ForagingSkill.Herb, ForagingSkill.Wood, MiningSkill.IronOre, MiningSkill.Obsidian, ForagingSkill.Glowcap, ForagingSkill.EmberBloom })
        {
            Assert.True(catalog.TryGet(item.Id, out var found));
            Assert.Equal(item, found);
        }
    }

    [Fact]
    public void Catalog_RejectsDuplicateIds()
    {
        var catalog = new ItemCatalog(LootTables.Coin);

        Assert.Throws<ArgumentException>(() => catalog.Add(new Item("coin", "Other Coin")));
    }

    [Fact]
    public void Catalog_TryGet_UnknownOrNullId_ReturnsFalse()
    {
        var catalog = ItemCatalog.CreateDefault();

        Assert.False(catalog.TryGet("nothing", out _));
        Assert.False(catalog.TryGet(null, out _));
    }

    [Fact]
    public void Capture_StoresTheCurrentAreaAndTheHubTeleportCooldown()
    {
        var game = new World();
        SaveData data = SaveData.Capture(game.Skills, game.Inventory, game.Bank, game.KeepSlots, game.Shop, "caves_depths", 42f);

        Assert.Equal("caves_depths", data.CurrentArea);
        Assert.Equal(42f, data.HubTeleportCooldown);
        Assert.Null(game.Capture().CurrentArea);
    }
}
