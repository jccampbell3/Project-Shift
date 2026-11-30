namespace Shift.Core;

/// <summary>The mini-boss's attacks.</summary>
public enum BossAttack
{
    /// <summary>Runs fast along the ground toward the player.</summary>
    Charge,

    /// <summary>Jumps toward the player and slams down on landing.</summary>
    JumpSlam,
}

/// <summary>What the boss is doing right now.</summary>
public enum BossPhase
{
    /// <summary>Waiting for the player to enter the arena.</summary>
    Idle,

    /// <summary>Telegraphing the next attack so the player can react.</summary>
    Windup,

    /// <summary>Performing the attack.</summary>
    Attacking,

    /// <summary>Resting after an attack. The player's chance to hit back.</summary>
    Recovering,

    /// <summary>Defeated. The pattern never changes again.</summary>
    Stopped,
}

/// <summary>
/// Decides when the mini-boss attacks and which attack it uses. Once engaged it loops
/// windup, attack, recover, switching between <see cref="BossAttack.Charge"/> and
/// <see cref="BossAttack.JumpSlam"/> every time, so the player always sees both.
/// The game calls <see cref="Update"/> each frame and does the actual movement.
/// This class has no Godot references.
/// </summary>
public sealed class BossAttackPattern
{
    private readonly MiniBossStats _stats;
    private float _timeLeft;

    /// <summary>Creates an idle pattern. <paramref name="firstAttack"/> is used first after engaging.</summary>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="stats"/> is null.</exception>
    public BossAttackPattern(MiniBossStats stats, BossAttack firstAttack = BossAttack.Charge)
    {
        ArgumentNullException.ThrowIfNull(stats);
        _stats = stats;
        CurrentAttack = firstAttack;
    }

    /// <summary>Raised when the phase changes, with the new phase.</summary>
    public event Action<BossPhase>? PhaseChanged;

    /// <summary>The current phase.</summary>
    public BossPhase Phase { get; private set; } = BossPhase.Idle;

    /// <summary>The attack being wound up or performed, or the one just finished while recovering.</summary>
    public BossAttack CurrentAttack { get; private set; }

    /// <summary>Seconds left in the current phase. 0 while idle or stopped.</summary>
    public float TimeLeft => _timeLeft;

    /// <summary>True while an attack is being performed.</summary>
    public bool IsAttacking => Phase == BossPhase.Attacking;

    /// <summary>Starts the fight. Does nothing unless the pattern is idle.</summary>
    public void Engage()
    {
        if (Phase == BossPhase.Idle)
        {
            Enter(BossPhase.Windup, _stats.WindupTime);
        }
    }

    /// <summary>
    /// Moves time forward by <paramref name="delta"/> seconds. Leftover time carries into the
    /// next phase, so a long frame can move through more than one phase.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="delta"/> is negative or NaN.</exception>
    public void Update(float delta)
    {
        if (float.IsNaN(delta) || delta < 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(delta), delta, "Delta cannot be negative.");
        }

        if (Phase is BossPhase.Idle or BossPhase.Stopped)
        {
            return;
        }

        _timeLeft -= delta;
        while (_timeLeft <= 0f && Phase is not (BossPhase.Idle or BossPhase.Stopped))
        {
            var overshoot = -_timeLeft;
            Advance();
            _timeLeft -= overshoot;
        }
    }

    /// <summary>
    /// Ends the current attack early, for example when a charge hits a wall or a jump lands.
    /// Does nothing if the boss isn't attacking.
    /// </summary>
    public void EndAttack()
    {
        if (Phase == BossPhase.Attacking)
        {
            Advance();
        }
    }

    /// <summary>Stops the pattern for good, for when the boss is defeated.</summary>
    public void Stop()
    {
        if (Phase != BossPhase.Stopped)
        {
            Enter(BossPhase.Stopped, 0f);
        }
    }

    private void Advance()
    {
        switch (Phase)
        {
            case BossPhase.Windup:
                Enter(BossPhase.Attacking, CurrentAttack == BossAttack.Charge ? _stats.ChargeTime : _stats.JumpTime);
                break;
            case BossPhase.Attacking:
                Enter(BossPhase.Recovering, _stats.RecoverTime);
                break;
            case BossPhase.Recovering:
                CurrentAttack = CurrentAttack == BossAttack.Charge ? BossAttack.JumpSlam : BossAttack.Charge;
                Enter(BossPhase.Windup, _stats.WindupTime);
                break;
        }
    }

    private void Enter(BossPhase phase, float duration)
    {
        Phase = phase;
        _timeLeft = duration;
        PhaseChanged?.Invoke(phase);
    }
}
