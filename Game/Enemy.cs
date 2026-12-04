using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Shift.Core;

/// <summary>
/// A basic enemy that walks back and forth and hurts the player on contact.
/// It turns around at walls and at the edge of ledges, using <see cref="Patrol"/> from Shift.Core.
/// When the player comes close it chases them, glows red while winding up, and lunges (<see cref="EnemyAggro"/>).
/// While chasing or lunging it stops at walls and ledge edges instead of turning around or falling off.
/// It flashes when hit, and when its health runs out it is removed and leaves a <see cref="LootDrop"/>.
/// Tuning numbers come from <see cref="EnemyStats"/>; set them per enemy in the Inspector.
/// A subclass can swap the brain (see <see cref="Spitter"/>) by overriding <see cref="SetUpBrain"/>, <see cref="UpdateBrain"/>,
/// <see cref="IsAggro"/>, <see cref="AggroDirection"/>, <see cref="AggroVelocityX"/> and <see cref="TouchDamage"/>.
/// Setting <see cref="Elite"/> before the enemy enters the tree makes it an elite (<see cref="EliteModifiers"/>): its
/// stats are scaled, it glows and shows its affix name, it bursts or heals for the Explosive and Vampiric affixes, and
/// it drops an extra loot roll.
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

    /// <summary>The real-loot scene an elite's extra roll drops as. Defaults to ItemPickup.tscn.</summary>
    [Export] public PackedScene? PickupScene { get; set; }

    /// <summary>
    /// Makes this enemy an elite. Set it before the enemy is added to the tree; null (the default) is a normal enemy.
    /// </summary>
    public EliteModifiers? Elite { get; set; }

    /// <summary>True for an elite enemy.</summary>
    public bool IsElite => Elite != null;

    /// <summary>The elite glow and name label, or null for a normal enemy.</summary>
    public EliteAura? Aura { get; private set; }

    /// <summary>Health a Vampiric elite has healed from its hits so far. Handy for checks and tests.</summary>
    public int HealedFromHits { get; private set; }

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

    /// <summary>The way the enemy is facing: toward the player while after them, else the patrol's direction.</summary>
    public virtual int Direction => IsAggro ? AggroDirection : Patrol.Direction;

    /// <summary>True for a flying enemy: no gravity or ledge checks, and the brain sets the full velocity.</summary>
    protected virtual bool Flies => false;

    /// <summary>The velocity a flying enemy wants this frame. Only used when <see cref="Flies"/> is true.</summary>
    protected virtual Vector2 FlightVelocity() => Vector2.Zero;

    /// <summary>True while the brain is after the player, so the patrol is ignored.</summary>
    protected virtual bool IsAggro => Aggro.IsAggro;

    /// <summary>The way the brain faces while after the player: 1 right, -1 left.</summary>
    protected virtual int AggroDirection => Aggro.Direction;

    /// <summary>True while the brain is winding up an attack; the glow is cleared once this turns false.</summary>
    protected virtual bool IsWindingUp => Aggro.State == AggroState.WindingUp;

    /// <summary>Damage touching the player deals right now.</summary>
    protected virtual int TouchDamage => Aggro.CurrentDamage;

    /// <summary>The player's offset from this enemy (player minus enemy), updated each physics frame.</summary>
    protected Vector2 TargetOffset { get; private set; }

    /// <summary>The player to chase. If left empty, the first node in the player group is used.</summary>
    public Player? Target { get; set; }

    /// <summary>The enemy's health. The player's melee swing damages it.</summary>
    public HealthComponent Health { get; private set; } = null!;

    public override void _Ready()
    {
        if (Elite != null)
        {
            // Scale the exported numbers first, so every stats record built from them (and the brains) sees the elite values.
            MaxHealth = Elite.ScaleHealth(MaxHealth);
            PatrolSpeed = Elite.ScaleSpeed(PatrolSpeed);
            KillXp = Elite.ScaleXp(KillXp);
        }

        Stats = new EnemyStats { MaxHealth = MaxHealth, ContactDamage = ContactDamage, PatrolSpeed = PatrolSpeed, KillXp = KillXp };
        Stats = Stats with { LungeSpeed = EliteSpeed(Stats.LungeSpeed) };
        Patrol = new Patrol(StartDirection);
        SetUpBrain();

        _ledgeRay = GetNode<RayCast2D>("LedgeRay");
        _contactArea = GetNode<Area2D>("ContactArea");
        _visual = GetNode<CanvasItem>("Visual");
        GroundMovement.Apply(this);
        _baseColor = VisualTint.Get(_visual);
        Vector2 bodySize = ((RectangleShape2D)GetNode<CollisionShape2D>("Shape").Shape).Size;
        _halfWidth = bodySize.X / 2f;
        if (Elite != null)
        {
            MarkAsElite(bodySize);
        }

        // The child HealthComponent is ready before this node, so apply our max health and refill.
        Health = GetNode<HealthComponent>(nameof(HealthComponent));
        Health.MaxHealth = Stats.MaxHealth;
        Health.Reset();
        Health.Damaged += OnDamaged;
        Health.Died += OnDied;

        AimLedgeRay(Direction);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_dead)
        {
            return;
        }

        if (Flies)
        {
            FlyStep((float)delta);
            return;
        }

        Vector2 velocity = Velocity;

        if (!IsOnFloor())
        {
            velocity.Y += GetGravity().Y * (float)delta;
        }

        UpdateAggro((float)delta);

        if (!IsAggro)
        {
            Sense(Patrol.Direction, out bool wallAhead, out bool groundAhead);
            if (Patrol.Update(wallAhead, groundAhead, IsOnFloor()))
            {
                AimLedgeRay(Patrol.Direction);
            }

            velocity.X = Patrol.VelocityX(Stats.PatrolSpeed);
        }
        else
        {
            // After the player: check the way the enemy wants to move (backwards for a Spitter backing off),
            // and hold position at a wall or a ledge edge instead of turning or falling off.
            float wanted = AggroVelocityX(Patrol.Direction);
            int moveDirection = wanted != 0f ? MathF.Sign(wanted) : Direction;
            Sense(moveDirection, out bool wallAhead, out bool groundAhead);
            bool blocked = wallAhead || (IsOnFloor() && !groundAhead);
            if (blocked)
            {
                OnBlocked();
            }

            velocity.X = blocked ? 0f : wanted;
        }
        Velocity = velocity;
        MoveAndSlide();

        // The drawn art faces the way the enemy is going and strides while it moves.
        if (_visual is EnemyArt art)
        {
            art.Facing = Direction;
            art.Moving = Mathf.Abs(Velocity.X) > 5f;
        }

        DamageTouchingPlayer();
    }

    /// <summary>
    /// One physics step for a flying enemy: no gravity and no ledge checks. The brain sets the whole velocity
    /// (<see cref="FlightVelocity"/>); bumping into a wall, floor or ceiling the way it is flying calls <see cref="OnBlocked"/>.
    /// </summary>
    private void FlyStep(float delta)
    {
        UpdateAggro(delta);
        Vector2 wanted = FlightVelocity();

        // Contacts come from the last MoveAndSlide. Only count what is in the way of where it wants to go.
        bool blocked = (IsOnWall() && GetWallNormal().X * wanted.X < 0f)
            || (IsOnFloor() && wanted.Y > 0f)
            || (IsOnCeiling() && wanted.Y < 0f);
        if (blocked)
        {
            OnBlocked();
            wanted = FlightVelocity();
        }

        Velocity = wanted;
        MoveAndSlide();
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
        TargetOffset = hasTarget ? Target!.GlobalPosition - GlobalPosition : Vector2.Zero;
        UpdateBrain(delta, hasTarget, TargetOffset);

        if (!IsWindingUp)
        {
            EndWindupGlow();
        }
    }

    /// <summary>A speed scaled for an elite (faster for Swift); unchanged for a normal enemy.</summary>
    protected float EliteSpeed(float speed) => Elite?.ScaleSpeed(speed) ?? speed;

    /// <summary>
    /// Called when one of this enemy's attacks (touch, lunge, swoop or shot) lands on the player.
    /// A Vampiric elite heals part of the damage.
    /// </summary>
    protected void OnHitPlayer(int damage)
    {
        if (!IsInstanceValid(this) || _dead || Elite == null)
        {
            return;
        }

        int heal = Elite.HealFromHit(damage);
        if (heal <= 0 || Health.Health.IsDead)
        {
            return;
        }

        int before = Health.Health.CurrentHealth;
        Health.Health.Heal(heal);
        HealedFromHits += Health.Health.CurrentHealth - before;
    }

    /// <summary>Gives the enemy its elite glow, name label and a light tint in the affix colour.</summary>
    private void MarkAsElite(Vector2 bodySize)
    {
        Aura = new EliteAura();
        Aura.Setup(Elite!, (Mathf.Max(bodySize.X, bodySize.Y) / 2f) + 10f, (bodySize.Y / 2f) + 16f);
        AddChild(Aura);

        _baseColor = _baseColor.Lerp(EliteAura.ColorFor(Elite!.Affix) * 1.3f, 0.35f);
        VisualTint.Set(_visual, _baseColor);
    }

    /// <summary>Builds the brain from <see cref="Stats"/>. The base enemy uses <see cref="EnemyAggro"/> (chase and lunge).</summary>
    protected virtual void SetUpBrain()
    {
        Aggro = new EnemyAggro(Stats);
        Aggro.WindupStarted += () => StartWindupGlow(Stats.WindupTime);
        Aggro.LungeStarted += EndWindupGlow;
    }

    /// <summary>Feeds the brain one frame. <paramref name="offset"/> is the player's position minus the enemy's.</summary>
    protected virtual void UpdateBrain(float delta, bool hasTarget, Vector2 offset) =>
        Aggro.Update(delta, hasTarget, offset.X, offset.Y);

    /// <summary>The sideways speed the brain wants while after the player.</summary>
    protected virtual float AggroVelocityX(int patrolDirection) => Aggro.VelocityX(patrolDirection);

    /// <summary>Called when a wall or ledge edge stops the enemy while it is after the player.</summary>
    protected virtual void OnBlocked() => Aggro.StopLunge();

    /// <summary>Glows red over <paramref name="seconds"/>, the player's warning that an attack is coming.</summary>
    protected void StartWindupGlow(float seconds)
    {
        _windupGlow?.Kill();
        _windupGlow = CreateTween();
        _windupGlow.TweenProperty(_visual, VisualTint.Property(_visual), WindupColor, seconds);
    }

    /// <summary>Stops the wind-up glow and goes back to the normal colour.</summary>
    protected void EndWindupGlow()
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
    protected virtual void OnDied()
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

        if (Elite != null)
        {
            DropEliteLoot();
            if (Elite.Explodes)
            {
                Explode();
            }
        }

        QueueFree();
    }

    /// <summary>The elite's extra loot roll, dropped as real pickups next to the normal drop.</summary>
    private void DropEliteLoot()
    {
        PickupScene ??= GD.Load<PackedScene>("res://ItemPickup.tscn");
        IReadOnlyList<Shift.Core.LootDrop> loot = Elite!.RollExtraLoot();
        for (int i = 0; i < loot.Count; i++)
        {
            ItemPickup pickup = PickupScene.Instantiate<ItemPickup>();
            pickup.Setup(new LootPickup(loot[i]));
            pickup.Name = $"{Name}_EliteLoot{i}";
            pickup.Position = Position + LootOffset + new Vector2(18 + (i * 16), -8);
            GetParent().CallDeferred(Node.MethodName.AddChild, pickup);
        }

        GD.Print($"Elite {Elite.Name} {Name} dropped {string.Join(", ", loot.Select(d => $"{d.Quantity} {d.Item.Name}"))}.");
    }

    /// <summary>The Explosive elite's death burst: a flash, and damage to the player if they are in range.</summary>
    private void Explode()
    {
        var burst = new EliteBurst { Name = $"{Name}_Burst", Position = Position };
        GetParent().CallDeferred(Node.MethodName.AddChild, burst);

        Player? player = Target != null && IsInstanceValid(Target)
            ? Target
            : GetTree().GetFirstNodeInGroup(Player.GroupName) as Player;
        if (player == null || player.Health == null)
        {
            return;
        }

        Vector2 offset = player.GlobalPosition - GlobalPosition;
        int damage = Elite!.BlastDamageAt(offset.X, offset.Y);
        if (damage > 0 && player.TryTakeHit(damage))
        {
            GD.Print($"Explosive elite burst hit the player for {damage}.");
        }
    }

    /// <summary>Moves the ledge ray to the front foot, so it checks for floor in <paramref name="direction"/>.</summary>
    private void AimLedgeRay(int direction)
    {
        _ledgeRay.Position = new Vector2(direction * (_halfWidth + LedgeLookAhead), _ledgeRay.Position.Y);
        _ledgeRay.ForceRaycastUpdate();
    }

    /// <summary>
    /// What is ahead in <paramref name="direction"/>. Walls come from the last MoveAndSlide; only a wall in front
    /// counts (its normal points back toward the enemy). Floor ahead comes from the ledge ray.
    /// </summary>
    private void Sense(int direction, out bool wallAhead, out bool groundAhead)
    {
        AimLedgeRay(direction);
        wallAhead = IsOnWall() && GetWallNormal().X * direction < 0f;
        groundAhead = _ledgeRay.IsColliding();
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
                int damage = TouchDamage;
                if (player.TryTakeHit(damage))
                {
                    OnHitPlayer(damage);
                }
            }
        }
    }
}
