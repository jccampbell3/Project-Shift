using Godot;
using Shift.Core;

/// <summary>
/// The flash left by an Explosive elite when it dies: a ring that grows to the blast radius
/// (<see cref="EliteModifiers.ExplosionRadius"/>) and fades out, then removes itself. Only a visual;
/// the damage is dealt by <see cref="Enemy"/>.
/// </summary>
public partial class EliteBurst : Node2D
{
    private const float Lifetime = 0.35f;

    private float _age;

    /// <summary>The blast radius drawn, in pixels.</summary>
    public float Radius { get; set; } = EliteModifiers.ExplosionRadius;

    public override void _Ready() => ZIndex = 5;

    public override void _Process(double delta)
    {
        _age += (float)delta;
        if (_age >= Lifetime)
        {
            QueueFree();
            return;
        }

        QueueRedraw();
    }

    public override void _Draw()
    {
        float t = Mathf.Clamp(_age / Lifetime, 0f, 1f);
        float r = Radius * (0.3f + (0.7f * t));
        Color color = EliteAura.ColorFor(EliteAffix.Explosive);
        DrawCircle(Vector2.Zero, r, new Color(color, 0.45f * (1f - t)));
        DrawArc(Vector2.Zero, r, 0f, Mathf.Tau, 32, new Color(1f, 0.5f, 0.1f, 1f - t), 3f);
    }
}
