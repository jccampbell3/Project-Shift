namespace Shift.Core;

/// <summary>
/// An axis-aligned rectangle in world units. In Godot 2D, +Y points down, so
/// <see cref="Top"/> is the smaller Y value.
/// </summary>
public readonly record struct Box(float Left, float Top, float Right, float Bottom)
{
    /// <summary>A box of the given size centred on (<paramref name="x"/>, <paramref name="y"/>).</summary>
    public static Box Centered(float x, float y, float width, float height) =>
        new(x - (width / 2f), y - (height / 2f), x + (width / 2f), y + (height / 2f));

    /// <summary>True when the two boxes share some area. Boxes that only touch edges don't overlap.</summary>
    public bool Overlaps(Box other) =>
        Left < other.Right && other.Left < Right && Top < other.Bottom && other.Top < Bottom;
}

/// <summary>
/// Finds a spot where a large body (like the mini-boss) can spawn without starting inside a
/// wall or under a platform it can't fit beneath. This class has no Godot references.
/// </summary>
public static class SpawnClearance
{
    /// <summary>
    /// Looks for an X position where a <paramref name="width"/> x <paramref name="height"/> body
    /// centred at Y = <paramref name="y"/> overlaps none of <paramref name="blockers"/>.
    /// It tries <paramref name="preferredX"/> first, then steps outward one <paramref name="step"/>
    /// at a time, right then left, staying between <paramref name="minX"/> and <paramref name="maxX"/>.
    /// </summary>
    /// <returns>True and the X to use, or false if nowhere in range is clear.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="blockers"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Thrown when the size or step isn't above 0, or <paramref name="maxX"/> is below <paramref name="minX"/>.
    /// </exception>
    public static bool TryFindClearX(
        float preferredX,
        float y,
        float width,
        float height,
        float minX,
        float maxX,
        IReadOnlyList<Box> blockers,
        float step,
        out float x)
    {
        ArgumentNullException.ThrowIfNull(blockers);
        if (!(width > 0f) || !(height > 0f))
        {
            throw new ArgumentOutOfRangeException(nameof(width), "Width and height must be greater than 0.");
        }

        if (!(step > 0f))
        {
            throw new ArgumentOutOfRangeException(nameof(step), step, "Step must be greater than 0.");
        }

        if (maxX < minX)
        {
            throw new ArgumentOutOfRangeException(nameof(maxX), maxX, "Max X cannot be less than min X.");
        }

        float start = Math.Clamp(preferredX, minX, maxX);
        int maxSteps = (int)Math.Ceiling((maxX - minX) / step) + 1;
        for (int i = 0; i <= maxSteps; i++)
        {
            foreach (float candidate in i == 0 ? new[] { start } : new[] { start + (i * step), start - (i * step) })
            {
                if (candidate < minX || candidate > maxX)
                {
                    continue;
                }

                if (IsClear(Box.Centered(candidate, y, width, height), blockers))
                {
                    x = candidate;
                    return true;
                }
            }
        }

        x = start;
        return false;
    }

    /// <summary>True when <paramref name="body"/> overlaps none of <paramref name="blockers"/>.</summary>
    public static bool IsClear(Box body, IReadOnlyList<Box> blockers)
    {
        ArgumentNullException.ThrowIfNull(blockers);
        foreach (Box blocker in blockers)
        {
            if (body.Overlaps(blocker))
            {
                return false;
            }
        }

        return true;
    }
}
