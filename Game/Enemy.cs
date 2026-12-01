using Godot;
using Shift.Core;

/// <summary>
/// A basic enemy that walks back and forth and hurts the player on contact.
/// It turns around at walls and at the edge of ledges, using <see cref="Patrol"/> from Shift.Core.
/// When the player comes close it chases them, glows red while winding up, and lunges (<see cref="EnemyAggro"/>).
/// While chasing or lunging it stops at walls and ledge edges instead of turning around or falling off.
/// It flashes when hit, and when its health runs out it is removed and leaves a <see cref="LootDrop"/>.
/// Tuning numbers come from <see cref="EnemyStats"/>; set them per enemy in the Inspector.
/// </summary>
public partial class Enemy : CharacterBody2D
{
    // How far in front of the body's edge the ledge ray looks for floor, in pixels.
    private const float LedgeLookAhead = 4f;

    private const double HitFlashSeconds = 0.15;

    // The glow while winding up a lunge, so the player can see it coming.
    private static readonly Color WindupColor = new(1.8f, 0.45f, 0.45f);

    [Export] public int MaxHealth { get; set; } = EnemyStats.DefaultMaxHealth;
    [Export] public int ContactDamage { get; set; } = EnemyStats.DefaultContactDamage;
    [Export] public float PatrolSpeed { get; set; } = EnemyStats.DefaultPatrolSpeed;

    /// <summary>Combat XP the player earns for defeating this enemy.</summary>
    [Export] public int KillXp { get; set; } = EnemyStats.DefaultKillXp;

    /// <summary>1 to start walking right, -1 to start walking left.</summary>
    [Export(PropertyHint.Enum, "Left:-1,Right:1")] public int StartDirection { get; set; } = 1;

    /// <summary>The scene spawned where the enemy dies. Leave empty for no drop.</summary>
    [Export] public PackedScene? LootScene { get; set; }

    /// <summary>Where the drop appears, relative to the enemy's centre. Default is near its feet.</summary>
    [Export] public Vector2 LootOffset { get; set; } = new(0, 8);

    private RayCast2D _ledgeRay = null!;
    private CanvasItem _visual = null!;
    private Color _baseColor;
    private Tween? _flash;
    private Tween? _windupGlow;
    private bool _dead;
    private Area2D _contactArea = null!;
    private float _halfWidth;

    /// <summary>The stats built from the exported values when the enemy is ready.</summary>
    public EnemyStats Stats { get; private set; } = new();

    /// <summary>Which way the enemy is walking.</summary>
    public Patrol Patrol { get; private set; } = new();

    /// <summary>The chase-and-lunge brain. It decides the speed while the player is near.</summary>
    public EnemyAggro Aggro { get; private set; } = new();

    /// <summary>The way the enemy is moving or facing: the chase direction while after the player, else the patrol's.</summary>
    public int Direction => Aggro.IsAggro ? Aggro.Direction : Patrol.Direction;

    /// <summary>The player to chase. If left empty, the first node in the player group is used.</summary>
    public Player? Target { get; set; }

    /// <summary>The enemy's health. The player's melee swing damages it.</summary>
    public HealthComponent Health { get; private set; } = null!;

    public override void _Ready()
    {
        Stats = new EnemyStats { MaxHealth = MaxHealth, ContactDamage = ContactDamage, PatrolSpeed = PatrolSpeed, KillXp = KillXp };
        Patrol = new Patrol(StartDirection);
        Aggro = new EnemyAggro(Stats);
        Aggro.WindupStarted += OnWindupStarted;
        Aggro.LungeStarted += EndWindupGlow;

        _ledgeRay = GetNode<RayCast2D>("LedgeRay");
        _contactArea = GetNode<Area2D>("ContactArea");
        _visual = GetNode<CanvasItem>("Visual");
        _baseColor = VisualTint.Get(_visual);
        _halfWidth = ((RectangleShape2D)GetNode<CollisionShape2D>("Shape").Shape).Size.X / 2f;

        // The child HealthComponent is ready before this node, so apply our max health and refill.
        Health = GetNode<HealthComponent>(nameof(HealthComponent));
        Health.MaxHealth = Stats.MaxHealth;
        Health.Reset();
        Health.Damaged += OnDamaged;
        Health.Died += OnDied;

        AimLedgeRay();
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_dead)
        {
            return;
        }

        Vector2 velocity = Velocity;

        if (!IsOnFloor())
        {
            velocity.Y += GetGravity().Y * (float)delta;
        }

        UpdateAggro((float)delta);

        // Senses come from the last MoveAndSlide (walls) and the ray (floor ahead).
        // Only count a wall that's in front of us; its normal points back toward the enemy.
        AimLedgeRay();
        bool wallAhead = IsOnWall() && GetWallNormal().X * Direction < 0f;
        bool groundAhead = _ledgeRay.IsColliding();

        if (!Aggro.IsAggro)
        {
            if (Patrol.Update(wallAhead, groundAhead, IsOnFloor()))
            {
                AimLedgeRay();
            }

            velocity.X = Patrol.VelocityX(Stats.PatrolSpeed);
        }
        else
        {
            // After the player: hold position at a wall or a ledge edge instead of turning or falling off.
            bool blocked = wallAhead || (IsOnFloor() && !groundAhead);
            if (blocked)
            {
                Aggro.StopLunge();
            }

            velocity.X = blocked ? 0f : Aggro.VelocityX(Patrol.Direction);
        }
        Velocity = velocity;
        MoveAndSlide();

        // The slime art faces left, so mirror it while walking right.
        if (_visual is AnimatedSprite2D sprite)
        {
            sprite.FlipH = Direction > 0;
        }

        DamageTouchingPlayer();
    }

    /// <summary>Feeds the brain where the player is. A dead or missing player is ignored.</summary>
    private void UpdateAggro(float delta)
    {
        if (Target == null || !IsInstanceValid(Target))
        {
            Target = GetTree().GetFirstNodeInGroup(Player.GroupName) as Player;
        }

        bool hasTarget = Target != null && Target.Health != null && !Target.Health.Health.IsDead;
        Vector2 offset = hasTarget ? Target!.GlobalPosition - GlobalPosition : Vector2.Zero;
        Aggro.Update(delta, hasTarget, offset.X, offset.Y);

        if (Aggro.State != AggroState.WindingUp)
        {
            EndWindupGlow();
        }
    }

    /// <summary>Glows red for the wind-up, the player's warning that a lunge is coming.</summary>
    private void OnWindupStarted()
    {
        _windupGlow?.Kill();
        _windupGlow = CreateTween();
        _windupGlow.TweenProperty(_visual, VisualTint.Property(_visual), WindupColor, Stats.WindupTime);
    }

    private void EndWindupGlow()
    {
        if (_windupGlow == null)
        {
            return;
        }

        _windupGlow.Kill();
        _windupGlow = null;
        VisualTint.Set(_visual, _baseColor);
    }

    /// <summary>Flashes white, then fades back to the normal colour.</summary>
    private void OnDamaged(int amount)
    {
        EndWindupGlow();
        _flash?.Kill();
        _flash = VisualTint.FlashThenFade(this, _visual, _baseColor, HitFlashSeconds);
    }

    /// <summary>
    /// Stops the enemy, leaves the loot drop, and removes the enemy.
    /// This runs in the middle of the player's physics step (during the sword hit),
    /// so the drop is added deferred, after the step finishes.
    /// </summary>
    private void OnDied()
    {
        _dead = true;
        _flash?.Kill();
        _windupGlow?.Kill();

        if (LootScene != null)
        {
            var drop = LootScene.Instantiate<Node2D>();
            drop.Position = Position + LootOffset;
            GetParent().CallDeferred(Node.MethodName.AddChild, drop);
        }

        QueueFree();
    }

    /// <summary>Moves the ledge ray to the front foot, so it checks for floor in the direction the enemy is going.</summary>
    private void AimLedgeRay()
    {
        _ledgeRay.Position = new Vector2(Direction * (_halfWidth + LedgeLookAhead), _ledgeRay.Position.Y);
        _ledgeRay.ForceRaycastUpdate();
    }

    /// <summary>
    /// Hurts the player while they overlap the contact area. Checked every frame, so standing
    /// inside the enemy keeps hurting once the player's invulnerability window ends. A lunge hits harder.
    /// </summary>
    private void DamageTouchingPlayer()
    {
        foreach (Node2D body in _contactArea.GetOverlappingBodies())
        {
            if (body is Player player)
            {
                player.TryTakeHit(Aggro.CurrentDamage);
            }
        }
    }
}
