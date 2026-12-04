using Godot;

/// <summary>
/// A target for testing the melee attack in the hub. Shows its health, flashes when hit,
/// and greys out when it dies, then refills its health after a short wait.
/// </summary>
public partial class TrainingDummy : StaticBody2D
{
    private static readonly Color HitColor = new(1f, 0.25f, 0.25f);
    private static readonly Color DeadColor = new(0.4f, 0.4f, 0.4f);
    private const double RespawnSeconds = 1.5;

    private HealthComponent _health = null!;
    private CanvasItem _visual = null!;

    // The look when healthy: the art as drawn for a sprite, or the box colour for a placeholder.
    private Color _aliveColor;
    private Label _label = null!;
    private Tween? _flash;

    public override void _Ready()
    {
        _health = GetNode<HealthComponent>("HealthComponent");
        _visual = GetNode<CanvasItem>("Visual");
        _label = GetNode<Label>("Label");

        _health.Damaged += OnDamaged;
        _health.Died += OnDied;

        _aliveColor = VisualTint.Get(_visual);
        UpdateLabel();
    }

    private void OnDamaged(int amount)
    {
        UpdateLabel();

        if (_health.Health.IsDead)
        {
            return;
        }

        // Wobble on its post, flash red, then fade back to the normal colour.
        (_visual as EnemyArt)?.Jolt();
        _flash?.Kill();
        VisualTint.Set(_visual, HitColor);
        _flash = CreateTween();
        _flash.TweenProperty(_visual, VisualTint.Property(_visual), _aliveColor, 0.2);
    }

    private async void OnDied()
    {
        _flash?.Kill();
        VisualTint.Set(_visual, DeadColor);

        await ToSignal(GetTree().CreateTimer(RespawnSeconds), SceneTreeTimer.SignalName.Timeout);

        _health.Reset();
        VisualTint.Set(_visual, _aliveColor);
        UpdateLabel();
    }

    private void UpdateLabel() =>
        _label.Text = $"{_health.Health.CurrentHealth}/{_health.Health.MaxHealth}";
}
