using Godot;
using Shift.Core;

/// <summary>
/// Always-loaded node (autoload) that holds the player's long-term progress, which has to outlive
/// any one scene. Scenes such as the hub and rifts are freed and reloaded as the player travels,
/// and a death will reset the run, but nothing here is touched by either.
/// </summary>
public partial class GameState : Node
{
    /// <summary>The single GameState, available from any script.</summary>
    public static GameState Instance { get; private set; } = null!;

    /// <summary>The hub bank. Items stored here are safe from death and rifts.</summary>
    public Bank Bank { get; } = new();

    public override void _EnterTree()
    {
        Instance = this;
    }
}
