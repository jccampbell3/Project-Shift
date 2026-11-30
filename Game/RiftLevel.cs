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
/// The mini-boss appears in the boss room. The exit before it is always open, so the player can
/// leave with their loot without a fight; the exit after it stays locked until the boss is defeated.
/// A special rift turns <see cref="IncludeBoss"/> off: it has no boss, one exit, and a reward shrine
/// at its last room's RewardPoint. That exit stays locked until the player claims a power-up.
/// </remarks>
public partial class RiftLevel : Node2D
{
    /// <summary>The content ID for the basic enemy in spawn tables.</summary>
    public const string BasicEnemyId = "basic_enemy";

    /// <summary>The content ID for a copper ore node in spawn tables.</summary>
    public const string CopperOreId = "copper_ore";

    private const float WallThickness = 64f;

    // Extra space kept around the boss when checking its spawn spot, in pixels.
    private const float BossSpawnMargin = 16f;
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

    /// <summary>The mini-boss placed at the boss room's BossSpawn marker.</summary>
    [Export] public PackedScene? BossScene { get; set; }

    /// <summary>The reward shrine placed at the last room's RewardPoint marker, if any (special rifts).</summary>
    [Export] public PackedScene? RewardScene { get; set; }

    /// <summary>False for a special rift: no boss room, and a single exit at the end.</summary>
    [Export] public bool IncludeBoss { get; set; } = true;

    /// <summary>The fewest middle rooms this rift can have.</summary>
    [Export] public int MinMiddleRooms { get; set; } = RiftGenerator.DefaultMinMiddleRooms;

    /// <summary>The most middle rooms this rift can have.</summary>
    [Export] public int MaxMiddleRooms { get; set; } = RiftGenerator.DefaultMaxMiddleRooms;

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

    /// <summary>The exit before the boss room. Always open.</summary>
    public RiftExit? ExitBeforeBoss { get; private set; }

    /// <summary>The exit after the boss room. Locked until <see cref="Boss"/> is defeated.</summary>
    public RiftExit? ExitAfterBoss { get; private set; }

    /// <summary>The rift's mini-boss, or null once it has been defeated (or if none was placed).</summary>
    public MiniBoss? Boss { get; private set; }

    /// <summary>The exit in the last room: the post-boss exit, or a special rift's only exit.</summary>
    public RiftExit? FinalExit { get; private set; }

    /// <summary>A special rift's reward shrine, or null in a normal rift.</summary>
    public RewardShrine? RewardShrine { get; private set; }

    /// <summary>The power-ups the reward shrine adds to. Set this before the level is added to the tree.</summary>
    public PowerUps? PowerUps { get; set; }

    public override void _Ready()
    {
        _player = GetNode<Player>("Player");
        PowerUps ??= GameState.Instance?.PowerUps;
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

        Layout = new RiftGenerator(definitions, MinMiddleRooms, MaxMiddleRooms, IncludeBoss).Generate(seed);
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
        if (IncludeBoss)
        {
            AddBoss(rooms);
        }
        else
        {
            AddRewardShrine(rooms[^1]);
        }

        FillSpawns(seed, rooms);
    }

    /// <summary>
    /// Puts the reward shrine at the last room's RewardPoint marker and locks the exit until a
    /// power-up is claimed there.
    /// </summary>
    private void AddRewardShrine(RiftRoom lastRoom)
    {
        if (RewardScene is null || lastRoom.RewardPoint is not Marker2D point)
        {
            GD.PushWarning("This rift has no boss but no reward shrine either, so it gives no power-up.");
            return;
        }

        RewardShrine shrine = RewardScene.Instantiate<RewardShrine>();
        shrine.Name = "RewardShrine";
        shrine.Position = point.GlobalPosition;
        shrine.PowerUps = PowerUps;
        shrine.Claimed += OnRewardClaimed;
        GetNode<Node2D>("Spawns").AddChild(shrine);
        RewardShrine = shrine;

        // With every power-up maxed the shrine has nothing to give, so the exit stays open.
        if (FinalExit != null && !shrine.IsClaimed)
        {
            FinalExit.LockedText = "Claim your power-up first";
            FinalExit.Locked = true;
        }
    }

    private void OnRewardClaimed(PowerUpKind kind)
    {
        FinalExit?.Unlock();
    }

    /// <summary>
    /// Puts the mini-boss at the boss room's BossSpawn marker and locks the exit after it.
    /// Defeating the boss unlocks that exit. If the marker's spot would put the boss inside a wall
    /// or under a platform, <see cref="SpawnClearance"/> moves it to the nearest clear spot in the room.
    /// </summary>
    private void AddBoss(IReadOnlyList<RiftRoom> rooms)
    {
        if (BossScene is null)
        {
            GD.PushWarning("RiftLevel has no BossScene, so the post-boss exit is left open.");
            return;
        }

        RiftRoom bossRoom = rooms[Layout!.BossIndex];
        if (bossRoom.BossSpawn is not Marker2D spawn)
        {
            GD.PushWarning($"Boss room '{bossRoom.RoomId}' has no BossSpawn marker, so the post-boss exit is left open.");
            return;
        }

        MiniBoss boss = BossScene.Instantiate<MiniBoss>();
        boss.Name = "MiniBoss";
        boss.Position = FindClearBossSpot(boss, bossRoom, spawn.GlobalPosition, rooms);
        boss.Target = _player;
        boss.Defeated += OnBossDefeated;
        GetNode<Node2D>("Spawns").AddChild(boss);
        Boss = boss;

        if (ExitAfterBoss != null)
        {
            ExitAfterBoss.Locked = true;
        }
    }

    /// <summary>
    /// Returns <paramref name="preferred"/> if the boss's body (plus a margin, with extra headroom)
    /// overlaps nothing solid, otherwise the nearest clear spot inside the boss room.
    /// </summary>
    private static Vector2 FindClearBossSpot(MiniBoss boss, RiftRoom bossRoom, Vector2 preferred, IReadOnlyList<RiftRoom> rooms)
    {
        Vector2 size = ((RectangleShape2D)boss.GetNode<CollisionShape2D>("Shape").Shape).Size;
        var blockers = new List<Box>();
        foreach (RiftRoom room in rooms)
        {
            blockers.AddRange(room.SolidBoxes());
        }

        // Grow the box by the margin on the sides and top, but keep its bottom on the floor.
        float width = size.X + (2 * BossSpawnMargin);
        float height = size.Y + BossSpawnMargin;
        float centreY = preferred.Y - (BossSpawnMargin / 2);
        float roomLeft = bossRoom.GlobalPosition.X;
        float minX = roomLeft + (width / 2);
        float maxX = roomLeft + bossRoom.Width - (width / 2);

        if (!SpawnClearance.TryFindClearX(preferred.X, centreY, width, height, minX, maxX, blockers, step: 8f, out float x))
        {
            GD.PushWarning($"No clear spot for the boss in '{bossRoom.RoomId}'. Using the marker as is.");
            return preferred;
        }

        if (!Mathf.IsEqualApprox(x, preferred.X))
        {
            GD.Print($"Boss spawn moved from x {preferred.X:0} to x {x:0} so it isn't stuck.");
        }

        return new Vector2(x, preferred.Y);
    }

    private void OnBossDefeated(MiniBoss boss)
    {
        Boss = null;
        ExitAfterBoss?.Unlock();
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

            RiftExit exit = ExitScene.Instantiate<RiftExit>();
            exit.Position = point.GlobalPosition;
            FinalExit = exit;
            if (!Layout.HasBoss)
            {
                exit.Name = "Exit";
                exitsParent.AddChild(exit);
                continue;
            }

            bool beforeBoss = i < bossIndex;
            exit.Name = beforeBoss ? "ExitBeforeBoss" : "ExitAfterBoss";
            exitsParent.AddChild(exit);

            if (beforeBoss)
            {
                ExitBeforeBoss = exit;
            }
            else
            {
                ExitAfterBoss = exit;
            }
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

    // The same ruins block the room floors use, so the end walls match the rooms.
    private static readonly Texture2D WallTexture = GD.Load<Texture2D>("res://Assets/SuperGrottoEscape/Environment/ruins-block-2x.png");

    private static void AddWall(Node2D parent, string name, float x)
    {
        var wall = new StaticBody2D { Name = name, Position = new Vector2(x, RiftRoom.GroundY - (WallHeight / 2) + 64) };
        wall.AddChild(new CollisionShape2D { Shape = new RectangleShape2D { Size = new Vector2(WallThickness, WallHeight) } });
        wall.AddChild(new TextureRect
        {
            OffsetLeft = -WallThickness / 2,
            OffsetTop = -WallHeight / 2,
            OffsetRight = WallThickness / 2,
            OffsetBottom = WallHeight / 2,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Texture = WallTexture,
            TextureRepeat = CanvasItem.TextureRepeatEnum.Enabled,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Tile,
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
