using Godot;

/// <summary>
/// The game's own colour palette, taken from the art drawn in code so far (the Warden, the Bat, the menus, the
/// dialogue box and the intro): deep violet night, purple robes and wings, rift violet light, warm gold trim and
/// lantern light, and pale cyan eyes. Every custom drawing uses these, so the whole game reads as one style.
/// </summary>
public static class ArtPalette
{
    // Night and shadow.

    /// <summary>The darkest background (intro screen).</summary>
    public static readonly Color Night = new(0.04f, 0.03f, 0.08f);

    /// <summary>Menu and panel background.</summary>
    public static readonly Color Dusk = new(0.07f, 0.06f, 0.12f);

    /// <summary>The outline drawn around shapes, and shadowed faces.</summary>
    public static readonly Color Outline = new(0.06f, 0.05f, 0.09f);

    // Purples (robes, wings, fur).

    /// <summary>Darkest purple (robe folds, wing membranes).</summary>
    public static readonly Color PurpleDark = new(0.19f, 0.13f, 0.3f);

    /// <summary>Main purple (the Warden's robe).</summary>
    public static readonly Color Purple = new(0.28f, 0.2f, 0.42f);

    /// <summary>Wing purple (the Bat's wings).</summary>
    public static readonly Color PurpleWing = new(0.32f, 0.2f, 0.45f);

    /// <summary>Light purple (the Bat's body, highlights).</summary>
    public static readonly Color PurpleLight = new(0.45f, 0.3f, 0.6f);

    // Rift light.

    /// <summary>Rift glow (soft halos).</summary>
    public static readonly Color RiftGlow = new(0.5f, 0.25f, 0.85f);

    /// <summary>Rift violet (borders, cracks).</summary>
    public static readonly Color Rift = new(0.65f, 0.4f, 1f);

    /// <summary>The hot white core of rift light.</summary>
    public static readonly Color RiftCore = new(0.95f, 0.85f, 1f);

    // Gold and warm light.

    /// <summary>Bright gold (titles, the Bat's eye, special rifts).</summary>
    public static readonly Color Gold = new(1f, 0.85f, 0.4f);

    /// <summary>Muted gold trim (the Warden's hem, metal fittings).</summary>
    public static readonly Color Trim = new(0.75f, 0.6f, 0.3f);

    /// <summary>Lantern light (warm glows).</summary>
    public static readonly Color Lantern = new(1f, 0.75f, 0.35f);

    // Eyes and cold light.

    /// <summary>Pale cyan eyes (the Warden, the player's visor).</summary>
    public static readonly Color Eye = new(0.7f, 0.9f, 1f);

    /// <summary>Hostile eyes (enemies).</summary>
    public static readonly Color EnemyEye = new(1f, 0.35f, 0.3f);

    // Materials.

    /// <summary>Dark wood (staffs, posts, trunks).</summary>
    public static readonly Color Wood = new(0.45f, 0.3f, 0.15f);

    /// <summary>Light wood.</summary>
    public static readonly Color WoodLight = new(0.6f, 0.42f, 0.22f);

    /// <summary>Slate stone (rocks, walls), a cool purple-grey that sits with the palette.</summary>
    public static readonly Color Stone = new(0.3f, 0.28f, 0.38f);

    /// <summary>Lit stone edges.</summary>
    public static readonly Color StoneLight = new(0.44f, 0.41f, 0.54f);

    /// <summary>Stone in shadow.</summary>
    public static readonly Color StoneDark = new(0.18f, 0.16f, 0.24f);

    /// <summary>Leaves and moss, a cool green that sits with the purples.</summary>
    public static readonly Color Leaf = new(0.3f, 0.68f, 0.5f);

    /// <summary>Dark leaves.</summary>
    public static readonly Color LeafDark = new(0.16f, 0.4f, 0.34f);

    /// <summary>Copper ore.</summary>
    public static readonly Color Copper = new(0.88f, 0.52f, 0.3f);

    /// <summary>Crystal (shards and gems).</summary>
    public static readonly Color Crystal = new(0.55f, 0.95f, 1f);

    /// <summary>Hurt flash.</summary>
    public static readonly Color Hurt = new(1f, 0.35f, 0.35f);
}
