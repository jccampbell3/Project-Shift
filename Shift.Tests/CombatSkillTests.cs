using Shift.Core;

namespace Shift.Tests;

public class CombatSkillTests
{
    private static CombatSkill NewCombat() => CombatSkill.AddTo(new SkillSet());

    private static CombatSkill CombatAtLevel(int level)
    {
        var combat = NewCombat();
        combat.AwardEvent(XpCurve.TotalXpForLevel(level));
        return combat;
    }

    // ---- Setup ----

    [Fact]
    public void AddTo_AddsLevelOneCombatSkillToSet()
    {
        var skills = new SkillSet();

        var combat = CombatSkill.AddTo(skills);

        Assert.True(skills.Contains(CombatSkill.SkillName));
        Assert.Same(skills.Get(CombatSkill.SkillName), combat.Skill);
        Assert.Equal(1, combat.Level);
        Assert.Equal(0, combat.Skill.Xp);
    }

    [Fact]
    public void AddTo_CalledTwice_ReusesExistingSkill()
    {
        var skills = new SkillSet();

        var first = CombatSkill.AddTo(skills);
        first.AwardHit();
        var second = CombatSkill.AddTo(skills);

        Assert.Equal(1, skills.Count);
        Assert.Same(first.Skill, second.Skill);
        Assert.Equal(CombatSkill.XpPerHit, second.Skill.Xp);
    }

    [Fact]
    public void AddTo_NullSet_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => CombatSkill.AddTo(null!));
    }

    [Fact]
    public void Constructor_NullSkill_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new CombatSkill(null!));
    }

    // ---- XP gain ----

    [Fact]
    public void AwardHit_GivesSmallFlatXp()
    {
        var combat = NewCombat();

        combat.AwardHit();

        Assert.Equal(CombatSkill.XpPerHit, combat.Skill.Xp);
        Assert.Equal(2, CombatSkill.XpPerHit);
    }

    [Fact]
    public void AwardHit_SameXpAtHigherLevel()
    {
        var combat = CombatAtLevel(10);

        combat.AwardHit();

        Assert.Equal(CombatSkill.XpPerHit, combat.Skill.Xp);
    }

    [Fact]
    public void AwardKill_NoArgument_GivesDefaultKillXp()
    {
        var combat = NewCombat();

        combat.AwardKill();

        Assert.Equal(CombatSkill.DefaultKillXp, combat.Skill.Xp);
        Assert.Equal(20, CombatSkill.DefaultKillXp);
    }

    [Fact]
    public void AwardKill_UsesEnemyKillXp()
    {
        var combat = NewCombat();
        var toughEnemy = new EnemyStats { KillXp = 60 };

        combat.AwardKill(toughEnemy.KillXp);

        Assert.Equal(60, combat.Skill.Xp);
    }

    [Fact]
    public void AwardKill_NegativeXp_Throws()
    {
        var combat = NewCombat();

        Assert.Throws<ArgumentOutOfRangeException>(() => combat.AwardKill(-1));
    }

    [Fact]
    public void AwardEvent_GivesExactAmount()
    {
        var combat = NewCombat();

        combat.AwardEvent(37);

        Assert.Equal(37, combat.Skill.Xp);
    }

    [Fact]
    public void AwardEvent_NegativeXp_Throws()
    {
        var combat = NewCombat();

        Assert.Throws<ArgumentOutOfRangeException>(() => combat.AwardEvent(-5));
    }

    [Fact]
    public void KillsGiveMostXp_ForATypicalFight()
    {
        // A default enemy (30 HP) takes 3 hits from a 10-damage swing, then dies.
        int hitsToKill = EnemyStats.DefaultMaxHealth / MeleeStats.DefaultDamage;
        int hitXp = hitsToKill * CombatSkill.XpPerHit;
        int killXp = new EnemyStats().KillXp;

        Assert.True(killXp > hitXp, $"Kill XP ({killXp}) should be more than hit XP ({hitXp}).");
    }

    [Fact]
    public void HittingAlone_IsSlowerThanKilling()
    {
        int hitsForLevelTwo = XpCurve.XpToNextLevel(1) / CombatSkill.XpPerHit;
        int killsForLevelTwo = XpCurve.XpToNextLevel(1) / CombatSkill.DefaultKillXp;

        Assert.Equal(50, hitsForLevelTwo);
        Assert.Equal(5, killsForLevelTwo);
    }

    [Fact]
    public void EnoughKills_LevelUp()
    {
        var combat = NewCombat();
        int levelUps = 0;
        combat.Skill.LeveledUp += _ => levelUps++;

        for (int i = 0; i < 5; i++)
        {
            combat.AwardKill();
        }

        Assert.Equal(2, combat.Level);
        Assert.Equal(1, levelUps);
    }

    [Fact]
    public void LevelUp_RaisesSkillSetEvent()
    {
        var skills = new SkillSet();
        var combat = CombatSkill.AddTo(skills);
        Skill? leveled = null;
        skills.SkillLeveledUp += (skill, _) => leveled = skill;

        combat.AwardEvent(XpCurve.XpToNextLevel(1));

        Assert.Same(combat.Skill, leveled);
    }

    [Fact]
    public void XpAtCap_IsDiscarded()
    {
        var combat = CombatAtLevel(XpCurve.DefaultLevelCap);

        combat.AwardKill();

        Assert.Equal(XpCurve.DefaultLevelCap, combat.Level);
        Assert.Equal(0, combat.Skill.Xp);
    }

    // ---- Damage scaling ----

    [Fact]
    public void ScaleMelee_LevelOne_KeepsBaseDamage()
    {
        var combat = NewCombat();

        var scaled = combat.ScaleMelee(new MeleeStats());

        Assert.Equal(MeleeStats.DefaultDamage, scaled.Damage);
    }

    [Theory]
    [InlineData(2, 11)]   // x1.05 = 10.5, rounds up
    [InlineData(5, 12)]   // x1.20
    [InlineData(12, 16)]  // x1.55 = 15.5, rounds up
    [InlineData(15, 20)]  // x2.00
    public void ScaleMelee_HigherLevel_DealsMoreDamage(int level, int expectedDamage)
    {
        var combat = CombatAtLevel(level);

        var scaled = combat.ScaleMelee(new MeleeStats());

        Assert.Equal(level, combat.Level);
        Assert.Equal(expectedDamage, scaled.Damage);
    }

    [Fact]
    public void ScaleMelee_AfterCapUnlock_KeepsGrowing()
    {
        var combat = CombatAtLevel(XpCurve.DefaultLevelCap);
        combat.Skill.UnlockCap();
        combat.AwardEvent(XpCurve.TotalXpForLevel(XpCurve.MaxLevel));

        var scaled = combat.ScaleMelee(new MeleeStats());

        Assert.Equal(XpCurve.MaxLevel, combat.Level);
        Assert.Equal(35, scaled.Damage); // x3.50
    }

    [Fact]
    public void ScaleMelee_DoesNotChangeBaseStats()
    {
        var combat = CombatAtLevel(5);
        var baseStats = new MeleeStats();

        combat.ScaleMelee(baseStats);

        Assert.Equal(MeleeStats.DefaultDamage, baseStats.Damage);
    }

    [Fact]
    public void ScaleMelee_KeepsCooldownAndActiveTime()
    {
        var combat = CombatAtLevel(5);
        var baseStats = new MeleeStats { Cooldown = 0.6f, ActiveTime = 0.2f };

        var scaled = combat.ScaleMelee(baseStats);

        Assert.Equal(0.6f, scaled.Cooldown);
        Assert.Equal(0.2f, scaled.ActiveTime);
    }

    [Fact]
    public void ScaleMelee_NullStats_Throws()
    {
        var combat = NewCombat();

        Assert.Throws<ArgumentNullException>(() => combat.ScaleMelee(null!));
    }
}
