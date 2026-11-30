using System;
using Godot;
using Shift.Core;

/// <summary>
/// A shot fired by the player's ranged attack (right click). It flies in a straight line using
/// <see cref="Projectile"/> from Shift.Core, damages the first thing with a <see cref="HealthComponent"/> it touches,
/// and is removed on that hit, when it hits a wall, or when its lifetime runs out.
/// One-way platforms don't stop it, so the player can shoot up through them.
/// </summary>
/// <remarks>
/// The node is an Area2D on no layer (nothing collides with it) that looks at the World and Enemy layers.
/// The shooter decides what a hit means (damage and Combat XP) through the callback passed to <see cref="Launch"/>.
/// </remarks>
public partial class PlayerProjectile : Area2D
{
    /// <summary>Group every live player projectile is in. Handy for checks and tests.</summary>
    public const string GroupName = "player_projectiles";

    private Action<Node2D, HealthComponent, int>? _onHit;

    /// <summary>The flight state from Shift.Core. Null until <see cref="Launch"/> is called.</summary>
    public Projectile? Flight { get; private set; }

    /// <summary>True once the projectile has damaged a target (not just hit a wall).</summary>
    public bool HitATarget { get; private set; }

    /// <summary>Fires once when the projectile is removed, with true if it hit a target.</summary>
    public event Action<bool>? Finished;

    public override void _Ready()
    {
        AddToGroup(GroupName);
        BodyShapeEntered += OnBodyShapeEntered;
    }

    /// <summary>
    /// Starts the flight from <paramref name="start"/> toward <paramref name="direction"/> with the given stats.
    /// <paramref name="onHit"/> is called with the target, its health and the damage when the projectile hits something
    /// that can be hurt; the caller deals the damage.
    /// </summary>
    public void Launch(Vector2 start, Vector2 direction, RangedStats stats, Action<Node2D, HealthComponent, int> onHit)
    {
        Flight = new Projectile(new Offset2(start.X, start.Y), new Offset2(direction.X, direction.Y), stats);
        _onHit = onHit;
        GlobalPosition = start;
        Rotation = Flight.Angle;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (Flight == null)
        {
            return;
        }

        Offset2 step = Flight.Update((float)delta);
        GlobalPosition += new Vector2(step.X, step.Y);

        if (Flight.IsFinished)
        {
            Remove();
        }
    }

    private void OnBodyShapeEntered(Rid bodyRid, Node2D body, long bodyShapeIndex, long localShapeIndex)
    {
        if (Flight == null || Flight.IsFinished || body is Player)
        {
            return;
        }

        HealthComponent? health = HealthComponent.FindOn(body);
        if (health != null)
        {
            // A target that is already dead (fading out) doesn't block the shot.
            if (health.Health.IsDead)
            {
                return;
            }

            if (Flight.TryHit())
            {
                HitATarget = true;
                _onHit?.Invoke(body, health, Flight.Damage);
                Remove();
            }

            return;
        }

        if (IsOneWayShape(body, bodyShapeIndex))
        {
            return;
        }

        Flight.HitWall();
        Remove();
    }

    /// <summary>True when the touched shape is a one-way platform, which shots pass through.</summary>
    private static bool IsOneWayShape(Node2D body, long shapeIndex)
    {
        if (body is not CollisionObject2D collider)
        {
            return false;
        }

        uint owner = collider.ShapeFindOwner((int)shapeIndex);
        return collider.IsShapeOwnerOneWayCollisionEnabled(owner);
    }

    private void Remove()
    {
        if (IsQueuedForDeletion())
        {
            return;
        }

        Finished?.Invoke(HitATarget);
        SetDeferred(Area2D.PropertyName.Monitoring, false);
        QueueFree();
    }
}
