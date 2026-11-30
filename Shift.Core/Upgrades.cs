namespace Shift.Core;

/// <summary>An amount of one item that has to be paid, for example 20 coins.</summary>
public sealed record ItemCost
{
    public ItemCost(Item item, int amount)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (amount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), amount, "A cost amount must be greater than 0.");
        }

        Item = item;
        Amount = amount;
    }

    public Item Item { get; }

    public int Amount { get; }
}

/// <summary>
/// One tier you can buy on an <see cref="UpgradeTrack"/>. <see cref="Bonus"/> is a plain number
/// that the track's owner gives a meaning to: extra melee damage for weapons, and later armor,
/// tool speed or bag slots (#23).
/// </summary>
public sealed record UpgradeTier
{
    public UpgradeTier(string name, int bonus, params ItemCost[] cost)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Tier name cannot be empty.", nameof(name));
        }

        if (bonus < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(bonus), bonus, "Bonus cannot be negative.");
        }

        ArgumentNullException.ThrowIfNull(cost);
        if (cost.Length == 0)
        {
            throw new ArgumentException("A tier must cost something.", nameof(cost));
        }

        if (cost.Select(c => c.Item.Id).Distinct().Count() != cost.Length)
        {
            throw new ArgumentException("Each item may appear only once in a cost.", nameof(cost));
        }

        Name = name;
        Bonus = bonus;
        Cost = cost.ToArray();
    }

    public string Name { get; }

    public int Bonus { get; }

    public IReadOnlyList<ItemCost> Cost { get; }

    /// <summary>True when the inventory holds every item in the cost.</summary>
    public bool IsAffordable(Inventory inventory)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        return Cost.All(c => inventory.Count(c.Item) >= c.Amount);
    }
}

/// <summary>
/// An ordered list of tiers the player buys one after another, such as the weapon tiers.
/// <see cref="Level"/> 0 means nothing has been bought yet (the starting gear).
/// </summary>
public sealed class UpgradeTrack
{
    private readonly UpgradeTier[] _tiers;

    public UpgradeTrack(string id, string baseName, params UpgradeTier[] tiers)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new ArgumentException("Track id cannot be empty.", nameof(id));
        }

        if (string.IsNullOrWhiteSpace(baseName))
        {
            throw new ArgumentException("Base name cannot be empty.", nameof(baseName));
        }

        ArgumentNullException.ThrowIfNull(tiers);
        if (tiers.Length == 0)
        {
            throw new ArgumentException("A track needs at least one tier.", nameof(tiers));
        }

        Id = id;
        BaseName = baseName;
        _tiers = tiers.ToArray();
    }

    /// <summary>Raised after <see cref="Level"/> goes up.</summary>
    public event Action? Changed;

    /// <summary>Key the shop uses for this track, for example <c>"weapon"</c>.</summary>
    public string Id { get; }

    /// <summary>Name of the starting gear before any tier is bought.</summary>
    public string BaseName { get; }

    public IReadOnlyList<UpgradeTier> Tiers => _tiers;

    /// <summary>How many tiers have been bought.</summary>
    public int Level { get; private set; }

    public int MaxLevel => _tiers.Length;

    public bool IsMaxed => Level >= MaxLevel;

    /// <summary>The tier bought last, or <c>null</c> at level 0.</summary>
    public UpgradeTier? CurrentTier => Level == 0 ? null : _tiers[Level - 1];

    /// <summary>The tier that can be bought next, or <c>null</c> when maxed.</summary>
    public UpgradeTier? NextTier => IsMaxed ? null : _tiers[Level];

    /// <summary>Name of what the player has now.</summary>
    public string CurrentName => CurrentTier?.Name ?? BaseName;

    /// <summary>Bonus of the current tier, 0 at level 0.</summary>
    public int CurrentBonus => CurrentTier?.Bonus ?? 0;

    /// <summary>
    /// Sets how many tiers are owned straight from a save, without firing <see cref="Changed"/>.
    /// The level is clamped to 0..<see cref="MaxLevel"/>.
    /// </summary>
    /// <returns>True when the level was already in range.</returns>
    internal bool Restore(int level)
    {
        Level = Math.Clamp(level, 0, MaxLevel);
        return Level == level;
    }

    /// <summary>Moves up one tier. Only the <see cref="Shop"/> calls this, after payment.</summary>
    internal void Advance()
    {
        if (IsMaxed)
        {
            throw new InvalidOperationException("The track is already at its final tier.");
        }

        Level++;
        Changed?.Invoke();
    }
}

/// <summary>Outcome of <see cref="Shop.TryPurchase"/>.</summary>
public enum PurchaseResult
{
    Purchased,
    NotEnoughResources,
    MaxTier,
    UnknownUpgrade,
}

/// <summary>
/// Sells upgrade tiers. The shop knows nothing about weapons or armor; it only checks and takes
/// the cost and moves a track up a tier, so new kinds of upgrades are just new tracks.
/// </summary>
public sealed class Shop
{
    private readonly Dictionary<string, UpgradeTrack> _tracks = new();
    private readonly List<UpgradeTrack> _order = new();

    public Shop(params UpgradeTrack[] tracks)
    {
        ArgumentNullException.ThrowIfNull(tracks);
        foreach (var track in tracks)
        {
            Add(track);
        }
    }

    /// <summary>Tracks in the order they were added, for showing in a menu.</summary>
    public IReadOnlyList<UpgradeTrack> Tracks => _order;

    /// <summary>Adds another kind of upgrade to the shop.</summary>
    public void Add(UpgradeTrack track)
    {
        ArgumentNullException.ThrowIfNull(track);
        if (!_tracks.TryAdd(track.Id, track))
        {
            throw new ArgumentException($"The shop already sells a track with id '{track.Id}'.", nameof(track));
        }

        _order.Add(track);
    }

    public UpgradeTrack? Get(string trackId) => _tracks.GetValueOrDefault(trackId);

    /// <summary>
    /// Buys the next tier of a track if the inventory can pay for all of it. Nothing is taken
    /// unless the purchase succeeds.
    /// </summary>
    public PurchaseResult TryPurchase(string trackId, Inventory inventory)
    {
        ArgumentNullException.ThrowIfNull(inventory);

        if (trackId is null || !_tracks.TryGetValue(trackId, out var track))
        {
            return PurchaseResult.UnknownUpgrade;
        }

        if (track.NextTier is not { } tier)
        {
            return PurchaseResult.MaxTier;
        }

        if (!tier.IsAffordable(inventory))
        {
            return PurchaseResult.NotEnoughResources;
        }

        foreach (var cost in tier.Cost)
        {
            inventory.Remove(cost.Item, cost.Amount);
        }

        track.Advance();
        return PurchaseResult.Purchased;
    }
}
