namespace Shift.Core;

/// <summary>
/// One rift the player can step into.
/// </summary>
/// <param name="Id">A short unique key used in code, such as "test_rift".</param>
/// <param name="ScenePath">The Godot scene for the rift level, such as "res://RiftLevel.tscn".</param>
public sealed record RiftDefinition(string Id, string ScenePath);

/// <summary>
/// Where to put the player when they leave a rift: an area (such as the hub) and a position in it.
/// The position is normally just beside the rift they entered.
/// </summary>
/// <param name="AreaId">The area to go back to, such as "hub".</param>
/// <param name="X">The X position to place the player at.</param>
/// <param name="Y">The Y position to place the player at.</param>
public readonly record struct ReturnPoint(string AreaId, float X, float Y);

/// <summary>
/// Tracks trips into rifts: which rifts exist, whether the player is in one, and where to send
/// them back to when they use a rift exit. This class has no Godot references. The Godot side
/// asks it which scene to load and where to place the player, then does the loading.
/// </summary>
/// <remarks>
/// A trip goes like this:
/// 1. <see cref="Enter"/> with the rift's ID and a return point beside the rift. Load the rift scene.
/// 2. <see cref="Exit"/> when the player uses the rift exit. Load the area it returns.
/// 3. When that area's scene is ready, <see cref="TryTakePendingSpawn"/> gives the spot to place
///    the player. It only answers once, so a later normal visit to the area uses its usual spawn.
/// </remarks>
public sealed class RiftTravel
{
    private readonly Dictionary<string, RiftDefinition> _rifts = new(StringComparer.OrdinalIgnoreCase);
    private ReturnPoint? _returnPoint;
    private ReturnPoint? _pendingSpawn;

    /// <summary>The rift the player is in right now, or null when they are not in a rift.</summary>
    public RiftDefinition? CurrentRift { get; private set; }

    /// <summary>True while the player is inside a rift.</summary>
    public bool IsInRift => CurrentRift != null;

    /// <summary>Where the player will be sent when they exit the current rift, or null when not in a rift.</summary>
    public ReturnPoint? ReturnPoint => _returnPoint;

    /// <summary>Every registered rift.</summary>
    public IReadOnlyCollection<RiftDefinition> Rifts => _rifts.Values;

    /// <summary>Adds a new rift. Fails if the ID or scene path is blank or the ID is already used.</summary>
    public void Register(RiftDefinition rift)
    {
        ArgumentNullException.ThrowIfNull(rift);

        if (string.IsNullOrWhiteSpace(rift.Id))
        {
            throw new ArgumentException("Rift ID cannot be blank.", nameof(rift));
        }

        if (string.IsNullOrWhiteSpace(rift.ScenePath))
        {
            throw new ArgumentException($"Rift '{rift.Id}' needs a scene path.", nameof(rift));
        }

        if (!_rifts.TryAdd(rift.Id, rift))
        {
            throw new InvalidOperationException($"A rift with ID '{rift.Id}' is already registered.");
        }
    }

    /// <summary>True if a rift with this ID has been registered.</summary>
    public bool Contains(string id) => !string.IsNullOrWhiteSpace(id) && _rifts.ContainsKey(id);

    /// <summary>Returns the rift with this ID. Fails if it isn't registered.</summary>
    public RiftDefinition Get(string id)
    {
        if (string.IsNullOrWhiteSpace(id) || !_rifts.TryGetValue(id, out var rift))
        {
            throw new KeyNotFoundException($"No rift is registered with ID '{id}'.");
        }

        return rift;
    }

    /// <summary>
    /// Starts a trip into a rift and returns it, so the caller knows which scene to load.
    /// <paramref name="returnTo"/> is remembered for <see cref="Exit"/>.
    /// Fails if the rift isn't registered, the return area is blank, or the player is already in a rift.
    /// </summary>
    public RiftDefinition Enter(string riftId, ReturnPoint returnTo)
    {
        if (IsInRift)
        {
            throw new InvalidOperationException($"Already in rift '{CurrentRift!.Id}'. Exit it first.");
        }

        if (string.IsNullOrWhiteSpace(returnTo.AreaId))
        {
            throw new ArgumentException("The return point needs an area ID.", nameof(returnTo));
        }

        RiftDefinition rift = Get(riftId);
        CurrentRift = rift;
        _returnPoint = returnTo;
        _pendingSpawn = null;
        return rift;
    }

    /// <summary>
    /// Ends the current trip and returns where to send the player, so the caller knows which area
    /// to load. The same point is then waiting in <see cref="TryTakePendingSpawn"/>.
    /// Fails if the player is not in a rift.
    /// </summary>
    public ReturnPoint Exit()
    {
        if (!IsInRift)
        {
            throw new InvalidOperationException("Not in a rift, so there is nothing to exit.");
        }

        ReturnPoint returnTo = _returnPoint!.Value;
        CurrentRift = null;
        _returnPoint = null;
        _pendingSpawn = returnTo;
        return returnTo;
    }

    /// <summary>
    /// Forgets the waiting spawn point, for example when a death in a rift sends the player to the hub
    /// instead of back beside the rift they entered.
    /// </summary>
    public void ForgetPendingSpawn() => _pendingSpawn = null;

    /// <summary>
    /// If the player just left a rift for the area <paramref name="areaId"/>, gives the spot to
    /// place them and clears it. Returns false (and leaves it waiting) for any other area.
    /// </summary>
    public bool TryTakePendingSpawn(string areaId, out ReturnPoint spawn)
    {
        if (_pendingSpawn is { } pending && string.Equals(pending.AreaId, areaId, StringComparison.OrdinalIgnoreCase))
        {
            spawn = pending;
            _pendingSpawn = null;
            return true;
        }

        spawn = default;
        return false;
    }
}
