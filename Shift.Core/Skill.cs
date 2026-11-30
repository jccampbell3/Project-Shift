namespace Shift.Core;

/// <summary>
/// One skill the player levels up by using it, such as Melee.
/// A skill starts at level 1 with 0 XP. XP costs come from <see cref="XpCurve"/>.
/// The skill can't pass <see cref="LevelCap"/>; XP gained while at the cap is discarded.
/// The cap starts at <see cref="XpCurve.DefaultLevelCap"/> and can be raised with
/// <see cref="UnlockCap"/>, up to <see cref="XpCurve.MaxLevel"/>.
/// This class has no Godot references.
/// </summary>
public sealed class Skill
{
    /// <summary>First level of the mid tier, where each level adds a lot more bonus.</summary>
    public const int MidTierStartLevel = 13;

    /// <summary>First level of the late tier (past the default cap), where each level adds even more.</summary>
    public const int LateTierStartLevel = 16;

    /// <summary>Default bonus each level from 2 to 12 adds: +5%.</summary>
    public const double DefaultEarlyBonusPerLevel = 0.05;

    /// <summary>Default bonus each level from 13 to 15 adds: +15%.</summary>
    public const double DefaultMidBonusPerLevel = 0.15;

    /// <summary>Default bonus each level from 16 to 20 adds: +30%.</summary>
    public const double DefaultLateBonusPerLevel = 0.30;

    private readonly Func<int, double> _bonusForLevel;

    /// <summary>Creates a level 1 skill with 0 XP and the default level cap.</summary>
    /// <param name="name">The skill's name, such as "Melee".</param>
    /// <param name="bonusForLevel">
    /// Turns a level into the multiplier <see cref="GetBonus"/> returns, so each skill can scale its own way.
    /// Leave it out to use <see cref="TieredBonus"/> with the default per-level bonuses.
    /// </param>
    /// <exception cref="ArgumentException">Thrown when <paramref name="name"/> is empty or whitespace.</exception>
    public Skill(string name, Func<int, double>? bonusForLevel = null)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Skill name cannot be empty.", nameof(name));
        }

        Name = name;
        _bonusForLevel = bonusForLevel
            ?? TieredBonus(DefaultEarlyBonusPerLevel, DefaultMidBonusPerLevel, DefaultLateBonusPerLevel);
    }

    /// <summary>
    /// A bonus formula that starts at 1.0 (no bonus) at level 1. Each level from 2 to 12 adds
    /// <paramref name="early"/>, each level from 13 to 15 adds <paramref name="mid"/>, and each
    /// level from 16 to 20 adds <paramref name="late"/>.
    /// With the defaults, level 12 gives 1.55, level 15 gives 2.00 and level 20 gives 3.50.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when any per-level bonus is negative or NaN.</exception>
    public static Func<int, double> TieredBonus(double early, double mid, double late)
    {
        ThrowIfBadBonus(early, nameof(early));
        ThrowIfBadBonus(mid, nameof(mid));
        ThrowIfBadBonus(late, nameof(late));

        return level =>
        {
            int earlyLevels = Math.Clamp(level, XpCurve.MinLevel, MidTierStartLevel - 1) - XpCurve.MinLevel;
            int midLevels = Math.Clamp(level, MidTierStartLevel - 1, LateTierStartLevel - 1) - (MidTierStartLevel - 1);
            int lateLevels = Math.Max(level, LateTierStartLevel - 1) - (LateTierStartLevel - 1);

            return 1.0 + earlyLevels * early + midLevels * mid + lateLevels * late;
        };
    }

    /// <summary>
    /// A bonus formula that starts at 1.0 (no bonus) at level 1 and adds
    /// <paramref name="perLevel"/> for each level after that.
    /// With 0.05, level 15 gives 1.70 and level 20 gives 1.95.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="perLevel"/> is negative or NaN.</exception>
    public static Func<int, double> LinearBonus(double perLevel)
    {
        ThrowIfBadBonus(perLevel, nameof(perLevel));

        return level => 1.0 + (level - XpCurve.MinLevel) * perLevel;
    }

    private static void ThrowIfBadBonus(double perLevel, string paramName)
    {
        if (double.IsNaN(perLevel) || perLevel < 0)
        {
            throw new ArgumentOutOfRangeException(paramName, perLevel, "Bonus per level cannot be negative.");
        }
    }

    /// <summary>
    /// The multiplier this skill applies to its effect at its current level.
    /// 1.0 means no bonus. For example, melee damage could be <c>baseDamage * GetBonus()</c>.
    /// </summary>
    public double GetBonus() => _bonusForLevel(Level);

    /// <summary>The skill's name, such as "Melee".</summary>
    public string Name { get; }

    /// <summary>The current level, from 1 to <see cref="LevelCap"/>.</summary>
    public int Level { get; private set; } = XpCurve.MinLevel;

    /// <summary>XP earned toward the next level. Always 0 at the cap.</summary>
    public int Xp { get; private set; }

    /// <summary>The highest level this skill can reach right now.</summary>
    public int LevelCap { get; private set; } = XpCurve.DefaultLevelCap;

    /// <summary>True when the skill is at its cap and can't gain more XP.</summary>
    public bool IsAtCap => Level >= LevelCap;

    /// <summary>Total XP needed to finish the current level. 0 at the cap.</summary>
    public int XpToNextLevel => IsAtCap ? 0 : XpCurve.XpToNextLevel(Level);

    /// <summary>XP still needed to reach the next level. 0 at the cap.</summary>
    public int XpRemaining => XpToNextLevel - Xp;

    /// <summary>
    /// Fires once for every level gained, with the new level.
    /// A big XP gain that raises three levels fires this three times.
    /// </summary>
    public event Action<int>? LeveledUp;

    /// <summary>
    /// Fires once after anything a display shows changes: <see cref="Xp"/>, <see cref="Level"/>
    /// or <see cref="LevelCap"/>. A big XP gain that raises three levels fires this once, after
    /// every <see cref="LeveledUp"/>. Loading a save fires it too, but never <see cref="LeveledUp"/>.
    /// </summary>
    public event Action? Changed;

    /// <summary>
    /// Adds XP and levels up as many times as the XP allows.
    /// XP left over once the skill hits its cap is discarded.
    /// </summary>
    /// <returns>How many levels were gained.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="amount"/> is negative.</exception>
    public int AddXp(int amount)
    {
        if (amount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), amount, "XP amount cannot be negative.");
        }

        int levelsGained = 0;
        int remaining = amount;

        // Spend XP one level at a time. Subtracting instead of adding keeps a huge amount from overflowing int.
        while (remaining > 0 && !IsAtCap)
        {
            int needed = XpRemaining;

            if (remaining < needed)
            {
                Xp += remaining;
                remaining = 0;
                break;
            }

            remaining -= needed;
            Level++;
            Xp = 0;
            levelsGained++;
            LeveledUp?.Invoke(Level);
        }

        if (remaining != amount)
        {
            Changed?.Invoke();
        }

        return levelsGained;
    }

    /// <summary>
    /// Takes XP away from the progress toward the next level, for example as a death penalty.
    /// It never goes below 0 XP, so the skill never loses a level.
    /// </summary>
    /// <returns>How much XP was actually removed.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="amount"/> is negative.</exception>
    public int RemoveXp(int amount)
    {
        if (amount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), amount, "XP amount cannot be negative.");
        }

        int removed = Math.Min(amount, Xp);
        Xp -= removed;

        if (removed > 0)
        {
            Changed?.Invoke();
        }

        return removed;
    }

    /// <summary>
    /// Sets the level, XP and cap straight from a save, without firing <see cref="LeveledUp"/>.
    /// Out-of-range values are clamped: the cap to the default cap..max level, the level to 1..cap,
    /// and the XP to 0..one less than the level needs (0 at the cap).
    /// </summary>
    /// <returns>True when every value was already in range.</returns>
    internal bool Restore(int level, int xp, int levelCap)
    {
        int cap = Math.Clamp(levelCap, XpCurve.DefaultLevelCap, XpCurve.MaxLevel);
        int clampedLevel = Math.Clamp(level, XpCurve.MinLevel, cap);
        int maxXp = clampedLevel >= cap ? 0 : XpCurve.XpToNextLevel(clampedLevel) - 1;
        int clampedXp = Math.Clamp(xp, 0, maxXp);

        LevelCap = cap;
        Level = clampedLevel;
        Xp = clampedXp;
        Changed?.Invoke();

        return cap == levelCap && clampedLevel == level && clampedXp == xp;
    }

    /// <summary>
    /// Raises the level cap, for example when the player picks up a cap-unlock item.
    /// The skill can then gain XP again; XP discarded at the old cap is not returned.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Thrown when <paramref name="newCap"/> is below the current cap or above <see cref="XpCurve.MaxLevel"/>.
    /// </exception>
    public void UnlockCap(int newCap = XpCurve.MaxLevel)
    {
        if (newCap < LevelCap || newCap > XpCurve.MaxLevel)
        {
            throw new ArgumentOutOfRangeException(
                nameof(newCap), newCap, $"New cap must be between {LevelCap} and {XpCurve.MaxLevel}.");
        }

        if (newCap != LevelCap)
        {
            LevelCap = newCap;
            Changed?.Invoke();
        }
    }
}
