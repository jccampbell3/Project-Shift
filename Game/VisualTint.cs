using Godot;

/// <summary>
/// Colours a visual node the right way for its type. A placeholder <see cref="ColorRect"/> is
/// recoloured through its <c>Color</c>; a sprite keeps its art and is tinted through <c>Modulate</c>
/// (white = the art as drawn). Scripts use this so hit flashes and state tints work whether an
/// object has real art or still uses a coloured box.
/// </summary>
public static class VisualTint
{
    // Modulate above 1 brightens a sprite, which reads as a white flash on pixel art.
    private static readonly Color SpriteFlash = new(2.2f, 2.2f, 2.2f);

    /// <summary>The current colour (box) or tint (sprite).</summary>
    public static Color Get(CanvasItem visual) => visual is ColorRect rect ? rect.Color : visual.Modulate;

    /// <summary>Sets the colour (box) or tint (sprite).</summary>
    public static void Set(CanvasItem visual, Color color)
    {
        if (visual is ColorRect rect)
        {
            rect.Color = color;
        }
        else
        {
            visual.Modulate = color;
        }
    }

    /// <summary>The property a tween should animate to fade the colour or tint.</summary>
    public static string Property(CanvasItem visual) => visual is ColorRect ? "color" : "modulate";

    /// <summary>The colour for a short "got hit" flash.</summary>
    public static Color Flash(CanvasItem visual) => visual is ColorRect ? Colors.White : SpriteFlash;

    /// <summary>Starts a flash and fades back to <paramref name="back"/> over <paramref name="seconds"/>.</summary>
    public static Tween FlashThenFade(Node owner, CanvasItem visual, Color back, double seconds)
    {
        Set(visual, Flash(visual));
        Tween tween = owner.CreateTween();
        tween.TweenProperty(visual, Property(visual), back, seconds);
        return tween;
    }
}
