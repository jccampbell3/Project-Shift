using Godot;
using Shift.Core;
using Shift.Core.World;

/// <summary>
/// The hub overworld, the safe centre of the world. Places the player at the spawn point when the hub loads (or beside
/// the rift they just came out of, or at the gate they walked in through), sends them back there if they ever fall into
/// the kill zone below the map, and opens the bank screen when the player uses a bank chest and the shop screen when
/// they use the shop stall, and the crafting screen when they use the workbench. Gates at each end lead west to Whisperwood and east to the Echo Caves.
/// The ground is built from <see cref="HubLayout"/> on the same grid as the overworld: a raised terrace in the west, a
/// hollow under a rock ledge, small hills and a dip under floating ledges in the east.
/// The hub has no enemies, so nothing can kill the player here. The game auto-saves every time the hub loads.
/// </summary>
public partial class Hub : Node2D
{
    private Player _player = null!;
    private Marker2D _spawn = null!;
    private BankPanel _bankPanel = null!;
    private ShopPanel _shopPanel = null!;
    private CraftingPanel _craftingPanel = null!;

    /// <summary>The group the hub joins, so the unstuck can find it.</summary>
    public const string GroupName = "hub";

    public override void _Ready()
    {
        AddToGroup(GroupName);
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

        // Every workbench opens the same crafting screen.
        _craftingPanel = GetNode<CraftingPanel>("CraftingPanel");
        foreach (Node node in GetTree().GetNodesInGroup(WorkbenchStation.GroupName))
        {
            if (node is WorkbenchStation bench)
            {
                bench.Opened += inventory => _craftingPanel.Open(bench.Workbench, inventory, _player);
            }
        }

        // The ground: natural rock with a terrace, hills, a hollow and floating ledges (see HubLayout).
        TerrainBuilder.Build(
            GetNode<Node2D>("World"), HubLayout.ToMap(), new Vector2(HubLayout.OriginX, HubLayout.OriginY), TerrainStyle.Hub,
            outsideSolid: false);

        RespawnPlayer();

        // Arriving in the hub (starting the game, leaving a rift or dying) is a safe point, so save.
        GameState.Instance.Save();

        // Coming back out of a rift: stand beside that rift instead of at the usual spawn point.
        if (SceneTransition.Instance.Travel.TryTakePendingSpawn(AreaLoader.HubId, out ReturnPoint spot))
        {
            PlacePlayer(new Vector2(spot.X, spot.Y));
        }
        else if (SceneTransition.Instance.Areas.TryTakeArrival(AreaLoader.HubId, out string gateName))
        {
            // Walking in from another area: stand just inside the gate used.
            foreach (Node node in GetTree().GetNodesInGroup(AreaGate.GroupName))
            {
                if (node is AreaGate gate && gate.GateName == gateName)
                {
                    PlacePlayer(gate.ArrivalPosition);
                }
            }
        }

        _player.GetNodeOrNull<Hud>("HUD")?.ShowBanner("The Hub", "Safe ground");
    }

    /// <summary>Moves the player to the spawn point and stops all movement.</summary>
    public void RespawnPlayer() => PlacePlayer(_spawn.GlobalPosition);

    /// <summary>
    /// Moves the player to this position (or the nearest spot beside it that isn't inside solid ground, see
    /// <see cref="SafeSpot"/>) and stops all movement.
    /// </summary>
    private void PlacePlayer(Vector2 position)
    {
        _player.GlobalPosition = SafeSpot.Find(this, position, _player.BodySize);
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
