using Godot;
using Shift.Core;

/// <summary>
/// A basic enemy that walks back and forth and hurts the player on contact.
/// It turns around at walls and at the edge of ledges, using <see cref="Patrol"/> from Shift.Core.
/// It flashes when hit, and when its health runs out it is removed and leaves a <see cref="LootDrop"/>.
/// Tuning numbers come from <see cref="EnemyStats"/>; set them per enemy in the Inspector.
/// </summary>
public partial class Enemy : CharacterBody2D
{
    // How far in front of the body's edge the ledge ray looks for floor, in pixels.
    private const float LedgeLookAhead = 4f;

    private const double HitFlashSeconds = 0.15;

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
    private bool _dead;
    private Area2D _contactArea = null!;
    private float _halfWidth;

    /// <summary>The stats built from the exported values when the enemy is ready.</summary>
    public EnemyStats Stats { get; private set; } = new();

    /// <summary>Which way the enemy is walking.</summary>
    public Patrol Patrol { get; private set; } = new();

    /// <summary>The enemy's health. The player's melee swing damages it.</summary>
    public HealthComponent Health { get; private set; } = null!;

    public override void _Ready()
    {
        Stats = new EnemyStats { MaxHealth = MaxHealth, ContactDamage = ContactDamage, PatrolSpeed = PatrolSpeed, KillXp = KillXp };
        Patrol = new Patrol(StartDirection);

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

        // Senses come from the last MoveAndSlide (walls) and the ray (floor ahead).
        // Only count a wall that's in front of us; its normal points back toward the enemy.
        bool wallAhead = IsOnWall() && GetWallNormal().X * Patrol.Direction < 0f;
        bool groundAhead = _ledgeRay.IsColliding();

        if (Patrol.Update(wallAhead, groundAhead, IsOnFloor()))
        {
            AimLedgeRay();
        }

        velocity.X = Patrol.VelocityX(Stats.PatrolSpeed);
        Velocity = velocity;
        MoveAndSlide();

        // The slime art faces left, so mirror it while walking right.
        if (_visual is AnimatedSprite2D sprite)
        {
            sprite.FlipH = Patrol.Direction > 0;
        }

        DamageTouchingPlayer();
    }

    /// <summary>Flashes white, then fades back to the normal colour.</summary>
    private void OnDamaged(int amount)
    {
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

        if (LootScene != null)
        {
            var drop = LootScene.Instantiate<Node2D>();
            drop.Position = Position + LootOffset;
            GetParent().CallDeferred(Node.MethodName.AddChild, drop);
        }

        QueueFree();
    }

    /// <summary>Moves the ledge ray to the front foot, so it checks for floor in the walking direction.</summary>
    private void AimLedgeRay()
    {
        _ledgeRay.Position = new Vector2(Patrol.Direction * (_halfWidth + LedgeLookAhead), _ledgeRay.Position.Y);
        _ledgeRay.ForceRaycastUpdate();
    }

    /// <summary>
    /// Hurts the player while they overlap the contact area. Checked every frame, so standing
    /// inside the enemy keeps hurting once the player's invulnerability window ends.
    /// </summary>
    private void DamageTouchingPlayer()
    {
        foreach (Node2D body in _contactArea.GetOverlappingBodies())
        {
            if (body is Player player)
            {
                player.TryTakeHit(Stats.ContactDamage);
            }
        }
    }
}
