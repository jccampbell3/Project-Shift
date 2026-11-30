using Shift.Core;

namespace Shift.Tests;

public class HudModelTests
{
    private static readonly Item Ore = new("copper_ore", "Copper Ore", 10);
    private static readonly Item Coin = new("coin", "Coin");

    private static (HudModel Model, Health Health, SkillSet Skills, Inventory Inventory, KeepSlots KeepSlots) Create()
    {
        var health = new Health(100);
        var skills = new SkillSet();
        skills.Add(new Skill("Combat"));
        skills.Add(new Skill("Mining"));
        var inventory = new Inventory(4);
        var keepSlots = new KeepSlots();
        return (new HudModel(health, skills, inventory, keepSlots), health, skills, inventory, keepSlots);
    }

    // --- Display values ---

    [Fact]
    public void HealthDisplay_ShowsTextAndFraction()
    {
        var display = new HealthDisplay(75, 100);

        Assert.Equal("75 / 100", display.Text);
        Assert.Equal(0.75, display.Fraction);
    }

    [Fact]
    public void HealthDisplay_WithZeroMax_HasZeroFraction()
    {
        Assert.Equal(0, new HealthDisplay(0, 0).Fraction);
    }

    [Fact]
    public void SkillDisplay_ShowsLevelAndXpProgress()
    {
        var skill = new Skill("Mining");
        skill.AddXp(25);

        var display = SkillDisplay.From(skill);

        Assert.Equal("Mining", display.Name);
        Assert.Equal(1, display.Level);
        Assert.Equal(25, display.Xp);
        Assert.Equal(XpCurve.XpToNextLevel(1), display.XpToNextLevel);
        Assert.Equal(25.0 / XpCurve.XpToNextLevel(1), display.Fraction);
        Assert.Equal($"Mining 1 (25/{XpCurve.XpToNextLevel(1)} XP)", display.Text);
    }

    [Fact]
    public void SkillDisplay_AtCap_ShowsFullBarAndMax()
    {
        var skill = new Skill("Mining");
        skill.AddXp(XpCurve.TotalXpForLevel(XpCurve.DefaultLevelCap));

        var display = SkillDisplay.From(skill);

        Assert.True(display.IsAtCap);
        Assert.Equal(1, display.Fraction);
        Assert.Equal($"Mining {XpCurve.DefaultLevelCap} (max)", display.Text);
    }

    [Fact]
    public void SlotDisplay_ShowsNameAndCount_OrNothingWhenEmpty()
    {
        var full = SlotDisplay.From(new ItemStack(Ore, 7));
        var empty = SlotDisplay.From(null);

        Assert.False(full.IsEmpty);
        Assert.Equal("copper_ore", full.ItemId);
        Assert.Equal("Copper Ore x7", full.Text);
        Assert.True(empty.IsEmpty);
        Assert.Equal(string.Empty, empty.Text);
        Assert.Equal(0, empty.Count);
    }

    // --- Starting snapshot ---

    [Fact]
    public void NewModel_SnapshotsMatchCoreState()
    {
        var (model, _, _, inventory, keepSlots) = Create();
        inventory.Add(Coin, 5);
        keepSlots.StoreFrom(inventory, 0);
        inventory.Add(Ore, 3);

        Assert.Equal(new HealthDisplay(100, 100), model.Health);
        Assert.Equal(new[] { "Combat", "Mining" }, model.Skills.Select(s => s.Name));
        Assert.Equal(4, model.InventorySlots.Count);
        Assert.Equal("Copper Ore x3", model.InventorySlots[0].Text);
        Assert.Equal(3, model.KeepSlotDisplays.Count);
        Assert.Equal("Coin x5", model.KeepSlotDisplays[0].Text);
    }

    [Fact]
    public void NewModel_WithoutHealth_ShowsEmptyBar()
    {
        var model = new HudModel(null, new SkillSet(), new Inventory(), new KeepSlots());

        Assert.Equal(new HealthDisplay(0, 0), model.Health);
    }

    [Fact]
    public void Constructor_NullSkillsInventoryOrKeepSlots_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new HudModel(null, null!, new Inventory(), new KeepSlots()));
        Assert.Throws<ArgumentNullException>(() => new HudModel(null, new SkillSet(), null!, new KeepSlots()));
        Assert.Throws<ArgumentNullException>(() => new HudModel(null, new SkillSet(), new Inventory(), null!));
    }

    // --- Health bar updates immediately ---

    [Fact]
    public void TakingDamage_RaisesHealthChangedWithNewValue()
    {
        var (model, health, _, _, _) = Create();
        var seen = new List<HealthDisplay>();
        model.HealthChanged += seen.Add;

        health.TakeDamage(30);

        Assert.Equal(new[] { new HealthDisplay(70, 100) }, seen);
    }

    [Fact]
    public void Healing_RaisesHealthChangedWithNewValue()
    {
        var (model, health, _, _, _) = Create();
        health.TakeDamage(30);
        var seen = new List<HealthDisplay>();
        model.HealthChanged += seen.Add;

        health.Heal(10);

        Assert.Equal(new[] { new HealthDisplay(80, 100) }, seen);
    }

    [Fact]
    public void AttachHealth_SwitchesToNewPoolAndRaisesHealthChanged()
    {
        var (model, oldHealth, _, _, _) = Create();
        var seen = new List<HealthDisplay>();
        model.HealthChanged += seen.Add;
        var newHealth = new Health(120);

        model.AttachHealth(newHealth);
        oldHealth.TakeDamage(50);
        newHealth.TakeDamage(20);

        Assert.Equal(new[] { new HealthDisplay(120, 120), new HealthDisplay(100, 120) }, seen);
    }

    // --- Skill bars update when XP is gained ---

    [Fact]
    public void GainingXp_RaisesSkillChangedForThatSkill()
    {
        var (model, _, skills, _, _) = Create();
        var seen = new List<SkillDisplay>();
        model.SkillChanged += seen.Add;

        skills.AddXp("Mining", 5);

        var display = Assert.Single(seen);
        Assert.Equal("Mining", display.Name);
        Assert.Equal(5, display.Xp);
    }

    [Fact]
    public void LevelingUp_RaisesSkillChangedWithNewLevel()
    {
        var (model, _, skills, _, _) = Create();
        var seen = new List<SkillDisplay>();
        model.SkillChanged += seen.Add;

        skills.AddXp("Combat", XpCurve.TotalXpForLevel(3) + 4);

        var display = Assert.Single(seen);
        Assert.Equal(3, display.Level);
        Assert.Equal(4, display.Xp);
    }

    // --- Inventory display matches the Core inventory ---

    [Fact]
    public void AddingItems_RaisesInventoryChangedMatchingEverySlot()
    {
        var (model, _, _, inventory, _) = Create();
        IReadOnlyList<SlotDisplay>? latest = null;
        model.InventoryChanged += slots => latest = slots;

        inventory.Add(Ore, 13);

        Assert.NotNull(latest);
        Assert.Equal(inventory.SlotCount, latest!.Count);
        for (int i = 0; i < inventory.SlotCount; i++)
        {
            Assert.Equal(SlotDisplay.From(inventory.Slots[i]), latest[i]);
        }

        Assert.Equal(new[] { "Copper Ore x10", "Copper Ore x3", "", "" }, latest.Select(s => s.Text));
    }

    [Fact]
    public void RemovingItemsAndAddingSlots_KeepsDisplayMatching()
    {
        var (model, _, _, inventory, _) = Create();
        inventory.Add(Ore, 13);
        IReadOnlyList<SlotDisplay>? latest = null;
        model.InventoryChanged += slots => latest = slots;

        inventory.Remove(Ore, 5);
        Assert.Equal(new[] { "Copper Ore x8", "", "", "" }, latest!.Select(s => s.Text));

        inventory.AddSlots(2);
        Assert.Equal(6, latest!.Count);
    }

    [Fact]
    public void StoringInKeepSlot_UpdatesBothInventoryAndKeepSlots()
    {
        var (model, _, _, inventory, keepSlots) = Create();
        inventory.Add(Coin, 5);
        IReadOnlyList<SlotDisplay>? inventorySlots = null;
        IReadOnlyList<SlotDisplay>? keep = null;
        model.InventoryChanged += slots => inventorySlots = slots;
        model.KeepSlotsChanged += slots => keep = slots;

        keepSlots.StoreFrom(inventory, 0);

        Assert.True(inventorySlots![0].IsEmpty);
        Assert.Equal("Coin x5", keep![0].Text);
        Assert.Equal(3, keep.Count);
    }

    // --- Dispose ---

    [Fact]
    public void Dispose_StopsAllEvents()
    {
        var (model, health, skills, inventory, keepSlots) = Create();
        inventory.Add(Coin, 1);
        int events = 0;
        model.HealthChanged += _ => events++;
        model.SkillChanged += _ => events++;
        model.InventoryChanged += _ => events++;
        model.KeepSlotsChanged += _ => events++;

        model.Dispose();
        model.Dispose();
        health.TakeDamage(10);
        skills.AddXp("Mining", 5);
        keepSlots.StoreFrom(inventory, 0);
        inventory.Add(Ore, 1);
        model.AttachHealth(new Health(50));

        Assert.Equal(0, events);
    }
}
