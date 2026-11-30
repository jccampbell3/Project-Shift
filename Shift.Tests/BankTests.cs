using Shift.Core;

namespace Shift.Tests;

public class BankTests
{
    private static readonly Item Ore = new("copper_ore", "Copper Ore", 10);
    private static readonly Item Log = new("oak_log", "Oak Log", 10);
    private static readonly Item Sword = new("sword", "Sword", 1);

    private static Inventory InventoryWith(Item item, int amount, int slots = 5)
    {
        var inventory = new Inventory(slots);
        Assert.Equal(0, inventory.Add(item, amount));
        return inventory;
    }

    // --- Setup ---

    [Fact]
    public void NewBank_IsEmpty()
    {
        var bank = new Bank();

        Assert.True(bank.IsEmpty);
        Assert.Empty(bank.Items);
        Assert.Equal(0, bank.Count(Ore));
        Assert.False(bank.Contains(Ore));
    }

    // --- Deposit ---

    [Fact]
    public void Deposit_MovesItemsFromInventoryToBank()
    {
        var bank = new Bank();
        var inventory = InventoryWith(Ore, 7);

        bool deposited = bank.Deposit(inventory, Ore, 5);

        Assert.True(deposited);
        Assert.Equal(5, bank.Count(Ore));
        Assert.Equal(2, inventory.Count(Ore));
    }

    [Fact]
    public void Deposit_MoreThanInventoryHas_MovesNothing()
    {
        var bank = new Bank();
        var inventory = InventoryWith(Ore, 3);

        bool deposited = bank.Deposit(inventory, Ore, 4);

        Assert.False(deposited);
        Assert.Equal(0, bank.Count(Ore));
        Assert.Equal(3, inventory.Count(Ore));
        Assert.True(bank.IsEmpty);
    }

    [Fact]
    public void Deposit_HasNoStackLimit()
    {
        var bank = new Bank();
        var inventory = InventoryWith(Ore, 50);

        bank.Deposit(inventory, Ore, 50);

        // Five inventory stacks of 10 become one bank entry of 50.
        Assert.Single(bank.Items);
        Assert.Equal(new ItemStack(Ore, 50), bank.Items[0]);
        Assert.Equal(0, inventory.Count(Ore));
    }

    [Fact]
    public void Deposit_SameItemTwice_AddsToOneEntry()
    {
        var bank = new Bank();
        var inventory = InventoryWith(Ore, 8);

        bank.Deposit(inventory, Ore, 3);
        bank.Deposit(inventory, Ore, 5);

        Assert.Single(bank.Items);
        Assert.Equal(8, bank.Count(Ore));
    }

    [Fact]
    public void Deposit_MatchesItemsById()
    {
        var bank = new Bank();
        var inventory = InventoryWith(Ore, 4);
        var sameOre = new Item("copper_ore", "Copper Ore", 10);

        bank.Deposit(inventory, Ore, 4);

        Assert.Equal(4, bank.Count(sameOre));
    }

    [Fact]
    public void Items_KeepFirstDepositOrder()
    {
        var bank = new Bank();
        var inventory = new Inventory(5);
        inventory.Add(Log, 2);
        inventory.Add(Ore, 2);
        inventory.Add(Sword, 1);

        bank.Deposit(inventory, Log, 1);
        bank.Deposit(inventory, Ore, 2);
        bank.Deposit(inventory, Sword, 1);
        bank.Deposit(inventory, Log, 1);

        Assert.Equal(new[] { Log, Ore, Sword }, bank.Items.Select(entry => entry.Item));
    }

    [Fact]
    public void DepositAll_MovesEveryOneOfTheItem()
    {
        var bank = new Bank();
        var inventory = InventoryWith(Ore, 23);
        inventory.Add(Log, 4);

        int deposited = bank.DepositAll(inventory, Ore);

        Assert.Equal(23, deposited);
        Assert.Equal(23, bank.Count(Ore));
        Assert.Equal(0, inventory.Count(Ore));
        Assert.Equal(4, inventory.Count(Log));
    }

    [Fact]
    public void DepositAll_ItemNotCarried_ReturnsZero()
    {
        var bank = new Bank();
        var inventory = new Inventory(5);

        Assert.Equal(0, bank.DepositAll(inventory, Ore));
        Assert.True(bank.IsEmpty);
    }

    [Fact]
    public void Deposit_PastIntMax_ThrowsAndKeepsInventoryItems()
    {
        var bank = new Bank();
        var bigOre = new Item("copper_ore", "Copper Ore", int.MaxValue);
        var first = InventoryWith(bigOre, int.MaxValue, slots: 1);
        bank.Deposit(first, bigOre, int.MaxValue);
        var second = InventoryWith(bigOre, 1, slots: 1);

        Assert.Throws<InvalidOperationException>(() => bank.Deposit(second, bigOre, 1));
        Assert.Equal(1, second.Count(bigOre));
        Assert.Equal(int.MaxValue, bank.Count(bigOre));
    }

    // --- Withdraw ---

    [Fact]
    public void Withdraw_MovesItemsFromBankToInventory()
    {
        var bank = new Bank();
        var inventory = InventoryWith(Ore, 9);
        bank.Deposit(inventory, Ore, 9);

        int withdrawn = bank.Withdraw(inventory, Ore, 6);

        Assert.Equal(6, withdrawn);
        Assert.Equal(3, bank.Count(Ore));
        Assert.Equal(6, inventory.Count(Ore));
    }

    [Fact]
    public void Withdraw_Everything_RemovesTheEntry()
    {
        var bank = new Bank();
        var inventory = InventoryWith(Ore, 4);
        bank.Deposit(inventory, Ore, 4);

        bank.Withdraw(inventory, Ore, 4);

        Assert.True(bank.IsEmpty);
        Assert.False(bank.Contains(Ore));
    }

    [Fact]
    public void Withdraw_MoreThanBankHas_GivesOnlyWhatItHas()
    {
        var bank = new Bank();
        var inventory = InventoryWith(Ore, 4);
        bank.Deposit(inventory, Ore, 4);

        int withdrawn = bank.Withdraw(inventory, Ore, 100);

        Assert.Equal(4, withdrawn);
        Assert.Equal(4, inventory.Count(Ore));
        Assert.True(bank.IsEmpty);
    }

    [Fact]
    public void Withdraw_ItemNotInBank_ReturnsZero()
    {
        var bank = new Bank();
        var inventory = new Inventory(5);

        Assert.Equal(0, bank.Withdraw(inventory, Ore, 3));
        Assert.Equal(0, inventory.Count(Ore));
    }

    [Fact]
    public void Withdraw_IntoFullInventory_LeavesEverythingInBank()
    {
        var bank = new Bank();
        var source = InventoryWith(Ore, 8);
        bank.Deposit(source, Ore, 8);
        var full = InventoryWith(Log, 20, slots: 2);
        Assert.True(full.IsFull);

        int withdrawn = bank.Withdraw(full, Ore, 8);

        Assert.Equal(0, withdrawn);
        Assert.Equal(8, bank.Count(Ore));
        Assert.Equal(0, full.Count(Ore));
    }

    [Fact]
    public void Withdraw_IntoNearlyFullInventory_LeavesLeftoverInBank()
    {
        var bank = new Bank();
        var source = InventoryWith(Ore, 30);
        bank.Deposit(source, Ore, 30);

        // 2 slots: one Log stack and one Ore stack of 7 with room for 3 more.
        var inventory = new Inventory(2);
        inventory.Add(Log, 10);
        inventory.Add(Ore, 7);

        int withdrawn = bank.Withdraw(inventory, Ore, 30);

        Assert.Equal(3, withdrawn);
        Assert.Equal(10, inventory.Count(Ore));
        Assert.Equal(27, bank.Count(Ore));
    }

    [Fact]
    public void WithdrawAll_TakesAsMuchAsFits()
    {
        var bank = new Bank();
        var source = InventoryWith(Ore, 25);
        bank.Deposit(source, Ore, 25);
        var inventory = new Inventory(2);

        int withdrawn = bank.WithdrawAll(inventory, Ore);

        Assert.Equal(20, withdrawn);
        Assert.True(inventory.IsFull);
        Assert.Equal(5, bank.Count(Ore));
    }

    // --- Clear ---

    [Fact]
    public void Clear_EmptiesBankAndReturnsWhatWasRemoved()
    {
        var bank = new Bank();
        var inventory = InventoryWith(Ore, 10);
        inventory.Add(Log, 5);
        bank.Deposit(inventory, Ore, 10);
        bank.Deposit(inventory, Log, 5);
        int changes = 0;
        bank.Changed += () => changes++;

        IReadOnlyList<ItemStack> removed = bank.Clear();

        Assert.Equal(new[] { new ItemStack(Ore, 10), new ItemStack(Log, 5) }, removed);
        Assert.True(bank.IsEmpty);
        Assert.Equal(1, changes);
    }

    [Fact]
    public void Clear_EmptyBank_DoesNotRaiseChanged()
    {
        var bank = new Bank();
        int changes = 0;
        bank.Changed += () => changes++;

        Assert.Empty(bank.Clear());
        Assert.Equal(0, changes);
    }

    // --- Changed event ---

    [Fact]
    public void Changed_RaisedOnDepositAndWithdraw()
    {
        var bank = new Bank();
        var inventory = InventoryWith(Ore, 4);
        int changes = 0;
        bank.Changed += () => changes++;

        bank.Deposit(inventory, Ore, 4);
        bank.Withdraw(inventory, Ore, 2);

        Assert.Equal(2, changes);
    }

    [Fact]
    public void Changed_NotRaisedWhenNothingMoves()
    {
        var bank = new Bank();
        var inventory = InventoryWith(Ore, 2);
        int changes = 0;
        bank.Changed += () => changes++;

        bank.Deposit(inventory, Ore, 5);
        bank.Deposit(inventory, Ore, 0);
        bank.Withdraw(inventory, Log, 3);

        Assert.Equal(0, changes);
    }

    // --- Argument checks ---

    [Fact]
    public void NegativeAmounts_Throw()
    {
        var bank = new Bank();
        var inventory = new Inventory(5);

        Assert.Throws<ArgumentOutOfRangeException>(() => bank.Deposit(inventory, Ore, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => bank.Withdraw(inventory, Ore, -1));
    }

    [Fact]
    public void NullArguments_Throw()
    {
        var bank = new Bank();
        var inventory = new Inventory(5);

        Assert.Throws<ArgumentNullException>(() => bank.Deposit(null!, Ore, 1));
        Assert.Throws<ArgumentNullException>(() => bank.Deposit(inventory, null!, 1));
        Assert.Throws<ArgumentNullException>(() => bank.Withdraw(null!, Ore, 1));
        Assert.Throws<ArgumentNullException>(() => bank.Withdraw(inventory, null!, 1));
        Assert.Throws<ArgumentNullException>(() => bank.Count(null!));
    }
}
