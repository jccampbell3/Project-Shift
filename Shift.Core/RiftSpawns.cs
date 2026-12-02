namespace Shift.Core;

/// <summary>What a spawn point in a room is for.</summary>
public enum SpawnKind
{
    /// <summary>An enemy can appear here.</summary>
    Enemy,

    /// <summary>A resource such as an ore node can appear here.</summary>
    Resource,

    /// <summary>A flying enemy can appear above here. Air points are the enemy markers, rolled separately.</summary>
    Air,
}

/// <summary>One spawn marker in a placed room.</summary>
/// <param name="RoomIndex">Which room of the layout the marker is in.</param>
/// <param name="PointIndex">Which marker it is inside that room, counting from 0.</param>
/// <param name="Kind">What may appear at the marker.</param>
public readonly record struct SpawnPoint(int RoomIndex, int PointIndex, SpawnKind Kind);

/// <summary>A spawn point that was picked to hold something.</summary>
/// <param name="Point">The spawn point.</param>
/// <param name="ContentId">What appears there, such as "basic_enemy" or "copper_ore".</param>
public readonly record struct SpawnResult(SpawnPoint Point, string ContentId);

/// <summary>
/// The rules for one kind of spawn point: how likely a point is to hold something, and what it
/// can hold. Each choice in <see cref="ContentIds"/> is equally likely.
/// </summary>
public sealed class SpawnTable
{
    /// <summary>
    /// Creates a table. Fails if the chance is outside 0 to 1, there are no content IDs,
    /// or a content ID is blank.
    /// </summary>
    /// <param name="kind">Which spawn points this table fills.</param>
    /// <param name="fillChance">The chance (0 to 1) that a point holds something.</param>
    /// <param name="contentIds">What a filled point can hold.</param>
    public SpawnTable(SpawnKind kind, double fillChance, params string[] contentIds)
    {
        if (double.IsNaN(fillChance) || fillChance < 0 || fillChance > 1)
        {
            throw new ArgumentOutOfRangeException(nameof(fillChance), "The fill chance must be between 0 and 1.");
        }

        ArgumentNullException.ThrowIfNull(contentIds);
        if (contentIds.Length == 0)
        {
            throw new ArgumentException("A spawn table needs at least one content ID.", nameof(contentIds));
        }

        if (contentIds.Any(string.IsNullOrWhiteSpace))
        {
            throw new ArgumentException("Content IDs cannot be blank.", nameof(contentIds));
        }

        Kind = kind;
        FillChance = fillChance;
        ContentIds = contentIds.ToArray();
    }

    /// <summary>Which spawn points this table fills.</summary>
    public SpawnKind Kind { get; }

    /// <summary>The chance (0 to 1) that a point holds something.</summary>
    public double FillChance { get; }

    /// <summary>What a filled point can hold.</summary>
    public IReadOnlyList<string> ContentIds { get; }
}

/// <summary>
/// Decides which spawn points in a rift hold an enemy or a resource, using the rift's seed.
/// </summary>
/// <remarks>
/// The same seed with the same spawn points always gives the same result. If a kind has spawn
/// points but none were picked by chance, one of them is filled anyway, so a rift with enemy
/// markers always has at least one enemy and one with resource markers always has a resource.
/// The filler uses its own random numbers (made from the seed), so it does not change the room
/// layout that <see cref="BranchingRiftGenerator"/> makes from the same seed.
/// </remarks>
public sealed class SpawnFiller
{
    private readonly Dictionary<SpawnKind, SpawnTable> _tables = new();

    /// <summary>Creates a filler. Fails if two tables are for the same kind.</summary>
    public SpawnFiller(IEnumerable<SpawnTable> tables)
    {
        ArgumentNullException.ThrowIfNull(tables);
        foreach (SpawnTable table in tables)
        {
            ArgumentNullException.ThrowIfNull(table, nameof(tables));
            if (!_tables.TryAdd(table.Kind, table))
            {
                throw new ArgumentException($"There are two spawn tables for {table.Kind}.", nameof(tables));
            }
        }
    }

    /// <summary>Turns a rift seed into the seed used for spawns, so spawns and layout do not share numbers.</summary>
    public static int SpawnSeed(int riftSeed) => unchecked((riftSeed * 486187739) + 1013904223);

    /// <summary>
    /// Picks what appears at each spawn point. Points whose kind has no table stay empty.
    /// The results keep the order of <paramref name="points"/>.
    /// </summary>
    public IReadOnlyList<SpawnResult> Fill(int seed, IEnumerable<SpawnPoint> points)
    {
        ArgumentNullException.ThrowIfNull(points);
        SpawnPoint[] all = points.ToArray();
        var random = new Random(SpawnSeed(seed));
        var chosen = new string?[all.Length];

        // First pass: roll every point in order.
        for (int i = 0; i < all.Length; i++)
        {
            if (!_tables.TryGetValue(all[i].Kind, out SpawnTable? table))
            {
                continue;
            }

            bool filled = random.NextDouble() < table.FillChance;
            string contentId = table.ContentIds[random.Next(table.ContentIds.Count)];
            if (filled)
            {
                chosen[i] = contentId;
            }
        }

        // Second pass: make sure every kind with points (and a chance above 0) got at least one.
        foreach (SpawnTable table in _tables.Values.OrderBy(t => t.Kind))
        {
            if (table.FillChance <= 0)
            {
                continue;
            }

            int[] ofKind = Enumerable.Range(0, all.Length).Where(i => all[i].Kind == table.Kind).ToArray();
            if (ofKind.Length > 0 && ofKind.All(i => chosen[i] is null))
            {
                int pick = ofKind[random.Next(ofKind.Length)];
                chosen[pick] = table.ContentIds[random.Next(table.ContentIds.Count)];
            }
        }

        var results = new List<SpawnResult>();
        for (int i = 0; i < all.Length; i++)
        {
            if (chosen[i] is string id)
            {
                results.Add(new SpawnResult(all[i], id));
            }
        }

        return results;
    }
}

/// <summary>
/// The enemy content IDs a rift's spawn table picks from. Each entry in a <see cref="SpawnTable"/> is equally likely,
/// so the mix is made by repeating the basic enemy: one in <c>spitterOneIn</c> enemies is a Spitter.
/// </summary>
public static class RiftEnemies
{
    /// <summary>The content ID for the rift's basic (biome) enemy.</summary>
    public const string Basic = "basic_enemy";

    /// <summary>The content ID for the ranged Spitter.</summary>
    public const string Spitter = "spitter";

    /// <summary>The content ID for the flying Bat, rolled at air spawn points.</summary>
    public const string Bat = "bat";

    /// <summary>By default one enemy in four is a Spitter.</summary>
    public const int DefaultSpitterOneIn = 4;

    /// <summary>
    /// The enemy IDs for a spawn table: <paramref name="spitterOneIn"/> - 1 basic enemies and one Spitter.
    /// 1 means every enemy is a Spitter; 0 means no Spitters at all.
    /// </summary>
    public static string[] ContentIds(int spitterOneIn = DefaultSpitterOneIn)
    {
        if (spitterOneIn < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(spitterOneIn), spitterOneIn, "Cannot be negative.");
        }

        if (spitterOneIn == 0)
        {
            return new[] { Basic };
        }

        var ids = Enumerable.Repeat(Basic, spitterOneIn - 1).ToList();
        ids.Add(Spitter);
        return ids.ToArray();
    }

    /// <summary>
    /// The seed for a rift's air spawns (Bats). Air points are filled in their own pass with this seed, so adding
    /// Bats never changes which ground markers get enemies or resources.
    /// </summary>
    public static int AirSeed(int riftSeed) => unchecked((riftSeed * 1103515245) + 12345);
}
