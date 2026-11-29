namespace Shift.Core;

/// <summary>
/// Works out the sword's angle during a swing aimed in any direction.
/// Angles are in radians and use Godot's 2D convention: 0 points right and,
/// because +Y points down, positive angles turn clockwise on screen.
/// The swing sweeps across the aim direction, always from the top side to the bottom side,
/// so aiming left mirrors a swing aimed right. This class has no Godot references.
/// </summary>
public static class MeleeArc
{
    /// <summary>Half of the default swing arc (65 degrees each side of the aim).</summary>
    public const float DefaultHalfArc = 65f * MathF.PI / 180f;

    /// <summary>
    /// Returns the sword angle at <paramref name="progress"/> (0 to 1) through a swing aimed at <paramref name="aim"/>.
    /// The swing eases out: it starts fast and slows near the end.
    /// </summary>
    /// <param name="aim">The direction the player is aiming, in radians.</param>
    /// <param name="progress">How far through the swing, from 0 to 1. Values outside are clamped.</param>
    /// <param name="halfArc">How far the swing reaches on each side of the aim, in radians.</param>
    public static float AngleAt(float aim, float progress, float halfArc = DefaultHalfArc)
    {
        float p = Math.Clamp(progress, 0f, 1f);
        float eased = 1f - (1f - p) * (1f - p);
        float offset = -halfArc + 2f * halfArc * eased;

        return aim + SweepDirection(aim) * offset;
    }

    /// <summary>
    /// +1 when aiming right of straight up/down (the swing turns clockwise), -1 when aiming left.
    /// Aiming straight up or down counts as right.
    /// </summary>
    public static int SweepDirection(float aim) => MathF.Cos(aim) >= -1e-6f ? 1 : -1;
}
