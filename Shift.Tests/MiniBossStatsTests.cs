using Shift.Core;

namespace Shift.Tests;

public class MiniBossStatsTests
{
    [Fact]
    public void NewStats_UseDefaults()
    {
        var stats = new MiniBossStats();

        Assert.Equal(MiniBossStats.DefaultMaxHealth, stats.MaxHealth);
        Assert.Equal(MiniBossStats.DefaultContactDamage, stats.ContactDamage);
        Assert.Equal(MiniBossStats.DefaultChargeDamage, stats.ChargeDamage);
        Assert.Equal(MiniBossStats.DefaultSlamDamage, stats.SlamDamage);
        Assert.Equal(MiniBossStats.DefaultChargeSpeed, stats.ChargeSpeed);
        Assert.Equal(MiniBossStats.DefaultWindupTime, stats.WindupTime);
        Assert.Equal(MiniBossStats.DefaultChargeTime, stats.ChargeTime);
        Assert.Equal(MiniBossStats.DefaultJumpTime, stats.JumpTime);
        Assert.Equal(MiniBossStats.DefaultRecoverTime, stats.RecoverTime);
        Assert.Equal(MiniBossStats.DefaultBonusXp, stats.BonusXp);
    }

    [Fact]
    public void Defaults_AreTougherAndMoreRewardingThanABasicEnemy()
    {
        var boss = new MiniBossStats();
        var enemy = new EnemyStats();

        Assert.True(boss.MaxHealth > enemy.MaxHealth);
        Assert.True(boss.BonusXp > enemy.KillXp);
    }

    [Fact]
    public void CustomValues_AreKept()
    {
        var stats = new MiniBossStats { MaxHealth = 1, ChargeDamage = 0, BonusXp = 0, WindupTime = 2f };

        Assert.Equal(1, stats.MaxHealth);
        Assert.Equal(0, stats.ChargeDamage);
        Assert.Equal(0, stats.BonusXp);
        Assert.Equal(2f, stats.WindupTime);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void MaxHealthBelowOne_Throws(int value)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new MiniBossStats { MaxHealth = value });
    }

    [Fact]
    public void NegativeDamageOrXp_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new MiniBossStats { ContactDamage = -1 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new MiniBossStats { ChargeDamage = -1 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new MiniBossStats { SlamDamage = -1 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new MiniBossStats { BonusXp = -1 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new MiniBossStats { ChargeSpeed = -1f });
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(-1f)]
    [InlineData(float.NaN)]
    public void TimesNotAboveZero_Throw(float value)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new MiniBossStats { WindupTime = value });
        Assert.Throws<ArgumentOutOfRangeException>(() => new MiniBossStats { ChargeTime = value });
        Assert.Throws<ArgumentOutOfRangeException>(() => new MiniBossStats { JumpTime = value });
        Assert.Throws<ArgumentOutOfRangeException>(() => new MiniBossStats { RecoverTime = value });
    }
}
