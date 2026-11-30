using Shift.Core;

namespace Shift.Tests;

public class HealthTests
{
    // --- Starting state ---

    [Fact]
    public void NewHealth_StartsFull_AndAlive()
    {
        var health = new Health(100);

        Assert.Equal(100, health.MaxHealth);
        Assert.Equal(100, health.CurrentHealth);
        Assert.False(health.IsDead);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Constructor_MaxHealthZeroOrLess_Throws(int maxHealth)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Health(maxHealth));
    }

    // --- Damage and clamping ---

    [Fact]
    public void TakeDamage_LowersHealth()
    {
        var health = new Health(100);

        health.TakeDamage(30);

        Assert.Equal(70, health.CurrentHealth);
        Assert.False(health.IsDead);
    }

    [Fact]
    public void TakeDamage_MoreThanRemaining_ClampsToZero()
    {
        var health = new Health(100);

        health.TakeDamage(250);

        Assert.Equal(0, health.CurrentHealth);
        Assert.True(health.IsDead);
    }

    [Fact]
    public void TakeDamage_HugeAmount_ClampsToZero()
    {
        var health = new Health(100);

        health.TakeDamage(int.MaxValue);

        Assert.Equal(0, health.CurrentHealth);
        Assert.True(health.IsDead);
    }

    [Fact]
    public void TakeDamage_Negative_Throws()
    {
        var health = new Health(100);

        Assert.Throws<ArgumentOutOfRangeException>(() => health.TakeDamage(-5));
        Assert.Equal(100, health.CurrentHealth);
    }

    // --- Healing and clamping ---

    [Fact]
    public void Heal_RaisesHealth()
    {
        var health = new Health(100);
        health.TakeDamage(50);

        health.Heal(20);

        Assert.Equal(70, health.CurrentHealth);
    }

    [Fact]
    public void Heal_PastMax_ClampsToMax()
    {
        var health = new Health(100);
        health.TakeDamage(10);

        health.Heal(500);

        Assert.Equal(100, health.CurrentHealth);
    }

    [Fact]
    public void Heal_HugeAmount_ClampsToMax_WithoutOverflow()
    {
        var health = new Health(100);
        health.TakeDamage(40);

        health.Heal(int.MaxValue);

        Assert.Equal(100, health.CurrentHealth);
        Assert.False(health.IsDead);
    }

    [Fact]
    public void Heal_Negative_Throws()
    {
        var health = new Health(100);
        health.TakeDamage(50);

        Assert.Throws<ArgumentOutOfRangeException>(() => health.Heal(-5));
        Assert.Equal(50, health.CurrentHealth);
    }

    // --- Damaged event ---

    [Fact]
    public void Damaged_ReportsDamageTaken()
    {
        var health = new Health(100);
        var reported = new List<int>();
        health.Damaged += reported.Add;

        health.TakeDamage(25);

        Assert.Equal(new[] { 25 }, reported);
    }

    [Fact]
    public void Damaged_ReportsOnlyDamageActuallyTaken_WhenHealthRunsOut()
    {
        var health = new Health(100);
        health.TakeDamage(90);
        var reported = new List<int>();
        health.Damaged += reported.Add;

        health.TakeDamage(30);

        Assert.Equal(new[] { 10 }, reported);
    }

    [Fact]
    public void Damaged_DoesNotFire_ForZeroDamage()
    {
        var health = new Health(100);
        var fired = 0;
        health.Damaged += _ => fired++;

        health.TakeDamage(0);

        Assert.Equal(0, fired);
        Assert.Equal(100, health.CurrentHealth);
    }

    // --- Died event ---

    [Fact]
    public void Died_FiresOnce_WhenHealthReachesZero()
    {
        var health = new Health(100);
        var deaths = 0;
        health.Died += () => deaths++;

        health.TakeDamage(60);
        Assert.Equal(0, deaths);

        health.TakeDamage(40);
        Assert.Equal(1, deaths);
    }

    [Fact]
    public void Died_DoesNotFireAgain_WhenDamagedAfterDeath()
    {
        var health = new Health(100);
        var deaths = 0;
        var damagedAfterDeath = 0;
        health.Died += () => deaths++;
        health.TakeDamage(100);
        health.Damaged += _ => damagedAfterDeath++;

        health.TakeDamage(10);
        health.TakeDamage(999);

        Assert.Equal(1, deaths);
        Assert.Equal(0, damagedAfterDeath);
        Assert.Equal(0, health.CurrentHealth);
    }

    [Fact]
    public void Damaged_FiresBeforeDied_OnKillingBlow()
    {
        var health = new Health(100);
        var order = new List<string>();
        health.Damaged += _ => order.Add("Damaged");
        health.Died += () => order.Add("Died");

        health.TakeDamage(100);

        Assert.Equal(new[] { "Damaged", "Died" }, order);
    }

    // --- Healing a dead entity ---

    [Fact]
    public void Heal_WhenDead_DoesNothing()
    {
        var health = new Health(100);
        health.TakeDamage(100);

        health.Heal(50);

        Assert.Equal(0, health.CurrentHealth);
        Assert.True(health.IsDead);
    }

    [Fact]
    public void Died_DoesNotFireAgain_AfterHealAttemptAndMoreDamage()
    {
        var health = new Health(100);
        var deaths = 0;
        health.Died += () => deaths++;

        health.TakeDamage(100);
        health.Heal(50);
        health.TakeDamage(50);

        Assert.Equal(1, deaths);
    }

    // --- Healed and Changed events (used by the HUD) ---

    [Fact]
    public void Heal_FiresHealedWithAmountActuallyGained_ThenChanged()
    {
        var health = new Health(100);
        health.TakeDamage(10);
        var fired = new List<string>();
        health.Healed += amount => fired.Add($"healed {amount}");
        health.Changed += () => fired.Add("changed");

        health.Heal(25);

        Assert.Equal(new[] { "healed 10", "changed" }, fired);
        Assert.Equal(100, health.CurrentHealth);
    }

    [Fact]
    public void Heal_AtFullHealth_FiresNothing()
    {
        var health = new Health(100);
        int events = 0;
        health.Healed += _ => events++;
        health.Changed += () => events++;

        health.Heal(20);

        Assert.Equal(0, events);
    }

    [Fact]
    public void Heal_WhenDead_FiresNothing()
    {
        var health = new Health(10);
        health.TakeDamage(10);
        int events = 0;
        health.Healed += _ => events++;
        health.Changed += () => events++;

        health.Heal(5);

        Assert.Equal(0, events);
    }

    [Fact]
    public void TakeDamage_FiresChangedAfterDamaged_AndBeforeDied()
    {
        var health = new Health(10);
        var fired = new List<string>();
        health.Damaged += _ => fired.Add("damaged");
        health.Changed += () => fired.Add("changed");
        health.Died += () => fired.Add("died");

        health.TakeDamage(10);

        Assert.Equal(new[] { "damaged", "changed", "died" }, fired);
    }

    [Fact]
    public void TakeDamage_ZeroOrWhenDead_DoesNotFireChanged()
    {
        var health = new Health(10);
        int changed = 0;
        health.Changed += () => changed++;

        health.TakeDamage(0);
        health.TakeDamage(10);
        health.TakeDamage(5);

        Assert.Equal(1, changed);
    }

    [Fact]
    public void SetMaxHealth_Raise_AddsTheGainToCurrentHealth()
    {
        var health = new Health(100);
        health.TakeDamage(30);

        health.SetMaxHealth(125);

        Assert.Equal(125, health.MaxHealth);
        Assert.Equal(95, health.CurrentHealth);
    }

    [Fact]
    public void SetMaxHealth_Lower_TrimsCurrentHealthToNewMax()
    {
        var health = new Health(150);

        health.SetMaxHealth(100);

        Assert.Equal(100, health.MaxHealth);
        Assert.Equal(100, health.CurrentHealth);
    }

    [Fact]
    public void SetMaxHealth_Lower_KeepsCurrentHealthWhenItStillFits()
    {
        var health = new Health(150);
        health.TakeDamage(100);

        health.SetMaxHealth(100);

        Assert.Equal(50, health.CurrentHealth);
    }

    [Fact]
    public void SetMaxHealth_WhenDead_StaysAtZero()
    {
        var health = new Health(100);
        health.TakeDamage(100);

        health.SetMaxHealth(200);

        Assert.Equal(200, health.MaxHealth);
        Assert.Equal(0, health.CurrentHealth);
        Assert.True(health.IsDead);
    }

    [Fact]
    public void SetMaxHealth_FiresChanged_OnlyWhenMaxChanges()
    {
        var health = new Health(100);
        int changed = 0;
        health.Changed += () => changed++;

        health.SetMaxHealth(100);
        Assert.Equal(0, changed);

        health.SetMaxHealth(125);
        Assert.Equal(1, changed);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void SetMaxHealth_ZeroOrNegative_Throws(int newMax)
    {
        var health = new Health(100);

        Assert.Throws<ArgumentOutOfRangeException>(() => health.SetMaxHealth(newMax));
    }
}
