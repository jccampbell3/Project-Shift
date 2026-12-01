using System.Collections.Generic;
using Godot;
using Shift.Core;

/// <summary>
/// Keeps the player from being placed inside solid ground. When the game puts the player somewhere (arriving
/// from a rift or a gate, respawning), it checks the player's body against every solid rectangle in the scene
/// and, if it overlaps one, slides sideways to the nearest clear spot using <see cref="SpawnClearance"/>.
/// One-way platforms don't count, since the player can stand inside them and drop or jump out.
/// </summary>
public static class SafeSpot
{
    /// <summary>How far left or right to look for a clear spot, in pixels.</summary>
    public const float SearchDistance = 600f;

    /// <summary>How far each try moves, in pixels.</summary>
    public const float Step = 8f;

    // Physics layer 1 is the world.
    private const uint WorldLayer = 1;

    /// <summary>
    /// Returns <paramref name="preferred"/> if a body of <paramref name="bodySize"/> centred there overlaps nothing
    /// solid under <paramref name="root"/>, otherwise the nearest clear spot at the same height. If nowhere nearby
    /// is clear, it returns <paramref name="preferred"/> and logs a warning.
    /// </summary>
    public static Vector2 Find(Node root, Vector2 preferred, Vector2 bodySize)
    {
        List<Box> blockers = SolidBoxes(root);
        if (SpawnClearance.IsClear(Box.Centered(preferred.X, preferred.Y, bodySize.X, bodySize.Y), blockers))
        {
            return preferred;
        }

        if (SpawnClearance.TryFindClearX(preferred.X, preferred.Y, bodySize.X, bodySize.Y,
                preferred.X - SearchDistance, preferred.X + SearchDistance, blockers, Step, out float x))
        {
            GD.Print($"Spawn at {preferred} was inside solid ground; moved to ({x}, {preferred.Y}).");
            return new Vector2(x, preferred.Y);
        }

        GD.PushWarning($"No clear spot near {preferred}. Using it as is.");
        return preferred;
    }

    /// <summary>Every solid (not one-way, not disabled) rectangle on the world layer under <paramref name="root"/>.</summary>
    public static List<Box> SolidBoxes(Node root)
    {
        var boxes = new List<Box>();
        Collect(root, boxes);
        return boxes;
    }

    private static void Collect(Node node, List<Box> boxes)
    {
        if (node is CollisionShape2D { Disabled: false, OneWayCollision: false, Shape: RectangleShape2D rect } shape
            && shape.GetParent() is StaticBody2D body
            && (body.CollisionLayer & WorldLayer) != 0)
        {
            Vector2 size = (rect.Size * shape.GlobalScale).Abs();
            Vector2 centre = shape.GlobalPosition;
            boxes.Add(Box.Centered(centre.X, centre.Y, size.X, size.Y));
        }

        foreach (Node child in node.GetChildren())
        {
            Collect(child, boxes);
        }
    }
}
