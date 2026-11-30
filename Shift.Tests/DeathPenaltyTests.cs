using Shift.Core;

namespace Shift.Tests;

public class DeathPenaltyTests
{
    private static readonly Item Ore = new("copper_ore", "Copper Ore", 10);
    private static readonly Item Coin = new("coin", "Coin");
    private static readonly Item Blade = new("void_blade", "Void Blade", 1);

    private static SkillSet ThreeSkills()
    {
        var skills = new SkillSet();
        skills.Add(new Skill("Combat"));
        skills.Add(new Skill("Mining"));
        skills.Add(new Skill("Agility"));
        return skills;
    }

    // --- XP loss math ---

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 0)]
    [InlineData(3, 0)]
    [InlineData(4, 1)]
    [InlineData(10, 3)]
    [InlineData(99, 29)]
    [InlineData(100, 30)]
    [InlineData(155, 46)]
    public void XpLoss_IsThirtyPercentRoundedDown(int progress, int expected)
    {
        Assert.Equal(expected, DeathPenalty.XpLoss(progress));
    }

    [Fact]
    public void XpLoss_HugeProgress_DoesNotOverflow()
    {
        Assert.Equal(644245094, DeathPenalty.XpLoss(int.MaxValue));
    }

    [Fact]
    public void XpLoss_Negative_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => DeathPenalty.XpLoss(-1));
    }

    // --- Skills ---

    [Fact]
    public void Apply_EachSkillLosesThirtyPercentOfProgress()
    {
        var skills = ThreeSkills();
        skills.AddXp("Combat", 90);
        skills.AddXp("Mining", XpCurve.XpToNextLevel(1) + 55);
        skills.AddXp("Agility", 7);

        DeathResult result = DeathPenalty.Apply(new Inventory(), new Bank(), skills);

        Assert.Equal(63, skills.Get("Combat").Xp);
        Assert.Equal(39, skills.Get("Mining").Xp);
        Assert.Equal(5, skills.Get("Agility").Xp);
        Assert.Equal(new[] { 27, 16, 2 }, result.XpLost.Select(loss => loss.XpLost));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(5)]
    [InlineData(14)]
    public void Apply_NeverDropsALevel(int level)
    {
        var skills = ThreeSkills();
        var combat = skills.Get("Combat");
        combat.AddXp(XpCurve.TotalXpForLevel(level) + XpCurve.XpToNextLevel(level) - 1);
        Assert.Equal(level, combat.Level);

        for (int death = 0; death < 50; death++)
        {
            DeathPenalty.Apply(new Inventory(), new Bank(), skills);
        }

        Assert.Equal(level, combat.Level);
        Assert.True(combat.Xp >= 0);
    }

    [Fact]
    public void Apply_SkillWithNoProgress_LosesNothing()
    {
        var skills = ThreeSkills();
        skills.AddXp("Combat", XpCurve.XpToNextLevel(1));

        DeathResult result = DeathPenalty.Apply(new Inventory(), new Bank(), skills);

        Assert.Equal(2, skills.Get("Combat").Level);
        Assert.Equal(0, skills.Get("Combat").Xp);
        Assert.All(result.XpLost, loss => Assert.Equal(0, loss.XpLost));
    }

    [Fact]
    public void Apply_SkillAtCap_StaysAtCap()
    {
        var skills = ThreeSkills();
        skills.AddXp("Combat", XpCurve.TotalXpForLevel(XpCurve.DefaultLevelCap));

        DeathPenalty.Apply(new Inventory(), new Bank(), skills);

        Assert.Equal(XpCurve.DefaultLevelCap, skills.Get("Combat").Level);
        Assert.True(skills.Get("Combat").IsAtCap);
    }

    // --- Items ---

    [Fact]
    public void Apply_ClearsInventoryAndReportsWhatWasLost()
    {
        var inventory = new Inventory(5);
        inventory.Add(Ore, 12);
        inventory.Add(Coin, 4);

        DeathResult result = DeathPenalty.Apply(inventory, new Bank(), ThreeSkills());

        Assert.Equal(5, inventory.FreeSlots);
        Assert.Equal(16, result.ItemsLost.Sum(stack => stack.Count));
    }

    [Fact]
    public void Apply_KeepSlotItemsAreProtected()
    {
        var inventory = new Inventory(5);
        inventory.Add(Blade, 1);
        inventory.Add(Coin, 30);
        inventory.Add(Ore, 8);
        var keep = new KeepSlots();
        keep.StoreFrom(inventory, 0);
        keep.StoreFrom(inventory, 1);

        DeathPenalty.Apply(inventory, new Bank(), ThreeSkills());

        Assert.Equal(0, inventory.Count(Ore));
        Assert.Equal(1, keep.Count(Blade));
        Assert.Equal(30, keep.Count(Coin));
        Assert.Equal(1, keep.FreeSlots);
    }

    [Fact]
    public void Apply_ClearsBankAndReportsWhatWasLost()
    {
        var inventory = new Inventory(5);
        inventory.Add(Ore, 10);
        inventory.Add(Coin, 5);
        var bank = new Bank();
        bank.Deposit(inventory, Ore, 10);

        DeathResult result = DeathPenalty.Apply(inventory, bank, ThreeSkills());

        Assert.Equal(0, inventory.Count(Coin));
        Assert.True(bank.IsEmpty);
        Assert.Equal(new[] { new ItemStack(Ore, 10) }, result.BankItemsLost);
        Assert.Equal(new[] { new ItemStack(Coin, 5) }, result.ItemsLost);
    }

    [Fact]
    public void Apply_KeepSlotsAreTheOnlyItemsThatSurvive()
    {
        var inventory = new Inventory(5);
        inventory.Add(Blade, 1);
        inventory.Add(Ore, 10);
        inventory.Add(Coin, 20);
        var keep = new KeepSlots();
        keep.StoreFrom(inventory, 0);
        var bank = new Bank();
        bank.Deposit(inventory, Ore, 10);

        DeathPenalty.Apply(inventory, bank, ThreeSkills());

        Assert.Equal(5, inventory.FreeSlots);
        Assert.True(bank.IsEmpty);
        Assert.Equal(1, keep.Count(Blade));
    }

    [Fact]
    public void Apply_NullArguments_Throw()
    {
        Assert.Throws<ArgumentNullException>(() => DeathPenalty.Apply(null!, new Bank(), ThreeSkills()));
        Assert.Throws<ArgumentNullException>(() => DeathPenalty.Apply(new Inventory(), null!, ThreeSkills()));
        Assert.Throws<ArgumentNullException>(() => DeathPenalty.Apply(new Inventory(), new Bank(), null!));
    }
}
