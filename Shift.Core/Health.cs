namespace Shift.Core;

/// <summary>
/// Tracks the health of anything that can be hurt, such as the player or an enemy.
/// Health always stays between 0 and <see cref="MaxHealth"/>. Once health reaches 0
/// the owner is dead: <see cref="Died"/> fires once, and later damage or healing does nothing.
/// This class has no Godot references.
/// </summary>
public sealed class Health
{
    /// <summary>Creates a health pool that starts full.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="maxHealth"/> is 0 or less.</exception>
    public Health(int maxHealth)
    {
        if (maxHealth <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxHealth), maxHealth, "Max health must be greater than 0.");
        }

        MaxHealth = maxHealth;
        CurrentHealth = maxHealth;
    }

    /// <summary>The most health this pool can hold. Armor upgrades raise it with <see cref="SetMaxHealth"/>.</summary>
    public int MaxHealth { get; private set; }

    /// <summary>The health left right now, from 0 to <see cref="MaxHealth"/>.</summary>
    public int CurrentHealth { get; private set; }

    /// <summary>True once health has reached 0.</summary>
    public bool IsDead => CurrentHealth == 0;

    /// <summary>
    /// Fires after damage is taken. The value is the damage actually taken,
    /// which can be less than the amount passed in when health runs out.
    /// </summary>
    public event Action<int>? Damaged;

    /// <summary>Fires once, when health first reaches 0.</summary>
    public event Action? Died;

    /// <summary>
    /// Fires after healing that actually raised health. The value is the health actually gained,
    /// which can be less than the amount passed in when health is near max.
    /// </summary>
    public event Action<int>? Healed;

    /// <summary>
    /// Fires whenever <see cref="CurrentHealth"/> changes, from damage or healing.
    /// It fires after <see cref="Damaged"/> or <see cref="Healed"/> and before <see cref="Died"/>,
    /// so a health bar can listen to this one event.
    /// </summary>
    public event Action? Changed;

    /// <summary>Lowers health by <paramref name="amount"/>. Does nothing if already dead or the amount is 0.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="amount"/> is negative.</exception>
    public void TakeDamage(int amount)
    {
        ThrowIfNegative(amount);

        if (IsDead || amount == 0)
        {
            return;
        }

        int before = CurrentHealth;
        CurrentHealth = HealthMath.Clamp(CurrentHealth - amount, MaxHealth);

        Damaged?.Invoke(before - CurrentHealth);
        Changed?.Invoke();

        if (IsDead)
        {
            Died?.Invoke();
        }
    }

    /// <summary>Raises health by <paramref name="amount"/>, up to <see cref="MaxHealth"/>. Does nothing if dead.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="amount"/> is negative.</exception>
    public void Heal(int amount)
    {
        ThrowIfNegative(amount);

        if (IsDead)
        {
            return;
        }

        // Add only the room left below max, so a huge amount can't overflow int.
        int before = CurrentHealth;
        CurrentHealth = HealthMath.Clamp(CurrentHealth + Math.Min(amount, MaxHealth - CurrentHealth), MaxHealth);

        if (CurrentHealth != before)
        {
            Healed?.Invoke(CurrentHealth - before);
            Changed?.Invoke();
        }
    }

    /// <summary>
    /// Changes <see cref="MaxHealth"/>, for example after buying armor. Raising it also adds the
    /// same amount to current health, so new armor is felt straight away. Lowering it only trims
    /// current health down to the new max. A dead pool stays at 0. Fires <see cref="Changed"/>
    /// when anything changed.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="newMaxHealth"/> is 0 or less.</exception>
    public void SetMaxHealth(int newMaxHealth)
    {
        if (newMaxHealth <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(newMaxHealth), newMaxHealth, "Max health must be greater than 0.");
        }

        if (newMaxHealth == MaxHealth)
        {
            return;
        }

        int gained = Math.Max(newMaxHealth - MaxHealth, 0);
        MaxHealth = newMaxHealth;
        if (!IsDead)
        {
            CurrentHealth = HealthMath.Clamp(CurrentHealth + gained, MaxHealth);
        }

        Changed?.Invoke();
    }

    private static void ThrowIfNegative(int amount)
    {
        if (amount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), amount, "Amount cannot be negative.");
        }
    }
}
