using Godot;
using Shift.Core;

/// <summary>
/// The player character. Handles running, gravity, jumping, the melee swing, taking hits, skills, gathering, and opening the bank.
/// All tuning numbers come from <see cref="MovementStats"/>, <see cref="MeleeStats"/>,
/// <see cref="Shift.Core.Invulnerability"/>, <see cref="CombatSkill"/>, <see cref="MiningSkill"/>, <see cref="ForagingSkill"/> and <see cref="AgilitySkill"/> in Shift.Core.
/// </summary>
public partial class Player : CharacterBody2D
{
    // How many times per second the sprite blinks while invulnerable.
    private const float BlinkRate = 12f;

    // How long the hurt pose shows after a hit lands, in seconds.
    private const float HurtPoseSeconds = 0.25f;

    // Below this horizontal speed the player counts as standing still for the run animation.
    private const float RunAnimationThreshold = 10f;

    private AnimatedSprite2D _sprite = null!;
    private float _hurtPoseLeft;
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

    // Skills and inventory live in the GameState autoload, not on this node. Changing scenes
    // (hub to rift and back) frees this Player and builds a new one, and progress must survive that.

    /// <summary>All of the player's skills. Stored in <see cref="GameState"/>.</summary>
    public SkillSet Skills => GameState.Instance.Skills;

    /// <summary>The Combat skill. It earns XP by hitting and defeating enemies and scales melee damage.</summary>
    public CombatSkill Combat => GameState.Instance.Combat;

    /// <summary>The Mining skill. It earns XP from ore nodes and makes mining faster.</summary>
    public MiningSkill Mining => GameState.Instance.Mining;

    /// <summary>The Foraging skill. It earns XP from plant and tree nodes and makes foraging faster.</summary>
    public ForagingSkill Foraging => GameState.Instance.Foraging;

    /// <summary>The Agility skill. It earns XP from moving and jumping and makes the player run faster.</summary>
    public AgilitySkill Agility => GameState.Instance.Agility;

    /// <summary>What the player is carrying. Gathered resources go here. Stored in <see cref="GameState"/>.</summary>
    public Inventory Inventory => GameState.Instance.Inventory;

    /// <summary>
    /// True while a menu such as the bank is open. The player then stands still and ignores
    /// move, jump, attack and interact, so clicking a menu button doesn't also swing the sword.
    /// The HUD hides while the player is busy, so it doesn't cover the menu.
    /// </summary>
    public bool IsBusy
    {
        get => _isBusy;
        set
        {
            if (_isBusy == value)
            {
                return;
            }

            _isBusy = value;
            BusyChanged?.Invoke(value);
        }
    }

    /// <summary>Fires when <see cref="IsBusy"/> changes, with the new value.</summary>
    public event System.Action<bool>? BusyChanged;

    private bool _isBusy;

    /// <summary>The weapon upgrade track bought in the hub shop. Stored in <see cref="GameState"/>.</summary>
    public UpgradeTrack Weapon => GameState.Instance.Weapon;

    /// <summary>The armor track in <see cref="GameState"/>. Its tier adds to <see cref="BaseMaxHealth"/>.</summary>
    public UpgradeTrack Armor => GameState.Instance.Armor;

    /// <summary>The tool track in <see cref="GameState"/>. Its tier speeds up gathering.</summary>
    public UpgradeTrack Tools => GameState.Instance.Tools;

    /// <summary>Max health without armor, taken from the HealthComponent in Player.tscn.</summary>
    public int BaseMaxHealth { get; private set; }

    /// <summary>Gather speed multiplier from the current tools (1 = starting tools).</summary>
    public float ToolSpeed => ToolTiers.SpeedFor(Tools);

    /// <summary>
    /// The damage one sword hit deals right now: the base melee damage plus the weapon tier's bonus,
    /// then scaled by Combat level.
    /// </summary>
    public int MeleeDamage => Combat.ScaleMelee(Melee.Stats.WithBonusDamage(Weapon.CurrentBonus)).Damage;

    /// <summary>How fast the player runs right now: the base run speed scaled by Agility level, up to its cap.</summary>
    public float RunSpeed => Agility.ScaleMovement(Stats).RunSpeed;

    public override void _Ready()
    {
        _sprite = GetNode<AnimatedSprite2D>("Sprite");
        Health = GetNode<HealthComponent>(nameof(HealthComponent));
        Health.Died += OnDied;
        BaseMaxHealth = Health.MaxHealth;
        ApplyArmor();
        Armor.Changed += ApplyArmor;
        _swordPivot = GetNode<Node2D>("SwordPivot");
        _sword = GetNode<ColorRect>("SwordPivot/Sword");
        _hitbox = GetNode<Area2D>("SwordPivot/Hitbox");
        _hitboxShape = GetNode<CollisionShape2D>("SwordPivot/Hitbox/CollisionShape2D");

        FitHitboxToSword();
        BindHud();
    }

    public override void _ExitTree()
    {
        // GameState outlives this node, so stop listening when the scene is freed.
        Armor.Changed -= ApplyArmor;
    }

    /// <summary>
    /// Sets max health to the base plus the armor bonus. The HealthComponent's MaxHealth is set too,
    /// so a later <see cref="HealthComponent.Reset"/> (respawning in the hub) keeps the armor.
    /// </summary>
    private void ApplyArmor()
    {
        int maxHealth = ArmorTiers.MaxHealthFor(Armor, BaseMaxHealth);
        Health.MaxHealth = maxHealth;
        Health.Health.SetMaxHealth(maxHealth);
    }

    /// <summary>
    /// Connects the HUD child (in Player.tscn) to this player's health and the skills, inventory and
    /// keep slots in <see cref="GameState"/>. The hub and every rift use this scene, so the HUD shows in both.
    /// </summary>
    private void BindHud()
    {
        Hud? hud = GetNodeOrNull<Hud>("HUD");
        if (hud == null)
        {
            return;
        }

        hud.Bind(Health, Skills, Inventory, GameState.Instance.KeepSlots);
        hud.Visible = !IsBusy;
        BusyChanged += busy => hud.Visible = !busy;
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
        if (!IsBusy && Input.IsActionJustPressed("jump") && IsOnFloor())
        {
            velocity.Y = -Stats.JumpForce;
            Agility.AwardJump();
        }

        // Run: -1 (left), 0 (none or both), or +1 (right). Agility makes the run faster.
        float direction = IsBusy ? 0f : Input.GetAxis("move_left", "move_right");
        velocity.X = direction * RunSpeed;

        Velocity = velocity;
        float startX = GlobalPosition.X;
        MoveAndSlide();

        // Agility XP counts the distance actually moved, so running into a wall earns nothing.
        Agility.AddDistance(Mathf.Abs(GlobalPosition.X - startX));

        UpdateMelee((float)delta);
        UpdateInvulnerability((float)delta);
        UpdateAnimation((float)delta);

        if (!IsBusy && Input.IsActionJustPressed("interact"))
        {
            TryInteract();
        }
    }

    /// <summary>
    /// Interacts with whatever is in range. A bank chest in range opens first, then a shop stall, then a rift is entered
    /// or a rift exit is used; otherwise the player starts gathering from the closest resource node, using the skill that node asks for.
    /// Returns the gather result, or null if nothing was gathered.
    /// </summary>
    public GatherStartResult? TryInteract()
    {
        BankChest? chest = FindBankChestInRange();
        if (chest != null)
        {
            chest.Open(Inventory);
            return null;
        }

        ShopStall? stall = FindShopStallInRange();
        if (stall != null)
        {
            stall.Open(Inventory);
            return null;
        }

        Rift? rift = FindRiftInRange();
        if (rift != null)
        {
            rift.Enter();
            return null;
        }

        RiftExit? exit = FindRiftExitInRange();
        if (exit != null)
        {
            exit.Leave();
            return null;
        }

        ResourceNodeView? node = FindClosestNodeInRange();
        if (node == null)
        {
            return null;
        }

        if (!Skills.TryGet(node.SkillName, out Skill? skill) || skill == null)
        {
            GD.Print($"You don't have the {node.SkillName} skill.");
            return null;
        }

        GatherStartResult result = node.TryStartGather(skill, Inventory, ToolSpeed);
        switch (result)
        {
            case GatherStartResult.Started:
                GD.Print($"{node.ActionVerb} started ({node.Node.GatherTimeFor(skill):0.0}s at {skill.Name} {skill.Level})");
                break;
            case GatherStartResult.InventoryFull:
                GD.Print("Your inventory is full.");
                break;
            case GatherStartResult.Depleted:
                GD.Print($"That node is depleted. It respawns in {Mathf.CeilToInt(node.Node.RespawnTimeLeft)}s.");
                break;
        }

        return result;
    }

    private BankChest? FindBankChestInRange()
    {
        foreach (Node candidate in GetTree().GetNodesInGroup(BankChest.GroupName))
        {
            if (candidate is BankChest chest && chest.PlayerInRange)
            {
                return chest;
            }
        }

        return null;
    }

    private ShopStall? FindShopStallInRange()
    {
        foreach (Node candidate in GetTree().GetNodesInGroup(ShopStall.GroupName))
        {
            if (candidate is ShopStall stall && stall.PlayerInRange)
            {
                return stall;
            }
        }

        return null;
    }

    private Rift? FindRiftInRange()
    {
        foreach (Node candidate in GetTree().GetNodesInGroup(Rift.GroupName))
        {
            if (candidate is Rift rift && rift.PlayerInRange)
            {
                return rift;
            }
        }

        return null;
    }

    private RiftExit? FindRiftExitInRange()
    {
        foreach (Node candidate in GetTree().GetNodesInGroup(RiftExit.GroupName))
        {
            if (candidate is RiftExit exit && exit.PlayerInRange)
            {
                return exit;
            }
        }

        return null;
    }

    private ResourceNodeView? FindClosestNodeInRange()
    {
        ResourceNodeView? closest = null;
        float closestDistance = float.MaxValue;

        foreach (Node candidate in GetTree().GetNodesInGroup(ResourceNodeView.GroupName))
        {
            if (candidate is not ResourceNodeView node || !node.PlayerInRange)
            {
                continue;
            }

            float distance = GlobalPosition.DistanceSquaredTo(node.GlobalPosition);
            if (distance < closestDistance)
            {
                closest = node;
                closestDistance = distance;
            }
        }

        return closest;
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
        _hurtPoseLeft = HurtPoseSeconds;
        GD.Print($"Player hit for {damage}. Health: {Health.Health.CurrentHealth}/{Health.Health.MaxHealth}");
        return true;
    }

    /// <summary>
    /// Dying in a rift takes the death penalty and sends the player back to the hub.
    /// Nothing in the hub can kill the player, but if something does, health just refills.
    /// </summary>
    private void OnDied()
    {
        if (SceneTransition.Instance.Travel.IsInRift)
        {
            // Stand still and ignore input during the fade out.
            IsBusy = true;
            SceneTransition.Instance.DieInRift();
        }
        else
        {
            Health.Reset();
        }
    }

    private void UpdateInvulnerability(float delta)
    {
        Invulnerability.Update(delta);

        // Blink by fading the sprite on and off while hits are being ignored.
        bool dim = Invulnerability.IsActive && (int)(Invulnerability.TimeLeft * BlinkRate) % 2 == 0;
        _sprite.Modulate = dim ? new Color(1, 1, 1, 0.3f) : Colors.White;
    }

    /// <summary>
    /// Picks the sprite animation from what the body is doing: hurt just after a hit, jump (rising or
    /// falling frame) in the air, run while moving on the floor, otherwise idle. Only the look changes;
    /// movement and collision don't depend on it.
    /// </summary>
    private void UpdateAnimation(float delta)
    {
        _hurtPoseLeft = Mathf.Max(_hurtPoseLeft - delta, 0f);

        if (Mathf.Abs(Velocity.X) > RunAnimationThreshold)
        {
            _sprite.FlipH = Velocity.X < 0f;
        }

        if (_hurtPoseLeft > 0f)
        {
            Play("hurt");
        }
        else if (!IsOnFloor())
        {
            Play("jump");
            _sprite.Frame = Velocity.Y < 0f ? 0 : 1;
        }
        else
        {
            Play(Mathf.Abs(Velocity.X) > RunAnimationThreshold ? "run" : "idle");
        }
    }

    private void Play(string animation)
    {
        if (_sprite.Animation != animation)
        {
            _sprite.Play(animation);
        }
    }

    private void UpdateMelee(float delta)
    {
        Melee.Update(delta);

        if (!IsBusy && Input.IsActionJustPressed("attack"))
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
            else if (body is MiniBoss)
            {
                // Hit XP only. The boss gives its big kill bonus itself, with the loot roll.
                Combat.AwardHit();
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
