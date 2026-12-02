using Godot;
using Shift.Core;

/// <summary>
/// A shot lobbed by a <see cref="Spitter"/>. It flies in an arc using <see cref="ArcShot"/> from Shift.Core, hurts the
/// player once through <see cref="Player.TryTakeHit"/>, and is removed on that hit, when it hits a wall or floor,
/// or when its lifetime runs out. One-way platforms don't stop it.
/// </summary>
/// <remarks>
/// While the player is dashing the shot passes straight through them and keeps flying, so a well-timed dash
/// dodges it. The node is an Area2D on no layer that looks at the World and Player layers.
/// </remarks>
public partial class EnemyShot : Area2D
{
    /// <summary>Group every live enemy shot is in. Handy for checks and tests.</summary>
    public const string GroupName = "enemy_shots";

    /// <summary>The flight state from Shift.Core. Null until <see cref="Launch"/> is called.</summary>
    public ArcShot? Flight { get; private set; }

    /// <summary>True once the shot has damaged the player (not just hit a wall).</summary>
    public bool HitPlayer { get; private set; }

    /// <summary>Fires once when the shot is removed, with true if it hit the player.</summary>
    public event System.Action<bool>? Finished;

    public override void _Ready()
    {
        AddToGroup(GroupName);
        BodyShapeEntered += OnBodyShapeEntered;
    }

    /// <summary>Starts the flight.</summary>
    public void Launch(ArcShot flight)
    {
        Flight = flight;
        GlobalPosition = new Vector2(flight.Position.X, flight.Position.Y);
        Rotation = flight.Angle;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (Flight == null)
        {
            return;
        }

        // The player is checked every frame rather than on enter, so a shot that is still inside the
        // player when their dash ends can hit them then.
        foreach (Node2D body in GetOverlappingBodies())
        {
            if (body is Player player)
            {
                TryHitPlayer(player);
            }
        }

        Offset2 step = Flight.Update((float)delta);
        GlobalPosition += new Vector2(step.X, step.Y);
        Rotation = Flight.Angle;

        if (Flight.IsFinished)
        {
            Remove();
        }
    }

    private void TryHitPlayer(Player player)
    {
        if (Flight == null || Flight.IsFinished || player.Health.Health.IsDead || player.Dash.IsInvulnerable)
        {
            return;
        }

        if (Flight.TryHit())
        {
            HitPlayer = player.TryTakeHit(Flight.Damage);
            Remove();
        }
    }

    private void OnBodyShapeEntered(Rid bodyRid, Node2D body, long bodyShapeIndex, long localShapeIndex)
    {
        if (Flight == null || Flight.IsFinished)
        {
            return;
        }

        if (body is Player player)
        {
            TryHitPlayer(player);
            return;
        }

        if (body is CollisionObject2D collider &&
            collider.IsShapeOwnerOneWayCollisionEnabled(collider.ShapeFindOwner((int)bodyShapeIndex)))
        {
            return;
        }

        Flight.HitWall();
        Remove();
    }

    private void Remove()
    {
        if (IsQueuedForDeletion())
        {
            return;
        }

        Finished?.Invoke(HitPlayer);
        SetDeferred(Area2D.PropertyName.Monitoring, false);
        QueueFree();
    }
}
