using Shift.Core;

namespace Shift.Tests;

public class ResourceNodeTests
{
    private static readonly Item Ore = new("test_ore", "Test Ore");

    private static ResourceNode NewNode(float gatherTime = 2f, float respawnTime = 5f, int xp = 5, int yield = 1) =>
        new(Ore, yield, gatherTime, respawnTime, xp);

    private static Skill SkillAtLevel(int level)
    {
        var skill = new Skill("Mining");
        skill.AddXp(XpCurve.TotalXpForLevel(level));
        return skill;
    }

    // ---- Construction ----

    [Fact]
    public void NewNode_IsReadyWithNoProgress()
    {
        var node = NewNode();

        Assert.Equal(ResourceNodeState.Ready, node.State);
        Assert.Equal(0f, node.Progress);
        Assert.Equal(0f, node.RespawnTimeLeft);
    }

    [Fact]
    public void Constructor_NullItem_Throws() =>
        Assert.Throws<ArgumentNullException>(() => new ResourceNode(null!, 1, 1f, 1f, 1));

    [Theory]
    [InlineData(0, 1f, 1f, 1)]
    [InlineData(-1, 1f, 1f, 1)]
    [InlineData(1, 0f, 1f, 1)]
    [InlineData(1, -1f, 1f, 1)]
    [InlineData(1, float.NaN, 1f, 1)]
    [InlineData(1, float.PositiveInfinity, 1f, 1)]
    [InlineData(1, 1f, -1f, 1)]
    [InlineData(1, 1f, float.NaN, 1)]
    [InlineData(1, 1f, 1f, -1)]
    public void Constructor_BadNumbers_Throw(int yield, float gatherTime, float respawnTime, int xp) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new ResourceNode(Ore, yield, gatherTime, respawnTime, xp));

    // ---- Gather time scaling ----

    [Fact]
    public void GatherTime_AtLevelOne_IsBaseTime() =>
        Assert.Equal(2f, NewNode(gatherTime: 2f).GatherTimeFor(SkillAtLevel(1)), 4);

    [Fact]
    public void GatherTime_AtLevelFifteen_IsHalfBaseTime() =>
        Assert.Equal(1f, NewNode(gatherTime: 2f).GatherTimeFor(SkillAtLevel(15)), 4);

    [Fact]
    public void GatherTime_HigherLevel_IsAlwaysFaster()
    {
        var node = NewNode();
        var skill = new Skill("Mining");
        skill.UnlockCap();
        float previous = node.GatherTimeFor(skill);

        for (int level = 2; level <= XpCurve.MaxLevel; level++)
        {
            skill.AddXp(skill.XpRemaining);
            float current = node.GatherTimeFor(skill);
            Assert.True(current < previous, $"Level {level} ({current}s) should be faster than level {level - 1} ({previous}s).");
            previous = current;
        }
    }

    [Fact]
    public void GatherTime_UsesSkillsOwnBonusFormula()
    {
        var skill = new Skill("Mining", Skill.LinearBonus(1.0));
        skill.AddXp(XpCurve.TotalXpForLevel(2));

        Assert.Equal(1f, NewNode(gatherTime: 2f).GatherTimeFor(skill), 4);
    }

    [Fact]
    public void GatherTime_NullSkill_Throws() =>
        Assert.Throws<ArgumentNullException>(() => NewNode().GatherTimeFor(null!));

    [Fact]
    public void HigherLevel_FinishesGatherInFewerSeconds()
    {
        var lowNode = NewNode(gatherTime: 2f);
        var highNode = NewNode(gatherTime: 2f);
        lowNode.StartGather(SkillAtLevel(1), new Inventory());
        highNode.StartGather(SkillAtLevel(15), new Inventory());

        Assert.False(lowNode.Update(1.5f));
        Assert.True(highNode.Update(1.5f));
    }

    [Fact]
    public void GatherTime_IsLockedInWhenGatherStarts()
    {
        var node = NewNode(gatherTime: 2f);
        var skill = SkillAtLevel(1);
        node.StartGather(skill, new Inventory());

        skill.AddXp(XpCurve.TotalXpForLevel(15));

        Assert.False(node.Update(1.5f));
        Assert.True(node.Update(0.5f));
    }

    // ---- Starting a gather ----

    [Fact]
    public void StartGather_WhenReady_StartsGathering()
    {
        var node = NewNode();

        Assert.Equal(GatherStartResult.Started, node.StartGather(SkillAtLevel(1), new Inventory()));
        Assert.Equal(ResourceNodeState.Gathering, node.State);
    }

    [Fact]
    public void StartGather_WhileGathering_ReturnsAlreadyGathering()
    {
        var node = NewNode();
        node.StartGather(SkillAtLevel(1), new Inventory());

        Assert.Equal(GatherStartResult.AlreadyGathering, node.StartGather(SkillAtLevel(1), new Inventory()));
    }

    [Fact]
    public void StartGather_WhenDepleted_ReturnsDepleted()
    {
        var node = NewNode(gatherTime: 1f);
        node.StartGather(SkillAtLevel(1), new Inventory());
        node.Update(1f);

        Assert.Equal(GatherStartResult.Depleted, node.StartGather(SkillAtLevel(1), new Inventory()));
    }

    [Fact]
    public void StartGather_InventoryFull_ReturnsInventoryFullAndStaysReady()
    {
        var node = NewNode();
        var inventory = new Inventory(1);
        inventory.Add(new Item("rock", "Rock"), 1);

        Assert.Equal(GatherStartResult.InventoryFull, node.StartGather(SkillAtLevel(1), inventory));
        Assert.Equal(ResourceNodeState.Ready, node.State);
    }

    [Fact]
    public void StartGather_NullArguments_Throw()
    {
        var node = NewNode();

        Assert.Throws<ArgumentNullException>(() => node.StartGather(null!, new Inventory()));
        Assert.Throws<ArgumentNullException>(() => node.StartGather(SkillAtLevel(1), null!));
    }

    // ---- Finishing a gather ----

    [Fact]
    public void Gather_BeforeTimeIsUp_GivesNothing()
    {
        var node = NewNode(gatherTime: 2f);
        var skill = SkillAtLevel(1);
        var inventory = new Inventory();
        node.StartGather(skill, inventory);

        Assert.False(node.Update(1f));
        Assert.Equal(0.5f, node.Progress, 4);
        Assert.Equal(0, inventory.Count(Ore));
        Assert.Equal(0, skill.Xp);
    }

    [Fact]
    public void Gather_WhenTimeIsUp_AddsItemAndXpAndDepletes()
    {
        var node = NewNode(gatherTime: 2f, respawnTime: 5f, xp: 7, yield: 3);
        var skill = SkillAtLevel(1);
        var inventory = new Inventory();
        node.StartGather(skill, inventory);

        Assert.True(node.Update(2f));
        Assert.Equal(3, inventory.Count(Ore));
        Assert.Equal(7, skill.Xp);
        Assert.Equal(ResourceNodeState.Depleted, node.State);
        Assert.Equal(5f, node.RespawnTimeLeft, 4);
        Assert.Equal(0f, node.Progress);
    }

    [Fact]
    public void Gather_OverManyFrames_FinishesOnce()
    {
        var node = NewNode(gatherTime: 1f);
        var inventory = new Inventory();
        node.StartGather(SkillAtLevel(1), inventory);

        int finished = 0;
        for (int i = 0; i < 100; i++)
        {
            if (node.Update(0.05f))
            {
                finished++;
            }
        }

        Assert.Equal(1, finished);
        Assert.Equal(1, inventory.Count(Ore));
    }

    [Fact]
    public void Gather_FiresGatheredWithLevelsGained()
    {
        var node = NewNode(gatherTime: 1f, xp: XpCurve.XpToNextLevel(1));
        int? levels = null;
        node.Gathered += gained => levels = gained;
        node.StartGather(SkillAtLevel(1), new Inventory());

        node.Update(1f);

        Assert.Equal(1, levels);
    }

    [Fact]
    public void Gather_InventoryFilledDuringGather_GivesNothingAndStaysReady()
    {
        var node = NewNode(gatherTime: 1f);
        var skill = SkillAtLevel(1);
        var inventory = new Inventory(1);
        node.StartGather(skill, inventory);
        inventory.Add(new Item("rock", "Rock"), 1);

        Assert.False(node.Update(1f));
        Assert.Equal(ResourceNodeState.Ready, node.State);
        Assert.Equal(0, skill.Xp);
    }

    [Fact]
    public void CancelGather_StopsWithNoReward()
    {
        var node = NewNode(gatherTime: 1f);
        var inventory = new Inventory();
        node.StartGather(SkillAtLevel(1), inventory);
        node.Update(0.5f);

        node.CancelGather();

        Assert.Equal(ResourceNodeState.Ready, node.State);
        Assert.Equal(0f, node.Progress);
        Assert.False(node.Update(5f));
        Assert.Equal(0, inventory.Count(Ore));
    }

    [Fact]
    public void CancelGather_WhenDepleted_DoesNothing()
    {
        var node = NewNode(gatherTime: 1f);
        node.StartGather(SkillAtLevel(1), new Inventory());
        node.Update(1f);

        node.CancelGather();

        Assert.Equal(ResourceNodeState.Depleted, node.State);
    }

    // ---- Respawn ----

    [Fact]
    public void Depleted_RespawnsAfterRespawnTime()
    {
        var node = NewNode(gatherTime: 1f, respawnTime: 5f);
        bool respawned = false;
        node.Respawned += () => respawned = true;
        node.StartGather(SkillAtLevel(1), new Inventory());
        node.Update(1f);

        node.Update(4.9f);
        Assert.Equal(ResourceNodeState.Depleted, node.State);
        Assert.False(respawned);

        node.Update(0.1f);
        Assert.Equal(ResourceNodeState.Ready, node.State);
        Assert.True(respawned);
    }

    [Fact]
    public void AfterRespawn_CanGatherAgain()
    {
        var node = NewNode(gatherTime: 1f, respawnTime: 2f);
        var inventory = new Inventory();
        var skill = SkillAtLevel(1);
        node.StartGather(skill, inventory);
        node.Update(1f);
        node.Update(2f);

        Assert.Equal(GatherStartResult.Started, node.StartGather(skill, inventory));
        Assert.True(node.Update(1f));
        Assert.Equal(2, inventory.Count(Ore));
    }

    [Fact]
    public void ZeroRespawnTime_IsReadyRightAfterGather()
    {
        var node = NewNode(gatherTime: 1f, respawnTime: 0f);
        node.StartGather(SkillAtLevel(1), new Inventory());

        node.Update(1f);

        Assert.Equal(ResourceNodeState.Ready, node.State);
    }

    [Theory]
    [InlineData(-1f)]
    [InlineData(float.NaN)]
    public void Update_BadDelta_Throws(float delta) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => NewNode().Update(delta));

    [Fact]
    public void GatherTimeFor_ToolSpeed_DividesTheTime()
    {
        var node = new ResourceNode(Ore, 1, 3f, 10f, 5);
        var skill = new Skill("Mining");

        Assert.Equal(3f, node.GatherTimeFor(skill), 3);
        Assert.Equal(2f, node.GatherTimeFor(skill, 1.5f), 3);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(-1f)]
    [InlineData(float.NaN)]
    public void GatherTimeFor_BadToolSpeed_Throws(float toolSpeed)
    {
        var node = new ResourceNode(Ore, 1, 3f, 10f, 5);

        Assert.Throws<ArgumentOutOfRangeException>(() => node.GatherTimeFor(new Skill("Mining"), toolSpeed));
    }

    [Fact]
    public void StartGather_WithToolSpeed_FinishesSooner()
    {
        var node = new ResourceNode(Ore, 1, 3f, 10f, 5);
        var inventory = new Inventory();

        Assert.Equal(GatherStartResult.Started, node.StartGather(new Skill("Mining"), inventory, 1.5f));
        node.Update(1.9f);
        Assert.Equal(0, inventory.Count(Ore));
        node.Update(0.2f);
        Assert.Equal(1, inventory.Count(Ore));
    }

    [Fact]
    public void StartGather_BadToolSpeed_Throws_AndDoesNotStart()
    {
        var node = new ResourceNode(Ore, 1, 3f, 10f, 5);

        Assert.Throws<ArgumentOutOfRangeException>(() => node.StartGather(new Skill("Mining"), new Inventory(), 0f));
        Assert.Equal(ResourceNodeState.Ready, node.State);
    }
}
