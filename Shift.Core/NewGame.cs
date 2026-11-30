namespace Shift.Core;

/// <summary>
/// What a brand-new game (one with no save file) starts with. Loading a save never uses this.
/// </summary>
public static class NewGame
{
    /// <summary>Coins put in the inventory when a new game starts. A new game starts with none.</summary>
    public static readonly int StartingCoins = 0;

    /// <summary>Puts the starting items into a new game's inventory.</summary>
    public static void Apply(Inventory inventory)
    {
        if (StartingCoins > 0)
            inventory.Add(LootTables.Coin, StartingCoins);
    }
}
