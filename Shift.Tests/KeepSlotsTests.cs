using Shift.Core;

namespace Shift.Tests;

public class KeepSlotsTests
{
    private static readonly Item Ore = new("copper_ore", "Copper Ore", 10);
    private static readonly Item Coin = new("coin", "Coin");
    private static readonly Item Blade = new("void_blade", "Void Blade", 1);
    private static readonly Item Shard = new("rift_shard", "Rift Shard");

    // --- Setup ---

    [Fact]
    public void NewKeepSlots_HasThreeEmptySlots()
    {
        var keep = new KeepSlots();

        Assert.Equal(3, keep.SlotCount);
        Assert.Equal(3, keep.FreeSlots);
        Assert.False(keep.IsFull);
        Assert.All(keep.Slots, slot => Assert.Null(slot));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-2)]
    public void Constructor_NonPositiveSlotCount_Throws(int slots)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new KeepSlots(slots));
    }

    // --- StoreFrom ---

    [Fact]
    public void StoreFrom_MovesWholeStackOutOfInventory()
    {
        var inventory = new Inventory(5);
        inventory.Add(Ore, 7);
        var keep = new KeepSlots();

        bool stored = keep.StoreFrom(inventory, 0);

        Assert.True(stored);
        Assert.Equal(new ItemStack(Ore, 7), keep.Slots[0]);
        Assert.Equal(0, inventory.Count(Ore));
        Assert.Equal(2, keep.FreeSlots);
    }

    [Fact]
    public void StoreFrom_HoldsAnyKindOfItem()
    {
        var inventory = new Inventory(5);
        inventory.Add(Blade, 1);
        inventory.Add(Coin, 40);
        inventory.Add(Ore, 3);
        var keep = new KeepSlots();

        Assert.True(keep.StoreFrom(inventory, 0));
        Assert.True(keep.StoreFrom(inventory, 1));
        Assert.True(keep.StoreFrom(inventory, 2));

        Assert.True(keep.IsFull);
        Assert.Equal(1, keep.Count(Blade));
        Assert.Equal(40, keep.Count(Coin));
        Assert.Equal(3, keep.Count(Ore));
    }

    [Fact]
    public void StoreFrom_WhenFull_MovesNothing()
    {
        var inventory = new Inventory(5);
        inventory.Add(Blade, 1);
        inventory.Add(Coin, 1);
        inventory.Add(Ore, 1);
        inventory.Add(Shard, 1);
        var keep = new KeepSlots();
        keep.StoreFrom(inventory, 0);
        keep.StoreFrom(inventory, 1);
        keep.StoreFrom(inventory, 2);

        bool stored = keep.StoreFrom(inventory, 3);

        Assert.False(stored);
        Assert.Equal(1, inventory.Count(Shard));
        Assert.Equal(0, keep.Count(Shard));
    }

    [Fact]
    public void StoreFrom_EmptyInventorySlot_MovesNothing()
    {
        var inventory = new Inventory(5);
        var keep = new KeepSlots();
        int changes = 0;
        keep.Changed += () => changes++;

        Assert.False(keep.StoreFrom(inventory, 2));
        Assert.Equal(3, keep.FreeSlots);
        Assert.Equal(0, changes);
    }

    // --- RetrieveTo ---

    [Fact]
    public void RetrieveTo_MovesStackBackToInventory()
    {
        var inventory = new Inventory(5);
        inventory.Add(Ore, 7);
        var keep = new KeepSlots();
        keep.StoreFrom(inventory, 0);

        int moved = keep.RetrieveTo(inventory, 0);

        Assert.Equal(7, moved);
        Assert.Equal(7, inventory.Count(Ore));
        Assert.Null(keep.Slots[0]);
    }

    [Fact]
    public void RetrieveTo_InventoryTooFull_LeftoverStaysInKeepSlot()
    {
        var inventory = new Inventory(1);
        inventory.Add(Ore, 10);
        var keep = new KeepSlots();
        keep.StoreFrom(inventory, 0);
        inventory.Add(Ore, 6);

        int moved = keep.RetrieveTo(inventory, 0);

        Assert.Equal(4, moved);
        Assert.Equal(10, inventory.Count(Ore));
        Assert.Equal(new ItemStack(Ore, 6), keep.Slots[0]);
    }

    [Fact]
    public void RetrieveTo_NoRoomAtAll_MovesNothing()
    {
        var inventory = new Inventory(1);
        inventory.Add(Coin, 1);
        var keep = new KeepSlots();
        keep.StoreFrom(inventory, 0);
        inventory.Add(Ore, 10);
        int changes = 0;
        keep.Changed += () => changes++;

        Assert.Equal(0, keep.RetrieveTo(inventory, 0));
        Assert.Equal(new ItemStack(Coin, 1), keep.Slots[0]);
        Assert.Equal(0, changes);
    }

    [Fact]
    public void RetrieveTo_EmptyKeepSlot_ReturnsZero()
    {
        var keep = new KeepSlots();

        Assert.Equal(0, keep.RetrieveTo(new Inventory(5), 1));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(3)]
    public void RetrieveTo_OutOfRange_Throws(int slot)
    {
        var keep = new KeepSlots();

        Assert.Throws<ArgumentOutOfRangeException>(() => keep.RetrieveTo(new Inventory(5), slot));
    }
}
