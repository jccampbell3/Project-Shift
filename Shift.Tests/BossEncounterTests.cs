using Shift.Core;

namespace Shift.Tests;

public class BossEncounterTests
{
    private static BossEncounter NewEncounter(int maxHealth = 100) =>
        new(new MiniBossStats { MaxHealth = maxHealth }, LootTables.MiniBoss);

    private static CombatSkill NewCombat() => CombatSkill.AddTo(new SkillSet());

    /// <summary>All Combat XP earned so far: XP for the levels reached plus XP toward the next one.</summary>
    private static int TotalXp(CombatSkill combat) => XpCurve.TotalXpForLevel(combat.Level) + combat.Skill.Xp;

    [Fact]
    public void NewEncounter_HasFullHealthAndLockedPostBossExit()
    {
        var encounter = NewEncounter();

        Assert.Equal(100, encounter.Health.CurrentHealth);
        Assert.False(encounter.IsDefeated);
        Assert.False(encounter.PostBossExitOpen);
        Assert.Equal(BossPhase.Idle, encounter.Pattern.Phase);
    }

    [Fact]
    public void PostBossExit_StaysLockedWhileBossIsAlive()
    {
        var encounter = NewEncounter();

        encounter.Health.TakeDamage(99);

        Assert.False(encounter.PostBossExitOpen);
    }

    [Fact]
    public void DefeatingBoss_OpensPostBossExitAndStopsAttacks()
    {
        var encounter = NewEncounter();
        encounter.Pattern.Engage();
        bool defeatedRaised = false;
        encounter.Defeated += () => defeatedRaised = true;

        encounter.Health.TakeDamage(100);

        Assert.True(encounter.IsDefeated);
        Assert.True(encounter.PostBossExitOpen);
        Assert.True(defeatedRaised);
        Assert.Equal(BossPhase.Stopped, encounter.Pattern.Phase);
    }


    [Fact]
    public void Reward_BeforeDefeat_IsRefused()
    {
        var encounter = NewEncounter();
        var combat = NewCombat();

        bool claimed = encounter.TryClaimReward(new Random(1), combat, out _);

        Assert.False(claimed);
        Assert.False(encounter.RewardClaimed);
        Assert.Equal(0, TotalXp(combat));
    }

    [Fact]
    public void Reward_AfterDefeat_RollsLootAndGivesBonusXp()
    {
        var encounter = NewEncounter();
        var combat = NewCombat();
        encounter.Health.TakeDamage(100);

        bool claimed = encounter.TryClaimReward(new Random(7), combat, out var reward);

        Assert.True(claimed);
        Assert.True(encounter.RewardClaimed);
        Assert.Contains(LootTables.MiniBoss.Entries, entry => entry.Item == reward.Drop.Item);
        Assert.True(reward.Drop.Quantity >= 1);
        Assert.Equal(MiniBossStats.DefaultBonusXp, reward.BonusXp);
        Assert.Equal(MiniBossStats.DefaultBonusXp, TotalXp(combat));
    }

    [Fact]
    public void Reward_UsesTheMiniBossLootTableRoll()
    {
        var encounter = NewEncounter();
        encounter.Health.TakeDamage(100);

        encounter.TryClaimReward(new Random(42), NewCombat(), out var reward);

        Assert.Equal(LootTables.MiniBoss.Roll(new Random(42)), reward.Drop);
    }

    [Fact]
    public void Reward_IsOnlyGivenOnce()
    {
        var encounter = NewEncounter();
        var combat = NewCombat();
        encounter.Health.TakeDamage(100);
        encounter.TryClaimReward(new Random(3), combat, out _);

        bool again = encounter.TryClaimReward(new Random(3), combat, out _);

        Assert.False(again);
        Assert.Equal(MiniBossStats.DefaultBonusXp, TotalXp(combat));
    }

    [Fact]
    public void Reward_Drop_CanBePickedUpIntoTheInventory()
    {
        var encounter = NewEncounter();
        var inventory = new Inventory();
        encounter.Health.TakeDamage(100);
        encounter.TryClaimReward(new Random(9), NewCombat(), out var reward);
        var pickup = new LootPickup(reward.Drop);

        int collected = pickup.Collect(inventory);

        Assert.Equal(reward.Drop.Quantity, collected);
        Assert.Equal(reward.Drop.Quantity, inventory.Count(reward.Drop.Item));
        Assert.True(pickup.IsEmpty);
    }

    [Fact]
    public void BonusXp_CanLevelUpCombat()
    {
        var encounter = NewEncounter();
        var combat = NewCombat();
        encounter.Health.TakeDamage(100);

        encounter.TryClaimReward(new Random(1), combat, out var reward);

        Assert.True(reward.LevelsGained > 0);
        Assert.Equal(1 + reward.LevelsGained, combat.Level);
    }

    [Fact]
    public void NullArguments_Throw()
    {
        Assert.Throws<ArgumentNullException>(() => new BossEncounter(null!, LootTables.MiniBoss));
        Assert.Throws<ArgumentNullException>(() => new BossEncounter(new MiniBossStats(), null!));

        var encounter = NewEncounter();
        Assert.Throws<ArgumentNullException>(() => encounter.TryClaimReward(null!, NewCombat(), out _));
        Assert.Throws<ArgumentNullException>(() => encounter.TryClaimReward(new Random(1), null!, out _));
    }
}
