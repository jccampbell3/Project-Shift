using Shift.Core;

namespace Shift.Tests;

public class EnemyStatsTests
{
    [Fact]
    public void NewStats_UseDefaults()
    {
        var stats = new EnemyStats();

        Assert.Equal(EnemyStats.DefaultMaxHealth, stats.MaxHealth);
        Assert.Equal(EnemyStats.DefaultContactDamage, stats.ContactDamage);
        Assert.Equal(EnemyStats.DefaultPatrolSpeed, stats.PatrolSpeed);
        Assert.Equal(EnemyStats.DefaultKillXp, stats.KillXp);
    }

    [Fact]
    public void CustomKillXp_IsKept()
    {
        var stats = new EnemyStats { KillXp = 0 };

        Assert.Equal(0, stats.KillXp);
    }

    [Fact]
    public void NegativeKillXp_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new EnemyStats { KillXp = -1 });
    }

    [Fact]
    public void CustomValues_AreKept()
    {
        var stats = new EnemyStats { MaxHealth = 50, ContactDamage = 0, PatrolSpeed = 0f };

        Assert.Equal(50, stats.MaxHealth);
        Assert.Equal(0, stats.ContactDamage);
        Assert.Equal(0f, stats.PatrolSpeed);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void MaxHealthZeroOrLess_Throws(int maxHealth)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new EnemyStats { MaxHealth = maxHealth });
    }

    [Fact]
    public void NegativeContactDamage_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new EnemyStats { ContactDamage = -1 });
    }

    [Theory]
    [InlineData(-1f)]
    [InlineData(float.NaN)]
    public void InvalidPatrolSpeed_Throws(float speed)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new EnemyStats { PatrolSpeed = speed });
    }

    [Fact]
    public void With_MakesVariant_WithoutChangingOriginal()
    {
        var baseStats = new EnemyStats();
        var tough = baseStats with { MaxHealth = 100 };

        Assert.Equal(100, tough.MaxHealth);
        Assert.Equal(EnemyStats.DefaultMaxHealth, baseStats.MaxHealth);
    }
}
