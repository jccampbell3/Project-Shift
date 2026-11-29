namespace Shift.Core;

/// <summary>
/// One overworld area the player can be in, such as the hub.
/// </summary>
/// <param name="Id">A short unique key used in code, such as "hub".</param>
/// <param name="ScenePath">The Godot scene for the area, such as "res://Hub.tscn".</param>
public sealed record AreaDefinition(string Id, string ScenePath);

/// <summary>
/// Keeps track of the overworld areas and which one the player is in.
/// To add a new area, make its scene and register it here. The hub itself
/// doesn't need to change. This class has no Godot references. The Godot side
/// asks it which scene to load, then loads that scene.
/// </summary>
public sealed class AreaLoader
{
    public const string HubId = "hub";
    public const string HubScenePath = "res://Hub.tscn";

    private readonly Dictionary<string, AreaDefinition> _areas = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Creates a loader that starts in the area with this ID.</summary>
    public AreaLoader(AreaDefinition startArea)
    {
        Register(startArea);
        StartAreaId = startArea.Id;
        CurrentArea = startArea;
    }

    /// <summary>Creates a loader with the hub registered and set as the start area.</summary>
    public static AreaLoader CreateDefault() => new(new AreaDefinition(HubId, HubScenePath));

    /// <summary>The ID of the area the game starts in.</summary>
    public string StartAreaId { get; }

    /// <summary>The area the player is in right now.</summary>
    public AreaDefinition CurrentArea { get; private set; }

    /// <summary>Every registered area.</summary>
    public IReadOnlyCollection<AreaDefinition> Areas => _areas.Values;

    /// <summary>Adds a new area. Fails if the ID or scene path is blank or the ID is already used.</summary>
    public void Register(AreaDefinition area)
    {
        ArgumentNullException.ThrowIfNull(area);

        if (string.IsNullOrWhiteSpace(area.Id))
        {
            throw new ArgumentException("Area ID cannot be blank.", nameof(area));
        }

        if (string.IsNullOrWhiteSpace(area.ScenePath))
        {
            throw new ArgumentException($"Area '{area.Id}' needs a scene path.", nameof(area));
        }

        if (!_areas.TryAdd(area.Id, area))
        {
            throw new InvalidOperationException($"An area with ID '{area.Id}' is already registered.");
        }
    }

    /// <summary>True if an area with this ID has been registered.</summary>
    public bool Contains(string id) => !string.IsNullOrWhiteSpace(id) && _areas.ContainsKey(id);

    /// <summary>Returns the area with this ID. Fails if it isn't registered.</summary>
    public AreaDefinition Get(string id)
    {
        if (string.IsNullOrWhiteSpace(id) || !_areas.TryGetValue(id, out var area))
        {
            throw new KeyNotFoundException($"No area is registered with ID '{id}'.");
        }

        return area;
    }

    /// <summary>
    /// Moves the player to another area and returns it, so the caller knows
    /// which scene to load. Fails if the area isn't registered.
    /// </summary>
    public AreaDefinition ChangeArea(string id)
    {
        CurrentArea = Get(id);
        return CurrentArea;
    }
}
