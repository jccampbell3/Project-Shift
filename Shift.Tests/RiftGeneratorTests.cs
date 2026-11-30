using Shift.Core;

namespace Shift.Tests;

public class RiftGeneratorTests
{
    /// <summary>
    /// A mixed pool with three heights. Some rooms change height and two are traps: "ledge_trap"
    /// exits at height 5, which nothing enters, and "pit_trap" is entered from height 3, which
    /// nothing exits at. The generator has to step around them.
    /// </summary>
    private static List<RoomDefinition> SamplePool() => new()
    {
        new("start_flat", 0, 0, RoomTags.Start),
        new("start_climb", 0, 1, RoomTags.Start),
        new("hall_flat", 0, 0, RoomTags.Middle),
        new("hall_up", 0, 1, RoomTags.Middle),
        new("hall_high", 1, 1, RoomTags.Middle),
        new("hall_down", 1, 0, RoomTags.Middle),
        new("tower_up", 1, 2, RoomTags.Middle),
        new("tower_top", 2, 2, RoomTags.Middle),
        new("tower_down", 2, 0, RoomTags.Middle),
        new("ledge_trap", 0, 5, RoomTags.Middle),
        new("pit_trap", 3, 0, RoomTags.Middle),
        new("exit_flat", 0, 0, RoomTags.Exit),
        new("exit_high", 1, 1, RoomTags.Exit),
        new("exit_drop", 2, 0, RoomTags.Exit),
        new("boss_arena", 0, 0, RoomTags.Boss),
        new("boss_balcony", 1, 1, RoomTags.Boss),
    };

    [Fact]
    public void Generate_StartsWithStartAndEndsExitBossExit()
    {
        var generator = new RiftGenerator(SamplePool());

        RiftLayout layout = generator.Generate(42);

        IReadOnlyList<RoomDefinition> rooms = layout.Rooms;
        Assert.True(rooms[0].HasTag(RoomTags.Start));
        Assert.True(rooms[^3].HasTag(RoomTags.Exit));
        Assert.True(rooms[^2].HasTag(RoomTags.Boss));
        Assert.True(rooms[^1].HasTag(RoomTags.Exit));
        Assert.Equal(rooms.Count - 2, layout.BossIndex);
        Assert.Equal(42, layout.Seed);
    }

    [Fact]
    public void Generate_SameSeed_SameLayout()
    {
        var first = new RiftGenerator(SamplePool()).Generate(1234);
        var second = new RiftGenerator(SamplePool()).Generate(1234);

        Assert.Equal(first.Rooms.Select(r => r.Id), second.Rooms.Select(r => r.Id));
    }

    [Fact]
    public void Generate_SameSeedTwiceOnOneGenerator_SameLayout()
    {
        var generator = new RiftGenerator(SamplePool());

        Assert.Equal(generator.Generate(7).ToString(), generator.Generate(7).ToString());
    }

    [Fact]
    public void Generate_ThousandSeeds_SameSeedAlwaysRepeats()
    {
        var generator = new RiftGenerator(SamplePool());
        var again = new RiftGenerator(SamplePool());

        for (int seed = 0; seed < 1000; seed++)
        {
            Assert.Equal(generator.Generate(seed).ToString(), again.Generate(seed).ToString());
        }
    }

    [Fact]
    public void Generate_ThousandSeeds_EveryLayoutIsValid()
    {
        var generator = new RiftGenerator(SamplePool());

        for (int seed = 0; seed < 1000; seed++)
        {
            RiftLayout layout = generator.Generate(seed);
            IReadOnlyList<string> problems = RiftLayoutValidator.Validate(layout.Rooms);

            Assert.True(problems.Count == 0, $"Seed {seed} gave {layout}: {string.Join(" ", problems)}");
        }
    }

    [Fact]
    public void Generate_ThousandSeeds_MiddleCountStaysInRange()
    {
        var generator = new RiftGenerator(SamplePool());

        for (int seed = 0; seed < 1000; seed++)
        {
            int middle = generator.Generate(seed).MiddleRoomCount;
            Assert.InRange(middle, RiftGenerator.DefaultMinMiddleRooms, RiftGenerator.DefaultMaxMiddleRooms);
        }
    }

    [Fact]
    public void Generate_ThousandSeeds_NeverUsesTrapRooms()
    {
        var generator = new RiftGenerator(SamplePool());

        for (int seed = 0; seed < 1000; seed++)
        {
            RiftLayout layout = generator.Generate(seed);
            Assert.DoesNotContain(layout.Rooms, r => r.Id is "ledge_trap" or "pit_trap");
        }
    }

    [Fact]
    public void Generate_ManySeeds_ProduceDifferentLayouts()
    {
        var generator = new RiftGenerator(SamplePool());

        int distinct = Enumerable.Range(0, 200).Select(s => generator.Generate(s).ToString()).Distinct().Count();

        Assert.True(distinct > 50, $"Only {distinct} different layouts from 200 seeds.");
    }

    [Fact]
    public void Generate_NegativeAndExtremeSeeds_AreValid()
    {
        var generator = new RiftGenerator(SamplePool());

        foreach (int seed in new[] { -1, int.MinValue, int.MaxValue })
        {
            Assert.True(RiftLayoutValidator.IsValid(generator.Generate(seed).Rooms));
        }
    }

    [Fact]
    public void Generate_FixedMiddleCount_UsesExactlyThatMany()
    {
        var generator = new RiftGenerator(SamplePool(), minMiddleRooms: 4, maxMiddleRooms: 4);

        Assert.Equal(4, generator.Generate(99).MiddleRoomCount);
        Assert.Equal(8, generator.Generate(99).Rooms.Count);
    }

    [Fact]
    public void Generate_ZeroMiddleRooms_NeedsNoMiddleRoomsInPool()
    {
        var pool = new[]
        {
            new RoomDefinition("start", 0, 0, RoomTags.Start),
            new RoomDefinition("exit", 0, 0, RoomTags.Exit),
            new RoomDefinition("boss", 0, 0, RoomTags.Boss),
        };
        var generator = new RiftGenerator(pool, minMiddleRooms: 0, maxMiddleRooms: 0);

        Assert.Equal("start > exit > boss > exit", generator.Generate(5).ToString());
    }

    [Fact]
    public void Generate_OnlyPathNeedsBacktracking_FindsIt()
    {
        // Every start exits at height 1, and only one middle room ("bridge") can take the player
        // back down to the exit at height 0. Most random picks hit a dead end first.
        var pool = new[]
        {
            new RoomDefinition("start", 0, 1, RoomTags.Start),
            new RoomDefinition("dead_end_a", 1, 4, RoomTags.Middle),
            new RoomDefinition("dead_end_b", 1, 5, RoomTags.Middle),
            new RoomDefinition("dead_end_c", 1, 6, RoomTags.Middle),
            new RoomDefinition("bridge", 1, 0, RoomTags.Middle),
            new RoomDefinition("exit", 0, 0, RoomTags.Exit),
            new RoomDefinition("boss", 0, 0, RoomTags.Boss),
        };
        var generator = new RiftGenerator(pool, minMiddleRooms: 1, maxMiddleRooms: 1);

        for (int seed = 0; seed < 100; seed++)
        {
            Assert.Equal("start > bridge > exit > boss > exit", generator.Generate(seed).ToString());
        }
    }

    [Fact]
    public void Generate_WantedCountImpossible_FallsBackToAnotherCount()
    {
        // The only middle room goes up and nothing comes back down, so only 0 middle rooms works.
        var pool = new[]
        {
            new RoomDefinition("start", 0, 0, RoomTags.Start),
            new RoomDefinition("one_way_up", 0, 1, RoomTags.Middle),
            new RoomDefinition("exit", 0, 0, RoomTags.Exit),
            new RoomDefinition("boss", 0, 0, RoomTags.Boss),
        };
        var generator = new RiftGenerator(pool, minMiddleRooms: 0, maxMiddleRooms: 3);

        for (int seed = 0; seed < 50; seed++)
        {
            Assert.Equal(0, generator.Generate(seed).MiddleRoomCount);
        }
    }

    [Fact]
    public void Generate_NoPathExists_Throws()
    {
        var pool = new[]
        {
            new RoomDefinition("start", 0, 1, RoomTags.Start),
            new RoomDefinition("middle", 0, 0, RoomTags.Middle),
            new RoomDefinition("exit", 0, 0, RoomTags.Exit),
            new RoomDefinition("boss", 0, 0, RoomTags.Boss),
        };
        var generator = new RiftGenerator(pool);

        Assert.False(generator.TryGenerate(1, out RiftLayout? layout));
        Assert.Null(layout);
        Assert.Throws<InvalidOperationException>(() => generator.Generate(1));
    }

    [Fact]
    public void Generate_RoomTaggedBossAndExit_NeverUsedAsExit()
    {
        var pool = new[]
        {
            new RoomDefinition("start", 0, 0, RoomTags.Start),
            new RoomDefinition("middle", 0, 0, RoomTags.Middle),
            new RoomDefinition("exit", 0, 0, RoomTags.Exit),
            new RoomDefinition("boss_exit", 0, 0, RoomTags.Boss, RoomTags.Exit),
        };
        var generator = new RiftGenerator(pool);

        for (int seed = 0; seed < 200; seed++)
        {
            RiftLayout layout = generator.Generate(seed);
            Assert.Equal(1, layout.Rooms.Count(r => r.Id == "boss_exit"));
            Assert.True(RiftLayoutValidator.IsValid(layout.Rooms));
        }
    }

    [Theory]
    [InlineData(RoomTags.Start)]
    [InlineData(RoomTags.Middle)]
    [InlineData(RoomTags.Exit)]
    [InlineData(RoomTags.Boss)]
    public void New_PoolMissingATag_Throws(string missing)
    {
        List<RoomDefinition> pool = SamplePool().Where(r => !r.HasTag(missing)).ToList();

        Assert.Throws<ArgumentException>(() => new RiftGenerator(pool));
    }

    [Fact]
    public void New_EmptyPool_Throws()
    {
        Assert.Throws<ArgumentException>(() => new RiftGenerator(Array.Empty<RoomDefinition>()));
    }

    [Fact]
    public void New_DuplicateIds_Throws()
    {
        List<RoomDefinition> pool = SamplePool();
        pool.Add(new RoomDefinition("HALL_FLAT", 0, 0, RoomTags.Middle));

        Assert.Throws<ArgumentException>(() => new RiftGenerator(pool));
    }

    [Fact]
    public void New_BadMiddleRange_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new RiftGenerator(SamplePool(), -1, 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => new RiftGenerator(SamplePool(), 4, 2));
    }
}
