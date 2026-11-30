using Shift.Core;

namespace Shift.Tests;

public class InventoryTests
{
    private static readonly Item Ore = new("copper_ore", "Copper Ore", 10);
    private static readonly Item Log = new("oak_log", "Oak Log", 10);
    private static readonly Item Sword = new("sword", "Sword", 1);

    // --- Setup ---

    [Fact]
    public void NewInventory_UsesDefaultSlotCountAndIsEmpty()
    {
        var inventory = new Inventory();

        Assert.Equal(Inventory.DefaultSlotCount, inventory.SlotCount);
        Assert.Equal(Inventory.DefaultSlotCount, inventory.FreeSlots);
        Assert.False(inventory.IsFull);
        Assert.All(inventory.Slots, slot => Assert.Null(slot));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void SlotCountZeroOrLess_Throws(int slotCount)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Inventory(slotCount));
    }

    // --- Stacking ---

    [Fact]
    public void Add_PutsItemsInOneStack()
    {
        var inventory = new Inventory(3);

        int leftover = inventory.Add(Ore, 4);

        Assert.Equal(0, leftover);
        Assert.Equal(new ItemStack(Ore, 4), inventory.Slots[0]);
        Assert.Equal(2, inventory.FreeSlots);
    }

    [Fact]
    public void Add_TopsUpExistingStackBeforeUsingNewSlot()
    {
        var inventory = new Inventory(3);
        inventory.Add(Ore, 4);

        inventory.Add(Ore, 5);

        Assert.Equal(new ItemStack(Ore, 9), inventory.Slots[0]);
        Assert.Null(inventory.Slots[1]);
    }

    [Fact]
    public void Add_StacksOnlyUpToMaxStackSize()
    {
        var inventory = new Inventory(3);

        inventory.Add(Ore, 25);

        Assert.Equal(new ItemStack(Ore, 10), inventory.Slots[0]);
        Assert.Equal(new ItemStack(Ore, 10), inventory.Slots[1]);
        Assert.Equal(new ItemStack(Ore, 5), inventory.Slots[2]);
        Assert.Equal(25, inventory.Count(Ore));
    }

    [Fact]
    public void Add_DifferentItemsUseSeparateSlots()
    {
        var inventory = new Inventory(3);

        inventory.Add(Ore, 3);
        inventory.Add(Log, 3);

        Assert.Equal(Ore, inventory.Slots[0]!.Value.Item);
        Assert.Equal(Log, inventory.Slots[1]!.Value.Item);
    }

    [Fact]
    public void Add_UnstackableItemTakesOneSlotEach()
    {
        var inventory = new Inventory(3);

        inventory.Add(Sword, 2);

        Assert.Equal(new ItemStack(Sword, 1), inventory.Slots[0]);
        Assert.Equal(new ItemStack(Sword, 1), inventory.Slots[1]);
        Assert.Equal(1, inventory.FreeSlots);
    }

    [Fact]
    public void Add_MatchesItemsById()
    {
        var inventory = new Inventory(2);
        inventory.Add(Ore, 2);

        inventory.Add(new Item("copper_ore", "Copper Ore", 10), 3);

        Assert.Equal(5, inventory.Count(Ore));
        Assert.Equal(1, inventory.FreeSlots);
    }

    [Fact]
    public void Add_FillsGapLeftByRemoval()
    {
        var inventory = new Inventory(3);
        inventory.Add(Ore, 3);
        inventory.Add(Log, 3);
        inventory.Remove(Ore, 3);

        inventory.Add(Sword, 1);

        Assert.Equal(new ItemStack(Sword, 1), inventory.Slots[0]);
    }

    // --- Overflow and full inventory ---

    [Fact]
    public void Add_ReturnsLeftoverWhenNotEverythingFits()
    {
        var inventory = new Inventory(2);

        int leftover = inventory.Add(Ore, 27);

        Assert.Equal(7, leftover);
        Assert.Equal(20, inventory.Count(Ore));
        Assert.True(inventory.IsFull);
    }

    [Fact]
    public void Add_ToFullInventoryIsRejected()
    {
        var inventory = new Inventory(1);
        inventory.Add(Log, 10);

        int leftover = inventory.Add(Ore, 4);

        Assert.Equal(4, leftover);
        Assert.Equal(0, inventory.Count(Ore));
        Assert.Equal(new ItemStack(Log, 10), inventory.Slots[0]);
    }

    [Fact]
    public void Add_FullInventoryCanStillTopUpPartialStack()
    {
        var inventory = new Inventory(1);
        inventory.Add(Ore, 6);
        Assert.True(inventory.IsFull);

        int leftover = inventory.Add(Ore, 6);

        Assert.Equal(2, leftover);
        Assert.Equal(new ItemStack(Ore, 10), inventory.Slots[0]);
    }

    [Fact]
    public void IsFull_IsTrueOnlyWhenEverySlotIsUsed()
    {
        var inventory = new Inventory(2);

        inventory.Add(Ore, 1);
        Assert.False(inventory.IsFull);

        inventory.Add(Log, 1);
        Assert.True(inventory.IsFull);
    }

    [Fact]
    public void Add_ZeroDoesNothing()
    {
        var inventory = new Inventory(1);

        Assert.Equal(0, inventory.Add(Ore, 0));
        Assert.Null(inventory.Slots[0]);
    }

    [Fact]
    public void Add_NegativeAmountThrows()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Inventory().Add(Ore, -1));
    }

    [Fact]
    public void Add_NullItemThrows()
    {
        Assert.Throws<ArgumentNullException>(() => new Inventory().Add(null!, 1));
    }

    [Fact]
    public void CanAdd_ReportsWhetherEverythingFits()
    {
        var inventory = new Inventory(2);
        inventory.Add(Ore, 6);
        inventory.Add(Log, 10);

        Assert.True(inventory.CanAdd(Ore, 4));
        Assert.False(inventory.CanAdd(Ore, 5));
        Assert.False(inventory.CanAdd(Sword, 1));
        Assert.Equal(6, inventory.Count(Ore));
    }

    // --- Removal ---

    [Fact]
    public void Remove_TakesAmountAndKeepsTheRest()
    {
        var inventory = new Inventory(2);
        inventory.Add(Ore, 8);

        bool removed = inventory.Remove(Ore, 3);

        Assert.True(removed);
        Assert.Equal(new ItemStack(Ore, 5), inventory.Slots[0]);
    }

    [Fact]
    public void Remove_EmptiesSlotWhenStackIsUsedUp()
    {
        var inventory = new Inventory(2);
        inventory.Add(Ore, 4);

        inventory.Remove(Ore, 4);

        Assert.Null(inventory.Slots[0]);
        Assert.False(inventory.Contains(Ore));
    }

    [Fact]
    public void Remove_SpansStacksStartingFromLastSlot()
    {
        var inventory = new Inventory(3);
        inventory.Add(Ore, 25);

        inventory.Remove(Ore, 12);

        Assert.Equal(new ItemStack(Ore, 10), inventory.Slots[0]);
        Assert.Equal(new ItemStack(Ore, 3), inventory.Slots[1]);
        Assert.Null(inventory.Slots[2]);
        Assert.Equal(13, inventory.Count(Ore));
    }

    [Fact]
    public void Remove_MoreThanHeldRemovesNothing()
    {
        var inventory = new Inventory(2);
        inventory.Add(Ore, 4);

        bool removed = inventory.Remove(Ore, 5);

        Assert.False(removed);
        Assert.Equal(4, inventory.Count(Ore));
    }

    [Fact]
    public void Remove_ItemNotHeldReturnsFalse()
    {
        Assert.False(new Inventory().Remove(Ore, 1));
    }

    [Fact]
    public void Remove_LeavesOtherItemsAlone()
    {
        var inventory = new Inventory(2);
        inventory.Add(Ore, 4);
        inventory.Add(Log, 4);

        inventory.Remove(Ore, 4);

        Assert.Equal(4, inventory.Count(Log));
    }

    [Fact]
    public void Remove_NegativeAmountThrows()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Inventory().Remove(Ore, -1));
    }

    // --- Slot upgrades ---

    [Fact]
    public void AddSlots_IncreasesSlotCountAndKeepsItems()
    {
        var inventory = new Inventory(1);
        inventory.Add(Ore, 10);

        inventory.AddSlots(2);

        Assert.Equal(3, inventory.SlotCount);
        Assert.Equal(2, inventory.FreeSlots);
        Assert.False(inventory.IsFull);
        Assert.Equal(new ItemStack(Ore, 10), inventory.Slots[0]);
    }

    [Fact]
    public void AddSlots_LetsFullInventoryAcceptMore()
    {
        var inventory = new Inventory(1);
        inventory.Add(Ore, 10);
        Assert.Equal(5, inventory.Add(Ore, 5));

        inventory.AddSlots(1);

        Assert.Equal(0, inventory.Add(Ore, 5));
        Assert.Equal(15, inventory.Count(Ore));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-2)]
    public void AddSlotsZeroOrLess_Throws(int extraSlots)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Inventory().AddSlots(extraSlots));
    }

    // --- Change event ---

    [Fact]
    public void Changed_FiresOnAddRemoveAndAddSlots()
    {
        var inventory = new Inventory(1);
        int calls = 0;
        inventory.Changed += () => calls++;

        inventory.Add(Ore, 2);
        inventory.Remove(Ore, 1);
        inventory.AddSlots(1);

        Assert.Equal(3, calls);
    }

    [Fact]
    public void Changed_DoesNotFireWhenNothingChanges()
    {
        var inventory = new Inventory(1);
        inventory.Add(Log, 10);
        int calls = 0;
        inventory.Changed += () => calls++;

        inventory.Add(Ore, 3);
        inventory.Remove(Ore, 1);
        inventory.Add(Ore, 0);

        Assert.Equal(0, calls);
    }

    // --- TakeSlot and Clear ---

    [Fact]
    public void TakeSlot_ReturnsStackAndEmptiesSlot()
    {
        var ore = new Item("copper_ore", "Copper Ore", 10);
        var inventory = new Inventory(3);
        inventory.Add(ore, 7);
        int changes = 0;
        inventory.Changed += () => changes++;

        ItemStack? taken = inventory.TakeSlot(0);

        Assert.Equal(new ItemStack(ore, 7), taken);
        Assert.Null(inventory.Slots[0]);
        Assert.Equal(0, inventory.Count(ore));
        Assert.Equal(1, changes);
    }

    [Fact]
    public void TakeSlot_EmptySlot_ReturnsNullWithoutChange()
    {
        var inventory = new Inventory(3);
        int changes = 0;
        inventory.Changed += () => changes++;

        Assert.Null(inventory.TakeSlot(1));
        Assert.Equal(0, changes);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(3)]
    public void TakeSlot_OutOfRange_Throws(int index)
    {
        var inventory = new Inventory(3);

        Assert.Throws<ArgumentOutOfRangeException>(() => inventory.TakeSlot(index));
    }

    [Fact]
    public void Clear_EmptiesEverySlotAndReturnsWhatWasRemoved()
    {
        var ore = new Item("copper_ore", "Copper Ore", 10);
        var coin = new Item("coin", "Coin");
        var inventory = new Inventory(4);
        inventory.Add(ore, 15);
        inventory.Add(coin, 3);

        IReadOnlyList<ItemStack> removed = inventory.Clear();

        Assert.Equal(new[] { new ItemStack(ore, 10), new ItemStack(ore, 5), new ItemStack(coin, 3) }, removed);
        Assert.Equal(4, inventory.FreeSlots);
        Assert.Equal(4, inventory.SlotCount);
    }
}
