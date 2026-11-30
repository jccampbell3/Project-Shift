using Shift.Core;

namespace Shift.Tests;

public class NewGameTests
{
    [Fact]
    public void StartingCoins_IsZero()
    {
        Assert.Equal(0, NewGame.StartingCoins);
    }

    [Fact]
    public void Apply_LeavesANewInventoryWithNoCoins()
    {
        var inventory = new Inventory();

        NewGame.Apply(inventory);

        Assert.Equal(0, inventory.Count(LootTables.Coin));
        Assert.Equal(Inventory.DefaultSlotCount, inventory.FreeSlots);
    }
}
