namespace Shift.Core;

/// <summary>
/// The one place that decides how much XP each skill level costs.
/// Skills start at level 1. They are capped at <see cref="DefaultLevelCap"/> until the cap is
/// unlocked, and can never go past <see cref="MaxLevel"/>.
/// Levels below <see cref="LateGameStartLevel"/> grow by <see cref="GrowthRate"/> each level.
/// From <see cref="LateGameStartLevel"/> on, each level is also multiplied by
/// <see cref="LateGameMultiplier"/> again, so the last few levels take a very long time.
/// </summary>
public static class XpCurve
{
    public const int MinLevel = 1;

    /// <summary>The level cap every skill starts with.</summary>
    public const int DefaultLevelCap = 15;

    /// <summary>The highest level any skill can ever reach, even with its cap unlocked.</summary>
    public const int MaxLevel = 20;

    /// <summary>XP needed to go from level 1 to level 2.</summary>
    public const int BaseXp = 100;

    /// <summary>How much more each level costs than the one before it.</summary>
    public const double GrowthRate = 1.25;

    /// <summary>The first level whose cost gets the extra late-game multiplier.</summary>
    public const int LateGameStartLevel = 15;

    /// <summary>Extra multiplier stacked once per level from <see cref="LateGameStartLevel"/> on.</summary>
    public const double LateGameMultiplier = 2.0;

    /// <summary>
    /// XP needed to go from <paramref name="level"/> to the next level.
    /// Returns 0 at <see cref="MaxLevel"/>, since there is no next level.
    /// </summary>
    public static int XpToNextLevel(int level)
    {
        ValidateLevel(level);

        if (level == MaxLevel)
        {
            return 0;
        }

        double xp = BaseXp * Math.Pow(GrowthRate, level - 1);

        if (level >= LateGameStartLevel)
        {
            xp *= Math.Pow(LateGameMultiplier, level - LateGameStartLevel + 1);
        }

        return (int)Math.Round(xp, MidpointRounding.AwayFromZero);
    }

    /// <summary>Total XP needed to reach <paramref name="level"/> from level 1 with 0 XP.</summary>
    public static int TotalXpForLevel(int level)
    {
        ValidateLevel(level);

        int total = 0;
        for (int l = MinLevel; l < level; l++)
        {
            total += XpToNextLevel(l);
        }

        return total;
    }

    private static void ValidateLevel(int level)
    {
        if (level < MinLevel || level > MaxLevel)
        {
            throw new ArgumentOutOfRangeException(nameof(level), level, $"Level must be between {MinLevel} and {MaxLevel}.");
        }
    }
}
