using Godot;

/// <summary>
/// The first scene. It sends the player to the area they saved in (the hub for a new game or an old save), so
/// quitting in the Echo Caves carries on in the Echo Caves. GameState has already loaded the save by now.
/// </summary>
public partial class Boot : Node
{
    public override void _Ready() => CallDeferred(MethodName.GoToStartArea);

    private void GoToStartArea() => AreaManager.Instance.GoTo(GameState.Instance.StartAreaId);
}
