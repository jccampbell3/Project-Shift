using Godot;
using Shift.Core;
using Shift.Core.World;

/// <summary>
/// Always-loaded node (autoload) that knows the overworld areas and loads the one the player goes to.
/// The area list and the current area live in <see cref="AreaLoader"/> in Shift.Core.
/// </summary>
/// <remarks>
/// The hub is its own hand-built scene. Every other area is a text map in Shift.Core (see <see cref="WorldAtlas"/>)
/// and is built by the one <see cref="OverworldArea"/> scene, so adding an area only needs a new map file.
/// </remarks>
public partial class AreaManager : Node
{
    /// <summary>The scene that builds every map-based area.</summary>
    public const string OverworldScenePath = "res://World/OverworldArea.tscn";

    /// <summary>The single AreaManager, available from any script.</summary>
    public static AreaManager Instance { get; private set; } = null!;

    /// <summary>The list of areas and which one the player is in.</summary>
    public AreaLoader Loader { get; } = AreaLoader.CreateDefault();

    /// <summary>The id of the area the player is in (or entered their current rift from).</summary>
    public string CurrentAreaId => Loader.CurrentArea.Id;

    /// <summary>True while the player is in the hub itself (not in a rift entered from it).</summary>
    public bool IsInHub =>
        CurrentAreaId == AreaLoader.HubId && !(SceneTransition.Instance?.Travel.IsInRift ?? false);

    public override void _EnterTree()
    {
        Instance = this;
        RegisterAreas();
    }

    /// <summary>Registers every map-based area. The hub is already registered.</summary>
    private void RegisterAreas()
    {
        foreach (AreaMap map in WorldAtlas.Default.Areas)
        {
            Loader.Register(new AreaDefinition(map.Id, OverworldScenePath));
        }
    }

    /// <summary>Moves the player to the area with this ID and loads its scene.</summary>
    public void GoTo(string areaId)
    {
        AreaDefinition area = Loader.ChangeArea(areaId);
        Error result = GetTree().ChangeSceneToFile(area.ScenePath);
        if (result != Error.Ok)
        {
            GD.PushError($"Could not load area '{area.Id}' from {area.ScenePath}: {result}");
        }
    }
}
