namespace Shift.Core;

/// <summary>
/// Counts the extra jumps the player may make in the air (the double jump). A jump from the floor is free;
/// each jump in the air uses one, and landing or grabbing a climbable wall gives them all back.
/// This class has no Godot references.
/// </summary>
public sealed class AirJumps
{
    private int _used;

    /// <param name="count">How many jumps are allowed in the air. 1 gives a double jump.</param>
    public AirJumps(int count = MovementStats.DefaultAirJumps)
    {
        Count = count >= 0
            ? count
            : throw new ArgumentOutOfRangeException(nameof(count), count, "Air jumps cannot be negative.");
    }

    /// <summary>How many jumps are allowed in the air before landing.</summary>
    public int Count { get; }

    /// <summary>Jumps left before the player has to land.</summary>
    public int Left => Math.Max(Count - _used, 0);

    /// <summary>
    /// Asks to jump. On the floor it is always allowed and uses nothing. In the air it uses an air jump if one
    /// is left. Returns true if the jump should happen.
    /// </summary>
    public bool TryJump(bool onFloor)
    {
        if (onFloor)
        {
            return true;
        }

        if (Left <= 0)
        {
            return false;
        }

        _used++;
        return true;
    }

    /// <summary>Call when the player lands or grabs a climbable wall. It gives the air jumps back.</summary>
    public void Refill() => _used = 0;
}
