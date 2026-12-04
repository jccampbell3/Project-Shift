using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Shift.Core;

/// <summary>
/// A rift level built when it loads. It picks a seed, asks <see cref="BranchingRiftGenerator"/> for a grid layout
/// (a main path that can turn up and down, plus side branches), places each room scene in its grid cell, seals the
/// doors each room doesn't use, then fills the rooms' spawn markers with enemies and ore using <see cref="SpawnFiller"/>.
/// The same seed always builds the same rift.
/// </summary>
/// <remarks>
/// The rooms come from <see cref="RoomScenes"/>; each one is a <see cref="RiftRoom"/> scene. Each room walls off its
/// own unused doors, rows are joined by climbable shafts, and pits and a kill zone under everything send a falling
/// player back to the start. Rift exits are placed in the exit rooms before and after the boss.
/// The mini-boss appears in the boss room. The exit before it is always open, so the player can
/// leave with their loot without a fight; the exit after it stays locked until the boss is defeated.
/// A special rift turns <see cref="IncludeBoss"/> off: it has no boss, one exit, and a reward shrine
/// at its last room's RewardPoint. That exit stays locked until the player claims a power-up.
/// </remarks>
public partial class RiftLevel : Node2D
{
    /// <summary>The content ID for the basic enemy in spawn tables.</summary>
    public const string BasicEnemyId = RiftEnemies.Basic;

    /// <summary>The content ID for the ranged Spitter in spawn tables.</summary>
    public const string SpitterId = RiftEnemies.Spitter;

    /// <summary>The content ID for a copper ore node in spawn tables.</summary>
    public const string CopperOreId = "copper_ore";

    // Extra space kept around the boss when checking its spawn spot, in pixels.
    private const float BossSpawnMargin = 16f;

    // How far below the lowest row the kill zone sits, in pixels.
    private const float KillZoneDrop = 400f;

    private Player _player = null!;
    private Vector2 _spawnPosition;

    /// <summary>Every room chunk this rift can use.</summary>
    [Export] public PackedScene[] RoomScenes { get; set; } = System.Array.Empty<PackedScene>();

    /// <summary>The enemy placed at filled enemy markers.</summary>
    [Export] public PackedScene? EnemyScene { get; set; }

    /// <summary>The ranged Spitter. Leave empty for a rift without Spitters.</summary>
    [Export] public PackedScene? SpitterScene { get; set; }

    /// <summary>One enemy in this many is a Spitter (0 = none).</summary>
    [Export(PropertyHint.Range, "0,10,1")] public int SpitterOneIn { get; set; } = RiftEnemies.DefaultSpitterOneIn;

    /// <summary>The flying Bat, placed above enemy markers in a separate air pass. Leave empty for no Bats.</summary>
    [Export] public PackedScene? BatScene { get; set; }

    /// <summary>
    /// The chance an enemy marker also gets a Bat above it, as a multiple of <see cref="EnemyFillChance"/>.
    /// 1 means about as many Bats as ground enemies, on top of them; 0 means no Bats.
    /// </summary>
    [Export(PropertyHint.Range, "0,2,0.05")] public double AirFillScale { get; set; } = 1.0;

    /// <summary>The Bats placed by the air pass, once it has run (one physics frame after the rift loads).</summary>
    public IReadOnlyList<Bat> Bats => _bats;

    private readonly List<Bat> _bats = new();

    /// <summary>The chance (0 to 1) that a spawned enemy (ground, air or ambush) is an elite.</summary>
    [Export(PropertyHint.Range, "0,1,0.01")] public double EliteChance { get; set; } = EliteRoll.DefaultChance;

    /// <summary>The elite enemies spawned so far in this rift.</summary>
    public IReadOnlyList<Enemy> Elites => _elites;

    /// <summary>How many enemies have been spawned so far (ground, air and ambush), elite or not.</summary>
    public int EnemiesSpawned { get; private set; }

    private readonly List<Enemy> _elites = new();
    private int _eliteSeed;

    // Spawn numbers for the elite roll. Each kind of spawn has its own range so they never share a roll.
    private const int AirEliteIndex = 100_000;
    private const int AmbushEliteIndex = 200_000;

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
    [Export] public int MinMiddleRooms { get; set; } = BranchingRiftGenerator.DefaultMinMiddleRooms;

    /// <summary>The most middle rooms this rift can have.</summary>
    [Export] public int MaxMiddleRooms { get; set; } = BranchingRiftGenerator.DefaultMaxMiddleRooms;

    /// <summary>The fewest side branches (each ending in a dead end). 0 for a special rift.</summary>
    [Export] public int MinBranches { get; set; } = BranchingRiftGenerator.DefaultMinBranches;

    /// <summary>The most side branches.</summary>
    [Export] public int MaxBranches { get; set; } = BranchingRiftGenerator.DefaultMaxBranches;

    /// <summary>The chance (0 to 1) that each step of the main path turns up or down. 0 keeps the rift on one row.</summary>
    [Export(PropertyHint.Range, "0,1,0.05")] public float TurnChance { get; set; } = BranchingRiftGenerator.DefaultTurnChance;

    /// <summary>When true a new random seed is picked each visit. Turn off to replay <see cref="Seed"/>.</summary>
    [Export] public bool RandomSeed { get; set; } = true;

    /// <summary>The seed used when <see cref="RandomSeed"/> is off. After loading it holds the seed that was used.</summary>
    [Export] public int Seed { get; set; }

    /// <summary>The chance (0 to 1) that an enemy marker gets an enemy.</summary>
    [Export(PropertyHint.Range, "0,1,0.05")] public double EnemyFillChance { get; set; } = 0.6;

    /// <summary>The chance (0 to 1) that a resource marker gets an ore node.</summary>
    [Export(PropertyHint.Range, "0,1,0.05")] public double ResourceFillChance { get; set; } = 0.5;

    /// <summary>The rooms that were placed, in the same order as <see cref="GridRiftLayout.Rooms"/> (main path first).</summary>
    public IReadOnlyList<RiftRoom> PlacedRooms { get; private set; } = System.Array.Empty<RiftRoom>();

    /// <summary>The grid layout that was generated.</summary>
    public GridRiftLayout? Layout { get; private set; }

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
        _eliteSeed = seed;
        // Read each room scene's settings once, keyed by room ID.
        var scenesById = new Dictionary<string, PackedScene>();
        var definitions = new List<RoomDefinition>();
        foreach (PackedScene scene in RoomScenes)
        {
            RiftRoom sample = scene.Instantiate<RiftRoom>();
            RoomDefinition definition = sample.ToDefinition();
            scenesById[definition.Id] = scene;
            definitions.Add(definition);
            sample.Free();
        }

        var generator = new BranchingRiftGenerator(definitions, MinMiddleRooms, MaxMiddleRooms, IncludeBoss,
            MinBranches, MaxBranches, TurnChance);
        Layout = generator.Generate(seed);
        GD.Print($"Rift seed {seed}: {Layout}\n{Layout.ToMap()}");

        // Put each room in its grid cell, then seal the doors it doesn't use.
        Node2D roomsParent = GetNode<Node2D>("Rooms");
        var rooms = new List<RiftRoom>();
        for (int i = 0; i < Layout.Rooms.Count; i++)
        {
            GridRoom placed = Layout.Rooms[i];
            RiftRoom room = scenesById[placed.Room.Id].Instantiate<RiftRoom>();
            room.Name = $"{i:00}_{placed.Role}_{placed.Room.Id}";
            room.Position = RiftRoom.CellPosition(placed.Cell);
            roomsParent.AddChild(room);
            room.ApplyDoors(placed.OpenDoors);
            foreach (Area2D pit in room.Pits)
            {
                pit.BodyEntered += OnKillZoneBodyEntered;
            }

            rooms.Add(room);
        }

        PlacedRooms = rooms;
        _spawnPosition = rooms[0].PlayerSpawn?.GlobalPosition ?? new Vector2(150, RiftRoom.GroundY - 30);
        PlaceKillZone(Layout);
        AddExits(rooms);
        if (IncludeBoss)
        {
            AddBoss(rooms);
        }
        else
        {
            AddRewardShrine(rooms[Layout.FinalExitIndex]);
        }

        FillSpawns(seed, rooms);
        WireRoomFeatures(seed, rooms);
    }

    /// <summary>The ambushes in this rift, one per ambush room, in room order.</summary>
    public IReadOnlyList<AmbushTrigger> Ambushes => _ambushes;

    private readonly List<AmbushTrigger> _ambushes = new();

    /// <summary>
    /// Gives every treasure chest a seed made from the rift's seed and its room, so the same rift holds the same
    /// treasure, and arms each ambush room: the first time the player walks in, the rift's enemy appears at every
    /// AmbushSpawns marker.
    /// </summary>
    private void WireRoomFeatures(int seed, IReadOnlyList<RiftRoom> rooms)
    {
        for (int i = 0; i < rooms.Count; i++)
        {
            RiftRoom room = rooms[i];
            foreach (TreasureChestView chest in room.Chests)
            {
                chest.Seed = unchecked((seed * 31) + (i * 7919) + 17);
            }

            if (room.AmbushArea is not Area2D area || room.AmbushSpawns.Count == 0)
            {
                continue;
            }

            var ambush = new AmbushTrigger();
            _ambushes.Add(ambush);
            area.BodyEntered += body =>
            {
                if (body == _player && ambush.TryTrigger())
                {
                    // Added after the physics step, since this runs inside it.
                    CallDeferred(MethodName.SpawnAmbush, room);
                }
            };
        }
    }

    private void SpawnAmbush(RiftRoom room)
    {
        if (EnemyScene is null)
        {
            return;
        }

        Node2D spawnsParent = GetNode<Node2D>("Spawns");
        int n = 0;
        int roomIndex = PlacedRooms.ToList().IndexOf(room);
        foreach (Marker2D marker in room.AmbushSpawns)
        {
            Node2D enemy = EnemyScene.Instantiate<Node2D>();
            RollElite(enemy, AmbushEliteIndex + (roomIndex * 100) + n);
            enemy.Name = $"ambush_{room.Name}_{n++}";
            enemy.Position = marker.GlobalPosition;
            spawnsParent.AddChild(enemy);
        }

        GD.Print($"Ambush in {room.RoomId}: {n} enemies.");
        _player.GetNodeOrNull<Hud>("HUD")?.ShowToast("Ambush!");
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

        // The story moves on: the Warden has new lines once a guardian falls.
        if (GameState.Instance.Story.MarkBossBeaten())
        {
            GD.Print("First rift guardian beaten. The Warden has something new to say.");
        }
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
            new SpawnTable(SpawnKind.Enemy, EnemyFillChance, RiftEnemies.ContentIds(SpitterScene is null ? 0 : SpitterOneIn)),
            new SpawnTable(SpawnKind.Resource, ResourceFillChance, CopperOreId),
        });

        Node2D spawnsParent = GetNode<Node2D>("Spawns");
        IReadOnlyList<SpawnResult> results = filler.Fill(seed, points);
        int groundIndex = 0;
        foreach (SpawnResult result in results)
        {
            PackedScene? scene = result.ContentId switch
            {
                BasicEnemyId => EnemyScene,
                SpitterId => SpitterScene,
                CopperOreId => OreScene,
                _ => null,
            };
            if (scene is null)
            {
                GD.PushWarning($"No scene for spawn content '{result.ContentId}'.");
                continue;
            }

            Node2D spawned = scene.Instantiate<Node2D>();
            if (result.Point.Kind == SpawnKind.Enemy)
            {
                RollElite(spawned, groundIndex++);
            }

            spawned.Name = $"{result.ContentId}_r{result.Point.RoomIndex}_{result.Point.PointIndex}";
            spawned.Position = markers[result.Point].GlobalPosition;
            spawnsParent.AddChild(spawned);
        }

        int enemies = results.Count(r => r.Point.Kind == SpawnKind.Enemy);
        GD.Print($"Rift spawns: {enemies} enemies, {results.Count - enemies} resources from {points.Count} markers.");

        var airMarkers = points.Where(p => p.Kind == SpawnKind.Enemy)
            .ToDictionary(p => p with { Kind = SpawnKind.Air }, p => markers[p]);
        FillAirSpawns(seed, airMarkers);

        void Add(SpawnPoint point, Marker2D marker)
        {
            points.Add(point);
            markers[point] = marker;
        }
    }

    /// <summary>
    /// The air pass: every enemy marker may also get a Bat above it, rolled with its own seed
    /// (<see cref="RiftEnemies.AirSeed"/>) so ground spawns never change. It waits one physics frame so the rooms'
    /// walls are in the physics world, then raycasts up from each marker and lifts the Bat with <see cref="BatSpawn.Lift"/>.
    /// </summary>
    private async void FillAirSpawns(int seed, Dictionary<SpawnPoint, Marker2D> airMarkers)
    {
        double chance = Math.Clamp(EnemyFillChance * AirFillScale, 0.0, 1.0);
        if (BatScene is null || chance <= 0.0 || airMarkers.Count == 0)
        {
            return;
        }

        var filler = new SpawnFiller(new[] { new SpawnTable(SpawnKind.Air, chance, RiftEnemies.Bat) });
        IReadOnlyList<SpawnResult> results = filler.Fill(RiftEnemies.AirSeed(seed), airMarkers.Keys);

        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        if (!IsInsideTree())
        {
            return;
        }

        PhysicsDirectSpaceState2D space = GetWorld2D().DirectSpaceState;
        Node2D spawnsParent = GetNode<Node2D>("Spawns");
        float reach = BatStats.DefaultHoverHeight + BatSpawn.DefaultHeadroom;
        int airIndex = 0;
        foreach (SpawnResult result in results)
        {
            Vector2 marker = airMarkers[result.Point].GlobalPosition;
            var query = PhysicsRayQueryParameters2D.Create(marker, marker - new Vector2(0, reach), 1);
            Godot.Collections.Dictionary hit = space.IntersectRay(query);
            float ceiling = hit.Count > 0 ? marker.Y - ((Vector2)hit["position"]).Y : float.PositiveInfinity;

            var bat = BatScene.Instantiate<Bat>();
            RollElite(bat, AirEliteIndex + airIndex++);
            bat.Name = $"{result.ContentId}_r{result.Point.RoomIndex}_{result.Point.PointIndex}";
            bat.Position = marker - new Vector2(0, BatSpawn.Lift(ceiling, BatStats.DefaultHoverHeight));
            spawnsParent.AddChild(bat);
            _bats.Add(bat);
        }

        GD.Print($"Rift air spawns: {results.Count} bats from {airMarkers.Count} markers. Elites so far: {_elites.Count} of {EnemiesSpawned}.");
    }

    /// <summary>
    /// Rolls whether a freshly made enemy is an elite (<see cref="EliteRoll"/>), from the rift seed and its spawn number,
    /// and makes it one before it enters the tree. Anything that is not an <see cref="Enemy"/> is left alone.
    /// </summary>
    private void RollElite(Node2D spawned, int spawnIndex)
    {
        if (spawned is not Enemy enemy)
        {
            return;
        }

        EnemiesSpawned++;
        if (EliteRoll.Roll(_eliteSeed, spawnIndex, EliteChance) is EliteModifiers elite)
        {
            enemy.Elite = elite;
            _elites.Add(enemy);
        }
    }

    /// <summary>
    /// Puts a rift exit at the ExitPoint of the exit room before the boss (always open) and of the final room
    /// (locked until the boss is beaten). A rift without a boss has only the final exit.
    /// </summary>
    private void AddExits(IReadOnlyList<RiftRoom> rooms)
    {
        if (ExitScene is null)
        {
            GD.PushWarning("RiftLevel has no ExitScene, so the rift has no way out.");
            return;
        }

        Node2D exitsParent = GetNode<Node2D>("Exits");
        FinalExit = AddExit(rooms[Layout!.FinalExitIndex], Layout.HasBoss ? "ExitAfterBoss" : "Exit");
        if (Layout.HasBoss)
        {
            ExitAfterBoss = FinalExit;
            ExitBeforeBoss = AddExit(rooms[Layout.ExitBeforeBossIndex], "ExitBeforeBoss");
        }

        RiftExit? AddExit(RiftRoom room, string name)
        {
            if (room.ExitPoint is not Marker2D point)
            {
                GD.PushWarning($"Exit room '{room.RoomId}' has no ExitPoint marker.");
                return null;
            }

            RiftExit exit = ExitScene.Instantiate<RiftExit>();
            exit.Name = name;
            exit.Position = point.GlobalPosition;
            exitsParent.AddChild(exit);
            return exit;
        }
    }

    /// <summary>Stretches the kill zone under the whole grid, below the lowest row.</summary>
    private void PlaceKillZone(GridRiftLayout layout)
    {
        var (minX, maxX, _, maxY) = layout.Bounds;
        float left = minX * RiftRoom.CellWidth;
        float right = (maxX + 1) * RiftRoom.CellWidth;
        Area2D killZone = GetNode<Area2D>("KillZone");
        killZone.Position = new Vector2((left + right) / 2, (maxY * RiftRoom.CellHeight) + RiftRoom.CellBottom + KillZoneDrop);
        killZone.GetNode<CollisionShape2D>("Shape").Shape = new RectangleShape2D
        {
            Size = new Vector2(right - left + 2000, 200),
        };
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
