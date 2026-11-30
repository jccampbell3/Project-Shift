using Godot;
using Shift.Core;

/// <summary>
/// The hub overworld. Places the player at the spawn point when the hub loads (or beside the rift
/// they just came out of), sends them back there if they ever fall into the kill zone below the map, and opens the bank
/// screen when the player uses a bank chest and the shop screen when they use the shop stall.
/// The game auto-saves every time the hub loads.
/// </summary>
public partial class Hub : Node2D
{
    private Player _player = null!;
    private Marker2D _spawn = null!;
    private BankPanel _bankPanel = null!;
    private ShopPanel _shopPanel = null!;

    public override void _Ready()
    {
        _player = GetNode<Player>("Player");
        _spawn = GetNode<Marker2D>("PlayerSpawn");
        GetNode<Area2D>("KillZone").BodyEntered += OnKillZoneBodyEntered;

        // Every bank chest in the hub opens the same bank screen.
        _bankPanel = GetNode<BankPanel>("BankPanel");
        foreach (Node node in GetTree().GetNodesInGroup(BankChest.GroupName))
        {
            if (node is BankChest chest)
            {
                chest.Opened += inventory => _bankPanel.Open(chest.Bank, inventory, GameState.Instance.KeepSlots, _player);
            }
        }

        // Every shop stall opens the same shop screen.
        _shopPanel = GetNode<ShopPanel>("ShopPanel");
        foreach (Node node in GetTree().GetNodesInGroup(ShopStall.GroupName))
        {
            if (node is ShopStall stall)
            {
                stall.Opened += inventory => _shopPanel.Open(stall.Shop, inventory, _player);
            }
        }

        RespawnPlayer();

        // Arriving in the hub (starting the game, leaving a rift or dying) is a safe point, so save.
        GameState.Instance.Save();

        // Coming back out of a rift: stand beside that rift instead of at the usual spawn point.
        if (SceneTransition.Instance.Travel.TryTakePendingSpawn(AreaLoader.HubId, out ReturnPoint spot))
        {
            PlacePlayer(new Vector2(spot.X, spot.Y));
        }
    }

    /// <summary>Moves the player to the spawn point and stops all movement.</summary>
    public void RespawnPlayer() => PlacePlayer(_spawn.GlobalPosition);

    /// <summary>Moves the player to this position and stops all movement.</summary>
    private void PlacePlayer(Vector2 position)
    {
        _player.GlobalPosition = position;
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
