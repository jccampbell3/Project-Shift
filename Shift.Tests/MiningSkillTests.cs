using Shift.Core;

namespace Shift.Tests;

public class MiningSkillTests
{
    private static MiningSkill MiningAtLevel(int level)
    {
        var mining = MiningSkill.AddTo(new SkillSet());
        mining.Skill.AddXp(XpCurve.TotalXpForLevel(level));
        return mining;
    }

    // ---- Setup ----

    [Fact]
    public void AddTo_AddsLevelOneMiningSkillToSet()
    {
        var skills = new SkillSet();

        var mining = MiningSkill.AddTo(skills);

        Assert.True(skills.Contains(MiningSkill.SkillName));
        Assert.Same(skills.Get(MiningSkill.SkillName), mining.Skill);
        Assert.Equal(1, mining.Level);
    }

    [Fact]
    public void AddTo_CalledTwice_ReusesExistingSkill()
    {
        var skills = new SkillSet();

        var first = MiningSkill.AddTo(skills);
        var second = MiningSkill.AddTo(skills);

        Assert.Equal(1, skills.Count);
        Assert.Same(first.Skill, second.Skill);
    }

    [Fact]
    public void AddTo_SitsAlongsideCombat()
    {
        var skills = new SkillSet();

        CombatSkill.AddTo(skills);
        MiningSkill.AddTo(skills);

        Assert.Equal(2, skills.Count);
    }

    [Fact]
    public void NullArguments_Throw()
    {
        var mining = MiningAtLevel(1);

        Assert.Throws<ArgumentNullException>(() => new MiningSkill(null!));
        Assert.Throws<ArgumentNullException>(() => MiningSkill.AddTo(null!));
        Assert.Throws<ArgumentNullException>(() => mining.GatherTimeFor(null!));
        Assert.Throws<ArgumentNullException>(() => mining.StartMining(null!, new Inventory()));
    }

    // ---- Ore node ----

    [Fact]
    public void CreateOreNode_UsesDefaults()
    {
        var node = MiningSkill.CreateOreNode();

        Assert.Equal(MiningSkill.CopperOre, node.Yield);
        Assert.Equal(1, node.YieldAmount);
        Assert.Equal(MiningSkill.DefaultOreGatherTime, node.BaseGatherTime);
        Assert.Equal(MiningSkill.DefaultOreRespawnTime, node.RespawnTime);
        Assert.Equal(MiningSkill.DefaultOreXp, node.XpReward);
    }

    [Fact]
    public void OreXp_IsSmallerThanAnEnemyKill() =>
        Assert.True(MiningSkill.DefaultOreXp < CombatSkill.DefaultKillXp);

    // ---- Mining ----

    [Fact]
    public void Mining_GivesCopperOreAndMiningXp()
    {
        var mining = MiningAtLevel(1);
        var inventory = new Inventory();
        var node = MiningSkill.CreateOreNode();

        Assert.Equal(GatherStartResult.Started, mining.StartMining(node, inventory));
        Assert.True(node.Update(MiningSkill.DefaultOreGatherTime));

        Assert.Equal(1, inventory.Count(MiningSkill.CopperOre));
        Assert.Equal(MiningSkill.DefaultOreXp, mining.Skill.Xp);
    }

    [Theory]
    [InlineData(1, 3f)]
    [InlineData(15, 1.5f)]
    public void GatherTimeFor_ScalesWithLevel(int level, float expectedSeconds) =>
        Assert.Equal(expectedSeconds, MiningAtLevel(level).GatherTimeFor(MiningSkill.CreateOreNode()), 4);

    [Fact]
    public void HigherMiningLevel_MinesFaster()
    {
        var node = MiningSkill.CreateOreNode();

        Assert.True(MiningAtLevel(10).GatherTimeFor(node) < MiningAtLevel(5).GatherTimeFor(node));
    }
}
