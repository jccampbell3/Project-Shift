using Godot;

/// <summary>
/// The hub overworld. Places the player at the spawn point when the hub loads,
/// and sends them back there if they ever fall into the kill zone below the map.
/// </summary>
public partial class Hub : Node2D
{
    private Player _player = null!;
    private Marker2D _spawn = null!;

    public override void _Ready()
    {
        _player = GetNode<Player>("Player");
        _spawn = GetNode<Marker2D>("PlayerSpawn");
        GetNode<Area2D>("KillZone").BodyEntered += OnKillZoneBodyEntered;

        RespawnPlayer();
    }

    /// <summary>Moves the player to the spawn point and stops all movement.</summary>
    public void RespawnPlayer()
    {
        _player.GlobalPosition = _spawn.GlobalPosition;
        _player.Velocity = Vector2.Zero;
        // Snap the camera instead of letting it slowly pan back from where the player fell.
        _player.GetNode<Camera2D>("Camera2D").ResetSmoothing();
    }

    private void OnKillZoneBodyEntered(Node2D body)
    {
        if (body == _player)
        {
            // Wait until the physics step finishes before moving the player.
            CallDeferred(MethodName.RespawnPlayer);
        }
    }
}
