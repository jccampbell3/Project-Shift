using System.Collections.Generic;
using Godot;
using Shift.Core.World;

/// <summary>
/// One overworld area (Whisperwood, the Echo Caves, the Magma Heart and so on), built when it loads from its text map
/// in <see cref="WorldAtlas"/>. Every area uses this one scene: it reads which area to build from
/// <see cref="AreaManager"/>, then makes the ground, platforms, climbable walls, lava, resources, enemies, rifts and
/// gates, and places the player at the gate they came through (or beside the rift they left, or at the spawn).
/// </summary>
/// <remarks>
/// Solid cells are merged into a few big rectangles (see <see cref="AreaMap.MergeRects"/>), so even a large map only
/// needs a few hundred collision shapes. The look comes from the biome: the same ruins block tinted green, grey or
/// red, with grass, moss or glowing crust along every open top.
/// </remarks>
public partial class OverworldArea : Node2D
{
    private const int Tile = AreaMap.TileSize;

    // Each entity symbol in the map and the scene it becomes. Enemy symbols depend on the biome.
    private static readonly Dictionary<char, string> ResourceScenes = new()
    {
        ['o'] = "res://OreNode.tscn",
        ['i'] = "res://World/IronOreNode.tscn",
        ['x'] = "res://World/ObsidianNode.tscn",
        ['p'] = "res://PlantNode.tscn",
        ['t'] = "res://TreeNode.tscn",
        ['c'] = "res://World/GlowcapNode.tscn",
        ['f'] = "res://World/EmberBloomNode.tscn",
    };

    private static readonly Dictionary<Biome, (string Common, string Tough)> EnemyScenes = new()
    {
        [Biome.Forest] = ("res://Enemy.tscn", "res://World/Enemies/ThornSlime.tscn"),
        [Biome.Caves] = ("res://World/Enemies/CaveSlime.tscn", "res://World/Enemies/ShadeImp.tscn"),
        [Biome.LavaDeep] = ("res://World/Enemies/FireSlime.tscn", "res://World/Enemies/LavaImp.tscn"),
    };

    private static readonly Texture2D BlockTexture =
        GD.Load<Texture2D>("res://Assets/SuperGrottoEscape/Environment/ruins-block-2x.png");

    private static readonly Shader TintShader = GD.Load<Shader>("res://World/BiomeTint.gdshader");

    private Player _player = null!;
    private Vector2 _spawn;

    /// <summary>
    /// Builds this area instead of the one <see cref="AreaManager"/> says, for running the scene on its own.
    /// Leave empty in the game.
    /// </summary>
    [Export] public string AreaIdOverride { get; set; } = "";

    /// <summary>The map this area was built from.</summary>
    public AreaMap Map { get; private set; } = null!;

    /// <summary>The look for each biome.</summary>
    public static BiomeLook LookOf(Biome biome) => biome switch
    {
        Biome.Forest => new BiomeLook(
            Sky: new Color(0.13f, 0.22f, 0.26f), Ground: new Color(0.62f, 0.47f, 0.32f), Top: new Color(0.3f, 0.7f, 0.25f),
            Platform: new Color(0.5f, 0.34f, 0.2f), ClimbBack: new Color(0.08f, 0.16f, 0.07f, 0.6f), ClimbLine: new Color(0.35f, 0.75f, 0.3f),
            Rungs: false, Gate: new Color(0.7f, 1f, 0.6f, 0.3f)),
        Biome.Caves => new BiomeLook(
            Sky: new Color(0.05f, 0.06f, 0.1f), Ground: new Color(0.45f, 0.52f, 0.7f), Top: new Color(0.3f, 0.55f, 0.6f),
            Platform: new Color(0.45f, 0.4f, 0.35f), ClimbBack: new Color(0.05f, 0.05f, 0.08f, 0.6f), ClimbLine: new Color(0.7f, 0.55f, 0.35f),
            Rungs: true, Gate: new Color(0.6f, 0.85f, 1f, 0.3f)),
        _ => new BiomeLook(
            Sky: new Color(0.13f, 0.03f, 0.03f), Ground: new Color(0.62f, 0.26f, 0.2f), Top: new Color(1f, 0.45f, 0.1f),
            Platform: new Color(0.3f, 0.24f, 0.24f), ClimbBack: new Color(0.1f, 0.03f, 0.03f, 0.6f), ClimbLine: new Color(0.65f, 0.65f, 0.7f),
            Rungs: true, Gate: new Color(1f, 0.7f, 0.4f, 0.3f)),
    };

    public override void _Ready()
    {
        AreaManager areas = AreaManager.Instance;
        if (!string.IsNullOrEmpty(AreaIdOverride) && areas.Loader.CurrentArea.Id != AreaIdOverride)
        {
            areas.Loader.ChangeArea(AreaIdOverride);
        }

        Map = WorldAtlas.Default.Get(areas.Loader.CurrentArea.Id);
        Name = Map.Id;
        _player = GetNode<Player>("Player");

        BiomeLook look = LookOf(Map.Biome);
        BuildBackground(look);
        BuildTerrain(look);
        BuildClimbZones(look);
        BuildLava();
        BuildEntities();
        BuildGates(look);
        BuildKillZone();

        var (sx, sy) = AreaMap.FeetOf(Map.Spawn);
        _spawn = new Vector2(sx, sy - 24);
        Vector2 arrival = ArrivalSpot();
        PlacePlayer(arrival);

        // Arriving halfway up a climbable shaft: hold on instead of dropping straight down it.
        int cellX = (int)(arrival.X / Tile);
        int feetY = (int)((arrival.Y + 23) / Tile);
        if (Map.TileAt(cellX, feetY) == TileKind.Climb || Map.TileAt(cellX, feetY - 1) == TileKind.Climb)
        {
            _player.GrabWallOnArrival();
        }
        LimitCamera();

        _player.GetNodeOrNull<Hud>("HUD")?.ShowBanner(Map.Name, BiomeName(Map.Biome));
        GD.Print($"Entered {Map.Name} ({Map.Id}, {Map.Width}x{Map.Height} cells).");

        // Arriving in an area is a safe point, like the hub, so save.
        GameState.Instance.Save();
    }

    /// <summary>Moves the player back to the area's spawn, for example after falling out of the map.</summary>
    public void RespawnPlayer() => PlacePlayer(_spawn);

    /// <summary>Where the player should appear: beside the rift they left, at the gate they came through, or the spawn.</summary>
    private Vector2 ArrivalSpot()
    {
        SceneTransition travel = SceneTransition.Instance;
        if (travel.Travel.TryTakePendingSpawn(Map.Id, out Shift.Core.ReturnPoint back))
        {
            return new Vector2(back.X, back.Y);
        }

        if (travel.Areas.TryTakeArrival(Map.Id, out string gateName))
        {
            if (Map.GetGate(gateName) is { } gate)
            {
                var (x, y) = AreaMap.FeetOf(gate.Arrival);
                return new Vector2(x, y - 24);
            }

            GD.PushWarning($"{Map.Id} has no gate '{gateName}'. Using the spawn.");
        }

        return _spawn;
    }

    private void PlacePlayer(Vector2 position)
    {
        // Never start inside solid ground: slide to the nearest clear spot (see SafeSpot).
        _player.GlobalPosition = SafeSpot.Find(this, position, _player.BodySize);
        _player.Velocity = Vector2.Zero;
        _player.GetNode<Camera2D>("Camera2D").ResetSmoothing();
    }

    private void LimitCamera()
    {
        Camera2D camera = _player.GetNode<Camera2D>("Camera2D");
        camera.LimitLeft = 0;
        camera.LimitTop = 0;
        camera.LimitRight = Map.Width * Tile;
        camera.LimitBottom = Map.Height * Tile;
    }

    private void BuildBackground(BiomeLook look)
    {
        var layer = new CanvasLayer { Name = "Background", Layer = -1 };
        var colour = new ColorRect { Color = look.Sky, MouseFilter = Control.MouseFilterEnum.Ignore };
        colour.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        layer.AddChild(colour);
        AddChild(layer);
    }

    private void BuildTerrain(BiomeLook look)
    {
        var terrain = new StaticBody2D { Name = "Terrain", CollisionLayer = 1, CollisionMask = 0 };
        var groundMaterial = new ShaderMaterial { Shader = TintShader };
        groundMaterial.SetShaderParameter("tint", look.Ground);
        var visuals = new Node2D { Name = "TerrainArt", ZIndex = -2 };
        AddChild(visuals);
        AddChild(terrain);

        foreach (CellRect rect in Map.MergeRects(TileKind.Solid))
        {
            Rect2 px = ToPixels(rect);
            terrain.AddChild(new CollisionShape2D
            {
                Position = px.GetCenter(),
                Shape = new RectangleShape2D { Size = px.Size },
            });
            visuals.AddChild(new TextureRect
            {
                Position = px.Position,
                Size = px.Size,
                Texture = BlockTexture,
                TextureRepeat = TextureRepeatEnum.Enabled,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.Tile,
                Material = groundMaterial,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            });
        }

        // Grass, moss or glowing crust along every open top.
        foreach (CellRect run in Map.SurfaceRuns())
        {
            Rect2 px = ToPixels(run);
            visuals.AddChild(new ColorRect
            {
                Position = px.Position,
                Size = new Vector2(px.Size.X, 6),
                Color = look.Top,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            });
        }

        // One-way platforms: thin planks the player can jump up through.
        var platforms = new StaticBody2D { Name = "Platforms", CollisionLayer = 1, CollisionMask = 0 };
        AddChild(platforms);
        foreach (CellRect rect in Map.MergeRects(TileKind.OneWay))
        {
            for (int row = 0; row < rect.Height; row++)
            {
                var plank = new Rect2(rect.X * Tile, (rect.Y + row) * Tile, rect.Width * Tile, 12);
                platforms.AddChild(new CollisionShape2D
                {
                    Position = plank.GetCenter(),
                    Shape = new RectangleShape2D { Size = plank.Size },
                    OneWayCollision = true,
                });
                visuals.AddChild(new ColorRect { Position = plank.Position, Size = plank.Size, Color = look.Platform, MouseFilter = Control.MouseFilterEnum.Ignore });
                visuals.AddChild(new ColorRect
                {
                    Position = plank.Position + new Vector2(0, plank.Size.Y - 3),
                    Size = new Vector2(plank.Size.X, 3),
                    Color = look.Platform.Darkened(0.4f),
                    MouseFilter = Control.MouseFilterEnum.Ignore,
                });
            }
        }
    }

    private void BuildClimbZones(BiomeLook look)
    {
        var parent = new Node2D { Name = "ClimbZones" };
        AddChild(parent);
        foreach (CellRect rect in MergeVertical(TileKind.Climb))
        {
            Rect2 px = ToPixels(rect);
            parent.AddChild(new ClimbZone
            {
                Position = px.Position,
                Size = px.Size,
                BackColor = look.ClimbBack,
                LineColor = look.ClimbLine,
                Rungs = look.Rungs,
            });
        }
    }

    private void BuildLava()
    {
        var parent = new Node2D { Name = "Lava" };
        AddChild(parent);
        foreach (CellRect rect in Map.MergeRects(TileKind.Lava))
        {
            Rect2 px = ToPixels(rect);
            parent.AddChild(new LavaZone { Position = px.Position, Size = px.Size });
        }
    }

    private void BuildEntities()
    {
        var resources = new Node2D { Name = "ResourceNodes" };
        var enemies = new Node2D { Name = "Enemies" };
        var rifts = new Node2D { Name = "Rifts" };
        AddChild(resources);
        AddChild(enemies);
        AddChild(rifts);

        (string common, string tough) = EnemyScenes[Map.Biome];
        int count = 0;
        foreach (MapEntity entity in Map.Entities)
        {
            var (fx, fy) = AreaMap.FeetOf(entity.Cell);
            var feet = new Vector2(fx, fy);
            string name = $"{entity.Symbol}_{count++}";

            if (ResourceScenes.TryGetValue(entity.Symbol, out string? path))
            {
                Node2D node = Load(path).Instantiate<Node2D>();
                node.Name = name;
                node.Position = feet;
                resources.AddChild(node);
            }
            else if (entity.Symbol is 'e' or 'E')
            {
                Node2D enemy = Load(entity.Symbol == 'e' ? common : tough).Instantiate<Node2D>();
                enemy.Name = name;
                enemy.Position = feet + new Vector2(0, -16);
                if (enemy is Enemy walker)
                {
                    walker.StartDirection = count % 2 == 0 ? 1 : -1;
                }

                enemies.AddChild(enemy);
            }
            else if (entity.Symbol == 'R')
            {
                Rift rift = Load("res://Rift.tscn").Instantiate<Rift>();
                rift.Name = name;
                rift.Position = feet;
                rift.RiftId = Map.RiftId!;
                rift.ReturnOffset = new Vector2(ClearCellsTo(entity.Cell, -1) >= 3 ? -96 : 96, -30);
                rifts.AddChild(rift);
            }
        }
    }

    private void BuildGates(BiomeLook look)
    {
        var parent = new Node2D { Name = "Gates" };
        AddChild(parent);
        foreach (MapGate gate in Map.Gates)
        {
            Rect2 px = ToPixels(gate.Bounds);
            var node = new AreaGate
            {
                Name = $"Gate_{gate.Name}",
                GateName = gate.Name,
                TargetArea = gate.TargetArea,
                TargetGate = gate.TargetGate,
                Size = px.Size,
                Position = new Vector2(px.GetCenter().X, px.End.Y),
                GlowColor = look.Gate,
            };
            parent.AddChild(node);
        }
    }

    private void BuildKillZone()
    {
        // The maps are closed in by solid edges, so this only catches a bug; it puts the player back at the spawn.
        var zone = new Area2D { Name = "KillZone", CollisionLayer = 0, CollisionMask = 2 };
        zone.Position = new Vector2(Map.Width * Tile / 2f, (Map.Height * Tile) + 300);
        zone.AddChild(new CollisionShape2D { Shape = new RectangleShape2D { Size = new Vector2((Map.Width * Tile) + 4000, 200) } });
        zone.BodyEntered += body =>
        {
            if (body == _player)
            {
                CallDeferred(MethodName.RespawnPlayer);
            }
        };
        AddChild(zone);
    }

    /// <summary>Merges climbable cells into tall columns first, since climb walls are mostly vertical.</summary>
    private List<CellRect> MergeVertical(TileKind kind)
    {
        var rects = new List<CellRect>();
        var used = new bool[Map.Width, Map.Height];
        for (int x = 0; x < Map.Width; x++)
        {
            for (int y = 0; y < Map.Height; y++)
            {
                if (used[x, y] || Map.TileAt(x, y) != kind)
                {
                    continue;
                }

                int bottom = y;
                while (bottom < Map.Height && Map.TileAt(x, bottom) == kind)
                {
                    used[x, bottom] = true;
                    bottom++;
                }

                rects.Add(new CellRect(x, y, 1, bottom - y));
            }
        }

        return rects;
    }

    /// <summary>How many open cells there are beside <paramref name="cell"/> in direction <paramref name="dir"/>, up to 4.</summary>
    private int ClearCellsTo(Cell cell, int dir)
    {
        int n = 0;
        while (n < 4 && Map.TileAt(cell.X + (dir * (n + 1)), cell.Y) != TileKind.Solid
               && Map.TileAt(cell.X + (dir * (n + 1)), cell.Y + 1) is TileKind.Solid or TileKind.OneWay)
        {
            n++;
        }

        return n;
    }

    private static Rect2 ToPixels(CellRect rect) =>
        new(rect.X * Tile, rect.Y * Tile, rect.Width * Tile, rect.Height * Tile);

    private static PackedScene Load(string path) => GD.Load<PackedScene>(path);

    private static string BiomeName(Biome biome) => biome switch
    {
        Biome.Forest => "The Forest",
        Biome.Caves => "The Caves",
        _ => "The Lava Deep",
    };
}

/// <summary>The colours an area uses for its biome.</summary>
public readonly record struct BiomeLook(
    Color Sky, Color Ground, Color Top, Color Platform, Color ClimbBack, Color ClimbLine, bool Rungs, Color Gate);
