namespace Shift.Core;

/// <summary>How much XP one skill lost to a death.</summary>
public readonly record struct SkillXpLoss(Skill Skill, int XpLost);

/// <summary>What a death took from the player.</summary>
/// <param name="ItemsLost">Everything that was in the inventory.</param>
/// <param name="BankItemsLost">Everything that was in the bank.</param>
/// <param name="XpLost">How much XP each skill lost.</param>
public sealed record DeathResult(
    IReadOnlyList<ItemStack> ItemsLost,
    IReadOnlyList<ItemStack> BankItemsLost,
    IReadOnlyList<SkillXpLoss> XpLost);

/// <summary>
/// What dying in a rift costs. The inventory and the <see cref="Bank"/> are emptied and every skill
/// loses <see cref="XpLossPercent"/>% of its progress toward the next level, rounded down.
/// A skill never loses a level. <see cref="KeepSlots"/> aren't passed in, so they can't be touched;
/// they are the only items that survive.
/// This class has no Godot references.
/// </summary>
public static class DeathPenalty
{
    /// <summary>Percent of the progress toward the next level each skill loses.</summary>
    public const int XpLossPercent = 30;

    /// <summary>
    /// XP lost from <paramref name="progressXp"/> XP of progress: <see cref="XpLossPercent"/>%, rounded down.
    /// Uses whole-number math so there is no floating-point rounding error.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="progressXp"/> is negative.</exception>
    public static int XpLoss(int progressXp)
    {
        if (progressXp < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(progressXp), progressXp, "XP cannot be negative.");
        }

        return (int)((long)progressXp * XpLossPercent / 100);
    }

    /// <summary>Empties the inventory and the bank, and takes the XP loss from every skill.</summary>
    /// <returns>Everything that was lost.</returns>
    public static DeathResult Apply(Inventory inventory, Bank bank, SkillSet skills)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(bank);
        ArgumentNullException.ThrowIfNull(skills);

        IReadOnlyList<ItemStack> itemsLost = inventory.Clear();
        IReadOnlyList<ItemStack> bankItemsLost = bank.Clear();

        var xpLost = new List<SkillXpLoss>();
        foreach (Skill skill in skills)
        {
            xpLost.Add(new SkillXpLoss(skill, skill.RemoveXp(XpLoss(skill.Xp))));
        }

        return new DeathResult(itemsLost, bankItemsLost, xpLost);
    }
}
