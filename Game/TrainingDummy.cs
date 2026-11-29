using Godot;

/// <summary>
/// A target for testing the melee attack in the hub. Shows its health, flashes when hit,
/// and greys out when it dies, then refills its health after a short wait.
/// </summary>
public partial class TrainingDummy : StaticBody2D
{
    private static readonly Color AliveColor = new(0.8f, 0.55f, 0.3f);
    private static readonly Color HitColor = new(1f, 0.25f, 0.25f);
    private static readonly Color DeadColor = new(0.4f, 0.4f, 0.4f);
    private const double RespawnSeconds = 1.5;

    private HealthComponent _health = null!;
    private ColorRect _visual = null!;
    private Label _label = null!;
    private Tween? _flash;

    public override void _Ready()
    {
        _health = GetNode<HealthComponent>("HealthComponent");
        _visual = GetNode<ColorRect>("Visual");
        _label = GetNode<Label>("Label");

        _health.Damaged += OnDamaged;
        _health.Died += OnDied;

        _visual.Color = AliveColor;
        UpdateLabel();
    }

    private void OnDamaged(int amount)
    {
        UpdateLabel();

        if (_health.Health.IsDead)
        {
            return;
        }

        // Flash red, then fade back to the normal colour.
        _flash?.Kill();
        _visual.Color = HitColor;
        _flash = CreateTween();
        _flash.TweenProperty(_visual, "color", AliveColor, 0.2);
    }

    private async void OnDied()
    {
        _flash?.Kill();
        _visual.Color = DeadColor;

        await ToSignal(GetTree().CreateTimer(RespawnSeconds), SceneTreeTimer.SignalName.Timeout);

        _health.Reset();
        _visual.Color = AliveColor;
        UpdateLabel();
    }

    private void UpdateLabel() =>
        _label.Text = $"{_health.Health.CurrentHealth}/{_health.Health.MaxHealth}";
}
