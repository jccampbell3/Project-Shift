using System;
using Godot;
using Shift.Core;

/// <summary>
/// The rift mini-boss. It waits until the player comes close, then loops two attacks:
/// a fast <b>charge</b> along the ground and a <b>jump slam</b> that lands near the player.
/// Each attack is telegraphed by a colour change first, and the boss rests after it so the
/// player can hit back. The timing and the rules (health, the locked post-boss exit, the
/// one-time reward) live in <see cref="BossEncounter"/> and <see cref="BossAttackPattern"/> in Shift.Core.
/// When it dies it rolls the mini-boss loot table, drops the loot on the ground as an
/// <see cref="ItemPickup"/>, gives bonus Combat XP, and raises <see cref="Defeated"/> so the rift
/// can unlock the post-boss exit.
/// </summary>
public partial class MiniBoss : CharacterBody2D
{
    /// <summary>Group every mini-boss joins, so a level can find them.</summary>
    public const string GroupName = "mini_bosses";

    private static readonly Color ChargeWindupColor = new(1f, 0.55f, 0.1f);
    private static readonly Color JumpWindupColor = new(1f, 0.9f, 0.2f);
    private static readonly Color RecoverColor = new(0.45f, 0.35f, 0.6f);
    private const double HitFlashSeconds = 0.12;

    [Export] public int MaxHealth { get; set; } = MiniBossStats.DefaultMaxHealth;
    [Export] public int ContactDamage { get; set; } = MiniBossStats.DefaultContactDamage;
    [Export] public int ChargeDamage { get; set; } = MiniBossStats.DefaultChargeDamage;
    [Export] public int SlamDamage { get; set; } = MiniBossStats.DefaultSlamDamage;
    [Export] public float ChargeSpeed { get; set; } = MiniBossStats.DefaultChargeSpeed;

    /// <summary>Combat XP the player earns for defeating the boss.</summary>
    [Export] public int BonusXp { get; set; } = MiniBossStats.DefaultBonusXp;

    /// <summary>Upward speed of the jump attack, in pixels per second.</summary>
    [Export] public float JumpSpeed { get; set; } = 650f;

    /// <summary>How close (horizontally) the landing slam reaches, in pixels from the boss's centre.</summary>
    [Export] public float SlamRadius { get; set; } = 130f;

    /// <summary>The fight starts when the player is this close horizontally, in pixels.</summary>
    [Export] public float EngageRange { get; set; } = 600f;

    /// <summary>The pickup scene the loot roll is dropped as.</summary>
    [Export] public PackedScene? PickupScene { get; set; }

    // How high above the ground the dropped loot floats, in pixels.
    private const float PickupHeight = 20f;

    /// <summary>The player the boss fights. If left empty, the scene's "Player" node is used.</summary>
    public Player? Target { get; set; }

    private CanvasItem _visual = null!;
    private ColorRect _slamWave = null!;
    private Label _healthLabel = null!;
    private Area2D _contactArea = null!;
    private Color _baseColor;
    private Tween? _flash;
    private int _facing = -1;
    private bool _leftFloor;
    private bool _dead;

    /// <summary>The fight's rules: health, attack pattern, post-boss exit lock and reward.</summary>
    public BossEncounter Encounter { get; private set; } = null!;

    /// <summary>The boss's health. The player's melee swing damages it.</summary>
    public HealthComponent Health { get; private set; } = null!;

    /// <summary>What the player got for the kill, once the boss is defeated.</summary>
    public BossReward? Reward { get; private set; }

    /// <summary>The loot left on the ground when the boss died, until it's picked up.</summary>
    public ItemPickup? DroppedLoot { get; private set; }

    /// <summary>Raised once when the boss is defeated, after the reward is given.</summary>
    public event Action<MiniBoss>? Defeated;

    public override void _Ready()
    {
        AddToGroup(GroupName);

        var stats = new MiniBossStats
        {
            MaxHealth = MaxHealth,
            ContactDamage = ContactDamage,
            ChargeDamage = ChargeDamage,
            SlamDamage = SlamDamage,
            ChargeSpeed = ChargeSpeed,
            BonusXp = BonusXp,
        };
        Encounter = new BossEncounter(stats, LootTables.MiniBoss);

        _visual = GetNode<CanvasItem>("Visual");
        _slamWave = GetNode<ColorRect>("SlamWave");
        _healthLabel = GetNode<Label>("HealthLabel");
        _contactArea = GetNode<Area2D>("ContactArea");
        _baseColor = VisualTint.Get(_visual);
        _slamWave.Visible = false;

        // The melee hitbox damages whatever HealthComponent a body has, so share the
        // encounter's health with it. Then hits from the sword count toward the fight.
        Health = GetNode<HealthComponent>(nameof(HealthComponent));
        Health.Attach(Encounter.Health);
        Health.Damaged += OnDamaged;

        Encounter.Pattern.PhaseChanged += OnPhaseChanged;
        Encounter.Defeated += OnDefeated;
        UpdateHealthLabel();
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_dead)
        {
            return;
        }

        float dt = (float)delta;
        Target ??= GetTree().CurrentScene?.GetNodeOrNull<Player>("Player");
        BossAttackPattern pattern = Encounter.Pattern;

        if (pattern.Phase == BossPhase.Idle && Target != null
            && Mathf.Abs(Target.GlobalPosition.X - GlobalPosition.X) <= EngageRange)
        {
            pattern.Engage();
        }

        pattern.Update(dt);

        Vector2 velocity = Velocity;
        if (!IsOnFloor())
        {
            velocity.Y += GetGravity().Y * dt;
        }

        if (pattern.IsAttacking && pattern.CurrentAttack == BossAttack.Charge)
        {
            velocity.X = _facing * Encounter.Stats.ChargeSpeed;
        }
        else if (!pattern.IsAttacking)
        {
            // Stand still while idle, winding up or resting, and keep facing the player.
            velocity.X = Mathf.MoveToward(velocity.X, 0f, Encounter.Stats.ChargeSpeed * 4f * dt);
            if (pattern.Phase == BossPhase.Windup)
            {
                FacePlayer();
            }
        }

        Velocity = velocity;
        MoveAndSlide();
        UpdateAnimation(pattern);

        if (pattern.IsAttacking)
        {
            CheckAttackEnd();
        }

        DamageTouchingPlayer();
    }

    /// <summary>Starts the movement for each attack and shows each phase with a colour.</summary>
    private void OnPhaseChanged(BossPhase phase)
    {
        BossAttack attack = Encounter.Pattern.CurrentAttack;
        switch (phase)
        {
            case BossPhase.Windup:
                SetColor(attack == BossAttack.Charge ? ChargeWindupColor : JumpWindupColor);
                break;
            case BossPhase.Attacking:
                SetColor(_baseColor);
                FacePlayer();
                if (attack == BossAttack.JumpSlam)
                {
                    StartJump();
                }
                break;
            case BossPhase.Recovering:
                SetColor(RecoverColor);
                break;
        }
    }

    /// <summary>Jumps up and toward the player, aiming to land where they are standing now.</summary>
    private void StartJump()
    {
        float gravity = GetGravity().Y;
        float airTime = gravity > 0f ? 2f * JumpSpeed / gravity : 1f;
        float distance = Target != null ? Target.GlobalPosition.X - GlobalPosition.X : 0f;
        float speedX = Mathf.Clamp(distance / airTime, -Encounter.Stats.ChargeSpeed, Encounter.Stats.ChargeSpeed);

        Velocity = new Vector2(speedX, -JumpSpeed);
        _leftFloor = false;
    }

    /// <summary>Ends a charge at a wall, and a jump when the boss lands (with the slam).</summary>
    private void CheckAttackEnd()
    {
        if (Encounter.Pattern.CurrentAttack == BossAttack.Charge)
        {
            bool wallAhead = IsOnWall() && GetWallNormal().X * _facing < 0f;
            if (wallAhead)
            {
                Encounter.Pattern.EndAttack();
            }
            return;
        }

        if (!IsOnFloor())
        {
            _leftFloor = true;
        }
        else if (_leftFloor)
        {
            Slam();
            Encounter.Pattern.EndAttack();
        }
    }

    /// <summary>Hurts the player if they're on the ground close to where the boss landed.</summary>
    private void Slam()
    {
        ShowSlamWave();

        if (Target == null)
        {
            return;
        }

        Vector2 offset = Target.GlobalPosition - GlobalPosition;
        if (Mathf.Abs(offset.X) <= SlamRadius && Mathf.Abs(offset.Y) <= 64f)
        {
            Target.TryTakeHit(Encounter.Stats.SlamDamage);
        }
    }

    /// <summary>
    /// Hurts the player while they touch the boss. Being run into by a charge or landed on by a
    /// jump attack hits harder than just bumping into it.
    /// The player's invulnerability window stops this from hitting every frame.
    /// </summary>
    private void DamageTouchingPlayer()
    {
        BossAttackPattern pattern = Encounter.Pattern;
        int damage = !pattern.IsAttacking ? Encounter.Stats.ContactDamage
            : pattern.CurrentAttack == BossAttack.Charge ? Encounter.Stats.ChargeDamage
            : Encounter.Stats.SlamDamage;

        foreach (Node2D body in _contactArea.GetOverlappingBodies())
        {
            if (body is Player player)
            {
                player.TryTakeHit(damage);
            }
        }
    }

    private void FacePlayer()
    {
        if (Target != null && !Mathf.IsZeroApprox(Target.GlobalPosition.X - GlobalPosition.X))
        {
            _facing = Target.GlobalPosition.X > GlobalPosition.X ? 1 : -1;
        }
    }

    private void OnDamaged(int amount)
    {
        UpdateHealthLabel();

        _flash?.Kill();
        Color back = VisualTint.Get(_visual);
        _flash = VisualTint.FlashThenFade(this, _visual, back, HitFlashSeconds);
    }

    /// <summary>
    /// Rolls the loot and gives the bonus XP, drops the loot on the ground, tells the level, and
    /// removes the boss. This runs during the player's physics step (the sword hit), so the drop
    /// is added deferred and the boss is removed at the end of the frame.
    /// </summary>
    private void OnDefeated()
    {
        _dead = true;
        _flash?.Kill();

        CombatSkill combat = GameState.Instance.Combat;
        if (Encounter.TryClaimReward(new Random(), combat, out BossReward reward))
        {
            Reward = reward;
            GD.Print($"Mini-boss defeated! It dropped {reward.Drop.Quantity}x {reward.Drop.Item.Name}. "
                + $"+{reward.BonusXp} Combat XP (Combat {combat.Level}: {combat.Skill.Xp}/{combat.Skill.XpToNextLevel}).");
            DropLoot(reward.Drop);
        }

        Defeated?.Invoke(this);
        QueueFree();
    }

    /// <summary>Leaves the loot roll on the ground under where the boss died.</summary>
    private void DropLoot(Shift.Core.LootDrop drop)
    {
        if (PickupScene == null)
        {
            GD.PushWarning("MiniBoss has no PickupScene, so its loot was lost.");
            return;
        }

        ItemPickup pickup = PickupScene.Instantiate<ItemPickup>();
        pickup.Setup(new LootPickup(drop));
        pickup.Name = "BossLoot";

        Node parent = GetParent();
        Vector2 ground = FindGroundBelow();
        pickup.Position = parent is Node2D parent2D ? parent2D.ToLocal(ground) : ground;
        parent.CallDeferred(Node.MethodName.AddChild, pickup);
        DroppedLoot = pickup;
    }

    /// <summary>
    /// The point just above the first solid ground straight below the boss, so loot from a boss
    /// that died mid-jump doesn't hang in the air. Falls back to the boss's own position.
    /// </summary>
    private Vector2 FindGroundBelow()
    {
        var query = PhysicsRayQueryParameters2D.Create(
            GlobalPosition, GlobalPosition + new Vector2(0, 2000), collisionMask: 1,
            exclude: new Godot.Collections.Array<Rid> { GetRid() });
        Godot.Collections.Dictionary hit = GetWorld2D().DirectSpaceState.IntersectRay(query);
        return hit.Count > 0
            ? (Vector2)hit["position"] - new Vector2(0, PickupHeight)
            : GlobalPosition;
    }

    private void SetColor(Color color)
    {
        _flash?.Kill();
        VisualTint.Set(_visual, color);
    }

    /// <summary>
    /// The demon art faces left, so it is mirrored when facing right. It rolls up into its "run"
    /// animation while charging and stands in "idle" otherwise. Only the look changes.
    /// </summary>
    private void UpdateAnimation(BossAttackPattern pattern)
    {
        if (_visual is not AnimatedSprite2D sprite)
        {
            return;
        }

        sprite.FlipH = _facing > 0;
        string animation = pattern.IsAttacking && pattern.CurrentAttack == BossAttack.Charge ? "run" : "idle";
        if (sprite.Animation != animation)
        {
            sprite.Play(animation);
        }
    }

    private void ShowSlamWave()
    {
        _slamWave.Visible = true;
        _slamWave.Modulate = Colors.White;
        Tween wave = CreateTween();
        wave.TweenProperty(_slamWave, "modulate:a", 0f, 0.3);
        wave.TweenCallback(Callable.From(() => _slamWave.Visible = false));
    }

    private void UpdateHealthLabel()
    {
        Health health = Encounter.Health;
        _healthLabel.Text = $"Mini-Boss {health.CurrentHealth}/{health.MaxHealth}";
    }
}
