namespace Shift.Core;

/// <summary>What the player got for defeating a boss.</summary>
/// <param name="Drop">The loot table roll. It is dropped on the ground for the player to pick up.</param>
/// <param name="BonusXp">Combat XP given for the kill.</param>
/// <param name="LevelsGained">Combat levels gained from that XP.</param>
public readonly record struct BossReward(LootDrop Drop, int BonusXp, int LevelsGained);

/// <summary>
/// One mini-boss fight at the end of a rift. It owns the boss's health and attack pattern,
/// keeps the post-boss exit locked until the boss is defeated, and hands out the reward once.
/// The pre-boss exit isn't tracked here because it is always open: the player can leave
/// without fighting. This class has no Godot references.
/// </summary>
public sealed class BossEncounter
{
    private bool _rewardClaimed;

    /// <summary>Creates a fight with full health, an idle pattern and a locked post-boss exit.</summary>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="stats"/> or <paramref name="lootTable"/> is null.</exception>
    public BossEncounter(MiniBossStats stats, LootTable lootTable, BossAttack firstAttack = BossAttack.Charge)
    {
        ArgumentNullException.ThrowIfNull(stats);
        ArgumentNullException.ThrowIfNull(lootTable);

        Stats = stats;
        LootTable = lootTable;
        Health = new Health(stats.MaxHealth);
        Pattern = new BossAttackPattern(stats, firstAttack);
        Health.Died += OnDied;
    }

    /// <summary>Raised once when the boss is defeated, after the post-boss exit opens.</summary>
    public event Action? Defeated;

    /// <summary>The boss's numbers.</summary>
    public MiniBossStats Stats { get; }

    /// <summary>What the boss drops.</summary>
    public LootTable LootTable { get; }

    /// <summary>The boss's health. Damage it through this.</summary>
    public Health Health { get; }

    /// <summary>When the boss attacks and with what.</summary>
    public BossAttackPattern Pattern { get; }

    /// <summary>True once the boss's health reaches 0.</summary>
    public bool IsDefeated => Health.IsDead;

    /// <summary>True once the boss is defeated. The post-boss exit stays locked until then.</summary>
    public bool PostBossExitOpen => IsDefeated;

    /// <summary>True after <see cref="TryClaimReward"/> has paid out.</summary>
    public bool RewardClaimed => _rewardClaimed;

    /// <summary>
    /// Rolls the loot table and gives the bonus Combat XP. The drop is returned rather than put in
    /// the inventory, so the game can leave it on the ground as a <see cref="LootPickup"/>.
    /// Works only once, and only after the boss is defeated.
    /// </summary>
    /// <returns>False if the boss isn't defeated yet or the reward was already claimed.</returns>
    /// <exception cref="ArgumentNullException">Thrown when any argument is null.</exception>
    public bool TryClaimReward(Random random, CombatSkill combat, out BossReward reward)
    {
        ArgumentNullException.ThrowIfNull(random);
        ArgumentNullException.ThrowIfNull(combat);

        reward = default;
        if (!IsDefeated || _rewardClaimed)
        {
            return false;
        }

        _rewardClaimed = true;
        var drop = LootTable.Roll(random);
        var levels = combat.AwardEvent(Stats.BonusXp);
        reward = new BossReward(drop, Stats.BonusXp, levels);
        return true;
    }

    private void OnDied()
    {
        Pattern.Stop();
        Defeated?.Invoke();
    }
}
