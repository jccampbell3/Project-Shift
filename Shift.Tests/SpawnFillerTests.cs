using Shift.Core;

namespace Shift.Tests;

public class SpawnFillerTests
{
    /// <summary>Six rooms with two enemy markers and one resource marker each.</summary>
    private static List<SpawnPoint> SamplePoints()
    {
        var points = new List<SpawnPoint>();
        for (int room = 0; room < 6; room++)
        {
            points.Add(new SpawnPoint(room, 0, SpawnKind.Enemy));
            points.Add(new SpawnPoint(room, 1, SpawnKind.Enemy));
            points.Add(new SpawnPoint(room, 2, SpawnKind.Resource));
        }

        return points;
    }

    private static SpawnFiller SampleFiller() => new(new[]
    {
        new SpawnTable(SpawnKind.Enemy, 0.5, "basic_enemy"),
        new SpawnTable(SpawnKind.Resource, 0.5, "copper_ore", "tin_ore"),
    });

    /// <summary>Turns results into text so two runs are easy to compare.</summary>
    private static string Describe(IEnumerable<SpawnResult> results) =>
        string.Join(";", results.Select(r => $"{r.Point.RoomIndex}.{r.Point.PointIndex}={r.ContentId}"));

    [Fact]
    public void Fill_SameSeed_SameResult()
    {
        string first = Describe(SampleFiller().Fill(99, SamplePoints()));
        string second = Describe(SampleFiller().Fill(99, SamplePoints()));

        Assert.Equal(first, second);
    }

    [Fact]
    public void Fill_SameSeedTwiceOnOneFiller_SameResult()
    {
        SpawnFiller filler = SampleFiller();

        Assert.Equal(Describe(filler.Fill(5, SamplePoints())), Describe(filler.Fill(5, SamplePoints())));
    }

    [Fact]
    public void Fill_DifferentSeeds_VaryResults()
    {
        SpawnFiller filler = SampleFiller();

        int distinct = Enumerable.Range(0, 50)
            .Select(seed => Describe(filler.Fill(seed, SamplePoints())))
            .Distinct()
            .Count();

        // 18 points at a 50% chance each: 50 seeds landing on only a few patterns would mean the seed is ignored.
        Assert.True(distinct > 40, $"Only {distinct} different spawn patterns from 50 seeds.");
    }

    [Fact]
    public void Fill_ManySeeds_UseEveryContentId()
    {
        SpawnFiller filler = SampleFiller();

        var seen = Enumerable.Range(0, 200)
            .SelectMany(seed => filler.Fill(seed, SamplePoints()))
            .Select(r => r.ContentId)
            .ToHashSet();

        Assert.Equal(new[] { "basic_enemy", "copper_ore", "tin_ore" }.ToHashSet(), seen);
    }

    [Fact]
    public void Fill_ResultsMatchPointKinds()
    {
        for (int seed = 0; seed < 200; seed++)
        {
            foreach (SpawnResult result in SampleFiller().Fill(seed, SamplePoints()))
            {
                if (result.Point.Kind == SpawnKind.Enemy)
                {
                    Assert.Equal("basic_enemy", result.ContentId);
                }
                else
                {
                    Assert.Contains(result.ContentId, new[] { "copper_ore", "tin_ore" });
                }
            }
        }
    }

    [Fact]
    public void Fill_KeepsPointOrderAndNeverRepeatsAPoint()
    {
        List<SpawnPoint> points = SamplePoints();

        for (int seed = 0; seed < 200; seed++)
        {
            List<int> positions = SampleFiller().Fill(seed, points).Select(r => points.IndexOf(r.Point)).ToList();

            Assert.Equal(positions.OrderBy(p => p), positions);
            Assert.Equal(positions.Count, positions.Distinct().Count());
        }
    }

    [Fact]
    public void Fill_LowChance_StillGivesAtLeastOneOfEachKind()
    {
        var filler = new SpawnFiller(new[]
        {
            new SpawnTable(SpawnKind.Enemy, 0.0001, "basic_enemy"),
            new SpawnTable(SpawnKind.Resource, 0.0001, "copper_ore"),
        });

        for (int seed = 0; seed < 500; seed++)
        {
            IReadOnlyList<SpawnResult> results = filler.Fill(seed, SamplePoints());

            Assert.Contains(results, r => r.Point.Kind == SpawnKind.Enemy);
            Assert.Contains(results, r => r.Point.Kind == SpawnKind.Resource);
        }
    }

    [Fact]
    public void Fill_ZeroChance_LeavesKindEmpty()
    {
        var filler = new SpawnFiller(new[]
        {
            new SpawnTable(SpawnKind.Enemy, 0, "basic_enemy"),
            new SpawnTable(SpawnKind.Resource, 1, "copper_ore"),
        });

        IReadOnlyList<SpawnResult> results = filler.Fill(3, SamplePoints());

        Assert.DoesNotContain(results, r => r.Point.Kind == SpawnKind.Enemy);
    }

    [Fact]
    public void Fill_FullChance_FillsEveryPoint()
    {
        var filler = new SpawnFiller(new[]
        {
            new SpawnTable(SpawnKind.Enemy, 1, "basic_enemy"),
            new SpawnTable(SpawnKind.Resource, 1, "copper_ore"),
        });

        Assert.Equal(SamplePoints().Count, filler.Fill(11, SamplePoints()).Count);
    }

    [Fact]
    public void Fill_KindWithoutTable_StaysEmpty()
    {
        var filler = new SpawnFiller(new[] { new SpawnTable(SpawnKind.Enemy, 1, "basic_enemy") });

        IReadOnlyList<SpawnResult> results = filler.Fill(1, SamplePoints());

        Assert.All(results, r => Assert.Equal(SpawnKind.Enemy, r.Point.Kind));
        Assert.Equal(12, results.Count);
    }

    [Fact]
    public void Fill_NoPoints_ReturnsEmpty()
    {
        Assert.Empty(SampleFiller().Fill(1, Array.Empty<SpawnPoint>()));
    }

    [Fact]
    public void SpawnSeed_IsNotTheRiftSeed()
    {
        // Spawns must not reuse the layout's random numbers.
        Assert.NotEqual(42, SpawnFiller.SpawnSeed(42));
        Assert.Equal(SpawnFiller.SpawnSeed(42), SpawnFiller.SpawnSeed(42));
        Assert.NotEqual(SpawnFiller.SpawnSeed(1), SpawnFiller.SpawnSeed(2));
    }

    [Fact]
    public void SpawnSeed_ExtremeSeeds_DoNotThrow()
    {
        SpawnFiller.SpawnSeed(int.MaxValue);
        SpawnFiller.SpawnSeed(int.MinValue);
        SampleFiller().Fill(int.MinValue, SamplePoints());
    }

    [Fact]
    public void Constructor_TwoTablesForOneKind_Throws()
    {
        Assert.Throws<ArgumentException>(() => new SpawnFiller(new[]
        {
            new SpawnTable(SpawnKind.Enemy, 0.5, "basic_enemy"),
            new SpawnTable(SpawnKind.Enemy, 0.2, "big_enemy"),
        }));
    }

    [Fact]
    public void Constructor_NullArguments_Throw()
    {
        Assert.Throws<ArgumentNullException>(() => new SpawnFiller(null!));
        Assert.Throws<ArgumentNullException>(() => new SpawnFiller(new SpawnTable[] { null! }));
        Assert.Throws<ArgumentNullException>(() => SampleFiller().Fill(1, null!));
    }

    [Theory]
    [InlineData(-0.1)]
    [InlineData(1.1)]
    [InlineData(double.NaN)]
    public void SpawnTable_ChanceOutOfRange_Throws(double chance)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SpawnTable(SpawnKind.Enemy, chance, "basic_enemy"));
    }

    [Fact]
    public void SpawnTable_NoContentIds_Throws()
    {
        Assert.Throws<ArgumentException>(() => new SpawnTable(SpawnKind.Enemy, 0.5));
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void SpawnTable_BlankContentId_Throws(string id)
    {
        Assert.Throws<ArgumentException>(() => new SpawnTable(SpawnKind.Resource, 0.5, "copper_ore", id));
    }

    [Fact]
    public void SpawnTable_KeepsValues()
    {
        var table = new SpawnTable(SpawnKind.Resource, 0.25, "copper_ore", "tin_ore");

        Assert.Equal(SpawnKind.Resource, table.Kind);
        Assert.Equal(0.25, table.FillChance);
        Assert.Equal(new[] { "copper_ore", "tin_ore" }, table.ContentIds);
    }
}

public class RiftEnemiesTests
{
    [Fact]
    public void Default_IsOneSpitterInFour()
    {
        string[] ids = RiftEnemies.ContentIds();

        Assert.Equal(4, ids.Length);
        Assert.Equal(1, ids.Count(id => id == RiftEnemies.Spitter));
        Assert.Equal(3, ids.Count(id => id == RiftEnemies.Basic));
    }

    [Fact]
    public void Zero_MeansNoSpitters_AndOne_MeansOnlySpitters()
    {
        Assert.Equal(new[] { RiftEnemies.Basic }, RiftEnemies.ContentIds(0));
        Assert.Equal(new[] { RiftEnemies.Spitter }, RiftEnemies.ContentIds(1));
    }

    [Fact]
    public void Negative_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => RiftEnemies.ContentIds(-1));
    }

    [Fact]
    public void AddingSpitters_KeepsTheSameMarkersFilled()
    {
        var points = Enumerable.Range(0, 40).Select(i => new SpawnPoint(i / 4, i % 4, SpawnKind.Enemy)).ToArray();
        var plain = new SpawnFiller(new[] { new SpawnTable(SpawnKind.Enemy, 0.6, RiftEnemies.ContentIds(0)) });
        var mixed = new SpawnFiller(new[] { new SpawnTable(SpawnKind.Enemy, 0.6, RiftEnemies.ContentIds()) });

        for (int seed = 0; seed < 50; seed++)
        {
            var before = plain.Fill(seed, points).Select(r => r.Point);
            var after = mixed.Fill(seed, points).Select(r => r.Point);
            Assert.Equal(before, after);
        }
    }

    [Fact]
    public void OverManyRifts_AboutAQuarterAreSpitters()
    {
        var points = Enumerable.Range(0, 20).Select(i => new SpawnPoint(i, 0, SpawnKind.Enemy)).ToArray();
        var filler = new SpawnFiller(new[] { new SpawnTable(SpawnKind.Enemy, 0.6, RiftEnemies.ContentIds()) });

        var all = Enumerable.Range(0, 500).SelectMany(seed => filler.Fill(seed, points)).ToList();
        double share = all.Count(r => r.ContentId == RiftEnemies.Spitter) / (double)all.Count;

        Assert.InRange(share, 0.2, 0.3);
    }
}
