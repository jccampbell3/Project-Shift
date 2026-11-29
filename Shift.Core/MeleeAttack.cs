namespace Shift.Core;

/// <summary>
/// Runs the timing of a melee swing: starting a swing, keeping the hitbox on for
/// <see cref="MeleeStats.ActiveTime"/>, blocking new swings until the cooldown ends,
/// and making sure each target is hit at most once per swing.
/// The game calls <see cref="Update"/> every frame. This class has no Godot references.
/// </summary>
public sealed class MeleeAttack
{
    private readonly HashSet<object> _hitThisSwing = new();
    private float _timeSinceSwing;
    private bool _hasSwung;

    public MeleeAttack(MeleeStats stats)
    {
        Stats = stats ?? throw new ArgumentNullException(nameof(stats));
    }

    /// <summary>The stats this attack uses.</summary>
    public MeleeStats Stats { get; }

    /// <summary>True while the hitbox should be on.</summary>
    public bool IsHitboxActive => _hasSwung && _timeSinceSwing < Stats.ActiveTime;

    /// <summary>
    /// How far through the current swing's active time we are, from 0 (just started) to 1 (finished).
    /// It is 0 before the first swing and stays at 1 after a swing ends, until the next one starts.
    /// The game uses it to drive the swing animation, so the visible swing always matches the hitbox.
    /// </summary>
    public float SwingProgress => _hasSwung ? Math.Min(_timeSinceSwing / Stats.ActiveTime, 1f) : 0f;

    /// <summary>
    /// True when a new swing may start. The wait is the cooldown, but never shorter
    /// than the active time, so a swing can't restart while its hitbox is still on.
    /// </summary>
    public bool CanAttack => !_hasSwung || _timeSinceSwing >= Math.Max(Stats.Cooldown, Stats.ActiveTime);

    /// <summary>Starts a swing if the cooldown is over. Returns true if a swing started.</summary>
    public bool TryStartSwing()
    {
        if (!CanAttack)
        {
            return false;
        }

        _hasSwung = true;
        _timeSinceSwing = 0f;
        _hitThisSwing.Clear();
        return true;
    }

    /// <summary>Moves the timers forward by <paramref name="delta"/> seconds.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="delta"/> is negative or NaN.</exception>
    public void Update(float delta)
    {
        if (float.IsNaN(delta) || delta < 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(delta), delta, "Delta cannot be negative.");
        }

        if (_hasSwung)
        {
            _timeSinceSwing += delta;
        }
    }

    /// <summary>
    /// Records a hit on <paramref name="target"/>. Returns true only if the hitbox is on
    /// and this target hasn't been hit yet during the current swing.
    /// The caller deals <see cref="MeleeStats.Damage"/> when this returns true.
    /// </summary>
    public bool TryRegisterHit(object target)
    {
        ArgumentNullException.ThrowIfNull(target);

        return IsHitboxActive && _hitThisSwing.Add(target);
    }
}
