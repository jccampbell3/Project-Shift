using Shift.Core;

namespace Shift.Tests;

public class TreasureChestTests
{
    [Fact]
    public void NewChest_IsClosed_AndUsesTheTreasureTable()
    {
        var chest = new TreasureChest();
        Assert.False(chest.IsOpen);
        Assert.Same(LootTables.Treasure, chest.Table);
    }

    [Fact]
    public void Opening_GivesTwoToThreeRollsOfLoot_AndOpensTheChest()
    {
        for (int seed = 0; seed < 200; seed++)
        {
            var chest = new TreasureChest();
            IReadOnlyList<LootDrop> loot = chest.TryOpen(new Random(seed));

            Assert.True(chest.IsOpen);
            Assert.InRange(loot.Count, 1, TreasureChest.MaxRolls);
            Assert.All(loot, d => Assert.True(d.Quantity > 0));
            Assert.Equal(loot.Count, loot.Select(d => d.Item).Distinct().Count());
        }
    }

    [Fact]
    public void Opening_AddsRepeatsOfTheSameItemTogether()
    {
        // A table with one entry: every roll is coins, so 2-3 rolls must come back as one pile.
        var chest = new TreasureChest(new LootTable(new LootEntry(LootTables.Coin, 10, 10, 1)));
        IReadOnlyList<LootDrop> loot = chest.TryOpen(new Random(1));

        LootDrop pile = Assert.Single(loot);
        Assert.Equal(LootTables.Coin, pile.Item);
        Assert.InRange(pile.Quantity, 10 * TreasureChest.MinRolls, 10 * TreasureChest.MaxRolls);
    }

    [Fact]
    public void Opening_Again_GivesNothing()
    {
        var chest = new TreasureChest();
        chest.TryOpen(new Random(3));
        Assert.Empty(chest.TryOpen(new Random(3)));
        Assert.True(chest.IsOpen);
    }

    [Fact]
    public void Opened_FiresOnce_WithTheLoot()
    {
        var chest = new TreasureChest();
        var seen = new List<IReadOnlyList<LootDrop>>();
        chest.Opened += seen.Add;

        IReadOnlyList<LootDrop> loot = chest.TryOpen(new Random(5));
        chest.TryOpen(new Random(5));

        Assert.Single(seen);
        Assert.Equal(loot, seen[0]);
    }

    [Fact]
    public void SameSeed_GivesTheSameLoot()
    {
        IReadOnlyList<LootDrop> a = new TreasureChest().TryOpen(new Random(42));
        IReadOnlyList<LootDrop> b = new TreasureChest().TryOpen(new Random(42));
        Assert.Equal(a, b);
    }

    [Fact]
    public void NullRandom_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new TreasureChest().TryOpen(null!));
    }

    [Fact]
    public void TreasureTable_HasTheAgreedItemsAndWeights()
    {
        LootTable table = LootTables.Treasure;
        Assert.Equal(1000, table.TotalWeight);
        Assert.Equal(
            new[] { "coin", "copper_ore", "rift_shard", "healing_salve", "shift_crystal" },
            table.Entries.Select(e => e.Item.Id));
        Assert.Equal(new[] { 400, 250, 200, 100, 50 }, table.Entries.Select(e => e.Weight));
    }

    [Fact]
    public void TreasureItems_AreAllInTheItemCatalog_SoTheyCanBeSaved()
    {
        ItemCatalog catalog = ItemCatalog.CreateDefault();
        Assert.All(LootTables.Treasure.Entries, e => Assert.True(catalog.TryGet(e.Item.Id, out _), e.Item.Id));
    }
}

public class AmbushTriggerTests
{
    [Fact]
    public void FiresOnlyTheFirstTime()
    {
        var ambush = new AmbushTrigger();
        int fired = 0;
        ambush.Triggered += () => fired++;

        Assert.False(ambush.IsTriggered);
        Assert.True(ambush.TryTrigger());
        Assert.False(ambush.TryTrigger());
        Assert.False(ambush.TryTrigger());

        Assert.True(ambush.IsTriggered);
        Assert.Equal(1, fired);
    }
}

public class RoomHazardsTests
{
    [Fact]
    public void Spikes_HurtLessThanLava_AndBounceThePlayer()
    {
        Assert.Equal(15, RoomHazards.SpikeDamage);
        Assert.True(RoomHazards.SpikeDamage < 20);
        Assert.True(RoomHazards.SpikeBounceSpeed > 0f);
    }
}

public class TreasureRoomPlacementTests
{
    [Fact]
    public void TreasureRooms_OnlyFitDeadEnds()
    {
        var vault = new RoomDefinition("vault", 0, 0, RoomTags.Side, RoomTags.Treasure, RoomTags.Middle) { Doors = DoorSides.All };
        foreach (CellRole role in Enum.GetValues<CellRole>())
        {
            Assert.Equal(role == CellRole.DeadEnd, BranchingRiftGenerator.FitsRole(vault, role));
        }
    }

    [Fact]
    public void InTheGamePool_TreasureRoomsAreOnlyEverDeadEnds()
    {
        var generator = new BranchingRiftGenerator(GameRoomPoolTests.NormalPool());
        int chests = 0;
        for (int seed = 0; seed < 500; seed++)
        {
            foreach (GridRoom room in generator.Generate(seed).Rooms.Where(r => r.Room.HasTag(RoomTags.Treasure)))
            {
                Assert.Equal(CellRole.DeadEnd, room.Role);
                chests++;
            }
        }

        Assert.True(chests > 100, $"Only {chests} treasure rooms in 500 rifts.");
    }
}
