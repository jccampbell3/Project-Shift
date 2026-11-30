using Shift.Core;

namespace Shift.Tests;

public class SkillTests
{
    // --- Starting state ---

    [Fact]
    public void NewSkill_StartsAtLevelOne_WithNoXp_AndDefaultCap()
    {
        var skill = new Skill("Melee");

        Assert.Equal("Melee", skill.Name);
        Assert.Equal(1, skill.Level);
        Assert.Equal(0, skill.Xp);
        Assert.Equal(XpCurve.DefaultLevelCap, skill.LevelCap);
        Assert.Equal(100, skill.XpToNextLevel);
        Assert.Equal(100, skill.XpRemaining);
        Assert.False(skill.IsAtCap);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Constructor_EmptyName_Throws(string? name)
    {
        Assert.Throws<ArgumentException>(() => new Skill(name!));
    }

    // --- Gaining XP ---

    [Fact]
    public void AddXp_NotEnoughToLevel_OnlyAddsXp()
    {
        var skill = new Skill("Melee");
        int fired = 0;
        skill.LeveledUp += _ => fired++;

        int gained = skill.AddXp(60);

        Assert.Equal(0, gained);
        Assert.Equal(1, skill.Level);
        Assert.Equal(60, skill.Xp);
        Assert.Equal(40, skill.XpRemaining);
        Assert.Equal(0, fired);
    }

    [Fact]
    public void AddXp_ExactlyEnough_LevelsUp_AndFiresLeveledUp()
    {
        var skill = new Skill("Melee");
        var levels = new List<int>();
        skill.LeveledUp += levels.Add;

        int gained = skill.AddXp(100);

        Assert.Equal(1, gained);
        Assert.Equal(2, skill.Level);
        Assert.Equal(0, skill.Xp);
        Assert.Equal(new[] { 2 }, levels);
    }

    [Fact]
    public void AddXp_InSmallSteps_LevelsUpWhenTotalIsReached()
    {
        var skill = new Skill("Melee");

        skill.AddXp(50);
        skill.AddXp(49);
        Assert.Equal(1, skill.Level);

        skill.AddXp(1);
        Assert.Equal(2, skill.Level);
        Assert.Equal(0, skill.Xp);
    }

    [Fact]
    public void AddXp_Overflow_CarriesIntoNextLevel()
    {
        var skill = new Skill("Melee");

        skill.AddXp(130);

        Assert.Equal(2, skill.Level);
        Assert.Equal(30, skill.Xp);
        Assert.Equal(95, skill.XpRemaining);
    }

    [Fact]
    public void AddXp_LargeGain_RaisesSeveralLevels_AndFiresOncePerLevel()
    {
        var skill = new Skill("Melee");
        var levels = new List<int>();
        skill.LeveledUp += levels.Add;

        // 100 + 125 + 156 = 381 reaches level 4, plus 75 toward level 5.
        int gained = skill.AddXp(456);

        Assert.Equal(3, gained);
        Assert.Equal(4, skill.Level);
        Assert.Equal(75, skill.Xp);
        Assert.Equal(new[] { 2, 3, 4 }, levels);
    }

    [Fact]
    public void AddXp_LeveledUp_SeesUpdatedLevelInsideHandler()
    {
        var skill = new Skill("Melee");
        var seen = new List<int>();
        skill.LeveledUp += _ => seen.Add(skill.Level);

        skill.AddXp(225);

        Assert.Equal(new[] { 2, 3 }, seen);
    }

    [Fact]
    public void AddXp_Zero_DoesNothing()
    {
        var skill = new Skill("Melee");

        Assert.Equal(0, skill.AddXp(0));
        Assert.Equal(1, skill.Level);
        Assert.Equal(0, skill.Xp);
    }

    [Fact]
    public void AddXp_Negative_Throws()
    {
        var skill = new Skill("Melee");

        Assert.Throws<ArgumentOutOfRangeException>(() => skill.AddXp(-1));
    }

    [Fact]
    public void AddXp_HugeAmount_DoesNotOverflow()
    {
        var skill = new Skill("Melee");

        skill.AddXp(int.MaxValue);

        Assert.Equal(XpCurve.DefaultLevelCap, skill.Level);
        Assert.Equal(0, skill.Xp);
    }

    // --- XP toward next level at every level ---

    public static IEnumerable<object[]> AllLevelsBelowMax() =>
        Enumerable.Range(XpCurve.MinLevel, XpCurve.MaxLevel - XpCurve.MinLevel).Select(l => new object[] { l });

    [Theory]
    [MemberData(nameof(AllLevelsBelowMax))]
    public void XpTowardNextLevel_IsCorrect_AtEveryLevel(int level)
    {
        var skill = new Skill("Melee");
        skill.UnlockCap();

        skill.AddXp(XpCurve.TotalXpForLevel(level));
        Assert.Equal(level, skill.Level);
        Assert.Equal(0, skill.Xp);
        Assert.Equal(XpCurve.XpToNextLevel(level), skill.XpToNextLevel);

        int partial = skill.XpToNextLevel / 2;
        skill.AddXp(partial);
        Assert.Equal(level, skill.Level);
        Assert.Equal(partial, skill.Xp);
        Assert.Equal(skill.XpToNextLevel - partial, skill.XpRemaining);

        skill.AddXp(skill.XpRemaining);
        Assert.Equal(level + 1, skill.Level);
        Assert.Equal(0, skill.Xp);
    }

    // --- Level cap ---

    [Fact]
    public void AddXp_AtDefaultCap_StopsAtFifteen_AndDiscardsExtraXp()
    {
        var skill = new Skill("Melee");
        var levels = new List<int>();
        skill.LeveledUp += levels.Add;

        int gained = skill.AddXp(XpCurve.TotalXpForLevel(15) + 1000);

        Assert.Equal(14, gained);
        Assert.Equal(15, skill.Level);
        Assert.Equal(0, skill.Xp);
        Assert.Equal(0, skill.XpToNextLevel);
        Assert.Equal(0, skill.XpRemaining);
        Assert.True(skill.IsAtCap);
        Assert.Equal(Enumerable.Range(2, 14), levels);
    }

    [Fact]
    public void AddXp_WhileAtCap_GainsNothing()
    {
        var skill = new Skill("Melee");
        skill.AddXp(XpCurve.TotalXpForLevel(15));
        int fired = 0;
        skill.LeveledUp += _ => fired++;

        Assert.Equal(0, skill.AddXp(5000));
        Assert.Equal(15, skill.Level);
        Assert.Equal(0, skill.Xp);
        Assert.Equal(0, fired);
    }

    [Fact]
    public void UnlockCap_AfterCapping_DiscardedXpIsNotReturned_ButNewXpCounts()
    {
        var skill = new Skill("Melee");
        skill.AddXp(XpCurve.TotalXpForLevel(15) + 1000);

        skill.UnlockCap();

        Assert.Equal(XpCurve.MaxLevel, skill.LevelCap);
        Assert.False(skill.IsAtCap);
        Assert.Equal(15, skill.Level);
        Assert.Equal(0, skill.Xp);

        skill.AddXp(XpCurve.XpToNextLevel(15));
        Assert.Equal(16, skill.Level);
    }

    [Fact]
    public void UnlockCap_ToMax_AllowsLevelTwenty_ButNoFurther()
    {
        var skill = new Skill("Melee");
        skill.UnlockCap();

        skill.AddXp(int.MaxValue);

        Assert.Equal(20, skill.Level);
        Assert.True(skill.IsAtCap);
        Assert.Equal(0, skill.Xp);
    }

    [Fact]
    public void UnlockCap_ToInBetweenLevel_StopsThere()
    {
        var skill = new Skill("Melee");
        skill.UnlockCap(17);

        skill.AddXp(int.MaxValue);

        Assert.Equal(17, skill.Level);
    }

    [Theory]
    [InlineData(14)]
    [InlineData(21)]
    public void UnlockCap_BelowCurrentCapOrAboveMax_Throws(int newCap)
    {
        var skill = new Skill("Melee");

        Assert.Throws<ArgumentOutOfRangeException>(() => skill.UnlockCap(newCap));
    }

    // --- Bonus ---

    [Theory]
    [InlineData(1, 1.00)]
    [InlineData(2, 1.05)]
    [InlineData(12, 1.55)]
    [InlineData(13, 1.70)]
    [InlineData(15, 2.00)]
    [InlineData(16, 2.30)]
    [InlineData(20, 3.50)]
    public void GetBonus_Default_IsTiered(int level, double expected)
    {
        var skill = new Skill("Melee");
        skill.UnlockCap();
        skill.AddXp(XpCurve.TotalXpForLevel(level));

        Assert.Equal(expected, skill.GetBonus(), precision: 10);
    }

    [Fact]
    public void GetBonus_Default_GrowsFasterInEachTier()
    {
        var bonus = Skill.TieredBonus(
            Skill.DefaultEarlyBonusPerLevel, Skill.DefaultMidBonusPerLevel, Skill.DefaultLateBonusPerLevel);

        double early = bonus(12) - bonus(11);
        double mid = bonus(15) - bonus(14);
        double late = bonus(20) - bonus(19);

        Assert.True(mid > early);
        Assert.True(late > mid);
    }

    [Fact]
    public void GetBonus_LinearFormula_AddsSameAmountEachLevel()
    {
        var skill = new Skill("Mining", Skill.LinearBonus(0.10));
        Assert.Equal(1.0, skill.GetBonus(), precision: 10);

        skill.AddXp(XpCurve.TotalXpForLevel(4));

        Assert.Equal(1.3, skill.GetBonus(), precision: 10);
    }

    [Fact]
    public void GetBonus_CustomFormula_IsUsed()
    {
        var skill = new Skill("Luck", level => level * 2.0);
        skill.AddXp(XpCurve.TotalXpForLevel(3));

        Assert.Equal(6.0, skill.GetBonus(), precision: 10);
    }

    [Fact]
    public void BonusFormulas_NegativeOrNaN_Throw()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Skill.LinearBonus(-0.1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Skill.LinearBonus(double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => Skill.TieredBonus(0.05, -1, 0.3));
    }

    // --- RemoveXp ---

    [Fact]
    public void RemoveXp_TakesXpFromProgress()
    {
        var skill = new Skill("Melee");
        skill.AddXp(80);

        int removed = skill.RemoveXp(30);

        Assert.Equal(30, removed);
        Assert.Equal(50, skill.Xp);
        Assert.Equal(1, skill.Level);
    }

    [Fact]
    public void RemoveXp_MoreThanProgress_StopsAtZeroAndKeepsLevel()
    {
        var skill = new Skill("Melee");
        skill.AddXp(XpCurve.XpToNextLevel(1) + 10);
        Assert.Equal(2, skill.Level);

        int removed = skill.RemoveXp(500);

        Assert.Equal(10, removed);
        Assert.Equal(0, skill.Xp);
        Assert.Equal(2, skill.Level);
    }

    [Fact]
    public void RemoveXp_Negative_Throws()
    {
        var skill = new Skill("Melee");

        Assert.Throws<ArgumentOutOfRangeException>(() => skill.RemoveXp(-1));
    }

    // --- Changed event (used by the HUD) ---

    [Fact]
    public void AddXp_WithoutLevelUp_FiresChangedOnce()
    {
        var skill = new Skill("Mining");
        int changed = 0;
        skill.Changed += () => changed++;

        skill.AddXp(5);

        Assert.Equal(1, changed);
    }

    [Fact]
    public void AddXp_SeveralLevels_FiresChangedOnceAfterEveryLevelUp()
    {
        var skill = new Skill("Mining");
        var fired = new List<string>();
        skill.LeveledUp += level => fired.Add($"level {level}");
        skill.Changed += () => fired.Add($"changed at {skill.Level}");

        skill.AddXp(XpCurve.TotalXpForLevel(4));

        Assert.Equal(new[] { "level 2", "level 3", "level 4", "changed at 4" }, fired);
    }

    [Fact]
    public void AddXp_ZeroOrAtCap_DoesNotFireChanged()
    {
        var skill = new Skill("Mining");
        skill.AddXp(XpCurve.TotalXpForLevel(XpCurve.DefaultLevelCap));
        int changed = 0;
        skill.Changed += () => changed++;

        skill.AddXp(0);
        skill.AddXp(50);

        Assert.Equal(0, changed);
    }

    [Fact]
    public void RemoveXp_FiresChangedOnlyWhenXpWasRemoved()
    {
        var skill = new Skill("Mining");
        int changed = 0;
        skill.Changed += () => changed++;

        skill.RemoveXp(10);
        skill.AddXp(20);
        skill.RemoveXp(5);

        Assert.Equal(2, changed);
    }

    [Fact]
    public void UnlockCap_FiresChangedOnlyWhenTheCapRises()
    {
        var skill = new Skill("Mining");
        int changed = 0;
        skill.Changed += () => changed++;

        skill.UnlockCap(XpCurve.DefaultLevelCap);
        skill.UnlockCap(XpCurve.MaxLevel);

        Assert.Equal(1, changed);
    }
}
