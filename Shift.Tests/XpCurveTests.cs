using Shift.Core;

namespace Shift.Tests;

public class XpCurveTests
{
    // --- XP needed per level ---

    [Theory]
    [InlineData(1, 100)]
    [InlineData(2, 125)]
    [InlineData(3, 156)]
    [InlineData(5, 244)]
    [InlineData(9, 596)]
    [InlineData(14, 1819)]
    public void XpToNextLevel_BeforeLateGame_FollowsGrowthRate(int level, int expected)
    {
        Assert.Equal(expected, XpCurve.XpToNextLevel(level));
    }

    [Theory]
    [InlineData(15, 4547)]
    [InlineData(16, 11369)]
    [InlineData(17, 28422)]
    [InlineData(18, 71054)]
    [InlineData(19, 177636)]
    public void XpToNextLevel_LateGame_StacksExtraMultiplier(int level, int expected)
    {
        Assert.Equal(expected, XpCurve.XpToNextLevel(level));
    }

    [Fact]
    public void XpToNextLevel_AlwaysGrows_UpToMaxLevel()
    {
        for (int level = XpCurve.MinLevel + 1; level < XpCurve.MaxLevel; level++)
        {
            Assert.True(
                XpCurve.XpToNextLevel(level) > XpCurve.XpToNextLevel(level - 1),
                $"Level {level} should cost more than level {level - 1}.");
        }
    }

    [Fact]
    public void XpToNextLevel_AtMaxLevel_IsZero()
    {
        Assert.Equal(0, XpCurve.XpToNextLevel(XpCurve.MaxLevel));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(21)]
    public void XpToNextLevel_LevelOutOfRange_Throws(int level)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => XpCurve.XpToNextLevel(level));
    }

    // --- Total XP ---

    [Theory]
    [InlineData(1, 0)]
    [InlineData(2, 100)]
    [InlineData(3, 225)]
    [InlineData(10, 2579)]
    [InlineData(15, 8693)]
    [InlineData(20, 301721)]
    public void TotalXpForLevel_SumsEveryLevelBefore(int level, int expected)
    {
        Assert.Equal(expected, XpCurve.TotalXpForLevel(level));
    }

    [Fact]
    public void Caps_DefaultIsBelowMax()
    {
        Assert.Equal(15, XpCurve.DefaultLevelCap);
        Assert.Equal(20, XpCurve.MaxLevel);
    }
}
