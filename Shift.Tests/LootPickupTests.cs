using Shift.Core;

namespace Shift.Tests;

public class LootPickupTests
{
    private static readonly Item Coin = new("coin", "Coin", maxStackSize: 1000);
    private static readonly Item Filler = new("filler", "Filler", maxStackSize: 1);

    [Fact]
    public void NewPickup_HoldsTheItemAndQuantity()
    {
        var pickup = new LootPickup(Coin, 12);

        Assert.Same(Coin, pickup.Item);
        Assert.Equal(12, pickup.Remaining);
        Assert.False(pickup.IsEmpty);
    }

    [Fact]
    public void PickupFromLootDrop_CopiesTheRoll()
    {
        var pickup = new LootPickup(new LootDrop(Coin, 7));

        Assert.Same(Coin, pickup.Item);
        Assert.Equal(7, pickup.Remaining);
    }

    [Fact]
    public void Collect_MovesEverythingIntoTheInventory()
    {
        var pickup = new LootPickup(Coin, 12);
        var inventory = new Inventory();

        int collected = pickup.Collect(inventory);

        Assert.Equal(12, collected);
        Assert.Equal(12, inventory.Count(Coin));
        Assert.True(pickup.IsEmpty);
    }

    [Fact]
    public void Collect_WithFullInventory_LeavesItOnTheGround()
    {
        var pickup = new LootPickup(Coin, 5);
        var inventory = new Inventory(slotCount: 1);
        inventory.Add(Filler, 1);

        int collected = pickup.Collect(inventory);

        Assert.Equal(0, collected);
        Assert.Equal(5, pickup.Remaining);
        Assert.False(pickup.IsEmpty);
    }

    [Fact]
    public void Collect_PartialFit_KeepsTheRestThenFinishesLater()
    {
        var stone = new Item("stone", "Stone", maxStackSize: 10);
        var pickup = new LootPickup(stone, 15);
        var inventory = new Inventory(slotCount: 1);

        Assert.Equal(10, pickup.Collect(inventory));
        Assert.Equal(5, pickup.Remaining);

        inventory.AddSlots(1);
        Assert.Equal(5, pickup.Collect(inventory));
        Assert.True(pickup.IsEmpty);
        Assert.Equal(15, inventory.Count(stone));
    }

    [Fact]
    public void Collect_WhenEmpty_DoesNothing()
    {
        var pickup = new LootPickup(Coin, 1);
        var inventory = new Inventory();
        pickup.Collect(inventory);

        Assert.Equal(0, pickup.Collect(inventory));
        Assert.Equal(1, inventory.Count(Coin));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public void QuantityBelowOne_Throws(int quantity)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new LootPickup(Coin, quantity));
    }

    [Fact]
    public void NullArguments_Throw()
    {
        Assert.Throws<ArgumentNullException>(() => new LootPickup(null!, 1));
        Assert.Throws<ArgumentNullException>(() => new LootPickup(Coin, 1).Collect(null!));
    }
}
