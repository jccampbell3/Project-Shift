using Shift.Core;

namespace Shift.Tests;

public class PowerUpsTests
{
    [Fact]
    public void NewPowerUps_HaveNothing_AndGiveNoBonus()
    {
        var powerUps = new PowerUps();

        foreach (PowerUpKind kind in PowerUps.AllKinds)
        {
            Assert.Equal(0, powerUps.Count(kind));
            Assert.False(powerUps.IsMaxed(kind));
        }

        Assert.Equal(0, powerUps.BonusMaxHealth);
        Assert.Equal(1f, powerUps.SpeedMultiplier);
        Assert.Equal(0, powerUps.BonusDamage);
        Assert.False(powerUps.AllMaxed);
        Assert.Equal(PowerUps.AllKinds, powerUps.AvailableKinds);
    }

    [Fact]
    public void AllKinds_AreHealthMovementAndDamage()
    {
        Assert.Equal(new[] { PowerUpKind.Health, PowerUpKind.Movement, PowerUpKind.Damage }, PowerUps.AllKinds);
    }

    [Fact]
    public void TryGrant_Health_AddsTenMaxHealthEach()
    {
        var powerUps = new PowerUps();

        Assert.True(powerUps.TryGrant(PowerUpKind.Health));
        Assert.True(powerUps.TryGrant(PowerUpKind.Health));

        Assert.Equal(2, powerUps.Count(PowerUpKind.Health));
        Assert.Equal(20, powerUps.BonusMaxHealth);
        Assert.Equal(1f, powerUps.SpeedMultiplier);
        Assert.Equal(0, powerUps.BonusDamage);
    }

    [Fact]
    public void TryGrant_Movement_AddsThreePercentSpeedEach()
    {
        var powerUps = new PowerUps();

        powerUps.TryGrant(PowerUpKind.Movement);
        Assert.Equal(1.03f, powerUps.SpeedMultiplier, 4);

        powerUps.TryGrant(PowerUpKind.Movement);
        Assert.Equal(1.06f, powerUps.SpeedMultiplier, 4);
    }

    [Fact]
    public void TryGrant_Damage_AddsTwoMeleeDamageEach()
    {
        var powerUps = new PowerUps();

        powerUps.TryGrant(PowerUpKind.Damage);
        powerUps.TryGrant(PowerUpKind.Damage);
        powerUps.TryGrant(PowerUpKind.Damage);

        Assert.Equal(6, powerUps.BonusDamage);
    }

    [Theory]
    [InlineData(PowerUpKind.Health)]
    [InlineData(PowerUpKind.Movement)]
    [InlineData(PowerUpKind.Damage)]
    public void TryGrant_StopsAtTenStacks(PowerUpKind kind)
    {
        var powerUps = new PowerUps();
        for (int i = 0; i < PowerUps.MaxStacks; i++)
        {
            Assert.True(powerUps.TryGrant(kind));
        }

        int changes = 0;
        powerUps.Changed += () => changes++;

        Assert.True(powerUps.IsMaxed(kind));
        Assert.False(powerUps.TryGrant(kind));
        Assert.Equal(PowerUps.MaxStacks, powerUps.Count(kind));
        Assert.Equal(0, changes);
        Assert.DoesNotContain(kind, powerUps.AvailableKinds);
    }

    [Fact]
    public void MaxedTotals_Are100Health30PercentAnd20Damage()
    {
        var powerUps = MaxedPowerUps();

        Assert.True(powerUps.AllMaxed);
        Assert.Empty(powerUps.AvailableKinds);
        Assert.Equal(100, powerUps.BonusMaxHealth);
        Assert.Equal(1.3f, powerUps.SpeedMultiplier, 4);
        Assert.Equal(20, powerUps.BonusDamage);
    }

    [Fact]
    public void TryGrant_UnknownKind_IsRefused()
    {
        var powerUps = new PowerUps();

        Assert.False(powerUps.TryGrant((PowerUpKind)99));
        Assert.Equal(0, powerUps.Count((PowerUpKind)99));
    }

    [Fact]
    public void TryGrant_FiresChangedOnce()
    {
        var powerUps = new PowerUps();
        int changes = 0;
        powerUps.Changed += () => changes++;

        powerUps.TryGrant(PowerUpKind.Damage);

        Assert.Equal(1, changes);
    }

    [Theory]
    [InlineData(PowerUpKind.Health, "+10 max health")]
    [InlineData(PowerUpKind.Movement, "+3% move speed")]
    [InlineData(PowerUpKind.Damage, "+2 melee damage")]
    public void Describe_GivesAShortLine(PowerUpKind kind, string expected)
    {
        Assert.Equal(expected, PowerUps.Describe(kind));
    }

    [Theory]
    [InlineData("Health", PowerUpKind.Health)]
    [InlineData("movement", PowerUpKind.Movement)]
    [InlineData("DAMAGE", PowerUpKind.Damage)]
    public void TryParse_ReadsNamesIgnoringCase(string name, PowerUpKind expected)
    {
        Assert.True(PowerUps.TryParse(name, out PowerUpKind kind));
        Assert.Equal(expected, kind);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("speed")]
    [InlineData("0")]
    [InlineData("99")]
    public void TryParse_RejectsUnknownNamesAndNumbers(string? name)
    {
        Assert.False(PowerUps.TryParse(name, out _));
    }

    [Fact]
    public void DeathPenalty_DoesNotTouchPowerUps()
    {
        var powerUps = new PowerUps();
        powerUps.TryGrant(PowerUpKind.Health);
        powerUps.TryGrant(PowerUpKind.Damage);
        var skills = new SkillSet();
        CombatSkill.AddTo(skills);

        DeathPenalty.Apply(new Inventory(), new Bank(), skills);

        Assert.Equal(1, powerUps.Count(PowerUpKind.Health));
        Assert.Equal(1, powerUps.Count(PowerUpKind.Damage));
    }

    internal static PowerUps MaxedPowerUps()
    {
        var powerUps = new PowerUps();
        foreach (PowerUpKind kind in PowerUps.AllKinds)
        {
            for (int i = 0; i < PowerUps.MaxStacks; i++)
            {
                powerUps.TryGrant(kind);
            }
        }

        return powerUps;
    }
}

public class SpecialRiftsTests
{
    [Fact]
    public void RollIsSpecial_ChanceZero_IsNeverSpecial()
    {
        var random = new Random(1);
        for (int i = 0; i < 1000; i++)
        {
            Assert.False(SpecialRifts.RollIsSpecial(random, 0));
        }
    }

    [Fact]
    public void RollIsSpecial_ChanceOne_IsAlwaysSpecial()
    {
        var random = new Random(1);
        for (int i = 0; i < 1000; i++)
        {
            Assert.True(SpecialRifts.RollIsSpecial(random, 1));
        }
    }

    [Fact]
    public void RollIsSpecial_DefaultChance_IsAboutOneInTen()
    {
        var random = new Random(2026);
        const int rolls = 20000;
        int special = 0;
        for (int i = 0; i < rolls; i++)
        {
            if (SpecialRifts.RollIsSpecial(random))
            {
                special++;
            }
        }

        double rate = special / (double)rolls;
        Assert.InRange(rate, 0.09, 0.11);
    }

    [Fact]
    public void DefaultChance_IsLessThanHalf_SoSpecialRiftsAreRarerThanNormalOnes()
    {
        Assert.Equal(0.10, SpecialRifts.DefaultChance);
        Assert.True(SpecialRifts.DefaultChance < 0.5);
    }

    [Theory]
    [InlineData(-0.1)]
    [InlineData(1.1)]
    [InlineData(double.NaN)]
    public void RollIsSpecial_BadChance_Throws(double chance)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => SpecialRifts.RollIsSpecial(new Random(1), chance));
    }

    [Fact]
    public void RollIsSpecial_NullRandom_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => SpecialRifts.RollIsSpecial(null!));
    }

    [Fact]
    public void PickRiftId_SpecialRoll_GivesTheSpecialRift()
    {
        string id = SpecialRifts.PickRiftId("forest_rift", new PowerUps(), new Random(1), chance: 1);

        Assert.Equal(SpecialRifts.RiftId, id);
    }

    [Fact]
    public void PickRiftId_NormalRoll_KeepsTheNormalRift()
    {
        string id = SpecialRifts.PickRiftId("forest_rift", new PowerUps(), new Random(1), chance: 0);

        Assert.Equal("forest_rift", id);
    }

    [Fact]
    public void PickRiftId_EverythingMaxed_AlwaysKeepsTheNormalRift()
    {
        PowerUps maxed = PowerUpsTests.MaxedPowerUps();

        string id = SpecialRifts.PickRiftId("cave_rift", maxed, new Random(1), chance: 1);

        Assert.Equal("cave_rift", id);
    }

    [Fact]
    public void PickRiftId_SameSeed_GivesTheSameAnswers()
    {
        var first = new Random(77);
        var second = new Random(77);
        for (int i = 0; i < 200; i++)
        {
            Assert.Equal(
                SpecialRifts.PickRiftId("lava_rift", new PowerUps(), first),
                SpecialRifts.PickRiftId("lava_rift", new PowerUps(), second));
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void PickRiftId_BlankNormalRift_Throws(string? normal)
    {
        Assert.ThrowsAny<ArgumentException>(() => SpecialRifts.PickRiftId(normal!, new PowerUps(), new Random(1)));
    }

    [Fact]
    public void RewardChoices_OffersAllThreeKinds_AtFirst()
    {
        Assert.Equal(PowerUps.AllKinds, SpecialRifts.RewardChoices(new PowerUps()));
    }

    [Fact]
    public void RewardChoices_LeavesOutMaxedKinds()
    {
        var powerUps = new PowerUps();
        for (int i = 0; i < PowerUps.MaxStacks; i++)
        {
            powerUps.TryGrant(PowerUpKind.Movement);
        }

        Assert.Equal(new[] { PowerUpKind.Health, PowerUpKind.Damage }, SpecialRifts.RewardChoices(powerUps));
    }

    private static List<RoomDefinition> Pool() => new()
    {
        new("start_flat", 0, 0, RoomTags.Start),
        new("start_climb", 0, 1, RoomTags.Start),
        new("hall_flat", 0, 0, RoomTags.Middle),
        new("hall_up", 0, 1, RoomTags.Middle),
        new("hall_high", 1, 1, RoomTags.Middle),
        new("hall_down", 1, 0, RoomTags.Middle),
        new("shrine_flat", 0, 0, RoomTags.Exit),
        new("shrine_high", 1, 1, RoomTags.Exit),
    };

    [Fact]
    public void Generator_WithoutBoss_NeedsNoBossRoomInThePool()
    {
        var generator = new RiftGenerator(Pool(), SpecialRifts.MinMiddleRooms, SpecialRifts.MaxMiddleRooms, includeBoss: false);

        Assert.False(generator.IncludesBoss);
    }

    [Fact]
    public void Generator_WithBoss_StillNeedsABossRoom()
    {
        Assert.Throws<ArgumentException>(() => new RiftGenerator(Pool()));
    }

    [Fact]
    public void Generator_WithoutBoss_BuildsStartMiddlesAndOneExit()
    {
        var generator = new RiftGenerator(Pool(), SpecialRifts.MinMiddleRooms, SpecialRifts.MaxMiddleRooms, includeBoss: false);

        for (int seed = 0; seed < 200; seed++)
        {
            RiftLayout layout = generator.Generate(seed);

            Assert.True(layout.Rooms[0].HasTag(RoomTags.Start));
            Assert.True(layout.Rooms[^1].HasTag(RoomTags.Exit));
            Assert.InRange(layout.MiddleRoomCount, SpecialRifts.MinMiddleRooms, SpecialRifts.MaxMiddleRooms);
            Assert.Equal(layout.MiddleRoomCount + 2, layout.Rooms.Count);
            Assert.False(layout.HasBoss);
            Assert.Equal(-1, layout.BossIndex);
            Assert.Empty(RiftLayoutValidator.ValidateWithoutBoss(layout.Rooms));
        }
    }

    [Fact]
    public void Generator_WithoutBoss_SkipsBossRoomsEvenIfThePoolHasThem()
    {
        List<RoomDefinition> pool = Pool();
        pool.Add(new RoomDefinition("boss_arena", 0, 0, RoomTags.Boss, RoomTags.Middle, RoomTags.Exit));
        var generator = new RiftGenerator(pool, 2, 3, includeBoss: false);

        for (int seed = 0; seed < 200; seed++)
        {
            Assert.DoesNotContain(generator.Generate(seed).Rooms, r => r.HasTag(RoomTags.Boss));
        }
    }

    [Fact]
    public void Generator_WithBoss_StillMakesTheNormalLayout()
    {
        List<RoomDefinition> pool = Pool();
        pool.Add(new RoomDefinition("boss_arena", 0, 0, RoomTags.Boss));
        var generator = new RiftGenerator(pool);

        RiftLayout layout = generator.Generate(3);

        Assert.True(generator.IncludesBoss);
        Assert.True(layout.HasBoss);
        Assert.Equal(layout.Rooms.Count - 2, layout.BossIndex);
        Assert.Empty(RiftLayoutValidator.Validate(layout.Rooms));
    }

    [Fact]
    public void ValidateWithoutBoss_CatchesEveryRuleBroken()
    {
        var rooms = new[]
        {
            new RoomDefinition("exit_first", 0, 0, RoomTags.Exit),
            new RoomDefinition("boss", 0, 1, RoomTags.Boss),
            new RoomDefinition("start_last", 0, 0, RoomTags.Start),
        };

        IReadOnlyList<string> problems = RiftLayoutValidator.ValidateWithoutBoss(rooms);

        Assert.Contains(problems, p => p.Contains("not a start room"));
        Assert.Contains(problems, p => p.Contains("should be a middle room"));
        Assert.Contains(problems, p => p.Contains("not an exit room"));
        Assert.Contains(problems, p => p.Contains("boss room"));
        Assert.Contains(problems, p => p.Contains("exits at height 1"));
        Assert.False(RiftLayoutValidator.IsValidWithoutBoss(rooms));
    }

    [Fact]
    public void ValidateWithoutBoss_TooFewRooms_IsAProblem()
    {
        var rooms = new[] { new RoomDefinition("start", 0, 0, RoomTags.Start) };

        Assert.Single(RiftLayoutValidator.ValidateWithoutBoss(rooms));
    }

    [Fact]
    public void ValidateWithoutBoss_StartAndExit_IsValid()
    {
        var rooms = new[]
        {
            new RoomDefinition("start", 0, 0, RoomTags.Start),
            new RoomDefinition("shrine", 0, 0, RoomTags.Exit),
        };

        Assert.True(RiftLayoutValidator.IsValidWithoutBoss(rooms));
    }
}

public class PowerUpSaveTests
{
    private sealed class World
    {
        public SkillSet Skills { get; } = new();
        public Inventory Inventory { get; } = new();
        public Bank Bank { get; } = new();
        public KeepSlots KeepSlots { get; } = new();
        public Shop Shop { get; } = new(WeaponTiers.CreateTrack());
        public PowerUps PowerUps { get; } = new();

        public SaveData Capture() => SaveData.Capture(Skills, Inventory, Bank, KeepSlots, Shop, powerUps: PowerUps);

        public SaveApplyReport Load(SaveData data) =>
            data.ApplyTo(Skills, Inventory, Bank, KeepSlots, Shop, ItemCatalog.CreateDefault(), PowerUps);
    }

    [Fact]
    public void CurrentVersion_IsAtLeastThree()
    {
        Assert.True(SaveData.CurrentVersion >= 3);
    }

    [Fact]
    public void PowerUps_SurviveSavingAndReloading()
    {
        var before = new World();
        before.PowerUps.TryGrant(PowerUpKind.Health);
        before.PowerUps.TryGrant(PowerUpKind.Health);
        before.PowerUps.TryGrant(PowerUpKind.Damage);

        string json = SaveSerializer.ToJson(before.Capture());
        SaveLoadResult result = SaveSerializer.FromJson(json);
        var after = new World();
        SaveApplyReport report = after.Load(result.Data!);

        Assert.Empty(report.Warnings);
        Assert.Equal(2, after.PowerUps.Count(PowerUpKind.Health));
        Assert.Equal(0, after.PowerUps.Count(PowerUpKind.Movement));
        Assert.Equal(1, after.PowerUps.Count(PowerUpKind.Damage));
        Assert.Equal(20, after.PowerUps.BonusMaxHealth);
        Assert.Equal(2, after.PowerUps.BonusDamage);
    }

    [Fact]
    public void Capture_WritesEveryKindByName()
    {
        var world = new World();
        world.PowerUps.TryGrant(PowerUpKind.Movement);

        SaveData data = world.Capture();

        Assert.Equal(new[] { "Health", "Movement", "Damage" }, data.PowerUps.Select(p => p!.Kind));
        Assert.Equal(new[] { 0, 1, 0 }, data.PowerUps.Select(p => p!.Count));
    }

    [Fact]
    public void ToJson_WritesThePowerUpsList()
    {
        var world = new World();
        world.PowerUps.TryGrant(PowerUpKind.Damage);

        string json = SaveSerializer.ToJson(world.Capture());

        Assert.Contains("\"powerUps\"", json);
        Assert.Contains("\"kind\": \"Damage\"", json);
    }

    [Fact]
    public void Capture_WithoutPowerUps_SavesAnEmptyList()
    {
        var world = new World();

        SaveData data = SaveData.Capture(world.Skills, world.Inventory, world.Bank, world.KeepSlots, world.Shop);

        Assert.Empty(data.PowerUps);
    }

    [Fact]
    public void Load_DoesNotFireChanged()
    {
        var before = new World();
        before.PowerUps.TryGrant(PowerUpKind.Health);
        SaveData data = before.Capture();
        var after = new World();
        int changes = 0;
        after.PowerUps.Changed += () => changes++;

        after.Load(data);

        Assert.Equal(0, changes);
    }

    [Fact]
    public void Load_ReplacesPowerUpsAlreadyHeld()
    {
        var world = new World();
        world.PowerUps.TryGrant(PowerUpKind.Damage);
        var empty = new World().Capture();

        world.Load(empty);

        Assert.Equal(0, world.PowerUps.Count(PowerUpKind.Damage));
    }

    [Fact]
    public void AVersion2Save_StillLoads_WithNoPowerUps()
    {
        SaveLoadResult result = SaveSerializer.FromJson("{\"version\": 2, \"currentArea\": \"forest_edge\"}");
        var world = new World();

        SaveApplyReport report = world.Load(result.Data!);

        Assert.Equal(SaveLoadStatus.Loaded, result.Status);
        Assert.Empty(report.Warnings);
        Assert.Equal(0, world.PowerUps.BonusMaxHealth + world.PowerUps.BonusDamage);
        Assert.Equal(1f, world.PowerUps.SpeedMultiplier);
    }

    [Fact]
    public void Load_SkipsOrFixesBadPowerUps_WithWarnings()
    {
        var data = new SaveData
        {
            PowerUps = new()
            {
                null,
                new PowerUpSave { Kind = "Flight", Count = 3 },
                new PowerUpSave { Kind = null, Count = 1 },
                new PowerUpSave { Kind = "health", Count = 4 },
                new PowerUpSave { Kind = "Health", Count = 9 },
                new PowerUpSave { Kind = "Damage", Count = 50 },
                new PowerUpSave { Kind = "Movement", Count = -2 },
            },
        };
        var world = new World();

        SaveApplyReport report = world.Load(data);

        Assert.Equal(4, world.PowerUps.Count(PowerUpKind.Health));
        Assert.Equal(PowerUps.MaxStacks, world.PowerUps.Count(PowerUpKind.Damage));
        Assert.Equal(0, world.PowerUps.Count(PowerUpKind.Movement));
        Assert.Equal(6, report.Warnings.Count);
        Assert.Contains(report.Warnings, w => w.Contains("Flight"));
        Assert.Contains(report.Warnings, w => w.Contains("out-of-range count for power-up 'Damage'"));
    }

    [Fact]
    public void ApplyTo_WithoutPowerUps_LeavesThemAlone()
    {
        var world = new World();
        world.PowerUps.TryGrant(PowerUpKind.Health);

        new SaveData().ApplyTo(world.Skills, world.Inventory, world.Bank, world.KeepSlots, world.Shop, ItemCatalog.CreateDefault());

        Assert.Equal(1, world.PowerUps.Count(PowerUpKind.Health));
    }
}
