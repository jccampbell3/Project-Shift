using Shift.Core;

namespace Shift.Tests;

public class MeleeAttackTests
{
    // Times chosen as exact binary fractions so float sums stay exact.
    private static MeleeAttack Create(float cooldown = 0.5f, float activeTime = 0.25f) =>
        new(new MeleeStats { Damage = 10, Cooldown = cooldown, ActiveTime = activeTime });

    // --- Starting state ---

    [Fact]
    public void NewAttack_CanAttack_AndHitboxIsOff()
    {
        var attack = Create();

        Assert.True(attack.CanAttack);
        Assert.False(attack.IsHitboxActive);
    }

    [Fact]
    public void Constructor_NullStats_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new MeleeAttack(null!));
    }

    // --- Hitbox timing ---

    [Fact]
    public void TryStartSwing_TurnsHitboxOn()
    {
        var attack = Create();

        Assert.True(attack.TryStartSwing());
        Assert.True(attack.IsHitboxActive);
    }

    [Fact]
    public void Hitbox_TurnsOff_AfterActiveTime()
    {
        var attack = Create(activeTime: 0.25f);
        attack.TryStartSwing();

        attack.Update(0.125f);
        Assert.True(attack.IsHitboxActive);

        attack.Update(0.125f);
        Assert.False(attack.IsHitboxActive);
    }

    // --- Cooldown ---

    [Fact]
    public void CannotAttack_DuringCooldown()
    {
        var attack = Create(cooldown: 0.5f);
        attack.TryStartSwing();

        attack.Update(0.25f);

        Assert.False(attack.CanAttack);
        Assert.False(attack.TryStartSwing());
    }

    [Fact]
    public void CanAttackAgain_WhenCooldownEnds()
    {
        var attack = Create(cooldown: 0.5f);
        attack.TryStartSwing();

        attack.Update(0.5f);

        Assert.True(attack.CanAttack);
        Assert.True(attack.TryStartSwing());
        Assert.True(attack.IsHitboxActive);
    }

    [Fact]
    public void CooldownShorterThanActiveTime_StillWaitsForActiveTime()
    {
        var attack = Create(cooldown: 0f, activeTime: 0.25f);
        attack.TryStartSwing();

        Assert.False(attack.TryStartSwing());

        attack.Update(0.25f);
        Assert.True(attack.TryStartSwing());
    }

    [Fact]
    public void Update_BeforeAnySwing_DoesNothing()
    {
        var attack = Create();

        attack.Update(10f);

        Assert.True(attack.CanAttack);
        Assert.False(attack.IsHitboxActive);
    }

    [Theory]
    [InlineData(-0.1f)]
    [InlineData(float.NaN)]
    public void Update_InvalidDelta_Throws(float delta)
    {
        var attack = Create();

        Assert.Throws<ArgumentOutOfRangeException>(() => attack.Update(delta));
    }

    // --- Swing progress (drives the animation) ---

    [Fact]
    public void SwingProgress_IsZero_BeforeAnySwing()
    {
        Assert.Equal(0f, Create().SwingProgress);
    }

    [Fact]
    public void SwingProgress_RisesFromZeroToOne_OverActiveTime()
    {
        var attack = Create(activeTime: 0.25f);
        attack.TryStartSwing();
        Assert.Equal(0f, attack.SwingProgress);

        attack.Update(0.125f);
        Assert.Equal(0.5f, attack.SwingProgress);

        attack.Update(0.125f);
        Assert.Equal(1f, attack.SwingProgress);
    }

    [Fact]
    public void SwingProgress_StaysAtOne_AfterSwing_AndResetsOnNextSwing()
    {
        var attack = Create(cooldown: 0.5f, activeTime: 0.25f);
        attack.TryStartSwing();

        attack.Update(0.5f);
        Assert.Equal(1f, attack.SwingProgress);

        attack.TryStartSwing();
        Assert.Equal(0f, attack.SwingProgress);
    }

    // --- One hit per target per swing ---

    [Fact]
    public void TryRegisterHit_SameTarget_OnlyOncePerSwing()
    {
        var attack = Create();
        var enemy = new object();
        attack.TryStartSwing();

        Assert.True(attack.TryRegisterHit(enemy));
        Assert.False(attack.TryRegisterHit(enemy));
    }

    [Fact]
    public void TryRegisterHit_DifferentTargets_EachHitOnce()
    {
        var attack = Create();
        attack.TryStartSwing();

        Assert.True(attack.TryRegisterHit(new object()));
        Assert.True(attack.TryRegisterHit(new object()));
    }

    [Fact]
    public void TryRegisterHit_WhenHitboxOff_ReturnsFalse()
    {
        var attack = Create(activeTime: 0.25f);
        var enemy = new object();

        Assert.False(attack.TryRegisterHit(enemy)); // before any swing

        attack.TryStartSwing();
        attack.Update(0.25f);

        Assert.False(attack.TryRegisterHit(enemy)); // after the hitbox turned off
    }

    [Fact]
    public void TryRegisterHit_SameTarget_CanBeHitAgainNextSwing()
    {
        var attack = Create(cooldown: 0.5f);
        var enemy = new object();

        attack.TryStartSwing();
        Assert.True(attack.TryRegisterHit(enemy));

        attack.Update(0.5f);
        attack.TryStartSwing();

        Assert.True(attack.TryRegisterHit(enemy));
    }

    [Fact]
    public void TryRegisterHit_NullTarget_Throws()
    {
        var attack = Create();

        Assert.Throws<ArgumentNullException>(() => attack.TryRegisterHit(null!));
    }
}
