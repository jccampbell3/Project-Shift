using Godot;
using Shift.Core;

/// <summary>
/// Always-loaded node (autoload) that connects <see cref="AreaLoader"/> in
/// Shift.Core to Godot. It registers every overworld area and swaps scenes
/// when the player moves between them.
/// </summary>
/// <remarks>
/// To add a new area:
/// 1. Create its scene, for example <c>res://Forest.tscn</c>.
/// 2. Register it in <see cref="RegisterAreas"/>:
///    <c>Loader.Register(new AreaDefinition("forest", "res://Forest.tscn"));</c>
/// 3. Travel there from anywhere with <c>AreaManager.Instance.GoTo("forest");</c>
/// </remarks>
public partial class AreaManager : Node
{
    /// <summary>The single AreaManager, available from any script.</summary>
    public static AreaManager Instance { get; private set; } = null!;

    /// <summary>The list of areas and which one the player is in.</summary>
    public AreaLoader Loader { get; } = AreaLoader.CreateDefault();

    public override void _EnterTree()
    {
        Instance = this;
        RegisterAreas();
    }

    /// <summary>Add new overworld areas here. The hub is already registered.</summary>
    private void RegisterAreas()
    {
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
