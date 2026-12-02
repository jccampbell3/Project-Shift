using Shift.Core;

namespace Shift.Tests;

internal static class CraftingTestHelpers
{
    /// <summary>A skill set with the four game skills.</summary>
    public static SkillSet NewSkills()
    {
        var skills = new SkillSet();
        CombatSkill.AddTo(skills);
        MiningSkill.AddTo(skills);
        ForagingSkill.AddTo(skills);
        AgilitySkill.AddTo(skills);
        return skills;
    }

    /// <summary>Adds XP until the skill reaches <paramref name="level"/>.</summary>
    public static void LevelTo(SkillSet skills, string name, int level)
    {
        Skill skill = skills.Get(name);
        while (skill.Level < level)
        {
            skill.AddXp(skill.XpRemaining);
        }
    }
}

public class MilestoneTests
{
    [Fact]
    public void Default_HasOneMilestonePerSkill_AtLevelFive()
    {
        var milestones = Milestones.CreateDefault();

        Assert.Equal(4, milestones.All.Count);
        Assert.Equal(
            new[] { ForagingSkill.SkillName, MiningSkill.SkillName, CombatSkill.SkillName, AgilitySkill.SkillName },
            milestones.All.Select(m => m.SkillName));
        Assert.All(milestones.All, m => Assert.Equal(5, m.Level));
    }

    [Fact]
    public void Default_EachMilestoneUnlocksARealRecipe()
    {
        var recipeIds = Recipes.All.Select(r => r.Id).ToHashSet();

        Assert.All(Milestones.CreateDefault().All, m => Assert.Contains(m.RecipeId, recipeIds));
    }

    [Fact]
    public void Default_MiningFiveUnlocksTheIronPickaxe()
    {
        Milestone? milestone = Milestones.CreateDefault().ForRecipe(Recipes.IronPickaxeId);

        Assert.NotNull(milestone);
        Assert.Equal("Mining 5", milestone!.Requirement);
    }

    [Fact]
    public void NewMilestones_AreAllLocked()
    {
        var milestones = Milestones.CreateDefault();

        Assert.Empty(milestones.UnlockedIds);
        Assert.All(milestones.All, m => Assert.False(milestones.IsUnlocked(m.Id)));
    }

    [Fact]
    public void Check_BelowTheLevel_UnlocksNothing()
    {
        var skills = CraftingTestHelpers.NewSkills();
        CraftingTestHelpers.LevelTo(skills, MiningSkill.SkillName, 4);
        var milestones = Milestones.CreateDefault();

        Assert.Empty(milestones.Check(skills));
        Assert.False(milestones.IsUnlocked("mining_5"));
    }

    [Fact]
    public void Check_AtTheLevel_UnlocksItAndFiresOnce()
    {
        var skills = CraftingTestHelpers.NewSkills();
        var milestones = Milestones.CreateDefault();
        var fired = new List<string>();
        milestones.Unlocked += m => fired.Add(m.Id);

        CraftingTestHelpers.LevelTo(skills, MiningSkill.SkillName, 5);
        IReadOnlyList<Milestone> first = milestones.Check(skills);
        IReadOnlyList<Milestone> second = milestones.Check(skills);

        Assert.Equal(new[] { "mining_5" }, first.Select(m => m.Id));
        Assert.Empty(second);
        Assert.Equal(new[] { "mining_5" }, fired);
        Assert.True(milestones.IsUnlocked("mining_5"));
    }

    [Fact]
    public void Watch_UnlocksOnLevelUp_ExactlyOnce_EvenWhenTheSkillKeepsLeveling()
    {
        var skills = CraftingTestHelpers.NewSkills();
        var milestones = Milestones.CreateDefault();
        milestones.Watch(skills);
        int fired = 0;
        milestones.Unlocked += _ => fired++;

        CraftingTestHelpers.LevelTo(skills, CombatSkill.SkillName, 8);

        Assert.Equal(1, fired);
        Assert.True(milestones.IsUnlocked("combat_5"));
    }

    [Fact]
    public void Watch_OtherSkillsLevelingUp_DoesNotRefireAnUnlockedMilestone()
    {
        var skills = CraftingTestHelpers.NewSkills();
        var milestones = Milestones.CreateDefault();
        milestones.Watch(skills);
        var fired = new List<string>();
        milestones.Unlocked += m => fired.Add(m.Id);

        CraftingTestHelpers.LevelTo(skills, AgilitySkill.SkillName, 5);
        CraftingTestHelpers.LevelTo(skills, ForagingSkill.SkillName, 5);
        CraftingTestHelpers.LevelTo(skills, MiningSkill.SkillName, 3);

        Assert.Equal(new[] { "agility_5", "foraging_5" }, fired);
    }

    [Fact]
    public void Check_SeveralReachedAtOnce_UnlocksThemAll()
    {
        var skills = CraftingTestHelpers.NewSkills();
        CraftingTestHelpers.LevelTo(skills, MiningSkill.SkillName, 6);
        CraftingTestHelpers.LevelTo(skills, ForagingSkill.SkillName, 5);
        var milestones = Milestones.CreateDefault();

        IReadOnlyList<Milestone> unlocked = milestones.Check(skills);

        Assert.Equal(new[] { "foraging_5", "mining_5" }, unlocked.Select(m => m.Id));
    }

    [Fact]
    public void Check_MissingSkill_UnlocksNothing()
    {
        var milestones = Milestones.CreateDefault();

        Assert.Empty(milestones.Check(new SkillSet()));
    }

    [Fact]
    public void Constructor_RepeatedId_Throws()
    {
        var a = new Milestone("x", "Mining", 5, "r1");
        var b = new Milestone("x", "Combat", 5, "r2");

        Assert.Throws<ArgumentException>(() => new Milestones(a, b));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(XpCurve.MaxLevel + 1)]
    public void Milestone_UnreachableLevel_Throws(int level)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Milestone("x", "Mining", level, "r"));
    }
}

public class CraftedGearTests
{
    [Fact]
    public void NewGear_OwnsNothing_AndGivesNoBonus()
    {
        var gear = new CraftedGear();

        Assert.Empty(gear.OwnedIds);
        Assert.Equal(1f, gear.MiningSpeedMultiplier);
        Assert.Equal(0, gear.BonusDamage);
        Assert.Equal(1f, gear.DashCooldownMultiplier);
    }

    [Fact]
    public void EachPiece_GivesItsBonus()
    {
        var gear = new CraftedGear();

        gear.TryGrant(CraftedGear.IronPickaxe);
        gear.TryGrant(CraftedGear.Whetstone);
        gear.TryGrant(CraftedGear.RiftBoots);

        Assert.Equal(1.25f, gear.MiningSpeedMultiplier);
        Assert.Equal(2, gear.BonusDamage);
        Assert.Equal(0.75f, gear.DashCooldownMultiplier);
    }

    [Fact]
    public void TryGrant_Twice_OnlyAddsOnce()
    {
        var gear = new CraftedGear();
        int changes = 0;
        gear.Changed += () => changes++;

        Assert.True(gear.TryGrant(CraftedGear.Whetstone));
        Assert.False(gear.TryGrant(CraftedGear.Whetstone));

        Assert.Equal(1, changes);
        Assert.Equal(new[] { CraftedGear.Whetstone }, gear.OwnedIds);
    }

    [Fact]
    public void TryGrant_UnknownId_ReturnsFalse()
    {
        Assert.False(new CraftedGear().TryGrant("golden_spoon"));
    }
}

public class ConsumablesTests
{
    [Fact]
    public void HealAmounts_AreSalve25AndTonic60()
    {
        Assert.Equal(25, Consumables.HealAmount(Consumables.HealingSalve));
        Assert.Equal(60, Consumables.HealAmount(Consumables.GlowcapTonic));
        Assert.Equal(0, Consumables.HealAmount(ForagingSkill.Herb));
    }

    [Fact]
    public void TryUseBestHealing_PicksTheTonicFirst()
    {
        var inventory = new Inventory();
        inventory.Add(Consumables.HealingSalve, 2);
        inventory.Add(Consumables.GlowcapTonic, 1);
        var health = new Health(100);
        health.TakeDamage(90);

        Item? used = Consumables.TryUseBestHealing(inventory, health);

        Assert.Equal(Consumables.GlowcapTonic, used);
        Assert.Equal(70, health.CurrentHealth);
        Assert.Equal(0, inventory.Count(Consumables.GlowcapTonic));
        Assert.Equal(2, inventory.Count(Consumables.HealingSalve));
    }

    [Fact]
    public void TryUseBestHealing_UsesASalveWhenThatIsAllThereIs()
    {
        var inventory = new Inventory();
        inventory.Add(Consumables.HealingSalve, 1);
        var health = new Health(100);
        health.TakeDamage(10);

        Assert.Equal(Consumables.HealingSalve, Consumables.TryUseBestHealing(inventory, health));
        Assert.Equal(100, health.CurrentHealth);
        Assert.False(inventory.Contains(Consumables.HealingSalve));
    }

    [Fact]
    public void TryUseBestHealing_AtFullHealth_UsesNothing()
    {
        var inventory = new Inventory();
        inventory.Add(Consumables.HealingSalve, 1);

        Assert.Null(Consumables.TryUseBestHealing(inventory, new Health(100)));
        Assert.Equal(1, inventory.Count(Consumables.HealingSalve));
    }

    [Fact]
    public void TryUseBestHealing_WithNoHealingItem_UsesNothing()
    {
        var inventory = new Inventory();
        inventory.Add(ForagingSkill.Herb, 5);
        var health = new Health(100);
        health.TakeDamage(50);

        Assert.Null(Consumables.TryUseBestHealing(inventory, health));
        Assert.Equal(50, health.CurrentHealth);
    }

    [Fact]
    public void Consumables_AreInTheItemCatalog()
    {
        var catalog = ItemCatalog.CreateDefault();

        Assert.True(catalog.TryGet("healing_salve", out _));
        Assert.True(catalog.TryGet("glowcap_tonic", out _));
    }
}

public class WorkbenchTests
{
    private static Workbench NewBench(out Milestones milestones, out CraftedGear gear)
    {
        milestones = Milestones.CreateDefault();
        gear = new CraftedGear();
        return new Workbench(milestones, gear);
    }

    private static void Unlock(Milestones milestones, string skillName)
    {
        var skills = CraftingTestHelpers.NewSkills();
        CraftingTestHelpers.LevelTo(skills, skillName, 5);
        milestones.Check(skills);
    }

    [Fact]
    public void Recipes_HaveTheAgreedCosts()
    {
        Assert.Equal(new[] { ("herb", 3), ("wood", 1) }, Recipes.HealingSalve.Cost.Select(c => (c.Item.Id, c.Amount)));
        Assert.Equal(new[] { ("glowcap", 2), ("herb", 1) }, Recipes.GlowcapTonic.Cost.Select(c => (c.Item.Id, c.Amount)));
        Assert.Equal(new[] { ("iron_ore", 5), ("wood", 3) }, Recipes.IronPickaxe.Cost.Select(c => (c.Item.Id, c.Amount)));
        Assert.Equal(new[] { ("obsidian", 3), ("copper_ore", 2) }, Recipes.Whetstone.Cost.Select(c => (c.Item.Id, c.Amount)));
        Assert.Equal(new[] { ("rift_shard", 2), ("ember_bloom", 2) }, Recipes.RiftBoots.Cost.Select(c => (c.Item.Id, c.Amount)));
    }

    [Fact]
    public void HealingSalve_IsKnownFromTheStart_AndTheRestAreLocked()
    {
        Workbench bench = NewBench(out _, out _);

        Assert.True(bench.IsUnlocked(Recipes.HealingSalve));
        Assert.Null(bench.RequiredMilestone(Recipes.HealingSalve));
        Assert.All(Recipes.All.Skip(1), r => Assert.False(bench.IsUnlocked(r)));
    }

    [Fact]
    public void TryCraft_HealingSalve_TakesTheCostAndGivesOneSalve()
    {
        Workbench bench = NewBench(out _, out _);
        var inventory = new Inventory();
        inventory.Add(ForagingSkill.Herb, 4);
        inventory.Add(ForagingSkill.Wood, 1);
        Recipe? crafted = null;
        bench.Crafted += r => crafted = r;

        Assert.Equal(CraftResult.Crafted, bench.TryCraft(Recipes.HealingSalve, inventory));

        Assert.Equal(1, inventory.Count(ForagingSkill.Herb));
        Assert.Equal(0, inventory.Count(ForagingSkill.Wood));
        Assert.Equal(1, inventory.Count(Consumables.HealingSalve));
        Assert.Equal(Recipes.HealingSalve, crafted);
    }

    [Fact]
    public void TryCraft_NotEnough_ChangesNothing()
    {
        Workbench bench = NewBench(out _, out _);
        var inventory = new Inventory();
        inventory.Add(ForagingSkill.Herb, 2);
        inventory.Add(ForagingSkill.Wood, 1);

        Assert.Equal(CraftResult.NotEnoughResources, bench.TryCraft(Recipes.HealingSalve, inventory));

        Assert.Equal(2, inventory.Count(ForagingSkill.Herb));
        Assert.Equal(1, inventory.Count(ForagingSkill.Wood));
    }

    [Fact]
    public void TryCraft_Locked_ChangesNothing()
    {
        Workbench bench = NewBench(out _, out CraftedGear gear);
        var inventory = new Inventory();
        inventory.Add(MiningSkill.IronOre, 5);
        inventory.Add(ForagingSkill.Wood, 3);

        Assert.Equal(CraftResult.Locked, bench.TryCraft(Recipes.IronPickaxe, inventory));

        Assert.False(gear.Has(CraftedGear.IronPickaxe));
        Assert.Equal(5, inventory.Count(MiningSkill.IronOre));
    }

    [Fact]
    public void TryCraft_AfterTheMilestone_GivesTheGearOnce()
    {
        Workbench bench = NewBench(out Milestones milestones, out CraftedGear gear);
        Unlock(milestones, MiningSkill.SkillName);
        var inventory = new Inventory();
        inventory.Add(MiningSkill.IronOre, 10);
        inventory.Add(ForagingSkill.Wood, 6);

        Assert.Equal(CraftResult.Crafted, bench.TryCraft(Recipes.IronPickaxe, inventory));
        Assert.Equal(CraftResult.AlreadyOwned, bench.TryCraft(Recipes.IronPickaxe, inventory));

        Assert.True(gear.Has(CraftedGear.IronPickaxe));
        Assert.Equal(5, inventory.Count(MiningSkill.IronOre));
        Assert.Equal(3, inventory.Count(ForagingSkill.Wood));
    }

    [Theory]
    [InlineData("Foraging", "glowcap_tonic")]
    [InlineData("Combat", "whetstone")]
    [InlineData("Agility", "rift_boots")]
    public void Milestone_UnlocksItsRecipe(string skillName, string recipeId)
    {
        Workbench bench = NewBench(out Milestones milestones, out _);
        Recipe recipe = Recipes.All.Single(r => r.Id == recipeId);

        Assert.False(bench.IsUnlocked(recipe));
        Unlock(milestones, skillName);
        Assert.True(bench.IsUnlocked(recipe));
    }

    [Fact]
    public void TryCraft_FullInventory_WhenPayingFreesASlot_StillCrafts()
    {
        Workbench bench = NewBench(out _, out _);
        var inventory = new Inventory(slotCount: 2);
        inventory.Add(ForagingSkill.Herb, 3);
        inventory.Add(ForagingSkill.Wood, 1);

        Assert.Equal(CraftResult.Crafted, bench.TryCraft(Recipes.HealingSalve, inventory));
        Assert.Equal(1, inventory.Count(Consumables.HealingSalve));
    }

    [Fact]
    public void TryCraft_FullInventory_WithNoRoom_GivesTheCostBack()
    {
        Workbench bench = NewBench(out _, out _);
        var inventory = new Inventory(slotCount: 3);
        inventory.Add(ForagingSkill.Herb, 10);
        inventory.Add(ForagingSkill.Wood, 5);
        inventory.Add(MiningSkill.IronOre, 1);

        Assert.Equal(CraftResult.InventoryFull, bench.TryCraft(Recipes.HealingSalve, inventory));

        Assert.Equal(10, inventory.Count(ForagingSkill.Herb));
        Assert.Equal(5, inventory.Count(ForagingSkill.Wood));
        Assert.False(inventory.Contains(Consumables.HealingSalve));
    }

    [Fact]
    public void Check_DoesNotChangeAnything()
    {
        Workbench bench = NewBench(out _, out _);
        var inventory = new Inventory();
        inventory.Add(ForagingSkill.Herb, 3);
        inventory.Add(ForagingSkill.Wood, 1);

        Assert.Equal(CraftResult.Crafted, bench.Check(Recipes.HealingSalve, inventory));
        Assert.Equal(3, inventory.Count(ForagingSkill.Herb));
    }
}

public class DashCooldownMultiplierTests
{
    [Fact]
    public void CooldownMultiplier_ScalesTheCooldown()
    {
        var dash = new Dash { CooldownMultiplier = CraftedGear.RiftBootsDashCooldown };

        dash.TryStart(1, 0, 1, onGround: true);

        Assert.Equal(DashStats.DefaultCooldown * 0.75f, dash.CooldownLeft, 4);
    }

    [Fact]
    public void CooldownMultiplier_Negative_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Dash { CooldownMultiplier = -1f });
    }
}

public class CraftingSaveTests
{
    private sealed class World
    {
        public SkillSet Skills { get; } = CraftingTestHelpers.NewSkills();
        public Inventory Inventory { get; } = new();
        public Bank Bank { get; } = new();
        public KeepSlots KeepSlots { get; } = new();
        public Shop Shop { get; } = new(WeaponTiers.CreateTrack());
        public Milestones Milestones { get; } = Milestones.CreateDefault();
        public CraftedGear Gear { get; } = new();

        public SaveData Capture() =>
            SaveData.Capture(Skills, Inventory, Bank, KeepSlots, Shop, milestones: Milestones, gear: Gear);

        public SaveApplyReport Load(SaveData data) =>
            data.ApplyTo(Skills, Inventory, Bank, KeepSlots, Shop, ItemCatalog.CreateDefault(), milestones: Milestones, gear: Gear);
    }

    [Fact]
    public void CurrentVersion_IsAtLeastFour()
    {
        Assert.True(SaveData.CurrentVersion >= 4);
    }

    [Fact]
    public void UnlocksGearAndConsumables_SurviveSavingAndReloading()
    {
        var before = new World();
        CraftingTestHelpers.LevelTo(before.Skills, MiningSkill.SkillName, 5);
        before.Milestones.Check(before.Skills);
        before.Gear.TryGrant(CraftedGear.IronPickaxe);
        before.Inventory.Add(Consumables.GlowcapTonic, 2);

        string json = SaveSerializer.ToJson(before.Capture());
        var after = new World();
        SaveApplyReport report = after.Load(SaveSerializer.FromJson(json).Data!);

        Assert.Empty(report.Warnings);
        Assert.Equal(new[] { "mining_5" }, after.Milestones.UnlockedIds);
        Assert.True(after.Gear.Has(CraftedGear.IronPickaxe));
        Assert.Equal(2, after.Inventory.Count(Consumables.GlowcapTonic));
    }

    [Fact]
    public void AfterReloading_AnUnlockedMilestoneDoesNotFireAgain()
    {
        var before = new World();
        CraftingTestHelpers.LevelTo(before.Skills, CombatSkill.SkillName, 5);
        before.Milestones.Check(before.Skills);

        var after = new World();
        after.Load(SaveSerializer.FromJson(SaveSerializer.ToJson(before.Capture())).Data!);
        int fired = 0;
        after.Milestones.Unlocked += _ => fired++;

        Assert.Empty(after.Milestones.Check(after.Skills));
        Assert.Equal(0, fired);
        Assert.True(after.Milestones.IsUnlocked("combat_5"));
    }

    [Fact]
    public void OldSave_WithoutTheLists_LoadsWithNothingUnlocked()
    {
        var world = new World();
        world.Gear.TryGrant(CraftedGear.Whetstone);
        var old = new SaveData { Version = 3, Milestones = null!, CraftedGear = null! };

        SaveApplyReport report = world.Load(old);

        Assert.Empty(report.Warnings);
        Assert.Empty(world.Milestones.UnlockedIds);
        Assert.Empty(world.Gear.OwnedIds);
    }

    [Fact]
    public void UnknownIds_AreSkippedWithWarnings()
    {
        var world = new World();
        var data = new SaveData
        {
            Milestones = new() { "mining_5", "fishing_99", null },
            CraftedGear = new() { "rift_boots", "golden_spoon" },
        };

        SaveApplyReport report = world.Load(data);

        Assert.Equal(3, report.Warnings.Count);
        Assert.Equal(new[] { "mining_5" }, world.Milestones.UnlockedIds);
        Assert.Equal(new[] { CraftedGear.RiftBoots }, world.Gear.OwnedIds);
    }
}
