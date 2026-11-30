using Shift.Core;

namespace Shift.Tests;

public class AgilitySkillTests
{
    private static AgilitySkill AgilityAtLevel(int level)
    {
        var agility = AgilitySkill.AddTo(new SkillSet());
        if (level > XpCurve.DefaultLevelCap)
        {
            agility.Skill.UnlockCap();
        }

        agility.Skill.AddXp(XpCurve.TotalXpForLevel(level));
        return agility;
    }

    // ---- Setup ----

    [Fact]
    public void AddTo_AddsLevelOneAgilitySkillToSet()
    {
        var skills = new SkillSet();

        var agility = AgilitySkill.AddTo(skills);

        Assert.True(skills.Contains(AgilitySkill.SkillName));
        Assert.Same(skills.Get(AgilitySkill.SkillName), agility.Skill);
        Assert.Equal(1, agility.Level);
    }

    [Fact]
    public void AddTo_CalledTwice_ReusesExistingSkill()
    {
        var skills = new SkillSet();

        var first = AgilitySkill.AddTo(skills);
        var second = AgilitySkill.AddTo(skills);

        Assert.Equal(1, skills.Count);
        Assert.Same(first.Skill, second.Skill);
    }

    [Fact]
    public void AddTo_SitsAlongsideCombatAndMining()
    {
        var skills = new SkillSet();

        CombatSkill.AddTo(skills);
        MiningSkill.AddTo(skills);
        AgilitySkill.AddTo(skills);

        Assert.Equal(3, skills.Count);
    }

    [Fact]
    public void AddTo_NullSet_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => AgilitySkill.AddTo(null!));
    }

    [Fact]
    public void Constructor_NullSkill_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new AgilitySkill(null!));
    }

    // ---- Distance XP ----

    [Fact]
    public void AddDistance_OneFullStep_GivesOneXp()
    {
        var agility = AgilitySkill.AddTo(new SkillSet());

        agility.AddDistance(AgilitySkill.DistancePerXp);

        Assert.Equal(1, agility.Skill.Xp);
        Assert.Equal(0f, agility.DistanceTowardNextXp);
    }

    [Fact]
    public void AddDistance_LessThanAStep_GivesNoXpButIsKept()
    {
        var agility = AgilitySkill.AddTo(new SkillSet());

        agility.AddDistance(100f);

        Assert.Equal(0, agility.Skill.Xp);
        Assert.Equal(100f, agility.DistanceTowardNextXp);
    }

    [Fact]
    public void AddDistance_PartialMovesAddUp()
    {
        var agility = AgilitySkill.AddTo(new SkillSet());

        agility.AddDistance(AgilitySkill.DistancePerXp / 2);
        agility.AddDistance(AgilitySkill.DistancePerXp / 2);

        Assert.Equal(1, agility.Skill.Xp);
        Assert.Equal(0f, agility.DistanceTowardNextXp);
    }

    [Fact]
    public void AddDistance_ManySmallFrames_MatchesOneBigMove()
    {
        var agility = AgilitySkill.AddTo(new SkillSet());

        // 10 seconds of running at base speed, 60 frames a second.
        float perFrame = MovementStats.DefaultRunSpeed / 60f;
        for (int i = 0; i < 600; i++)
        {
            agility.AddDistance(perFrame);
        }

        Assert.Equal(10, agility.Skill.Xp);
    }

    [Fact]
    public void AddDistance_SeveralSteps_GivesXpForEachAndKeepsRemainder()
    {
        var agility = AgilitySkill.AddTo(new SkillSet());

        agility.AddDistance(AgilitySkill.DistancePerXp * 3 + 50f);

        Assert.Equal(3, agility.Skill.Xp);
        Assert.Equal(50f, agility.DistanceTowardNextXp, 3);
    }

    [Fact]
    public void AddDistance_Zero_GivesNothing()
    {
        var agility = AgilitySkill.AddTo(new SkillSet());

        int levels = agility.AddDistance(0f);

        Assert.Equal(0, levels);
        Assert.Equal(0, agility.Skill.Xp);
    }

    [Theory]
    [InlineData(-1f)]
    [InlineData(float.NaN)]
    public void AddDistance_NegativeOrNaN_Throws(float distance)
    {
        var agility = AgilitySkill.AddTo(new SkillSet());

        Assert.Throws<ArgumentOutOfRangeException>(() => agility.AddDistance(distance));
    }

    [Fact]
    public void AddDistance_EnoughForLevelTwo_LevelsUp()
    {
        var agility = AgilitySkill.AddTo(new SkillSet());

        int levels = agility.AddDistance(AgilitySkill.DistancePerXp * XpCurve.XpToNextLevel(1));

        Assert.Equal(1, levels);
        Assert.Equal(2, agility.Level);
    }

    // ---- Jump XP ----

    [Fact]
    public void AwardJump_GivesJumpXp()
    {
        var agility = AgilitySkill.AddTo(new SkillSet());

        agility.AwardJump();

        Assert.Equal(AgilitySkill.XpPerJump, agility.Skill.Xp);
    }

    [Fact]
    public void AwardJump_RepeatedJumps_AddUp()
    {
        var agility = AgilitySkill.AddTo(new SkillSet());

        for (int i = 0; i < 5; i++)
        {
            agility.AwardJump();
        }

        Assert.Equal(5 * AgilitySkill.XpPerJump, agility.Skill.Xp);
    }

    [Fact]
    public void JumpAndDistanceXp_ShareOneSkill()
    {
        var agility = AgilitySkill.AddTo(new SkillSet());

        agility.AwardJump();
        agility.AddDistance(AgilitySkill.DistancePerXp);

        Assert.Equal(AgilitySkill.XpPerJump + 1, agility.Skill.Xp);
    }

    [Fact]
    public void AwardEvent_GivesThatAmount()
    {
        var agility = AgilitySkill.AddTo(new SkillSet());

        agility.AwardEvent(30);

        Assert.Equal(30, agility.Skill.Xp);
    }

    [Fact]
    public void RepeatableXp_IsSmall()
    {
        // Repeatable actions should stay tiny next to a Combat kill.
        Assert.True(AgilitySkill.XpPerJump < CombatSkill.DefaultKillXp);
        Assert.True(MovementStats.DefaultRunSpeed / AgilitySkill.DistancePerXp <= 1f);
    }

    // ---- Speed scaling ----

    [Fact]
    public void SpeedMultiplier_LevelOne_IsNoBonus()
    {
        var agility = AgilitySkill.AddTo(new SkillSet());

        Assert.Equal(1.0, agility.SpeedMultiplier, 6);
    }

    [Theory]
    [InlineData(2, 1.03)]
    [InlineData(10, 1.27)]
    [InlineData(15, 1.42)]
    public void SpeedMultiplier_RisesThreePercentPerLevel(int level, double expected)
    {
        var agility = AgilityAtLevel(level);

        Assert.Equal(level, agility.Level);
        Assert.Equal(expected, agility.SpeedMultiplier, 6);
    }

    [Fact]
    public void SpeedMultiplier_HigherLevel_IsFaster()
    {
        Assert.True(AgilityAtLevel(8).SpeedMultiplier > AgilityAtLevel(7).SpeedMultiplier);
    }

    [Theory]
    [InlineData(18)]
    [InlineData(20)]
    public void SpeedMultiplier_AfterCapUnlock_NeverPassesMaxSpeed(int level)
    {
        var agility = AgilityAtLevel(level);

        Assert.Equal(level, agility.Level);
        Assert.Equal(AgilitySkill.MaxSpeedMultiplier, agility.SpeedMultiplier, 6);
    }

    [Fact]
    public void SpeedMultiplier_WrappingSkillWithBigBonus_IsStillCapped()
    {
        // A skill made with the default tiered bonus (x2.00 at level 15) is still held to the cap.
        var skill = new Skill(AgilitySkill.SkillName);
        skill.AddXp(XpCurve.TotalXpForLevel(15));
        var agility = new AgilitySkill(skill);

        Assert.Equal(AgilitySkill.MaxSpeedMultiplier, agility.SpeedMultiplier, 6);
    }

    [Fact]
    public void ScaleMovement_ScalesRunSpeedOnly()
    {
        var agility = AgilityAtLevel(15);
        var baseStats = new MovementStats();

        MovementStats scaled = agility.ScaleMovement(baseStats);

        Assert.Equal(MovementStats.DefaultRunSpeed * 1.42f, scaled.RunSpeed, 2);
        Assert.Equal(baseStats.JumpForce, scaled.JumpForce);
        Assert.Equal(baseStats.Gravity, scaled.Gravity);
    }

    [Fact]
    public void ScaleMovement_AtMaxLevel_RunSpeedStopsAtCap()
    {
        var agility = AgilityAtLevel(20);

        MovementStats scaled = agility.ScaleMovement(new MovementStats());

        Assert.Equal(MovementStats.DefaultRunSpeed * 1.5f, scaled.RunSpeed, 2);
    }

    [Fact]
    public void ScaleMovement_DoesNotChangeBaseStats()
    {
        var agility = AgilityAtLevel(10);
        var baseStats = new MovementStats();

        agility.ScaleMovement(baseStats);

        Assert.Equal(MovementStats.DefaultRunSpeed, baseStats.RunSpeed);
    }

    [Fact]
    public void ScaleMovement_NullStats_Throws()
    {
        var agility = AgilitySkill.AddTo(new SkillSet());

        Assert.Throws<ArgumentNullException>(() => agility.ScaleMovement(null!));
    }

    [Fact]
    public void AwardDash_GivesOneXp()
    {
        var skills = new SkillSet();
        AgilitySkill agility = AgilitySkill.AddTo(skills);

        agility.AwardDash();

        Assert.Equal(AgilitySkill.XpPerDash, agility.Skill.Xp);
    }
}
