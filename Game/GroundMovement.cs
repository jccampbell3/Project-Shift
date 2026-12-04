using Godot;

/// <summary>
/// Settings that let bodies walk smoothly over sloped ground: they stick to the floor going downhill instead of
/// bouncing off it, keep the same speed up and down slopes, don't slide when standing still on one, and count slopes
/// up to <see cref="MaxSlopeDegrees"/> as floor. The player and every walking enemy use them.
/// </summary>
public static class GroundMovement
{
    /// <summary>The steepest ground that still counts as floor. Map slopes are 45 degrees.</summary>
    public const float MaxSlopeDegrees = 50f;

    /// <summary>How far down a body looks for the floor to stay stuck to it, in pixels.</summary>
    public const float SnapLength = 14f;

    /// <summary>Applies the slope settings to <paramref name="body"/>.</summary>
    public static void Apply(CharacterBody2D body)
    {
        body.FloorMaxAngle = Mathf.DegToRad(MaxSlopeDegrees);
        body.FloorSnapLength = SnapLength;
        body.FloorConstantSpeed = true;
        body.FloorStopOnSlope = true;
    }
}
