using Shift.Core;

namespace Shift.Tests;

public class ItemTests
{
    [Fact]
    public void NewItem_KeepsValues()
    {
        var item = new Item("copper_ore", "Copper Ore", 25);

        Assert.Equal("copper_ore", item.Id);
        Assert.Equal("Copper Ore", item.Name);
        Assert.Equal(25, item.MaxStackSize);
    }

    [Fact]
    public void NewItem_UsesDefaultStackSize()
    {
        var item = new Item("copper_ore", "Copper Ore");

        Assert.Equal(Item.DefaultMaxStackSize, item.MaxStackSize);
    }

    [Fact]
    public void StackSizeOfOne_IsAllowed()
    {
        var item = new Item("sword", "Sword", 1);

        Assert.Equal(1, item.MaxStackSize);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public void StackSizeZeroOrLess_Throws(int maxStackSize)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Item("copper_ore", "Copper Ore", maxStackSize));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void EmptyId_Throws(string? id)
    {
        Assert.Throws<ArgumentException>(() => new Item(id!, "Copper Ore"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void EmptyName_Throws(string? name)
    {
        Assert.Throws<ArgumentException>(() => new Item("copper_ore", name!));
    }

    [Fact]
    public void ItemsWithSameValues_AreEqual()
    {
        Assert.Equal(new Item("copper_ore", "Copper Ore"), new Item("copper_ore", "Copper Ore"));
    }
}
