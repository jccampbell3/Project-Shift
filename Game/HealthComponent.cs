using System;
using Godot;
using Shift.Core;

/// <summary>
/// Gives a node health. Add it as a child named "HealthComponent" to anything that can be hurt.
/// It wraps the Core <see cref="Shift.Core.Health"/> class, so all the health rules stay unit tested.
/// The melee hitbox damages any body that has one of these as a child.
/// </summary>
public partial class HealthComponent : Node
{
    /// <summary>Starting and maximum health. Set it per object in the Inspector.</summary>
    [Export] public int MaxHealth { get; set; } = 30;

    /// <summary>The current health pool. Replaced by <see cref="Reset"/>.</summary>
    public Health Health { get; private set; } = null!;

    /// <summary>Fires after damage is taken, with the damage actually taken.</summary>
    public event Action<int>? Damaged;

    /// <summary>Fires once, when health first reaches 0.</summary>
    public event Action? Died;

    /// <summary>
    /// Fires after <see cref="Reset"/> or <see cref="Attach"/> swaps in a new health pool, with the new pool.
    /// Anything that listens to <see cref="Shift.Core.Health"/> directly, such as the HUD, should move to it.
    /// </summary>
    public event Action<Health>? HealthReplaced;

    public override void _Ready() => Reset();

    /// <summary>Refills health by starting a fresh pool. Listeners on this component keep working.</summary>
    public void Reset() => Attach(new Health(MaxHealth));

    /// <summary>
    /// Uses an existing health pool instead of this component's own, for example one owned by a
    /// Core class such as <see cref="BossEncounter"/>. Listeners on this component keep working.
    /// </summary>
    public void Attach(Health health)
    {
        ArgumentNullException.ThrowIfNull(health);

        MaxHealth = health.MaxHealth;
        Health = health;
        Health.Damaged += amount => Damaged?.Invoke(amount);
        Health.Died += () => Died?.Invoke();
        HealthReplaced?.Invoke(health);
    }

    /// <summary>Returns the HealthComponent on <paramref name="node"/>, or null if it has none.</summary>
    public static HealthComponent? FindOn(Node node) =>
        node.GetNodeOrNull<HealthComponent>(nameof(HealthComponent));
}
