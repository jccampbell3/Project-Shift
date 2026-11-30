using Shift.Core;

namespace Shift.Tests;

public class ForagingSkillTests
{
    private static ForagingSkill ForagingAtLevel(int level)
    {
        var foraging = ForagingSkill.AddTo(new SkillSet());
        foraging.Skill.AddXp(XpCurve.TotalXpForLevel(level));
        return foraging;
    }

    // ---- Setup ----

    [Fact]
    public void AddTo_AddsLevelOneForagingSkillToSet()
    {
        var skills = new SkillSet();

        var foraging = ForagingSkill.AddTo(skills);

        Assert.True(skills.Contains(ForagingSkill.SkillName));
        Assert.Same(skills.Get(ForagingSkill.SkillName), foraging.Skill);
        Assert.Equal(1, foraging.Level);
    }

    [Fact]
    public void AddTo_CalledTwice_ReusesExistingSkill()
    {
        var skills = new SkillSet();

        var first = ForagingSkill.AddTo(skills);
        var second = ForagingSkill.AddTo(skills);

        Assert.Equal(1, skills.Count);
        Assert.Same(first.Skill, second.Skill);
    }

    [Fact]
    public void AddTo_SitsAlongsideOtherSkills()
    {
        var skills = new SkillSet();

        CombatSkill.AddTo(skills);
        MiningSkill.AddTo(skills);
        AgilitySkill.AddTo(skills);
        ForagingSkill.AddTo(skills);

        Assert.Equal(4, skills.Count);
    }

    [Fact]
    public void NullArguments_Throw()
    {
        var foraging = ForagingAtLevel(1);

        Assert.Throws<ArgumentNullException>(() => new ForagingSkill(null!));
        Assert.Throws<ArgumentNullException>(() => ForagingSkill.AddTo(null!));
        Assert.Throws<ArgumentNullException>(() => foraging.GatherTimeFor(null!));
        Assert.Throws<ArgumentNullException>(() => foraging.StartForaging(null!, new Inventory()));
        Assert.Throws<ArgumentNullException>(() => foraging.StartForaging(ForagingSkill.CreatePlantNode(), null!));
    }

    // ---- Nodes ----

    [Fact]
    public void CreatePlantNode_UsesDefaults()
    {
        var node = ForagingSkill.CreatePlantNode();

        Assert.Equal(ForagingSkill.Herb, node.Yield);
        Assert.Equal(ForagingSkill.DefaultPlantYield, node.YieldAmount);
        Assert.Equal(ForagingSkill.DefaultPlantGatherTime, node.BaseGatherTime);
        Assert.Equal(ForagingSkill.DefaultPlantRespawnTime, node.RespawnTime);
        Assert.Equal(ForagingSkill.DefaultPlantXp, node.XpReward);
    }

    [Fact]
    public void CreateTreeNode_UsesDefaults()
    {
        var node = ForagingSkill.CreateTreeNode();

        Assert.Equal(ForagingSkill.Wood, node.Yield);
        Assert.Equal(ForagingSkill.DefaultTreeYield, node.YieldAmount);
        Assert.Equal(ForagingSkill.DefaultTreeGatherTime, node.BaseGatherTime);
        Assert.Equal(ForagingSkill.DefaultTreeRespawnTime, node.RespawnTime);
        Assert.Equal(ForagingSkill.DefaultTreeXp, node.XpReward);
    }

    [Fact]
    public void CreateNodes_AcceptCustomValues()
    {
        var plant = ForagingSkill.CreatePlantNode(1f, 2f, 4);
        var tree = ForagingSkill.CreateTreeNode(5f, 6f, 7);

        Assert.Equal((1f, 2f, 4), (plant.BaseGatherTime, plant.RespawnTime, plant.XpReward));
        Assert.Equal((5f, 6f, 7), (tree.BaseGatherTime, tree.RespawnTime, tree.XpReward));
    }

    [Fact]
    public void TreeIsSlowerThanPlantButGivesMore()
    {
        var plant = ForagingSkill.CreatePlantNode();
        var tree = ForagingSkill.CreateTreeNode();

        Assert.True(tree.BaseGatherTime > plant.BaseGatherTime);
        Assert.True(tree.YieldAmount > plant.YieldAmount);
        Assert.True(tree.XpReward > plant.XpReward);
    }

    [Fact]
    public void ForagingXp_IsSmallerThanAnEnemyKill()
    {
        Assert.True(ForagingSkill.DefaultPlantXp < CombatSkill.DefaultKillXp);
        Assert.True(ForagingSkill.DefaultTreeXp < CombatSkill.DefaultKillXp);
    }

    [Fact]
    public void HerbAndWood_HaveDistinctIds()
    {
        Assert.Equal("herb", ForagingSkill.Herb.Id);
        Assert.Equal("wood", ForagingSkill.Wood.Id);
    }

    // ---- Foraging ----

    [Fact]
    public void ForagingPlant_GivesHerbAndForagingXp()
    {
        var foraging = ForagingAtLevel(1);
        var inventory = new Inventory();
        var node = ForagingSkill.CreatePlantNode();

        Assert.Equal(GatherStartResult.Started, foraging.StartForaging(node, inventory));
        Assert.True(node.Update(ForagingSkill.DefaultPlantGatherTime));

        Assert.Equal(ForagingSkill.DefaultPlantYield, inventory.Count(ForagingSkill.Herb));
        Assert.Equal(ForagingSkill.DefaultPlantXp, foraging.Skill.Xp);
        Assert.Equal(ResourceNodeState.Depleted, node.State);
    }

    [Fact]
    public void ForagingTree_GivesWoodAndForagingXp()
    {
        var foraging = ForagingAtLevel(1);
        var inventory = new Inventory();
        var node = ForagingSkill.CreateTreeNode();

        Assert.Equal(GatherStartResult.Started, foraging.StartForaging(node, inventory));
        Assert.True(node.Update(ForagingSkill.DefaultTreeGatherTime));

        Assert.Equal(ForagingSkill.DefaultTreeYield, inventory.Count(ForagingSkill.Wood));
        Assert.Equal(ForagingSkill.DefaultTreeXp, foraging.Skill.Xp);
    }

    [Fact]
    public void Foraging_DoesNotGiveMiningXp()
    {
        var skills = new SkillSet();
        var mining = MiningSkill.AddTo(skills);
        var foraging = ForagingSkill.AddTo(skills);
        var node = ForagingSkill.CreatePlantNode();

        foraging.StartForaging(node, new Inventory());
        node.Update(ForagingSkill.DefaultPlantGatherTime);

        Assert.Equal(0, mining.Skill.Xp);
        Assert.Equal(ForagingSkill.DefaultPlantXp, foraging.Skill.Xp);
    }

    [Fact]
    public void Foraging_NotFinished_GivesNothing()
    {
        var foraging = ForagingAtLevel(1);
        var inventory = new Inventory();
        var node = ForagingSkill.CreateTreeNode();

        foraging.StartForaging(node, inventory);

        Assert.False(node.Update(ForagingSkill.DefaultTreeGatherTime / 2f));
        Assert.Equal(0, inventory.Count(ForagingSkill.Wood));
        Assert.Equal(0, foraging.Skill.Xp);
    }

    [Fact]
    public void Foraging_DepletedNode_DoesNotStartUntilRespawn()
    {
        var foraging = ForagingAtLevel(1);
        var inventory = new Inventory();
        var node = ForagingSkill.CreatePlantNode();

        foraging.StartForaging(node, inventory);
        node.Update(ForagingSkill.DefaultPlantGatherTime);

        Assert.Equal(GatherStartResult.Depleted, foraging.StartForaging(node, inventory));

        node.Update(ForagingSkill.DefaultPlantRespawnTime);

        Assert.Equal(GatherStartResult.Started, foraging.StartForaging(node, inventory));
    }

    [Fact]
    public void Foraging_FullInventory_DoesNotStart()
    {
        var foraging = ForagingAtLevel(1);
        var inventory = new Inventory(1);
        inventory.Add(LootTables.Coin, 1);

        Assert.Equal(GatherStartResult.InventoryFull, foraging.StartForaging(ForagingSkill.CreateTreeNode(), inventory));
    }

    [Theory]
    [InlineData(1, 2f, 4f)]
    [InlineData(15, 1f, 2f)]
    public void GatherTimeFor_ScalesWithLevel(int level, float plantSeconds, float treeSeconds)
    {
        var foraging = ForagingAtLevel(level);

        Assert.Equal(plantSeconds, foraging.GatherTimeFor(ForagingSkill.CreatePlantNode()), 4);
        Assert.Equal(treeSeconds, foraging.GatherTimeFor(ForagingSkill.CreateTreeNode()), 4);
    }

    [Fact]
    public void HigherForagingLevel_ForagesFaster()
    {
        var node = ForagingSkill.CreateTreeNode();

        Assert.True(ForagingAtLevel(10).GatherTimeFor(node) < ForagingAtLevel(5).GatherTimeFor(node));
    }

    [Fact]
    public void HigherForagingLevel_FinishesSoonerInPractice()
    {
        var foraging = ForagingAtLevel(15);
        var inventory = new Inventory();
        var node = ForagingSkill.CreateTreeNode();

        foraging.StartForaging(node, inventory);

        // Half the level 1 time is enough at level 15.
        Assert.True(node.Update(ForagingSkill.DefaultTreeGatherTime / 2f));
        Assert.Equal(ForagingSkill.DefaultTreeYield, inventory.Count(ForagingSkill.Wood));
    }

    // ---- Saving ----

    [Fact]
    public void ForagingProgressAndItems_SurviveSaveAndLoad()
    {
        static (SkillSet, Inventory, Bank, KeepSlots, Shop) NewWorld()
        {
            var skills = new SkillSet();
            ForagingSkill.AddTo(skills);
            return (skills, new Inventory(), new Bank(), new KeepSlots(), new Shop(WeaponTiers.CreateTrack()));
        }

        var (skills, inventory, bank, keep, shop) = NewWorld();
        skills.AddXp(ForagingSkill.SkillName, XpCurve.TotalXpForLevel(3) + 4);
        inventory.Add(ForagingSkill.Herb, 7);
        inventory.Add(ForagingSkill.Wood, 12);
        Assert.True(bank.Deposit(inventory, ForagingSkill.Wood, 5));

        string json = SaveSerializer.ToJson(SaveData.Capture(skills, inventory, bank, keep, shop));
        var loaded = SaveSerializer.FromJson(json);

        var (skills2, inventory2, bank2, keep2, shop2) = NewWorld();
        loaded.Data!.ApplyTo(skills2, inventory2, bank2, keep2, shop2, ItemCatalog.CreateDefault());

        Assert.Equal(skills.Get(ForagingSkill.SkillName).Level, skills2.Get(ForagingSkill.SkillName).Level);
        Assert.Equal(skills.Get(ForagingSkill.SkillName).Xp, skills2.Get(ForagingSkill.SkillName).Xp);
        Assert.Equal(7, inventory2.Count(ForagingSkill.Herb));
        Assert.Equal(7, inventory2.Count(ForagingSkill.Wood));
        Assert.Equal(5, bank2.Count(ForagingSkill.Wood));
    }
}
