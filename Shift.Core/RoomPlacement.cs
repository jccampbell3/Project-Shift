namespace Shift.Core;

/// <summary>Where one room of a rift sits in the level.</summary>
/// <param name="Index">The room's position in the layout, counting from 0 at the start room.</param>
/// <param name="Room">The room chunk placed here.</param>
/// <param name="X">The left edge of the room in the level.</param>
/// <param name="Width">How wide the room is.</param>
public readonly record struct RoomPlacement(int Index, RoomDefinition Room, int X, int Width)
{
    /// <summary>The right edge of the room, which is also the left edge of the next room.</summary>
    public int Right => X + Width;
}

/// <summary>
/// Lines up the rooms of a <see cref="RiftLayout"/> from left to right so each room starts exactly
/// where the one before it ends. That means there are never gaps or overlaps between rooms.
/// </summary>
/// <remarks>
/// Rooms only move sideways. Every room uses the same height levels, so a room that exits at
/// height 1 lines up with a room entered at height 1 without moving either one up or down.
/// Widths are plain numbers (Godot uses pixels), so Core does not need to know about scenes.
/// </remarks>
public static class RoomPlacer
{
    /// <summary>
    /// Places every room in the layout. The first room's left edge is at <paramref name="startX"/>.
    /// Fails if <paramref name="widthOf"/> gives a width of 0 or less for any room.
    /// </summary>
    /// <param name="layout">The rooms to place.</param>
    /// <param name="widthOf">Returns how wide a room is.</param>
    /// <param name="startX">Where the start room's left edge goes.</param>
    public static IReadOnlyList<RoomPlacement> Place(RiftLayout layout, Func<RoomDefinition, int> widthOf, int startX = 0)
    {
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(widthOf);

        var placements = new List<RoomPlacement>(layout.Rooms.Count);
        int x = startX;
        for (int i = 0; i < layout.Rooms.Count; i++)
        {
            RoomDefinition room = layout.Rooms[i];
            int width = widthOf(room);
            if (width <= 0)
            {
                throw new ArgumentException($"Room '{room.Id}' has a width of {width}. Widths must be above 0.", nameof(widthOf));
            }

            placements.Add(new RoomPlacement(i, room, x, width));
            x += width;
        }

        return placements;
    }

    /// <summary>The width of the whole rift, from the start room's left edge to the last room's right edge.</summary>
    public static int TotalWidth(IReadOnlyList<RoomPlacement> placements)
    {
        ArgumentNullException.ThrowIfNull(placements);
        return placements.Count == 0 ? 0 : placements[^1].Right - placements[0].X;
    }
}
