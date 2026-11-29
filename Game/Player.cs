using Godot;
using Shift.Core;

/// <summary>
/// The player character. Handles running, gravity, and jumping.
/// All tuning numbers come from <see cref="MovementStats"/> in Shift.Core.
/// </summary>
public partial class Player : CharacterBody2D
{
    /// <summary>
    /// The current movement stats. Upgrades can swap this for a modified copy,
    /// for example <c>Stats = Stats.WithRunSpeedMultiplier(1.2f)</c>.
    /// </summary>
    public MovementStats Stats { get; set; } = new();

    public override void _PhysicsProcess(double delta)
    {
        Vector2 velocity = Velocity;

        // Gravity: speed up the fall while in the air. In Godot 2D, +Y points down.
        if (!IsOnFloor())
        {
            velocity.Y += Stats.Gravity * (float)delta;
        }

        // Jump: only allowed while standing on the floor. Negative Y is up.
        if (Input.IsActionJustPressed("jump") && IsOnFloor())
        {
            velocity.Y = -Stats.JumpForce;
        }

        // Run: -1 (left), 0 (none or both), or +1 (right).
        float direction = Input.GetAxis("move_left", "move_right");
        velocity.X = direction * Stats.RunSpeed;

        Velocity = velocity;
        MoveAndSlide();
    }
}
