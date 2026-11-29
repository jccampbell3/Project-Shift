using Godot;
using Shift.Core;

/// <summary>
/// The player character. Handles running, gravity, jumping, the melee swing, taking hits, and skills.
/// All tuning numbers come from <see cref="MovementStats"/>, <see cref="MeleeStats"/>,
/// <see cref="Shift.Core.Invulnerability"/> and <see cref="CombatSkill"/> in Shift.Core.
/// </summary>
public partial class Player : CharacterBody2D
{
    // How many times per second the sprite blinks while invulnerable.
    private const float BlinkRate = 12f;

    private ColorRect _sprite = null!;
    private Node2D _swordPivot = null!;
    private ColorRect _sword = null!;
    private Area2D _hitbox = null!;
    private CollisionShape2D _hitboxShape = null!;

    // Direction of the current swing in radians, locked when the swing starts
    // so moving the mouse mid-swing doesn't bend the arc.
    private float _aim;

    /// <summary>
    /// The current movement stats. Upgrades can swap this for a modified copy,
    /// for example <c>Stats = Stats.WithRunSpeedMultiplier(1.2f)</c>.
    /// </summary>
    public MovementStats Stats { get; set; } = new();

    /// <summary>The melee swing: timing, cooldown, and one hit per target per swing.</summary>
    public MeleeAttack Melee { get; private set; } = new(new MeleeStats());

    /// <summary>The player's health. Enemies hurt the player through <see cref="TryTakeHit"/>.</summary>
    public HealthComponent Health { get; private set; } = null!;

    /// <summary>The window after a hit where more hits are ignored.</summary>
    public Invulnerability Invulnerability { get; } = new();

    /// <summary>All of the player's skills.</summary>
    public SkillSet Skills { get; } = new();

    /// <summary>The Combat skill. It earns XP by hitting and defeating enemies and scales melee damage.</summary>
    public CombatSkill Combat { get; }

    public Player()
    {
        Combat = CombatSkill.AddTo(Skills);
        Skills.SkillLeveledUp += (skill, level) => GD.Print($"{skill.Name} leveled up to {level}!");
    }

    /// <summary>The damage one sword hit deals right now: the base melee damage scaled by Combat level.</summary>
    public int MeleeDamage => Combat.ScaleMelee(Melee.Stats).Damage;

    public override void _Ready()
    {
        _sprite = GetNode<ColorRect>("Sprite");
        Health = GetNode<HealthComponent>(nameof(HealthComponent));
        _swordPivot = GetNode<Node2D>("SwordPivot");
        _sword = GetNode<ColorRect>("SwordPivot/Sword");
        _hitbox = GetNode<Area2D>("SwordPivot/Hitbox");
        _hitboxShape = GetNode<CollisionShape2D>("SwordPivot/Hitbox/CollisionShape2D");

        FitHitboxToSword();
    }

    public override void _PhysicsProcess(double delta)
    {
        Vector2 velocity = Velocity;

        // Gravity: speed up the fall while in the air. In Godot 2D, +Y points down.
        if (!IsOnFloor())
        {
            velocity.Y += Stats.Gravity * (float)delta;
        }

        // Jump: only allowed while standing on the floor. Negative Y is up.
        if (Input.IsActionJustPressed("jump") && IsOnFloor())
        {
            velocity.Y = -Stats.JumpForce;
        }

        // Run: -1 (left), 0 (none or both), or +1 (right).
        float direction = Input.GetAxis("move_left", "move_right");
        velocity.X = direction * Stats.RunSpeed;

        Velocity = velocity;
        MoveAndSlide();

        UpdateMelee((float)delta);
        UpdateInvulnerability((float)delta);
    }

    /// <summary>
    /// Deals <paramref name="damage"/> to the player unless they're still invulnerable from the last hit.
    /// A hit that lands starts a new invulnerability window. Returns true if the hit landed.
    /// </summary>
    public bool TryTakeHit(int damage)
    {
        if (Health.Health.IsDead || !Invulnerability.TryHit())
        {
            return false;
        }

        Health.Health.TakeDamage(damage);
        GD.Print($"Player hit for {damage}. Health: {Health.Health.CurrentHealth}/{Health.Health.MaxHealth}");
        return true;
    }

    private void UpdateInvulnerability(float delta)
    {
        Invulnerability.Update(delta);

        // Blink by fading the sprite on and off while hits are being ignored.
        bool dim = Invulnerability.IsActive && (int)(Invulnerability.TimeLeft * BlinkRate) % 2 == 0;
        _sprite.Modulate = dim ? new Color(1, 1, 1, 0.3f) : Colors.White;
    }

    private void UpdateMelee(float delta)
    {
        Melee.Update(delta);

        if (Input.IsActionJustPressed("attack"))
        {
            TryAttackToward(GetGlobalMousePosition());
        }

        bool active = Melee.IsHitboxActive;
        _sword.Visible = active;

        // Deferred so the physics server isn't changed in the middle of a physics step.
        _hitboxShape.SetDeferred(CollisionShape2D.PropertyName.Disabled, !active);

        // The arc maths (sweep across the aim, mirrored when aiming left, ease-out) is in Core.
        // Rotating, rather than flipping with a negative scale, keeps the physics shape reliable.
        _swordPivot.Rotation = MeleeArc.AngleAt(_aim, Melee.SwingProgress);

        if (active)
        {
            DamageOverlappingTargets();
        }
    }

    /// <summary>
    /// Starts a swing aimed at <paramref name="target"/> (a point in world space, such as the mouse).
    /// Does nothing during the cooldown. Returns true if a swing started.
    /// </summary>
    public bool TryAttackToward(Vector2 target)
    {
        if (!Melee.TryStartSwing())
        {
            return false;
        }

        _aim = (target - _swordPivot.GlobalPosition).Angle();
        return true;
    }

    /// <summary>
    /// Damages every body touching the hitbox that has a <see cref="HealthComponent"/>.
    /// Checking overlaps each frame (instead of only the BodyEntered signal) also catches
    /// a target that was already touching the sword when the swing started.
    /// <see cref="MeleeAttack.TryRegisterHit"/> makes sure each target is hit at most once per swing.
    /// </summary>
    private void DamageOverlappingTargets()
    {
        foreach (Node2D body in _hitbox.GetOverlappingBodies())
        {
            if (body == this)
            {
                continue; // never hit yourself
            }

            HealthComponent? health = HealthComponent.FindOn(body);
            if (health == null || health.Health.IsDead || !Melee.TryRegisterHit(body))
            {
                continue;
            }

            health.Health.TakeDamage(MeleeDamage);

            // Only real enemies give Combat XP, so the training dummy can't be farmed.
            if (body is Enemy enemy)
            {
                AwardCombatXp(enemy, killed: health.Health.IsDead);
            }
        }
    }

    /// <summary>A small amount of XP for the hit, plus the enemy's kill reward if the hit defeated it.</summary>
    private void AwardCombatXp(Enemy enemy, bool killed)
    {
        Combat.AwardHit();
        int gained = CombatSkill.XpPerHit;

        if (killed)
        {
            Combat.AwardKill(enemy.Stats.KillXp);
            gained += enemy.Stats.KillXp;
        }

        Skill skill = Combat.Skill;
        GD.Print($"+{gained} Combat XP. Combat {skill.Level}: {skill.Xp}/{skill.XpToNextLevel} XP, melee damage {MeleeDamage}");
    }

    /// <summary>
    /// Sizes and places the hitbox to exactly cover the Sword rectangle.
    /// Resize or move the Sword in the editor and the hitbox follows on the next run.
    /// </summary>
    private void FitHitboxToSword()
    {
        _hitboxShape.Shape = new RectangleShape2D { Size = _sword.Size };
        _hitboxShape.Position = _sword.Position + _sword.Size / 2f;
    }
}
