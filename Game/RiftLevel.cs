using System.Collections.Generic;
using System.Linq;
using Godot;
using Shift.Core;

/// <summary>
/// A rift level built when it loads. It picks a seed, asks <see cref="RiftGenerator"/> for a room
/// order, lines the room scenes up with <see cref="RoomPlacer"/>, then fills the rooms' spawn markers
/// with enemies and ore using <see cref="SpawnFiller"/>. The same seed always builds the same rift.
/// </summary>
/// <remarks>
/// The rooms come from <see cref="RoomScenes"/>; each one is a <see cref="RiftRoom"/> scene. Walls are
/// added at both ends of the rift and a kill zone runs under all of it, which sends a falling player
/// back to the start. Rift exits are placed in the exit rooms before and after the boss.
/// </remarks>
public partial class RiftLevel : Node2D
{
    /// <summary>The content ID for the basic enemy in spawn tables.</summary>
    public const string BasicEnemyId = "basic_enemy";

    /// <summary>The content ID for a copper ore node in spawn tables.</summary>
    public const string CopperOreId = "copper_ore";

    private const float WallThickness = 64f;
    private const float WallHeight = 1600f;
    private const float KillZoneY = 800f;

    private Player _player = null!;
    private Vector2 _spawnPosition;

    /// <summary>Every room chunk this rift can use.</summary>
    [Export] public PackedScene[] RoomScenes { get; set; } = System.Array.Empty<PackedScene>();

    /// <summary>The enemy placed at filled enemy markers.</summary>
    [Export] public PackedScene? EnemyScene { get; set; }

    /// <summary>The ore node placed at filled resource markers.</summary>
    [Export] public PackedScene? OreScene { get; set; }

    /// <summary>The rift exit placed at each exit room's ExitPoint marker.</summary>
    [Export] public PackedScene? ExitScene { get; set; }

    /// <summary>When true a new random seed is picked each visit. Turn off to replay <see cref="Seed"/>.</summary>
    [Export] public bool RandomSeed { get; set; } = true;

    /// <summary>The seed used when <see cref="RandomSeed"/> is off. After loading it holds the seed that was used.</summary>
    [Export] public int Seed { get; set; }

    /// <summary>The chance (0 to 1) that an enemy marker gets an enemy.</summary>
    [Export(PropertyHint.Range, "0,1,0.05")] public double EnemyFillChance { get; set; } = 0.6;

    /// <summary>The chance (0 to 1) that a resource marker gets an ore node.</summary>
    [Export(PropertyHint.Range, "0,1,0.05")] public double ResourceFillChance { get; set; } = 0.5;

    /// <summary>The rooms that were placed, from left to right.</summary>
    public IReadOnlyList<RiftRoom> PlacedRooms { get; private set; } = System.Array.Empty<RiftRoom>();

    /// <summary>The room order that was generated.</summary>
    public RiftLayout? Layout { get; private set; }

    public override void _Ready()
    {
        _player = GetNode<Player>("Player");
        GetNode<Area2D>("KillZone").BodyEntered += OnKillZoneBodyEntered;

        if (RandomSeed)
        {
            Seed = (int)GD.Randi();
        }

        Build(Seed);
        RespawnPlayer();
    }

    /// <summary>Moves the player to the start room's spawn point and stops all movement.</summary>
    public void RespawnPlayer()
    {
        _player.GlobalPosition = _spawnPosition;
        _player.Velocity = Vector2.Zero;
        // Snap the camera instead of letting it slowly pan back from where the player fell.
        _player.GetNode<Camera2D>("Camera2D").ResetSmoothing();
    }

    private void Build(int seed)
    {
        // Read each room scene's settings once, keyed by room ID.
        var scenesById = new Dictionary<string, PackedScene>();
        var widthsById = new Dictionary<string, int>();
        var definitions = new List<RoomDefinition>();
        foreach (PackedScene scene in RoomScenes)
        {
            RiftRoom sample = scene.Instantiate<RiftRoom>();
            RoomDefinition definition = sample.ToDefinition();
            scenesById[definition.Id] = scene;
            widthsById[definition.Id] = sample.Width;
            definitions.Add(definition);
            sample.Free();
        }

        Layout = new RiftGenerator(definitions).Generate(seed);
        IReadOnlyList<RoomPlacement> placements = RoomPlacer.Place(Layout, room => widthsById[room.Id]);
        GD.Print($"Rift seed {seed}: {Layout}");

        // Place the rooms side by side.
        Node2D roomsParent = GetNode<Node2D>("Rooms");
        var rooms = new List<RiftRoom>();
        foreach (RoomPlacement placement in placements)
        {
            RiftRoom room = scenesById[placement.Room.Id].Instantiate<RiftRoom>();
            room.Name = $"{placement.Index:00}_{placement.Room.Id}";
            room.Position = new Vector2(placement.X, 0);
            roomsParent.AddChild(room);
            rooms.Add(room);
        }

        PlacedRooms = rooms;
        _spawnPosition = rooms[0].PlayerSpawn?.GlobalPosition ?? new Vector2(150, RiftRoom.GroundY - 30);
        AddBounds(placements[0].X, placements[^1].Right);
        AddExits(rooms);
        FillSpawns(seed, rooms);
    }

    private void FillSpawns(int seed, IReadOnlyList<RiftRoom> rooms)
    {
        // List every marker in room order, remembering which node each spawn point came from.
        var points = new List<SpawnPoint>();
        var markers = new Dictionary<SpawnPoint, Marker2D>();
        for (int roomIndex = 0; roomIndex < rooms.Count; roomIndex++)
        {
            int pointIndex = 0;
            foreach (Marker2D marker in rooms[roomIndex].EnemySpawns)
            {
                Add(new SpawnPoint(roomIndex, pointIndex++, SpawnKind.Enemy), marker);
            }

            foreach (Marker2D marker in rooms[roomIndex].ResourceSpawns)
            {
                Add(new SpawnPoint(roomIndex, pointIndex++, SpawnKind.Resource), marker);
            }
        }

        var filler = new SpawnFiller(new[]
        {
            new SpawnTable(SpawnKind.Enemy, EnemyFillChance, BasicEnemyId),
            new SpawnTable(SpawnKind.Resource, ResourceFillChance, CopperOreId),
        });

        Node2D spawnsParent = GetNode<Node2D>("Spawns");
        IReadOnlyList<SpawnResult> results = filler.Fill(seed, points);
        foreach (SpawnResult result in results)
        {
            PackedScene? scene = result.ContentId switch
            {
                BasicEnemyId => EnemyScene,
                CopperOreId => OreScene,
                _ => null,
            };
            if (scene is null)
            {
                GD.PushWarning($"No scene for spawn content '{result.ContentId}'.");
                continue;
            }

            Node2D spawned = scene.Instantiate<Node2D>();
            spawned.Name = $"{result.ContentId}_r{result.Point.RoomIndex}_{result.Point.PointIndex}";
            spawned.Position = markers[result.Point].GlobalPosition;
            spawnsParent.AddChild(spawned);
        }

        int enemies = results.Count(r => r.Point.Kind == SpawnKind.Enemy);
        GD.Print($"Rift spawns: {enemies} enemies, {results.Count - enemies} resources from {points.Count} markers.");

        void Add(SpawnPoint point, Marker2D marker)
        {
            points.Add(point);
            markers[point] = marker;
        }
    }

    /// <summary>
    /// Puts a rift exit at the ExitPoint marker of every exit room: the one just before the boss
    /// and the one just after it, so the player can leave early or after beating the boss room.
    /// </summary>
    private void AddExits(IReadOnlyList<RiftRoom> rooms)
    {
        if (ExitScene is null)
        {
            GD.PushWarning("RiftLevel has no ExitScene, so the rift has no way out.");
            return;
        }

        Node2D exitsParent = GetNode<Node2D>("Exits");
        int bossIndex = Layout!.BossIndex;
        for (int i = 0; i < rooms.Count; i++)
        {
            if (rooms[i].ExitPoint is not Marker2D point)
            {
                continue;
            }

            Node2D exit = ExitScene.Instantiate<Node2D>();
            exit.Name = i < bossIndex ? "ExitBeforeBoss" : "ExitAfterBoss";
            exit.Position = point.GlobalPosition;
            exitsParent.AddChild(exit);
        }
    }

    /// <summary>Adds a wall at each end of the rift and stretches the kill zone under all of it.</summary>
    private void AddBounds(float left, float right)
    {
        Node2D bounds = GetNode<Node2D>("Bounds");
        AddWall(bounds, "WallLeft", left - (WallThickness / 2));
        AddWall(bounds, "WallRight", right + (WallThickness / 2));

        Area2D killZone = GetNode<Area2D>("KillZone");
        killZone.Position = new Vector2((left + right) / 2, KillZoneY);
        killZone.GetNode<CollisionShape2D>("Shape").Shape = new RectangleShape2D
        {
            Size = new Vector2(right - left + 2000, 200),
        };
    }

    private static void AddWall(Node2D parent, string name, float x)
    {
        var wall = new StaticBody2D { Name = name, Position = new Vector2(x, RiftRoom.GroundY - (WallHeight / 2) + 64) };
        wall.AddChild(new CollisionShape2D { Shape = new RectangleShape2D { Size = new Vector2(WallThickness, WallHeight) } });
        wall.AddChild(new ColorRect
        {
            OffsetLeft = -WallThickness / 2,
            OffsetTop = -WallHeight / 2,
            OffsetRight = WallThickness / 2,
            OffsetBottom = WallHeight / 2,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Color = new Color(0.3f, 0.15f, 0.4f),
        });
        parent.AddChild(wall);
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
