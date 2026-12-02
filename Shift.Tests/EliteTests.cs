using Shift.Core;

namespace Shift.Tests;

public class EliteRollTests
{
    [Fact]
    public void Roll_AboutOneInTen_AreElites()
    {
        int elites = 0;
        const int Count = 20000;
        for (int i = 0; i < Count; i++)
        {
            if (EliteRoll.Roll(riftSeed: i / 40, spawnIndex: i % 40) != null)
            {
                elites++;
            }
        }

        double rate = elites / (double)Count;
        Assert.InRange(rate, 0.085, 0.115);
    }

    [Fact]
    public void Roll_SameSeedAndIndex_GivesSameResult()
    {
        for (int seed = 0; seed < 50; seed++)
        {
            for (int index = 0; index < 30; index++)
            {
                Assert.Equal(EliteRoll.Roll(seed, index)?.Affix, EliteRoll.Roll(seed, index)?.Affix);
            }
        }
    }

    [Fact]
    public void Roll_DifferentSeeds_GiveDifferentElites()
    {
        var first = Enumerable.Range(0, 200).Select(i => EliteRoll.Roll(1, i)?.Affix).ToArray();
        var second = Enumerable.Range(0, 200).Select(i => EliteRoll.Roll(2, i)?.Affix).ToArray();

        Assert.NotEqual(first, second);
    }

    [Fact]
    public void Roll_EveryAffixShowsUp_RoughlyEvenly()
    {
        var counts = EliteRoll.Affixes.ToDictionary(a => a, _ => 0);
        for (int i = 0; i < 40000; i++)
        {
            if (EliteRoll.Roll(i, 0, chance: 1) is EliteModifiers elite)
            {
                counts[elite.Affix]++;
            }
        }

        Assert.Equal(4, counts.Count);
        Assert.All(counts.Values, c => Assert.InRange(c, 8500, 11500));
    }

    [Fact]
    public void Roll_ChanceZero_NeverElite_ChanceOne_AlwaysElite()
    {
        for (int i = 0; i < 500; i++)
        {
            Assert.Null(EliteRoll.Roll(i, i, chance: 0));
            Assert.NotNull(EliteRoll.Roll(i, i, chance: 1));
        }
    }

    [Theory]
    [InlineData(-0.1)]
    [InlineData(1.1)]
    [InlineData(double.NaN)]
    public void Roll_BadChance_Throws(double chance)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => EliteRoll.Roll(1, 1, chance));
    }

    [Fact]
    public void Seed_MixesBothNumbers()
    {
        Assert.NotEqual(EliteRoll.Seed(1, 2), EliteRoll.Seed(2, 1));
        Assert.NotEqual(EliteRoll.Seed(5, 0), EliteRoll.Seed(5, 1));
        Assert.NotEqual(EliteRoll.Seed(0, 5), EliteRoll.Seed(1, 5));
    }
}

public class EliteModifiersTests
{
    [Fact]
    public void Swift_MovesFaster_OnlyThat()
    {
        var swift = new EliteModifiers(EliteAffix.Swift);

        Assert.Equal(96f, swift.ScaleSpeed(64f));
        Assert.Equal(30, swift.ScaleHealth(30));
        Assert.False(swift.Explodes);
        Assert.Equal(0, swift.HealFromHit(10));
    }

    [Fact]
    public void Tough_HasDoubleHealth_OnlyThat()
    {
        var tough = new EliteModifiers(EliteAffix.Tough);

        Assert.Equal(60, tough.ScaleHealth(30));
        Assert.Equal(50, tough.ScaleHealth(25));
        Assert.Equal(64f, tough.ScaleSpeed(64f));
        Assert.Equal(0, tough.BlastDamageAt(0, 0));
    }

    [Fact]
    public void Explosive_HurtsInsideRadius_NotOutside()
    {
        var explosive = new EliteModifiers(EliteAffix.Explosive);

        Assert.True(explosive.Explodes);
        Assert.Equal(EliteModifiers.ExplosionDamage, explosive.BlastDamageAt(0, 0));
        Assert.Equal(EliteModifiers.ExplosionDamage, explosive.BlastDamageAt(36, 48)); // exactly 60 px away
        Assert.Equal(EliteModifiers.ExplosionDamage, explosive.BlastDamageAt(-30, -20));
        Assert.Equal(0, explosive.BlastDamageAt(61, 0));
        Assert.Equal(0, explosive.BlastDamageAt(45, 45)); // about 63.6 px away
        Assert.Equal(0, explosive.HealFromHit(10));
    }

    [Fact]
    public void Vampiric_HealsHalfTheDamage_RoundedUp()
    {
        var vampiric = new EliteModifiers(EliteAffix.Vampiric);

        Assert.True(vampiric.Heals);
        Assert.Equal(5, vampiric.HealFromHit(10));
        Assert.Equal(8, vampiric.HealFromHit(15));
        Assert.Equal(1, vampiric.HealFromHit(1));
        Assert.Equal(0, vampiric.HealFromHit(0));
        Assert.Equal(0, vampiric.BlastDamageAt(0, 0));
    }

    [Theory]
    [InlineData(EliteAffix.Swift)]
    [InlineData(EliteAffix.Tough)]
    [InlineData(EliteAffix.Explosive)]
    [InlineData(EliteAffix.Vampiric)]
    public void EveryElite_GivesMoreXpAndLoot(EliteAffix affix)
    {
        var elite = new EliteModifiers(affix);

        Assert.Equal(50, elite.ScaleXp(25));
        Assert.Equal(0, elite.ScaleXp(0));
        Assert.Equal(2, elite.LootRolls());
        Assert.Equal(3, elite.LootRolls(2));
        Assert.Equal(affix.ToString(), elite.Name);
    }

    [Fact]
    public void RollExtraLoot_GivesOneRollFromTheEliteTable_SameSeedSameLoot()
    {
        var elite = new EliteModifiers(EliteAffix.Swift, lootSeed: 1234);

        IReadOnlyList<LootDrop> loot = elite.RollExtraLoot();

        Assert.Equal(EliteModifiers.ExtraLootRolls, loot.Count);
        Assert.All(loot, d => Assert.Contains(LootTables.Elite.Entries, e => e.Item == d.Item));
        Assert.Equal(loot, new EliteModifiers(EliteAffix.Tough, lootSeed: 1234).RollExtraLoot());
    }

    [Fact]
    public void RollExtraLoot_DifferentSeeds_GiveVariedLoot()
    {
        var items = Enumerable.Range(0, 300)
            .Select(seed => new EliteModifiers(EliteAffix.Vampiric, seed).RollExtraLoot()[0].Item)
            .Distinct()
            .Count();

        Assert.Equal(LootTables.Elite.Entries.Count, items);
    }

    [Fact]
    public void Roll_ElitesGetDifferentLootSeeds()
    {
        var seeds = Enumerable.Range(0, 100)
            .Select(i => EliteRoll.Roll(7, i, chance: 1)!.LootSeed)
            .Distinct()
            .Count();

        Assert.True(seeds > 90);
    }

    [Fact]
    public void EliteLootTable_WeightsAddUpTo1000()
    {
        Assert.Equal(1000, LootTables.Elite.TotalWeight);
    }

    [Fact]
    public void BadValues_Throw()
    {
        var elite = new EliteModifiers(EliteAffix.Tough);

        Assert.Throws<ArgumentOutOfRangeException>(() => new EliteModifiers((EliteAffix)99));
        Assert.Throws<ArgumentOutOfRangeException>(() => elite.ScaleHealth(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => elite.ScaleSpeed(-1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => elite.ScaleSpeed(float.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => elite.ScaleXp(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => elite.LootRolls(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => elite.HealFromHit(-1));
    }
}
