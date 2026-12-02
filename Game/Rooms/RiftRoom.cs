using System.Collections.Generic;
using Godot;
using Shift.Core;

/// <summary>
/// One room chunk scene that a rift is built from. Rifts are laid out on a grid (<see cref="BranchingRiftGenerator"/>):
/// each room fills <see cref="WidthCells"/> cells of <see cref="CellWidth"/> x <see cref="CellHeight"/> pixels, with its
/// left edge at x = 0 and its cell running from <see cref="CellTop"/> down to <see cref="CellBottom"/>.
/// </summary>
/// <remarks>
/// Every room uses the same floor heights: height 0 has its floor top at <see cref="GroundY"/>, and each height level is
/// <see cref="HeightStep"/> pixels higher. Floors reach down to the cell bottom, so one room's floor is the ceiling of the
/// room below. Side doors are the left and right edges at <see cref="EntryHeight"/> and <see cref="ExitHeight"/>; up and
/// down doors are a shaft in the middle of the cell (<see cref="ShaftLeft"/> to <see cref="ShaftRight"/>). Rooms with a
/// down door leave a hole in their floor there, filled by a "DownPlug" body. <see cref="ApplyDoors"/> seals every door
/// that isn't used and adds the climbing vines for the ones that are.
/// Spawn points are the <see cref="Marker2D"/> children of the "EnemySpawns" and "ResourceSpawns" nodes.
/// </remarks>
public partial class RiftRoom : Node2D
{
    /// <summary>The y position of the floor top at height 0.</summary>
    public const float GroundY = 100f;

    /// <summary>How many pixels higher each height level is. The player can jump about 84 px, so one step is easy to climb.</summary>
    public const float HeightStep = 64f;

    /// <summary>The width of one grid cell, in pixels.</summary>
    public const float CellWidth = 1200f;

    /// <summary>The height of one grid cell, in pixels. Rows of rooms stack this far apart.</summary>
    public const float CellHeight = 768f;

    /// <summary>The bottom of a room's cell: the underside of its floor.</summary>
    public const float CellBottom = 164f;

    /// <summary>The top of a room's cell, which is the underside of the floor of the room above.</summary>
    public const float CellTop = CellBottom - CellHeight;

    /// <summary>The left edge of the shaft hole for up and down doors.</summary>
    public const float ShaftLeft = 552f;

    /// <summary>The right edge of the shaft hole for up and down doors.</summary>
    public const float ShaftRight = 648f;

    // The vine is a little narrower than the hole, and pokes this far above the floor of the room above,
    // so the player can climb clear of the hole and step off onto the floor beside it.
    private const float VineWidth = 64f;
    private const float VineOverhang = 56f;
    private const float PlugThickness = 32f;

    private static readonly Texture2D BlockTexture = GD.Load<Texture2D>("res://Assets/SuperGrottoEscape/Environment/ruins-block-2x.png");

    /// <summary>The room's unique key, such as "middle_flat".</summary>
    [Export] public string RoomId { get; set; } = "";

    /// <summary>The height of the opening on the left side.</summary>
    [Export] public int EntryHeight { get; set; }

    /// <summary>The height of the opening on the right side.</summary>
    [Export] public int ExitHeight { get; set; }

    /// <summary>How wide the room is in pixels: <see cref="WidthCells"/> times <see cref="CellWidth"/>.</summary>
    [Export] public int Width { get; set; } = 1200;

    /// <summary>Where the room may be placed, using the names in <see cref="RoomTags"/>.</summary>
    [Export] public string[] Tags { get; set; } = System.Array.Empty<string>();

    /// <summary>The doors the room can open, as <see cref="DoorSides"/> flags. Left and right by default.</summary>
    [Export(PropertyHint.Flags, "Left,Right,Up,Down")] public int Doors { get; set; } = (int)(DoorSides.Left | DoorSides.Right);

    /// <summary>How many grid cells wide the room is. Only the boss arena is wider than 1.</summary>
    [Export] public int WidthCells { get; set; } = 1;

    /// <summary>The floor height around the shaft, for rooms with up or down doors.</summary>
    [Export] public int ShaftHeight { get; set; }

    /// <summary>The doors <see cref="ApplyDoors"/> left open.</summary>
    public DoorSides OpenDoors { get; private set; }

    /// <summary>The y position of the floor top at a height level.</summary>
    public static float FloorY(int height) => GroundY - (height * HeightStep);

    /// <summary>Where a room in grid cell <paramref name="cell"/> goes.</summary>
    public static Vector2 CellPosition(GridCell cell) => new(cell.X * CellWidth, cell.Y * CellHeight);

    /// <summary>Makes the Core description of this room, used by <see cref="BranchingRiftGenerator"/>.</summary>
    public RoomDefinition ToDefinition() => new(RoomId, EntryHeight, ExitHeight, Tags)
    {
        Doors = (DoorSides)Doors,
        WidthCells = WidthCells,
    };

    /// <summary>The enemy spawn markers, in scene order.</summary>
    public IReadOnlyList<Marker2D> EnemySpawns => MarkersIn("EnemySpawns");

    /// <summary>The resource spawn markers, in scene order.</summary>
    public IReadOnlyList<Marker2D> ResourceSpawns => MarkersIn("ResourceSpawns");

    /// <summary>Where the player appears. Only start rooms have one.</summary>
    public Marker2D? PlayerSpawn => GetNodeOrNull<Marker2D>("PlayerSpawn");

    /// <summary>Where the rift exit goes. Only exit rooms have one.</summary>
    public Marker2D? ExitPoint => GetNodeOrNull<Marker2D>("ExitPoint");

    /// <summary>Where the mini-boss appears. Only boss rooms have one.</summary>
    public Marker2D? BossSpawn => GetNodeOrNull<Marker2D>("BossSpawn");

    /// <summary>Where a special rift's reward shrine stands, or null if the room has none.</summary>
    public Marker2D? RewardPoint => GetNodeOrNull<Marker2D>("RewardPoint");

    /// <summary>The treasure chests in the room (dead-end treasure rooms).</summary>
    public IReadOnlyList<TreasureChestView> Chests
    {
        get
        {
            var chests = new List<TreasureChestView>();
            foreach (Node node in FindChildren("*", nameof(Area2D), recursive: true, owned: false))
            {
                if (node is TreasureChestView chest)
                {
                    chests.Add(chest);
                }
            }

            return chests;
        }
    }

    /// <summary>The area that sets off this room's ambush when the player walks in, or null in a normal room.</summary>
    public Area2D? AmbushArea => GetNodeOrNull<Area2D>("Ambush");

    /// <summary>Where the ambush's enemies appear. Not used for the room's normal enemies.</summary>
    public IReadOnlyList<Marker2D> AmbushSpawns => MarkersIn("AmbushSpawns");

    /// <summary>The pits in the room: falling into one sends the player back to the rift's start.</summary>
    public IReadOnlyList<Area2D> Pits
    {
        get
        {
            var pits = new List<Area2D>();
            foreach (Node child in GetNodeOrNull("Pits")?.GetChildren() ?? new Godot.Collections.Array<Node>())
            {
                if (child is Area2D pit)
                {
                    pits.Add(pit);
                }
            }

            return pits;
        }
    }

    /// <summary>
    /// Opens the doors in <paramref name="open"/> and seals every other side: a wall on a closed left or right edge
    /// (from the top of the cell down to the floor), the floor plug kept over the shaft when the down door is closed,
    /// and climbing vines up and down the shaft for open up and down doors. Call once, after adding the room to the tree.
    /// </summary>
    public void ApplyDoors(DoorSides open)
    {
        OpenDoors = open;
        var parent = new Node2D { Name = "Doors" };
        AddChild(parent);

        if ((open & DoorSides.Left) == 0)
        {
            AddBlock(parent, "SealLeft", new Rect2(0, CellTop, PlugThickness, FloorY(EntryHeight) - CellTop));
        }

        if ((open & DoorSides.Right) == 0)
        {
            AddBlock(parent, "SealRight", new Rect2(Width - PlugThickness, CellTop, PlugThickness, FloorY(ExitHeight) - CellTop));
        }

        float shaftFloor = FloorY(ShaftHeight);
        float vineLeft = ((ShaftLeft + ShaftRight) / 2) - (VineWidth / 2);
        if ((open & DoorSides.Down) != 0)
        {
            // Open the hole and hang a vine from just above the floor down into the room below.
            if (GetNodeOrNull("World/DownPlug") is Node plug)
            {
                plug.GetParent().RemoveChild(plug);
                plug.QueueFree();
            }
            else
            {
                GD.PushWarning($"Room '{RoomId}' opens its down door but has no World/DownPlug to remove.");
            }

            AddVine(parent, "VineDown", new Rect2(vineLeft, shaftFloor - VineOverhang, VineWidth, CellBottom - (shaftFloor - VineOverhang)));
        }

        if ((open & DoorSides.Up) != 0)
        {
            // A vine from the floor up to the top of the cell, where the room above carries it on.
            AddVine(parent, "VineUp", new Rect2(vineLeft, CellTop, VineWidth, shaftFloor - CellTop));
        }
    }

    /// <summary>
    /// The world-space rectangles of every solid rectangle shape in the room (floors, walls and
    /// platforms, including one-way ones). Used to check a spawn spot is clear. The room must be
    /// in the scene tree. Rotation is ignored, since room pieces are never rotated.
    /// </summary>
    public List<Box> SolidBoxes()
    {
        var boxes = new List<Box>();
        foreach (Node node in FindChildren("*", nameof(StaticBody2D), recursive: true, owned: false))
        {
            if (node.IsQueuedForDeletion())
            {
                continue;
            }

            foreach (Node child in node.GetChildren())
            {
                if (child is CollisionShape2D { Disabled: false, Shape: RectangleShape2D rect } shape)
                {
                    Vector2 size = rect.Size * shape.GlobalScale.Abs();
                    Vector2 centre = shape.GlobalPosition;
                    boxes.Add(Box.Centered(centre.X, centre.Y, size.X, size.Y));
                }
            }
        }

        return boxes;
    }

    private static void AddBlock(Node parent, string name, Rect2 area)
    {
        var body = new StaticBody2D { Name = name, Position = area.GetCenter() };
        body.AddChild(new CollisionShape2D { Shape = new RectangleShape2D { Size = area.Size } });
        body.AddChild(new TextureRect
        {
            OffsetLeft = -area.Size.X / 2,
            OffsetTop = -area.Size.Y / 2,
            OffsetRight = area.Size.X / 2,
            OffsetBottom = area.Size.Y / 2,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Texture = BlockTexture,
            TextureRepeat = CanvasItem.TextureRepeatEnum.Enabled,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Tile,
        });
        parent.AddChild(body);
    }

    private static void AddVine(Node parent, string name, Rect2 area)
    {
        parent.AddChild(new ClimbZone
        {
            Name = name,
            Position = area.Position,
            Size = area.Size,
            BackColor = new Color(0.1f, 0.06f, 0.18f, 0.55f),
            LineColor = new Color(0.6f, 0.45f, 0.95f),
        });
    }

    private List<Marker2D> MarkersIn(string parentName)
    {
        var markers = new List<Marker2D>();
        Node? parent = GetNodeOrNull(parentName);
        if (parent is null)
        {
            return markers;
        }

        foreach (Node child in parent.GetChildren())
        {
            if (child is Marker2D marker)
            {
                markers.Add(marker);
            }
        }

        return markers;
    }
}
