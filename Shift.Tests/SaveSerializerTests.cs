using Shift.Core;

namespace Shift.Tests;

public class SaveSerializerTests
{
    [Fact]
    public void ToJson_ThenFromJson_ReadsTheSameData()
    {
        var data = new SaveData
        {
            InventorySlotCount = 20,
            Skills = { new SkillSave { Name = "Combat", Level = 3, Xp = 40, LevelCap = 15 } },
            Inventory = { new SlotSave { Slot = 2, ItemId = "coin", Count = 99 } },
            Bank = { new StackSave { ItemId = "copper_ore", Count = 12 } },
            KeepSlots = { new SlotSave { Slot = 0, ItemId = "void_blade", Count = 1 } },
            Upgrades = { new UpgradeSave { TrackId = "weapon", Level = 2 } },
        };

        var result = SaveSerializer.FromJson(SaveSerializer.ToJson(data));

        Assert.Equal(SaveLoadStatus.Loaded, result.Status);
        Assert.Null(result.Error);
        var loaded = result.Data!;
        Assert.Equal(SaveData.CurrentVersion, loaded.Version);
        Assert.Equal(20, loaded.InventorySlotCount);
        Assert.Equal(("Combat", 3, 40, 15), (loaded.Skills[0]!.Name, loaded.Skills[0]!.Level, loaded.Skills[0]!.Xp, loaded.Skills[0]!.LevelCap));
        Assert.Equal((2, "coin", 99), (loaded.Inventory[0]!.Slot, loaded.Inventory[0]!.ItemId, loaded.Inventory[0]!.Count));
        Assert.Equal(("copper_ore", 12), (loaded.Bank[0]!.ItemId, loaded.Bank[0]!.Count));
        Assert.Equal((0, "void_blade", 1), (loaded.KeepSlots[0]!.Slot, loaded.KeepSlots[0]!.ItemId, loaded.KeepSlots[0]!.Count));
        Assert.Equal(("weapon", 2), (loaded.Upgrades[0]!.TrackId, loaded.Upgrades[0]!.Level));
    }

    [Fact]
    public void ToJson_WritesTheVersionAndReadableNames()
    {
        string json = SaveSerializer.ToJson(new SaveData());

        Assert.Contains($"\"version\": {SaveData.CurrentVersion}", json);
        Assert.Contains("\"skills\"", json);
        Assert.Contains("\"keepSlots\"", json);
    }

    [Fact]
    public void CurrentAreaAndHubTeleportCooldown_SurviveARoundTrip()
    {
        var data = new SaveData { CurrentArea = "lava_core", HubTeleportCooldown = 123.5f };

        SaveData loaded = SaveSerializer.FromJson(SaveSerializer.ToJson(data)).Data!;

        Assert.Equal("lava_core", loaded.CurrentArea);
        Assert.Equal(123.5f, loaded.HubTeleportCooldown);
    }

    [Fact]
    public void FromJson_AVersion1Save_StillLoads_WithTheHubAndNoCooldown()
    {
        var result = SaveSerializer.FromJson("{\"version\": 1, \"skills\": []}");

        Assert.Equal(SaveLoadStatus.Loaded, result.Status);
        Assert.Null(result.Data!.CurrentArea);
        Assert.Equal(0f, result.Data.HubTeleportCooldown);
    }

    [Fact]
    public void ToJson_Null_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => SaveSerializer.ToJson(null!));
    }

    // --- Missing save ---

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   \n\t ")]
    public void FromJson_NoText_IsMissing(string? json)
    {
        var result = SaveSerializer.FromJson(json);

        Assert.Equal(SaveLoadStatus.Missing, result.Status);
        Assert.Null(result.Data);
    }

    // --- Corrupted save ---

    [Theory]
    [InlineData("{ this is not json")]
    [InlineData("{\"version\": 1, \"skills\": [")]
    [InlineData("\u0000\u0001garbage")]
    [InlineData("[1, 2, 3]")]
    [InlineData("\"just a string\"")]
    [InlineData("{\"version\": \"one\"}")]
    [InlineData("{\"skills\": 5}")]
    [InlineData("{\"inventory\": [{\"slot\": \"zero\"}]}")]
    public void FromJson_BrokenText_IsCorrupted_AndDoesNotThrow(string json)
    {
        var result = SaveSerializer.FromJson(json);

        Assert.Equal(SaveLoadStatus.Corrupted, result.Status);
        Assert.Null(result.Data);
        Assert.False(string.IsNullOrEmpty(result.Error));
    }

    [Fact]
    public void FromJson_LiteralNull_IsCorrupted()
    {
        var result = SaveSerializer.FromJson("null");

        Assert.Equal(SaveLoadStatus.Corrupted, result.Status);
    }

    [Fact]
    public void FromJson_TruncatedRealSave_IsCorrupted()
    {
        string json = SaveSerializer.ToJson(new SaveData
        {
            Skills = { new SkillSave { Name = "Combat", Level = 3, LevelCap = 15 } },
        });

        var result = SaveSerializer.FromJson(json[..(json.Length / 2)]);

        Assert.Equal(SaveLoadStatus.Corrupted, result.Status);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(SaveData.CurrentVersion + 1)]
    public void FromJson_UnsupportedVersion_IsCorrupted(int version)
    {
        var result = SaveSerializer.FromJson($"{{\"version\": {version}}}");

        Assert.Equal(SaveLoadStatus.Corrupted, result.Status);
        Assert.Contains(version.ToString(), result.Error);
    }

    // --- Lenient reading ---

    [Fact]
    public void FromJson_EmptyObject_LoadsWithEmptyLists()
    {
        var result = SaveSerializer.FromJson("{\"version\": 1}");

        Assert.Equal(SaveLoadStatus.Loaded, result.Status);
        Assert.Empty(result.Data!.Skills);
        Assert.Empty(result.Data.Inventory);
    }

    [Fact]
    public void FromJson_IgnoresUnknownFields_AndPropertyCase()
    {
        var result = SaveSerializer.FromJson("{\"Version\": 1, \"futureThing\": true, \"BANK\": [{\"itemId\": \"coin\", \"count\": 3}]}");

        Assert.Equal(SaveLoadStatus.Loaded, result.Status);
        Assert.Equal(3, result.Data!.Bank[0]!.Count);
    }
}
