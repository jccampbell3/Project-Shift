using System.Collections.Generic;
using Godot;
using Shift.Core;

/// <summary>
/// One room chunk scene that a rift is built from. The room's left edge is at x = 0 and it is
/// <see cref="Width"/> pixels wide, so rooms can be lined up end to end by <see cref="RoomPlacer"/>.
/// </summary>
/// <remarks>
/// Every room uses the same floor heights: height 0 has its floor top at <see cref="GroundY"/>, and
/// each height level is <see cref="HeightStep"/> pixels higher. That way a room that exits at height 1
/// always lines up with a room entered at height 1.
/// Spawn points are the <see cref="Marker2D"/> children of the "EnemySpawns" and "ResourceSpawns" nodes.
/// </remarks>
public partial class RiftRoom : Node2D
{
    /// <summary>The y position of the floor top at height 0.</summary>
    public const float GroundY = 100f;

    /// <summary>How many pixels higher each height level is. The player can jump about 84 px, so one step is easy to climb.</summary>
    public const float HeightStep = 64f;

    /// <summary>The room's unique key, such as "middle_flat".</summary>
    [Export] public string RoomId { get; set; } = "";

    /// <summary>The height of the opening on the left side.</summary>
    [Export] public int EntryHeight { get; set; }

    /// <summary>The height of the opening on the right side.</summary>
    [Export] public int ExitHeight { get; set; }

    /// <summary>How wide the room is in pixels.</summary>
    [Export] public int Width { get; set; } = 1200;

    /// <summary>Where the room may be placed, using the names in <see cref="RoomTags"/>.</summary>
    [Export] public string[] Tags { get; set; } = System.Array.Empty<string>();

    /// <summary>The y position of the floor top at a height level.</summary>
    public static float FloorY(int height) => GroundY - (height * HeightStep);

    /// <summary>Makes the Core description of this room, used by <see cref="RiftGenerator"/>.</summary>
    public RoomDefinition ToDefinition() => new(RoomId, EntryHeight, ExitHeight, Tags);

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
