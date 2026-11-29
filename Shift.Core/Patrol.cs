namespace Shift.Core;

/// <summary>
/// Decides which way a patrolling enemy walks. It walks in one direction and turns
/// around when it runs into a wall or reaches the edge of a ledge.
/// The game reports what the enemy senses each frame through <see cref="Update"/>.
/// This class has no Godot references.
/// </summary>
public sealed class Patrol
{
    /// <summary>Starts walking right (1) or left (-1).</summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="startDirection"/> isn't 1 or -1.</exception>
    public Patrol(int startDirection = 1)
    {
        if (startDirection is not (1 or -1))
        {
            throw new ArgumentOutOfRangeException(nameof(startDirection), startDirection, "Direction must be 1 or -1.");
        }

        Direction = startDirection;
    }

    /// <summary>1 when walking right, -1 when walking left.</summary>
    public int Direction { get; private set; }

    /// <summary>
    /// Checks the surroundings and turns around if needed. Returns true if the enemy turned.
    /// </summary>
    /// <param name="wallAhead">True when a wall blocks the way in the current direction.</param>
    /// <param name="groundAhead">True when there is floor just ahead of the enemy's front foot.</param>
    /// <param name="onFloor">
    /// True when the enemy is standing on the floor. Ledge checks are skipped in the air,
    /// so a falling enemy doesn't spin around.
    /// </param>
    public bool Update(bool wallAhead, bool groundAhead, bool onFloor)
    {
        bool atLedge = onFloor && !groundAhead;

        if (!wallAhead && !atLedge)
        {
            return false;
        }

        Direction = -Direction;
        return true;
    }

    /// <summary>Horizontal velocity for walking at <paramref name="speed"/> in the current direction.</summary>
    public float VelocityX(float speed) => Direction * speed;
}
