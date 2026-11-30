using Shift.Core;

namespace Shift.Tests;

public class MeleeStatsTests
{
    // --- Defaults ---

    [Fact]
    public void NewStats_UseDefaults()
    {
        var stats = new MeleeStats();

        Assert.Equal(MeleeStats.DefaultDamage, stats.Damage);
        Assert.Equal(MeleeStats.DefaultCooldown, stats.Cooldown);
        Assert.Equal(MeleeStats.DefaultActiveTime, stats.ActiveTime);
    }

    [Fact]
    public void CustomValues_AreKept()
    {
        var stats = new MeleeStats { Damage = 25, Cooldown = 1f, ActiveTime = 0.2f };

        Assert.Equal(25, stats.Damage);
        Assert.Equal(1f, stats.Cooldown);
        Assert.Equal(0.2f, stats.ActiveTime);
    }

    // --- Validation ---

    [Fact]
    public void NegativeDamage_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new MeleeStats { Damage = -1 });
    }

    [Theory]
    [InlineData(-0.1f)]
    [InlineData(float.NaN)]
    public void InvalidCooldown_Throws(float cooldown)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new MeleeStats { Cooldown = cooldown });
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(-0.1f)]
    [InlineData(float.NaN)]
    public void ActiveTimeZeroOrLess_Throws(float activeTime)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new MeleeStats { ActiveTime = activeTime });
    }

    [Fact]
    public void ZeroDamageAndZeroCooldown_AreAllowed()
    {
        var stats = new MeleeStats { Damage = 0, Cooldown = 0f };

        Assert.Equal(0, stats.Damage);
        Assert.Equal(0f, stats.Cooldown);
    }

    // --- Modifiers ---

    [Fact]
    public void WithDamageMultiplier_ReturnsRoundedCopy_AndKeepsBase()
    {
        var baseStats = new MeleeStats { Damage = 10 };

        var boosted = baseStats.WithDamageMultiplier(1.25f);

        Assert.Equal(13, boosted.Damage); // 12.5 rounds up to 13
        Assert.Equal(10, baseStats.Damage);
    }

    [Fact]
    public void WithCooldownMultiplier_ReturnsCopy_AndKeepsBase()
    {
        var baseStats = new MeleeStats { Cooldown = 0.5f };

        var faster = baseStats.WithCooldownMultiplier(0.5f);

        Assert.Equal(0.25f, faster.Cooldown, precision: 5);
        Assert.Equal(0.5f, baseStats.Cooldown);
    }

    [Fact]
    public void NegativeMultiplier_Throws()
    {
        var stats = new MeleeStats();

        Assert.Throws<ArgumentOutOfRangeException>(() => stats.WithDamageMultiplier(-1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => stats.WithCooldownMultiplier(-1f));
    }

    [Fact]
    public void WithBonusDamage_AddsFlatDamage_AndKeepsBase()
    {
        var baseStats = new MeleeStats { Damage = 10 };

        var boosted = baseStats.WithBonusDamage(5);

        Assert.Equal(15, boosted.Damage);
        Assert.Equal(10, baseStats.Damage);
        Assert.Equal(baseStats.Cooldown, boosted.Cooldown);
    }

    [Fact]
    public void WithBonusDamage_RejectsNegativeBonus()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new MeleeStats().WithBonusDamage(-1));
    }
}
