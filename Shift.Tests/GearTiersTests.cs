using Shift.Core;

namespace Shift.Tests;

public class GearTiersTests
{
    private static Inventory RichInventory()
    {
        var inventory = new Inventory(20);
        inventory.Add(LootTables.Coin, 1000);
        inventory.Add(LootTables.CopperOre, 50);
        inventory.Add(LootTables.RiftShard, 50);
        inventory.Add(LootTables.ShiftCrystal, 10);
        inventory.Add(ForagingSkill.Herb, 50);
        inventory.Add(ForagingSkill.Wood, 50);
        return inventory;
    }

    public static TheoryData<string> TrackIds => new() { ArmorTiers.TrackId, ToolTiers.TrackId, BagTiers.TrackId };

    private static UpgradeTrack Create(string trackId) => trackId switch
    {
        ArmorTiers.TrackId => ArmorTiers.CreateTrack(),
        ToolTiers.TrackId => ToolTiers.CreateTrack(),
        BagTiers.TrackId => BagTiers.CreateTrack(),
        _ => throw new ArgumentException(trackId),
    };

    // --- All three tracks ---

    [Theory]
    [MemberData(nameof(TrackIds))]
    public void CreateTrack_StartsAtLevelZero_WithThreeTiers(string trackId)
    {
        var track = Create(trackId);

        Assert.Equal(trackId, track.Id);
        Assert.Equal(0, track.Level);
        Assert.Equal(0, track.CurrentBonus);
        Assert.Equal(3, track.MaxLevel);
    }

    [Theory]
    [MemberData(nameof(TrackIds))]
    public void EachTier_GivesMoreThanTheLast(string trackId)
    {
        var bonuses = Create(trackId).Tiers.Select(t => t.Bonus).ToList();

        Assert.True(bonuses[0] > 0);
        for (int i = 1; i < bonuses.Count; i++)
        {
            Assert.True(bonuses[i] > bonuses[i - 1]);
        }
    }

    [Theory]
    [MemberData(nameof(TrackIds))]
    public void CreateTrack_ReturnsSeparateCopies(string trackId)
    {
        var first = Create(trackId);
        var second = Create(trackId);
        new Shop(first).TryPurchase(trackId, RichInventory());

        Assert.Equal(1, first.Level);
        Assert.Equal(0, second.Level);
    }

    [Theory]
    [MemberData(nameof(TrackIds))]
    public void AllTiers_CanBeBoughtInOrder_ThenMaxed(string trackId)
    {
        var track = Create(trackId);
        var shop = new Shop(track);
        var inventory = RichInventory();

        for (int i = 0; i < track.MaxLevel; i++)
        {
            Assert.Equal(PurchaseResult.Purchased, shop.TryPurchase(trackId, inventory));
        }

        Assert.True(track.IsMaxed);
        Assert.Equal(PurchaseResult.MaxTier, shop.TryPurchase(trackId, inventory));
    }

    [Theory]
    [MemberData(nameof(TrackIds))]
    public void FirstTier_IsAffordableWithHubMaterials(string trackId)
    {
        // Tier 1 must be buyable without going into a rift: only coins and hub resources.
        var hubItems = new[] { LootTables.Coin.Id, LootTables.CopperOre.Id, ForagingSkill.Herb.Id, ForagingSkill.Wood.Id };

        Assert.All(Create(trackId).Tiers[0].Cost, c => Assert.Contains(c.Item.Id, hubItems));
    }

    [Fact]
    public void Shop_CanSellEveryTrackTogether()
    {
        var shop = new Shop(WeaponTiers.CreateTrack(), ArmorTiers.CreateTrack(), ToolTiers.CreateTrack(), BagTiers.CreateTrack());

        Assert.Equal(
            new[] { WeaponTiers.TrackId, ArmorTiers.TrackId, ToolTiers.TrackId, BagTiers.TrackId },
            shop.Tracks.Select(t => t.Id));
    }

    [Fact]
    public void NotEnoughResources_TakesNothing()
    {
        var shop = new Shop(ArmorTiers.CreateTrack());
        var inventory = new Inventory();
        inventory.Add(LootTables.Coin, 25);

        Assert.Equal(PurchaseResult.NotEnoughResources, shop.TryPurchase(ArmorTiers.TrackId, inventory));
        Assert.Equal(25, inventory.Count(LootTables.Coin));
    }

    // --- Armor ---

    [Fact]
    public void Armor_PurchasedTier_IncreasesMaxHealth()
    {
        var armor = ArmorTiers.CreateTrack();
        var shop = new Shop(armor);
        var health = new Health(ArmorTiers.MaxHealthFor(armor, 100));
        Assert.Equal(100, health.MaxHealth);

        shop.TryPurchase(ArmorTiers.TrackId, RichInventory());
        health.SetMaxHealth(ArmorTiers.MaxHealthFor(armor, 100));

        Assert.Equal(125, health.MaxHealth);
        Assert.Equal(125, health.CurrentHealth);
    }

    [Fact]
    public void Armor_MaxHealthFor_AddsCurrentTierBonus()
    {
        var armor = ArmorTiers.CreateTrack();
        var shop = new Shop(armor);
        var inventory = RichInventory();
        var expected = new[] { 100, 125, 150, 200 };

        for (int level = 0; level <= armor.MaxLevel; level++)
        {
            Assert.Equal(expected[level], ArmorTiers.MaxHealthFor(armor, 100));
            shop.TryPurchase(ArmorTiers.TrackId, inventory);
        }
    }

    // --- Tools ---

    [Fact]
    public void Tools_StartingTools_HaveNoSpeedBonus()
    {
        Assert.Equal(1f, ToolTiers.SpeedFor(ToolTiers.CreateTrack()));
    }

    [Fact]
    public void Tools_PurchasedTier_ReducesMiningGatherTime()
    {
        var tools = ToolTiers.CreateTrack();
        var node = MiningSkill.CreateOreNode();
        var mining = new Skill(MiningSkill.SkillName);
        float before = node.GatherTimeFor(mining, ToolTiers.SpeedFor(tools));

        new Shop(tools).TryPurchase(ToolTiers.TrackId, RichInventory());
        float after = node.GatherTimeFor(mining, ToolTiers.SpeedFor(tools));

        Assert.Equal(1.2f, ToolTiers.SpeedFor(tools), 3);
        Assert.True(after < before);
        Assert.Equal(before / 1.2f, after, 3);
    }

    [Fact]
    public void Tools_PurchasedTier_ReducesForagingGatherTime()
    {
        var tools = ToolTiers.CreateTrack();
        var tree = ForagingSkill.CreateTreeNode();
        var foraging = new Skill(ForagingSkill.SkillName);
        float before = tree.GatherTimeFor(foraging, ToolTiers.SpeedFor(tools));

        var shop = new Shop(tools);
        var inventory = RichInventory();
        while (!tools.IsMaxed)
        {
            shop.TryPurchase(ToolTiers.TrackId, inventory);
        }

        Assert.Equal(before / 1.75f, tree.GatherTimeFor(foraging, ToolTiers.SpeedFor(tools)), 3);
    }

    [Fact]
    public void Tools_StackWithSkillLevelBonus()
    {
        var tools = ToolTiers.CreateTrack();
        new Shop(tools).TryPurchase(ToolTiers.TrackId, RichInventory());
        var node = MiningSkill.CreateOreNode();
        var mining = new Skill(MiningSkill.SkillName);
        mining.AddXp(XpCurve.TotalXpForLevel(10));

        float skillOnly = node.GatherTimeFor(mining);
        float both = node.GatherTimeFor(mining, ToolTiers.SpeedFor(tools));

        Assert.Equal(skillOnly / 1.2f, both, 3);
    }

    // --- Bag ---

    [Fact]
    public void Bag_PurchasedTier_AddsInventorySlots()
    {
        var bag = BagTiers.CreateTrack();
        var inventory = RichInventory();
        Assert.Equal(Inventory.DefaultSlotCount, inventory.SlotCount);

        new Shop(bag).TryPurchase(BagTiers.TrackId, inventory);
        int added = BagTiers.ApplyTo(bag, inventory);

        Assert.Equal(5, added);
        Assert.Equal(Inventory.DefaultSlotCount + 5, inventory.SlotCount);
    }

    [Fact]
    public void Bag_ApplyTo_EachTier_ReachesTheTierTotal()
    {
        var bag = BagTiers.CreateTrack();
        var shop = new Shop(bag);
        var inventory = RichInventory();
        var expected = new[] { 25, 30, 40 };

        for (int i = 0; i < bag.MaxLevel; i++)
        {
            shop.TryPurchase(BagTiers.TrackId, inventory);
            BagTiers.ApplyTo(bag, inventory);
            Assert.Equal(expected[i], inventory.SlotCount);
        }
    }

    [Fact]
    public void Bag_ApplyTo_Twice_DoesNotAddSlotsTwice()
    {
        var bag = BagTiers.CreateTrack();
        var inventory = RichInventory();
        new Shop(bag).TryPurchase(BagTiers.TrackId, inventory);

        BagTiers.ApplyTo(bag, inventory);
        int second = BagTiers.ApplyTo(bag, inventory);

        Assert.Equal(0, second);
        Assert.Equal(25, inventory.SlotCount);
    }

    [Fact]
    public void Bag_ApplyTo_AtLevelZero_AddsNothing()
    {
        var inventory = new Inventory();

        Assert.Equal(0, BagTiers.ApplyTo(BagTiers.CreateTrack(), inventory));
        Assert.Equal(Inventory.DefaultSlotCount, inventory.SlotCount);
    }

    [Fact]
    public void Bag_ApplyTo_KeepsItemsInPlace()
    {
        var bag = BagTiers.CreateTrack();
        var inventory = RichInventory();
        var before = inventory.Slots.ToList();
        new Shop(bag).TryPurchase(BagTiers.TrackId, inventory);
        var afterPurchase = inventory.Slots.ToList();

        BagTiers.ApplyTo(bag, inventory);

        Assert.Equal(afterPurchase, inventory.Slots.Take(afterPurchase.Count));
        Assert.All(inventory.Slots.Skip(afterPurchase.Count), slot => Assert.Null(slot));
        Assert.Equal(before.Count + 5, inventory.SlotCount);
    }

    // --- Saving ---

    [Fact]
    public void SaveRoundTrip_RestoresGearLevels_AndBagSlots()
    {
        var shop = new Shop(WeaponTiers.CreateTrack(), ArmorTiers.CreateTrack(), ToolTiers.CreateTrack(), BagTiers.CreateTrack());
        var inventory = RichInventory();
        shop.TryPurchase(ArmorTiers.TrackId, inventory);
        shop.TryPurchase(ToolTiers.TrackId, inventory);
        shop.TryPurchase(ToolTiers.TrackId, inventory);
        shop.TryPurchase(BagTiers.TrackId, inventory);
        BagTiers.ApplyTo(shop.Get(BagTiers.TrackId)!, inventory);
        var save = SaveData.Capture(new SkillSet(), inventory, new Bank(), new KeepSlots(), shop);

        var loadedShop = new Shop(WeaponTiers.CreateTrack(), ArmorTiers.CreateTrack(), ToolTiers.CreateTrack(), BagTiers.CreateTrack());
        var loadedInventory = new Inventory();
        save.ApplyTo(new SkillSet(), loadedInventory, new Bank(), new KeepSlots(), loadedShop, ItemCatalog.CreateDefault());

        Assert.Equal(1, loadedShop.Get(ArmorTiers.TrackId)!.Level);
        Assert.Equal(2, loadedShop.Get(ToolTiers.TrackId)!.Level);
        Assert.Equal(1, loadedShop.Get(BagTiers.TrackId)!.Level);
        Assert.Equal(25, loadedInventory.SlotCount);
        Assert.Equal(0, BagTiers.ApplyTo(loadedShop.Get(BagTiers.TrackId)!, loadedInventory));
    }

    [Fact]
    public void Death_KeepsGearLevels_AndBagSlots()
    {
        var bag = BagTiers.CreateTrack();
        var armor = ArmorTiers.CreateTrack();
        var shop = new Shop(armor, bag);
        var inventory = RichInventory();
        shop.TryPurchase(ArmorTiers.TrackId, inventory);
        shop.TryPurchase(BagTiers.TrackId, inventory);
        BagTiers.ApplyTo(bag, inventory);

        DeathPenalty.Apply(inventory, new Bank(), new SkillSet());

        Assert.Equal(1, armor.Level);
        Assert.Equal(1, bag.Level);
        Assert.Equal(25, inventory.SlotCount);
    }
}
