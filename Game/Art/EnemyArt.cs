using Godot;

/// <summary>
/// Base for enemies drawn in code. The enemy script sets <see cref="Facing"/> and <see cref="Moving"/> each step;
/// the drawing is mirrored for facing left, so subclasses always draw facing right. The node is the enemy's
/// "Visual", so hit flashes, windup glows and elite tints still work through <c>Modulate</c>
/// (see <see cref="VisualTint"/>). The origin is the centre of the enemy's collision body.
/// </summary>
public abstract partial class EnemyArt : DrawnArt
{
    /// <summary>1 when facing right, -1 when facing left.</summary>
    public int Facing { get; set; } = 1;

    /// <summary>True while walking or running, for stride and bounce motion.</summary>
    public bool Moving { get; set; }

    /// <summary>A short extra motion (a hop or a wobble), 1 at its start and fading to 0.</summary>
    protected float Kick { get; private set; }

    /// <summary>Starts the <see cref="Kick"/> motion, for example when hit.</summary>
    public void Jolt() => Kick = 1f;

    public override void _Process(double delta)
    {
        Kick = Mathf.Max(Kick - ((float)delta * 2.5f), 0f);
        base._Process(delta);
    }

    public sealed override void _Draw()
    {
        DrawSetTransform(Vector2.Zero, 0f, new Vector2(Facing < 0 ? -1f : 1f, 1f));
        DrawFacingRight(Time + Offset);
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    /// <summary>Draws the enemy facing right. <paramref name="t"/> is a running clock for idle motion.</summary>
    protected abstract void DrawFacingRight(float t);
}
