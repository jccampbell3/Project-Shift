using Shift.Core;

namespace Shift.Tests;

public class ShopTests
{
    private static readonly Item Coin = new("coin", "Coin", 1000);
    private static readonly Item Ore = new("copper_ore", "Copper Ore", 50);
    private static readonly Item Shard = new("rift_shard", "Rift Shard", 50);

    private static UpgradeTrack TwoTierTrack(string id = "weapon") => new(
        id,
        "Stick",
        new UpgradeTier("Club", 3, new ItemCost(Coin, 10)),
        new UpgradeTier("Mace", 8, new ItemCost(Coin, 30), new ItemCost(Ore, 5)));

    private static Inventory InventoryWith(params (Item Item, int Amount)[] items)
    {
        var inventory = new Inventory(10);
        foreach (var (item, amount) in items)
        {
            Assert.Equal(0, inventory.Add(item, amount));
        }

        return inventory;
    }

    // --- Track setup ---

    [Fact]
    public void NewTrack_StartsAtBase()
    {
        var track = TwoTierTrack();

        Assert.Equal(0, track.Level);
        Assert.Equal(2, track.MaxLevel);
        Assert.False(track.IsMaxed);
        Assert.Null(track.CurrentTier);
        Assert.Equal("Club", track.NextTier!.Name);
        Assert.Equal("Stick", track.CurrentName);
        Assert.Equal(0, track.CurrentBonus);
    }

    [Fact]
    public void Track_RejectsEmptyTierList()
    {
        Assert.Throws<ArgumentException>(() => new UpgradeTrack("weapon", "Stick"));
    }

    [Fact]
    public void Tier_RejectsEmptyCost_DuplicateItems_AndNegativeBonus()
    {
        Assert.Throws<ArgumentException>(() => new UpgradeTier("Club", 3));
        Assert.Throws<ArgumentException>(() =>
            new UpgradeTier("Club", 3, new ItemCost(Coin, 5), new ItemCost(Coin, 5)));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new UpgradeTier("Club", -1, new ItemCost(Coin, 5)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public void ItemCost_RejectsNonPositiveAmount(int amount)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ItemCost(Coin, amount));
    }

    // --- Purchasing ---

    [Fact]
    public void TryPurchase_WithEnoughResources_BuysNextTier_AndTakesCost()
    {
        var track = TwoTierTrack();
        var shop = new Shop(track);
        var inventory = InventoryWith((Coin, 15));

        var result = shop.TryPurchase("weapon", inventory);

        Assert.Equal(PurchaseResult.Purchased, result);
        Assert.Equal(1, track.Level);
        Assert.Equal("Club", track.CurrentName);
        Assert.Equal(3, track.CurrentBonus);
        Assert.Equal(5, inventory.Count(Coin));
    }

    [Fact]
    public void TryPurchase_ExactAmount_LeavesNothing()
    {
        var shop = new Shop(TwoTierTrack());
        var inventory = InventoryWith((Coin, 10));

        Assert.Equal(PurchaseResult.Purchased, shop.TryPurchase("weapon", inventory));
        Assert.Equal(0, inventory.Count(Coin));
        Assert.Equal(10, inventory.FreeSlots);
    }

    [Fact]
    public void TryPurchase_MultiItemCost_TakesEveryItem()
    {
        var track = TwoTierTrack();
        var shop = new Shop(track);
        var inventory = InventoryWith((Coin, 50), (Ore, 7));

        Assert.Equal(PurchaseResult.Purchased, shop.TryPurchase("weapon", inventory));
        Assert.Equal(PurchaseResult.Purchased, shop.TryPurchase("weapon", inventory));

        Assert.Equal(2, track.Level);
        Assert.Equal(10, inventory.Count(Coin)); // 50 - 10 - 30
        Assert.Equal(2, inventory.Count(Ore));   // 7 - 5
    }

    [Fact]
    public void TryPurchase_NotEnoughResources_TakesNothing_AndKeepsLevel()
    {
        var track = TwoTierTrack();
        var shop = new Shop(track);
        var inventory = InventoryWith((Coin, 9));

        var result = shop.TryPurchase("weapon", inventory);

        Assert.Equal(PurchaseResult.NotEnoughResources, result);
        Assert.Equal(0, track.Level);
        Assert.Equal(9, inventory.Count(Coin));
    }

    [Fact]
    public void TryPurchase_MissingOneOfSeveralItems_TakesNothing()
    {
        var track = TwoTierTrack();
        var shop = new Shop(track);
        var inventory = InventoryWith((Coin, 100), (Ore, 4));
        Assert.Equal(PurchaseResult.Purchased, shop.TryPurchase("weapon", inventory)); // Club, 90 coins left

        var result = shop.TryPurchase("weapon", inventory); // Mace needs 5 ore

        Assert.Equal(PurchaseResult.NotEnoughResources, result);
        Assert.Equal(1, track.Level);
        Assert.Equal(90, inventory.Count(Coin)); // coins not taken even though there were enough
        Assert.Equal(4, inventory.Count(Ore));
    }

    [Fact]
    public void TryPurchase_AtFinalTier_ReturnsMaxTier_AndTakesNothing()
    {
        var track = TwoTierTrack();
        var shop = new Shop(track);
        var inventory = InventoryWith((Coin, 500), (Ore, 50));
        shop.TryPurchase("weapon", inventory);
        shop.TryPurchase("weapon", inventory);
        int coinsBefore = inventory.Count(Coin);
        int oreBefore = inventory.Count(Ore);

        var result = shop.TryPurchase("weapon", inventory);

        Assert.Equal(PurchaseResult.MaxTier, result);
        Assert.True(track.IsMaxed);
        Assert.Null(track.NextTier);
        Assert.Equal(2, track.Level);
        Assert.Equal("Mace", track.CurrentName);
        Assert.Equal(coinsBefore, inventory.Count(Coin));
        Assert.Equal(oreBefore, inventory.Count(Ore));
    }

    [Fact]
    public void TryPurchase_UnknownTrack_ReturnsUnknownUpgrade()
    {
        var shop = new Shop(TwoTierTrack());
        var inventory = InventoryWith((Coin, 100));

        Assert.Equal(PurchaseResult.UnknownUpgrade, shop.TryPurchase("armor", inventory));
        Assert.Equal(PurchaseResult.UnknownUpgrade, shop.TryPurchase(null!, inventory));
        Assert.Equal(100, inventory.Count(Coin));
    }

    [Fact]
    public void TryPurchase_RaisesChangedOnlyOnSuccess()
    {
        var track = TwoTierTrack();
        var shop = new Shop(track);
        int changes = 0;
        track.Changed += () => changes++;

        shop.TryPurchase("weapon", InventoryWith((Coin, 1)));
        Assert.Equal(0, changes);

        shop.TryPurchase("weapon", InventoryWith((Coin, 10)));
        Assert.Equal(1, changes);
    }

    [Fact]
    public void IsAffordable_DoesNotChangeInventory()
    {
        var tier = new UpgradeTier("Club", 3, new ItemCost(Coin, 10));
        var inventory = InventoryWith((Coin, 10));

        Assert.True(tier.IsAffordable(inventory));
        Assert.False(new UpgradeTier("Big", 1, new ItemCost(Coin, 11)).IsAffordable(inventory));
        Assert.Equal(10, inventory.Count(Coin));
    }

    // --- Extending the shop (#23) ---

    [Fact]
    public void Shop_SellsSeveralTracks_Independently()
    {
        var weapon = TwoTierTrack("weapon");
        var armor = new UpgradeTrack("armor", "Cloth", new UpgradeTier("Leather", 2, new ItemCost(Shard, 1)));
        var shop = new Shop(weapon);
        shop.Add(armor);
        var inventory = InventoryWith((Shard, 1));

        Assert.Equal(PurchaseResult.Purchased, shop.TryPurchase("armor", inventory));
        Assert.Equal(1, armor.Level);
        Assert.Equal(0, weapon.Level);
        Assert.Same(armor, shop.Get("armor"));
        Assert.Equal(new[] { weapon, armor }, shop.Tracks);
    }

    [Fact]
    public void Shop_RejectsDuplicateTrackId()
    {
        var shop = new Shop(TwoTierTrack("weapon"));

        Assert.Throws<ArgumentException>(() => shop.Add(TwoTierTrack("weapon")));
    }
}
