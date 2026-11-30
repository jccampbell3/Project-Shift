using System.Reflection;

namespace Shift.Core.World;

/// <summary>A gate in the hand-built hub scene. The hub has no text map, so its gates are listed in code.</summary>
public sealed record HubGate(string Name, string TargetArea, string TargetGate);

/// <summary>
/// The whole overworld: every area map, plus the hub's gates, and how they link up. The maps are the
/// <c>World/Maps/*.txt</c> files built into this assembly, so the game and the tests read the same maps.
/// This class has no Godot references.
/// </summary>
public sealed class WorldAtlas
{
    /// <summary>The hub's area id. It matches <see cref="AreaLoader.HubId"/>.</summary>
    public const string HubId = AreaLoader.HubId;

    private static readonly Lazy<WorldAtlas> LazyDefault = new(LoadDefault);

    private readonly Dictionary<string, AreaMap> _areas = new(StringComparer.OrdinalIgnoreCase);

    public WorldAtlas(IEnumerable<AreaMap> areas, IEnumerable<HubGate> hubGates)
    {
        ArgumentNullException.ThrowIfNull(areas);
        ArgumentNullException.ThrowIfNull(hubGates);

        foreach (AreaMap area in areas)
        {
            if (string.Equals(area.Id, HubId, StringComparison.OrdinalIgnoreCase) || !_areas.TryAdd(area.Id, area))
            {
                throw new ArgumentException($"Area id '{area.Id}' is used twice (or is the hub's id).", nameof(areas));
            }
        }

        HubGates = hubGates.ToList();
    }

    /// <summary>The hub's two gates: west to the forest and east to the caves.</summary>
    public static IReadOnlyList<HubGate> DefaultHubGates { get; } = new[]
    {
        new HubGate("west", "forest_edge", "east"),
        new HubGate("east", "caves_entrance", "west"),
    };

    /// <summary>The game's world, loaded once from the built-in map files.</summary>
    public static WorldAtlas Default => LazyDefault.Value;

    /// <summary>Every area with a text map (everything except the hub).</summary>
    public IReadOnlyCollection<AreaMap> Areas => _areas.Values;

    /// <summary>The hub's gates.</summary>
    public IReadOnlyList<HubGate> HubGates { get; }

    /// <summary>Finds an area map by id. The hub has no map, so it returns false for the hub.</summary>
    public bool TryGet(string? id, out AreaMap? map)
    {
        map = null;
        return id is not null && _areas.TryGetValue(id, out map);
    }

    /// <summary>Returns an area map by id. Throws if there is none.</summary>
    public AreaMap Get(string id) =>
        TryGet(id, out AreaMap? map) ? map! : throw new KeyNotFoundException($"No area map has id '{id}'.");

    /// <summary>True for the hub and for every area with a map.</summary>
    public bool Contains(string? id) =>
        id is not null && (string.Equals(id, HubId, StringComparison.OrdinalIgnoreCase) || _areas.ContainsKey(id));

    /// <summary>The ids of the areas this one has gates to (each listed once).</summary>
    public IReadOnlyList<string> NeighboursOf(string id)
    {
        IEnumerable<string> targets = string.Equals(id, HubId, StringComparison.OrdinalIgnoreCase)
            ? HubGates.Select(g => g.TargetArea)
            : Get(id).Gates.Select(g => g.TargetArea);
        return targets.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>
    /// Checks that every gate leads to a real gate, and that the gate it leads to leads back. Returns a list of
    /// problems; an empty list means the world links up.
    /// </summary>
    public IReadOnlyList<string> CheckLinks()
    {
        var problems = new List<string>();

        foreach (HubGate gate in HubGates)
        {
            CheckLink(HubId, gate.Name, gate.TargetArea, gate.TargetGate, problems);
        }

        foreach (AreaMap area in _areas.Values)
        {
            foreach (MapGate gate in area.Gates)
            {
                CheckLink(area.Id, gate.Name, gate.TargetArea, gate.TargetGate, problems);
            }
        }

        return problems;
    }

    /// <summary>Every area that can be walked to from <paramref name="startId"/> through gates.</summary>
    public IReadOnlySet<string> ConnectedTo(string startId)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { startId };
        var queue = new Queue<string>(seen);
        while (queue.Count > 0)
        {
            foreach (string next in NeighboursOf(queue.Dequeue()))
            {
                if (Contains(next) && seen.Add(next))
                {
                    queue.Enqueue(next);
                }
            }
        }

        return seen;
    }

    private void CheckLink(string fromArea, string fromGate, string toArea, string toGate, List<string> problems)
    {
        string label = $"{fromArea}.{fromGate} -> {toArea}.{toGate}";
        (string Area, string Gate)? back = FindGate(toArea, toGate);
        if (back is null)
        {
            problems.Add($"{label}: the target gate doesn't exist.");
            return;
        }

        if (!string.Equals(back.Value.Area, fromArea, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(back.Value.Gate, fromGate, StringComparison.OrdinalIgnoreCase))
        {
            problems.Add($"{label}: the target gate leads to {back.Value.Area}.{back.Value.Gate}, not back here.");
        }
    }

    /// <summary>Where the gate <paramref name="gateName"/> in <paramref name="areaId"/> leads, or null if there's no such gate.</summary>
    private (string Area, string Gate)? FindGate(string areaId, string gateName)
    {
        if (string.Equals(areaId, HubId, StringComparison.OrdinalIgnoreCase))
        {
            HubGate? hub = HubGates.FirstOrDefault(g => string.Equals(g.Name, gateName, StringComparison.OrdinalIgnoreCase));
            return hub is null ? null : (hub.TargetArea, hub.TargetGate);
        }

        if (!TryGet(areaId, out AreaMap? map) || map!.GetGate(gateName) is not { } gate)
        {
            return null;
        }

        return (gate.TargetArea, gate.TargetGate);
    }

    private static WorldAtlas LoadDefault()
    {
        Assembly assembly = typeof(WorldAtlas).Assembly;
        var maps = new List<AreaMap>();
        foreach (string resource in assembly.GetManifestResourceNames()
                     .Where(n => n.Contains(".World.Maps.", StringComparison.Ordinal) && n.EndsWith(".txt", StringComparison.Ordinal))
                     .OrderBy(n => n, StringComparer.Ordinal))
        {
            using Stream stream = assembly.GetManifestResourceStream(resource)
                ?? throw new InvalidOperationException($"Couldn't open map resource '{resource}'.");
            using var reader = new StreamReader(stream);
            maps.Add(AreaMap.Parse(reader.ReadToEnd()));
        }

        return new WorldAtlas(maps, DefaultHubGates);
    }
}

/// <summary>
/// Remembers which gate the player is walking through, so the next area knows where to put them once its scene has
/// loaded. Like <see cref="RiftTravel.TryTakePendingSpawn"/>, the arrival is only handed out once.
/// </summary>
public sealed class AreaTravel
{
    private (string Area, string Gate)? _pending;

    /// <summary>True while an arrival is waiting to be taken.</summary>
    public bool HasPendingArrival => _pending is not null;

    /// <summary>Says the player is on their way to gate <paramref name="gateName"/> in area <paramref name="areaId"/>.</summary>
    public void SetArrival(string areaId, string gateName)
    {
        if (string.IsNullOrWhiteSpace(areaId) || string.IsNullOrWhiteSpace(gateName))
        {
            throw new ArgumentException("An arrival needs an area id and a gate name.");
        }

        _pending = (areaId, gateName);
    }

    /// <summary>If the player is arriving in <paramref name="areaId"/>, gives the gate they come out of and clears it.</summary>
    public bool TryTakeArrival(string areaId, out string gateName)
    {
        if (_pending is { } pending && string.Equals(pending.Area, areaId, StringComparison.OrdinalIgnoreCase))
        {
            gateName = pending.Gate;
            _pending = null;
            return true;
        }

        gateName = "";
        return false;
    }

    /// <summary>Forgets any waiting arrival, for example after a death sends the player to the hub instead.</summary>
    public void Clear() => _pending = null;
}
