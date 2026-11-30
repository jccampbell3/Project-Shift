using Shift.Core;

namespace Shift.Tests;

public class LootTableTests
{
    private static readonly Item Common = new("common", "Common");
    private static readonly Item Uncommon = new("uncommon", "Uncommon");
    private static readonly Item Rare = new("rare", "Rare");

    private const int RollCount = 10_000;
    private const double Tolerance = 0.01;

    /// <summary>A 70% / 25% / 5% table.</summary>
    private static LootTable SampleTable() => new(
        new LootEntry(Common, 1, 5, 70),
        new LootEntry(Uncommon, 2, 2, 25),
        new LootEntry(Rare, 1, 1, 5));

    /// <summary>Rolls the table many times with one seeded Random and counts drops per item id.</summary>
    private static Dictionary<string, int> CountDrops(LootTable table, int seed, int rolls)
    {
        var random = new Random(seed);
        var counts = table.Entries.ToDictionary(entry => entry.Item.Id, _ => 0);
        for (int i = 0; i < rolls; i++)
        {
            counts[table.Roll(random).Item.Id]++;
        }

        return counts;
    }

    // ---- LootEntry ----

    [Fact]
    public void Entry_StoresValues()
    {
        var entry = new LootEntry(Common, 2, 4, 10);

        Assert.Same(Common, entry.Item);
        Assert.Equal(2, entry.MinQuantity);
        Assert.Equal(4, entry.MaxQuantity);
        Assert.Equal(10, entry.Weight);
    }

    [Fact]
    public void Entry_NullItem_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new LootEntry(null!, 1, 1, 1));
    }

    [Theory]
    [InlineData(0, 1, 1)]
    [InlineData(-1, 1, 1)]
    [InlineData(3, 2, 1)]
    [InlineData(1, 1, 0)]
    [InlineData(1, 1, -5)]
    public void Entry_BadNumbers_Throw(int min, int max, int weight)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new LootEntry(Common, min, max, weight));
    }

    // ---- LootTable setup ----

    [Fact]
    public void Table_NoEntries_Throws()
    {
        Assert.Throws<ArgumentException>(() => new LootTable());
    }

    [Fact]
    public void Table_NullEntry_Throws()
    {
        Assert.Throws<ArgumentException>(() => new LootTable(new LootEntry(Common, 1, 1, 1), null!));
    }

    [Fact]
    public void Table_TotalWeightTooLarge_Throws()
    {
        Assert.Throws<ArgumentException>(() => new LootTable(
            new LootEntry(Common, 1, 1, int.MaxValue),
            new LootEntry(Rare, 1, 1, 1)));
    }

    [Fact]
    public void Table_TotalWeight_IsSumOfWeights()
    {
        Assert.Equal(100, SampleTable().TotalWeight);
    }

    [Fact]
    public void ChanceOf_IsWeightOverTotal()
    {
        var table = SampleTable();

        Assert.Equal(0.70, table.ChanceOf(table.Entries[0]), 10);
        Assert.Equal(0.25, table.ChanceOf(table.Entries[1]), 10);
        Assert.Equal(0.05, table.ChanceOf(table.Entries[2]), 10);
    }

    [Fact]
    public void ChanceOf_EntryFromOtherTable_Throws()
    {
        Assert.Throws<ArgumentException>(() => SampleTable().ChanceOf(new LootEntry(Common, 1, 1, 1)));
    }

    // ---- Rolling ----

    [Fact]
    public void Roll_SameSeed_SameDrop()
    {
        var table = SampleTable();
        for (int seed = 0; seed < 100; seed++)
        {
            Assert.Equal(table.Roll(seed), table.Roll(seed));
        }
    }

    [Fact]
    public void Roll_SameRandomSeed_SameSequence()
    {
        var table = SampleTable();
        var first = new Random(42);
        var second = new Random(42);

        for (int i = 0; i < 500; i++)
        {
            Assert.Equal(table.Roll(first), table.Roll(second));
        }
    }

    [Fact]
    public void Roll_NullRandom_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => SampleTable().Roll(null!));
    }

    [Fact]
    public void Roll_SingleEntry_AlwaysPicksIt()
    {
        var table = new LootTable(new LootEntry(Rare, 1, 1, 1));
        var random = new Random(7);

        for (int i = 0; i < 100; i++)
        {
            Assert.Same(Rare, table.Roll(random).Item);
        }
    }

    [Fact]
    public void Roll_QuantityStaysInRange_AndReachesBothEnds()
    {
        var table = new LootTable(new LootEntry(Common, 3, 6, 1));
        var random = new Random(3);
        var seen = new HashSet<int>();

        for (int i = 0; i < 1_000; i++)
        {
            int quantity = table.Roll(random).Quantity;
            Assert.InRange(quantity, 3, 6);
            seen.Add(quantity);
        }

        Assert.Equal(new[] { 3, 4, 5, 6 }, seen.OrderBy(q => q));
    }

    [Fact]
    public void Roll_HeavierEntry_DropsMoreOften()
    {
        var counts = CountDrops(SampleTable(), seed: 1, RollCount);

        Assert.True(counts["common"] > counts["uncommon"]);
        Assert.True(counts["uncommon"] > counts["rare"]);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2024)]
    [InlineData(99_999)]
    public void Roll_10000Rolls_EachRateWithinOnePercent(int seed)
    {
        var table = SampleTable();
        var counts = CountDrops(table, seed, RollCount);

        foreach (var entry in table.Entries)
        {
            double actual = (double)counts[entry.Item.Id] / RollCount;
            Assert.InRange(actual, table.ChanceOf(entry) - Tolerance, table.ChanceOf(entry) + Tolerance);
        }
    }

    // ---- Mini-boss table ----

    [Fact]
    public void MiniBoss_RareItemChance_IsTwoPercentOrLess()
    {
        double chance = LootTables.MiniBoss.ChanceOf(LootTables.MiniBossRareEntry);

        Assert.True(chance <= 0.02, $"Rare chance was {chance:P2}.");
        Assert.True(chance > 0);
    }

    [Fact]
    public void MiniBoss_RareItem_IsTheRarestEntry()
    {
        var table = LootTables.MiniBoss;

        Assert.Contains(LootTables.MiniBossRareEntry, table.Entries);
        Assert.Equal(table.Entries.Min(entry => entry.Weight), LootTables.MiniBossRareEntry.Weight);
        Assert.Equal(1, LootTables.MiniBossRareEntry.Item.MaxStackSize);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(777)]
    public void MiniBoss_10000Rolls_EachRateWithinOnePercent(int seed)
    {
        var table = LootTables.MiniBoss;
        var counts = CountDrops(table, seed, RollCount);

        foreach (var entry in table.Entries)
        {
            double actual = (double)counts[entry.Item.Id] / RollCount;
            Assert.InRange(actual, table.ChanceOf(entry) - Tolerance, table.ChanceOf(entry) + Tolerance);
        }

        double rareRate = (double)counts[LootTables.VoidBlade.Id] / RollCount;
        Assert.True(rareRate <= 0.02 + Tolerance);
    }

    [Fact]
    public void MiniBoss_DropsUseItemsThatFitInOneStack()
    {
        foreach (var entry in LootTables.MiniBoss.Entries)
        {
            Assert.True(entry.MaxQuantity <= entry.Item.MaxStackSize, $"{entry.Item.Id} can drop more than one stack.");
        }
    }

    [Fact]
    public void MiniBoss_CopperOre_MatchesMinedOreId()
    {
        Assert.Equal("copper_ore", LootTables.CopperOre.Id);
    }
}
