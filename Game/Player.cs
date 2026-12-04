using System.Collections.Generic;
using Godot;
using Shift.Core;

/// <summary>
/// The player character. Handles running, gravity, jumping, the dash, climbing, the hub teleport, the melee swing,
/// taking hits, skills, gathering, and opening the bank.
/// All tuning numbers come from <see cref="MovementStats"/>, <see cref="DashStats"/>, <see cref="ClimbStats"/>,
/// <see cref="MeleeStats"/>, <see cref="RangedStats"/>, <see cref="Shift.Core.Invulnerability"/>, <see cref="Shift.Core.HubTeleport"/>,
/// <see cref="CombatSkill"/>, <see cref="MiningSkill"/>, <see cref="ForagingSkill"/> and <see cref="AgilitySkill"/> in Shift.Core.
/// </summary>
/// <remarks>
/// Controls: A/D run, Space jump, W/S climb (on vines and ladders), Shift dash toward the held keys,
/// H hub teleport, E interact, left click swing, right click shoot.
/// </remarks>
public partial class Player : CharacterBody2D
{
    // How many times per second the sprite blinks while invulnerable.
    private const float BlinkRate = 12f;

    // How long the hurt pose shows after a hit lands, in seconds.
    private const float HurtPoseSeconds = 0.25f;

    // Below this horizontal speed the player counts as standing still for the run animation.
    private const float RunAnimationThreshold = 10f;

    // How many fading copies of the sprite a dash leaves along its path.
    private const int DashGhosts = 4;

    private static readonly Color DashGhostColor = new(0.55f, 0.85f, 1f, 0.55f);
    private static readonly Color ChannelColor = new(0.75f, 0.55f, 1f);

    private AnimatedSprite2D _sprite = null!;
    private float _hurtPoseLeft;
    private Node2D _swordPivot = null!;
    private ColorRect _sword = null!;
    private Area2D _hitbox = null!;
    private CollisionShape2D _hitboxShape = null!;
    private ProgressBar _channelBar = null!;
    private Hud? _hud;
    private int _climbZones;
    private int _facing = 1;

    // Direction of the current swing in radians, locked when the swing starts
    // so moving the mouse mid-swing doesn't bend the arc.
    private float _aim;

    /// <summary>
    /// The current movement stats. Upgrades can swap this for a modified copy,
    /// for example <c>Stats = Stats.WithRunSpeedMultiplier(1.2f)</c>.
    /// </summary>
    public MovementStats Stats { get; set; } = new();

    /// <summary>The name of the group the player joins, so enemies can find them.</summary>
    public const string GroupName = "player";

    /// <summary>The dash (Shift): a short teleport toward the held keys, with a cooldown.</summary>
    public Dash Dash { get; } = new();

    /// <summary>The size of the player's collision box (32 x 48), used to find clear spots to place them.</summary>
    public Vector2 BodySize => ((RectangleShape2D)GetNode<CollisionShape2D>("CollisionShape2D").Shape).Size;

    /// <summary>The double jump: one more jump in the air, given back on landing or grabbing a wall.</summary>
    public AirJumps AirJumps { get; } = new();

    /// <summary>Climbing marked walls with W and S.</summary>
    public Climbing Climbing { get; } = new();

    /// <summary>True while the player's body overlaps a climbable wall.</summary>
    public bool TouchingClimbable => _climbZones > 0;

    /// <summary>-1 when facing left, +1 when facing right. A dash with no keys held goes this way.</summary>
    public int Facing => _facing;

    /// <summary>The melee swing: timing, cooldown, and one hit per target per swing.</summary>
    public MeleeAttack Melee { get; private set; } = new(new MeleeStats());

    /// <summary>The ranged shot (right click): its stats and cooldown.</summary>
    public RangedAttack Ranged { get; private set; } = new(new RangedStats());

    /// <summary>The scene spawned for each ranged shot (Projectile.tscn).</summary>
    [Export] public PackedScene? ProjectileScene { get; set; }

    /// <summary>The scene spawned at the sword tip on every swing (SwordWave.tscn). Leave empty for no wave.</summary>
    [Export] public PackedScene? SwordWaveScene { get; set; }

    // Bodies already hurt by the current swing, by the blade or its wave, so one swing never hits a target twice.
    private HashSet<Node2D> _swingTargets = new();

    // How far from the aim point at the shoulder a shot appears, so it starts just in front of the player.
    private const float ShotSpawnDistance = 18f;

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

    /// <summary>The Agility skill. It earns XP from moving, climbing, jumping and dashing, and makes the player run faster.</summary>
    public AgilitySkill Agility => GameState.Instance.Agility;

    /// <summary>The hub teleport (H). Stored in <see cref="GameState"/> so its cooldown survives scene changes.</summary>
    public HubTeleport HubTeleport => GameState.Instance.HubTeleport;

    /// <summary>The mini tutorial (in <see cref="GameState"/>). The player tells it about each action it teaches.</summary>
    public Tutorial Tutorial => GameState.Instance.Tutorial;

    /// <summary>What the player is carrying. Gathered resources go here. Stored in <see cref="GameState"/>.</summary>
    public Inventory Inventory => GameState.Instance.Inventory;

    /// <summary>
    /// True while a menu such as the bank is open. The player then stands still and ignores
    /// move, jump, dash, attack and interact, so clicking a menu button doesn't also swing the sword.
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
            if (!value)
            {
                _freedOnPhysicsFrame = Engine.GetPhysicsFrames();
            }

            BusyChanged?.Invoke(value);
        }
    }

    /// <summary>
    /// Physics steps after a panel closes during which interact and attack presses are ignored. The key that closed
    /// the panel (E on the last dialogue line, a click) can still read as "just pressed" on the next step, and would
    /// otherwise open the same thing again or swing the sword.
    /// </summary>
    private const ulong PressGraceSteps = 3;

    private ulong _freedOnPhysicsFrame;

    /// <summary>True right after a panel closed, while the press that closed it must not count again.</summary>
    private bool JustFreed => _freedOnPhysicsFrame > 0 && Engine.GetPhysicsFrames() - _freedOnPhysicsFrame < PressGraceSteps;

    /// <summary>True when <paramref name="action"/> was just pressed and may be used (not busy, not the closing press).</summary>
    private bool FreshPress(string action) => !IsBusy && !JustFreed && Input.IsActionJustPressed(action);

    /// <summary>Fires when <see cref="IsBusy"/> changes, with the new value.</summary>
    public event System.Action<bool>? BusyChanged;

    private bool _isBusy;

    /// <summary>The weapon upgrade track bought in the hub shop. Stored in <see cref="GameState"/>.</summary>
    public UpgradeTrack Weapon => GameState.Instance.Weapon;

    /// <summary>The ranged weapon track bought in the hub shop. Stored in <see cref="GameState"/>.</summary>
    public UpgradeTrack RangedWeapon => GameState.Instance.RangedWeapon;

    /// <summary>The armor track in <see cref="GameState"/>. Its tier adds to <see cref="BaseMaxHealth"/>.</summary>
    public UpgradeTrack Armor => GameState.Instance.Armor;

    /// <summary>Permanent power-ups from special rifts, stored in <see cref="GameState"/>.</summary>
    public PowerUps PowerUps => GameState.Instance.PowerUps;

    /// <summary>The tool track in <see cref="GameState"/>. Its tier speeds up gathering.</summary>
    public UpgradeTrack Tools => GameState.Instance.Tools;

    /// <summary>Max health without armor, taken from the HealthComponent in Player.tscn.</summary>
    public int BaseMaxHealth { get; private set; }

    /// <summary>Gather speed multiplier from the current tools (1 = starting tools).</summary>
    public float ToolSpeed => ToolTiers.SpeedFor(Tools);

    /// <summary>Permanent gear crafted at the workbench, stored in <see cref="GameState"/>.</summary>
    public CraftedGear CraftedGear => GameState.Instance.CraftedGear;

    /// <summary>Gather speed for a node of this skill: the tools, times the Iron Pickaxe's bonus when mining.</summary>
    public float GatherSpeedFor(string skillName) =>
        skillName == MiningSkill.SkillName ? ToolSpeed * CraftedGear.MiningSpeedMultiplier : ToolSpeed;

    /// <summary>
    /// The damage one sword hit deals right now: the base melee damage plus the weapon tier's bonus and
    /// the Damage power-ups and the crafted Whetstone, then scaled by Combat level.
    /// </summary>
    public int MeleeDamage =>
        Combat.ScaleMelee(Melee.Stats.WithBonusDamage(Weapon.CurrentBonus + PowerUps.BonusDamage + CraftedGear.BonusDamage)).Damage;

    /// <summary>
    /// The damage one ranged shot deals right now: the base shot damage plus the ranged weapon tier's bonus and
    /// the crafted Whetstone, then scaled by Combat level. Damage power-ups are melee only.
    /// </summary>
    public int RangedDamage =>
        Combat.ScaleRanged(Ranged.Stats.WithBonusDamage(RangedWeapon.CurrentBonus + CraftedGear.BonusDamage)).Damage;

    /// <summary>
    /// How fast the player runs right now: the base run speed scaled by Agility level (up to its cap),
    /// then by the Movement power-ups.
    /// </summary>
    public float RunSpeed => Agility.ScaleMovement(Stats).RunSpeed * PowerUps.SpeedMultiplier;

    public override void _Ready()
    {
        AddToGroup(GroupName);
        _sprite = GetNode<AnimatedSprite2D>("Sprite");
        Health = GetNode<HealthComponent>(nameof(HealthComponent));
        Health.Died += OnDied;
        BaseMaxHealth = Health.MaxHealth;
        ApplyArmor();
        Armor.Changed += ApplyArmor;
        PowerUps.Changed += ApplyArmor;
        ApplyCraftedGear();
        CraftedGear.Changed += ApplyCraftedGear;
        GameState.Instance.MilestoneUnlocked += OnMilestoneUnlocked;
        _swordPivot = GetNode<Node2D>("SwordPivot");
        _sword = GetNode<ColorRect>("SwordPivot/Sword");
        _hitbox = GetNode<Area2D>("SwordPivot/Hitbox");
        _hitboxShape = GetNode<CollisionShape2D>("SwordPivot/Hitbox/CollisionShape2D");

        FitHitboxToSword();
        BuildChannelBar();
        BindHud();
    }

    public override void _ExitTree()
    {
        // GameState outlives this node, so stop listening when the scene is freed.
        Armor.Changed -= ApplyArmor;
        PowerUps.Changed -= ApplyArmor;
        CraftedGear.Changed -= ApplyCraftedGear;
        GameState.Instance.MilestoneUnlocked -= OnMilestoneUnlocked;

        // Leaving the scene (a gate, a rift, a death) stops a channel that hasn't finished.
        HubTeleport.Cancel();
    }

    /// <summary>
    /// Sets max health to the base plus the armor bonus and the Health power-ups. The HealthComponent's
    /// MaxHealth is set too, so a later <see cref="HealthComponent.Reset"/> (respawning in the hub) keeps them.
    /// </summary>
    private void ApplyArmor()
    {
        int maxHealth = ArmorTiers.MaxHealthFor(Armor, BaseMaxHealth) + PowerUps.BonusMaxHealth;
        Health.MaxHealth = maxHealth;
        Health.Health.SetMaxHealth(maxHealth);
    }

    /// <summary>Applies crafted gear that changes the player's own abilities (the Rift Boots' shorter dash cooldown).</summary>
    private void ApplyCraftedGear() => Dash.CooldownMultiplier = CraftedGear.DashCooldownMultiplier;

    private void OnMilestoneUnlocked(Milestone milestone) =>
        _hud?.ShowToast($"{milestone.Requirement} reached! New recipe: {GameState.RecipeName(milestone.RecipeId)}");

    /// <summary>
    /// Uses the strongest healing item carried (Q): a Glowcap Tonic before a Healing Salve.
    /// Returns the item used, or null when health is full or there is nothing to use.
    /// </summary>
    public Item? TryUseHealingItem()
    {
        Item? used = Consumables.TryUseBestHealing(Inventory, Health.Health);
        if (used != null)
        {
            _hud?.ShowToast($"Used {used.Name} (+{Consumables.HealAmount(used)} health)");
        }
        else if (Consumables.BestHealing(Inventory) == null)
        {
            _hud?.ShowToast("No healing items. Craft them at the workbench");
        }

        return used;
    }

    /// <summary>
    /// Connects the HUD child (in Player.tscn) to this player's health and the skills, inventory and
    /// keep slots in <see cref="GameState"/>. The hub, every area and every rift use this scene, so the HUD shows in all.
    /// </summary>
    private void BindHud()
    {
        _hud = GetNodeOrNull<Hud>("HUD");
        if (_hud == null)
        {
            return;
        }

        _hud.Bind(Health, Skills, Inventory, GameState.Instance.KeepSlots);
        _hud.BindAbilities(Dash, HubTeleport, Ranged);
        _hud.BindToggle(GameState.Instance.HudToggle);
        _hud.BindTutorial(Tutorial);
        _hud.Visible = !IsBusy;
        BusyChanged += busy => _hud.Visible = !busy;
    }

    // Steps left to grab a wall the player has just been placed on (see GrabWallOnArrival).
    private int _grabOnArrivalSteps;

    /// <summary>
    /// Holds on to the climbable wall the player has just been placed on, instead of falling, for example when they
    /// arrive at the top of a shaft. The wall is found over the next few physics steps.
    /// </summary>
    public void GrabWallOnArrival() => _grabOnArrivalSteps = 10;

    /// <summary>Called by a <see cref="ClimbZone"/> when the player's body starts touching it.</summary>
    public void EnterClimbZone() => _climbZones++;

    /// <summary>Called by a <see cref="ClimbZone"/> when the player's body stops touching it.</summary>
    public void ExitClimbZone() => _climbZones = Mathf.Max(_climbZones - 1, 0);

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        Dash.Update(dt);

        bool busy = IsBusy;
        float inputX = busy ? 0f : Input.GetAxis("move_left", "move_right");
        float inputY = busy ? 0f : Input.GetAxis("move_up", "move_down");
        bool jumpPressed = !busy && Input.IsActionJustPressed("jump");
        if (inputX != 0f)
        {
            Tutorial.ReportMove(dt);
        }
        if (Mathf.Abs(inputX) > 0.1f)
        {
            _facing = inputX < 0 ? -1 : 1;
        }

        if (_grabOnArrivalSteps > 0)
        {
            _grabOnArrivalSteps--;
            if (TouchingClimbable)
            {
                Climbing.Grab();
                _grabOnArrivalSteps = 0;
            }
        }

        ClimbStep climb = Climbing.Update(TouchingClimbable, inputX, inputY, jumpPressed, IsOnFloor());
        Vector2 velocity = Velocity;

        if (climb.IsClimbing)
        {
            // Holding the wall: no gravity, W/S move up and down, A/D move slowly sideways.
            velocity = new Vector2(climb.VelocityX, climb.VelocityY);
            Dash.Refill();
            AirJumps.Refill();
        }
        else
        {
            switch (climb.Event)
            {
                case ClimbEvent.ClimbedOffTop:
                    velocity.Y = climb.VelocityY;
                    break;
                case ClimbEvent.JumpedOff:
                    velocity.Y = -Stats.JumpForce;
                    Agility.AwardJump();
                    Tutorial.Report(TutorialAction.Jump);
                    break;
                case ClimbEvent.LetGo:
                    velocity.Y = 0f;
                    break;
            }

            // Gravity: speed up the fall while in the air. In Godot 2D, +Y points down.
            if (!IsOnFloor())
            {
                velocity.Y += Stats.Gravity * dt;
            }

            // Jump: free from the floor, and once more in the air (the double jump). Negative Y is up.
            if (jumpPressed && climb.Event != ClimbEvent.JumpedOff && AirJumps.TryJump(IsOnFloor()))
            {
                velocity.Y = -Stats.JumpForce;
                Agility.AwardJump();
                Tutorial.Report(TutorialAction.Jump);
            }

            // Run: -1 (left), 0 (none or both), or +1 (right). Agility makes the run faster.
            velocity.X = inputX * RunSpeed;
        }

        Velocity = velocity;
        Vector2 start = GlobalPosition;
        MoveAndSlide();

        if (IsOnFloor())
        {
            Dash.Refill();
            AirJumps.Refill();
        }

        // Agility XP counts the distance actually moved, so running into a wall earns nothing.
        // Climbing counts too.
        float moved = Mathf.Abs(GlobalPosition.X - start.X);
        if (Climbing.IsClimbing)
        {
            moved += Mathf.Abs(GlobalPosition.Y - start.Y);
        }

        Agility.AddDistance(moved);

        if (!busy && Input.IsActionJustPressed("dash"))
        {
            TryDash(inputX, inputY);
        }

        if (!busy && Input.IsActionJustPressed("hub_teleport"))
        {
            TryStartHubTeleport();
        }

        if (!busy && Input.IsActionJustPressed("use_item"))
        {
            TryUseHealingItem();
        }

        UpdateMelee(dt);
        UpdateRanged(dt);
        UpdateInvulnerability(dt);
        UpdateAnimation(dt);
        UpdateChannelBar();

        if (!busy && FreshPress("interact"))
        {
            TryInteract();
        }
    }

    /// <summary>
    /// Dashes toward the held direction keys (or the way the player faces). The body moves straight there in one
    /// step, stopping at walls and sliding along them, and leaves fading copies of itself along the way.
    /// Returns why it did or didn't dash.
    /// </summary>
    public DashResult TryDash(float inputX, float inputY)
    {
        bool grounded = IsOnFloor() || Climbing.IsClimbing;
        DashResult result = Dash.TryStart(inputX, inputY, _facing, grounded);
        if (result != DashResult.Dashed)
        {
            return result;
        }

        Climbing.Release();
        Vector2 from = GlobalPosition;
        var motion = new Vector2(Dash.LastOffset.X, Dash.LastOffset.Y);

        // One slide along whatever the dash hits, so a diagonal dash into a floor or wall still goes somewhere.
        KinematicCollision2D? hit = MoveAndCollide(motion);
        if (hit != null)
        {
            Vector2 rest = hit.GetRemainder().Slide(hit.GetNormal());
            if (rest.LengthSquared() > 1f)
            {
                MoveAndCollide(rest);
            }
        }

        // Stop falling, so a dash feels like a teleport instead of being dragged down by the fall.
        Velocity = new Vector2(Velocity.X, 0f);
        Agility.AwardDash();
        Tutorial.Report(TutorialAction.Dash);
        LeaveDashGhosts(from, GlobalPosition);
        return result;
    }

    /// <summary>
    /// Starts the hub teleport channel if it's allowed here and ready, and says why not if it isn't.
    /// Returns what happened.
    /// </summary>
    public HubTeleportStart TryStartHubTeleport()
    {
        bool inRift = SceneTransition.Instance.Travel.IsInRift;
        HubTeleportStart result = SceneTransition.Instance.IsTransitioning
            ? HubTeleportStart.AlreadyChanneling
            : HubTeleport.TryStart(inRift, AreaManager.Instance.IsInHub);

        string? message = result switch
        {
            HubTeleportStart.Started when HubTeleport.IsUnstuck => "Teleporting to the hub spawn... (unstuck, no cooldown)",
            HubTeleportStart.Started => "Teleporting home... (taking damage cancels it)",
            HubTeleportStart.OnCooldown => $"Hub teleport is recharging ({HubTeleport.FormatCooldown(HubTeleport.CooldownLeft)}).",
            HubTeleportStart.InRift => "The hub teleport doesn't work inside a rift. Find an exit.",
            _ => null,
        };

        if (message != null)
        {
            GD.Print(message);
            _hud?.ShowToast(message);
        }

        return result;
    }

    /// <summary>
    /// Called every physics step while the player touches lava: bounces them up and out, and hurts them unless
    /// they're still invulnerable from the last hit.
    /// </summary>
    public void TouchLava(int damage, float bounceSpeed)
    {
        Climbing.Release();
        if (Velocity.Y > -bounceSpeed * 0.5f)
        {
            Velocity = new Vector2(Velocity.X, -bounceSpeed);
        }

        TryTakeHit(damage);
    }

    /// <summary>
    /// Interacts with whatever is in range. A bank chest in range opens first, then the Warden talks, then a shop stall, then the workbench, then a rift is entered
    /// or a rift exit is used; otherwise the player starts gathering from the closest resource node, using the skill that node asks for.
    /// Returns the gather result, or null if nothing was gathered.
    /// </summary>
    public GatherStartResult? TryInteract()
    {
        BankChest? chest = FindBankChestInRange();
        if (chest != null)
        {
            chest.Open(Inventory);
            return Interacted();
        }

        Warden? warden = FindInRange<Warden>(Warden.GroupName, w => w.PlayerInRange);
        if (warden != null)
        {
            warden.Talk(this);
            return Interacted();
        }

        ShopStall? stall = FindShopStallInRange();
        if (stall != null)
        {
            stall.Open(Inventory);
            return Interacted();
        }

        WorkbenchStation? bench = FindInRange<WorkbenchStation>(WorkbenchStation.GroupName, b => b.PlayerInRange);
        if (bench != null)
        {
            bench.Open(Inventory);
            return Interacted();
        }

        Rift? rift = FindRiftInRange();
        if (rift != null)
        {
            rift.Enter();
            return Interacted();
        }

        TreasureChestView? treasure = FindInRange<TreasureChestView>(TreasureChestView.GroupName, c => c.PlayerInRange && !c.Chest.IsOpen);
        if (treasure != null)
        {
            treasure.Open();
            return Interacted();
        }

        RewardShrine? shrine = FindInRange<RewardShrine>(RewardShrine.GroupName, s => s.PlayerInRange);
        if (shrine != null)
        {
            shrine.Open(this);
            return Interacted();
        }

        RiftExit? exit = FindRiftExitInRange();
        if (exit != null)
        {
            exit.Leave();
            return Interacted();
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

        GatherStartResult result = node.TryStartGather(skill, Inventory, GatherSpeedFor(skill.Name));
        if (result == GatherStartResult.Started)
        {
            Interacted();
        }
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

    /// <summary>Tells the tutorial E was used on something. Returns null, as <see cref="TryInteract"/> does then.</summary>
    private GatherStartResult? Interacted()
    {
        Tutorial.Report(TutorialAction.Interact);
        return null;
    }

    private T? FindInRange<T>(string group, System.Func<T, bool> inRange) where T : Node
    {
        foreach (Node candidate in GetTree().GetNodesInGroup(group))
        {
            if (candidate is T node && inRange(node))
            {
                return node;
            }
        }

        return null;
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
    /// Deals <paramref name="damage"/> to the player unless they're still invulnerable from the last hit
    /// or from a dash (<see cref="Shift.Core.Dash.IsInvulnerable"/>).
    /// A hit that lands starts a new invulnerability window and cancels a hub teleport channel.
    /// Returns true if the hit landed.
    /// </summary>
    public bool TryTakeHit(int damage)
    {
        if (Health.Health.IsDead || Dash.IsInvulnerable || !Invulnerability.TryHit())
        {
            return false;
        }

        Health.Health.TakeDamage(damage);
        _hurtPoseLeft = HurtPoseSeconds;
        GD.Print($"Player hit for {damage}. Health: {Health.Health.CurrentHealth}/{Health.Health.MaxHealth}");

        if (HubTeleport.Cancel())
        {
            GD.Print("The hub teleport was interrupted.");
            _hud?.ShowToast("Hub teleport interrupted!");
        }

        return true;
    }

    /// <summary>
    /// Dying anywhere outside the hub (a rift or an overworld area) takes the death penalty and sends the player
    /// back to the hub. Nothing in the hub can kill the player, but if something does, health just refills.
    /// </summary>
    private void OnDied()
    {
        if (AreaManager.Instance.IsInHub)
        {
            Health.Reset();
            return;
        }

        // Stand still and ignore input during the fade out.
        IsBusy = true;
        SceneTransition.Instance.Die();
    }

    private void UpdateInvulnerability(float delta)
    {
        Invulnerability.Update(delta);

        // Blink by fading the sprite on and off while hits are being ignored.
        bool dim = Invulnerability.IsActive && (int)(Invulnerability.TimeLeft * BlinkRate) % 2 == 0;
        Color tint = HubTeleport.IsChanneling ? ChannelColor : Colors.White;
        _sprite.Modulate = dim ? tint with { A = 0.3f } : tint;
    }

    /// <summary>
    /// Picks the sprite animation from what the body is doing: hurt just after a hit, jump (rising or
    /// falling frame) in the air or on a wall, run while moving on the floor, otherwise idle. Only the look changes;
    /// movement and collision don't depend on it.
    /// </summary>
    private void UpdateAnimation(float delta)
    {
        _hurtPoseLeft = Mathf.Max(_hurtPoseLeft - delta, 0f);

        if (Mathf.Abs(Velocity.X) > RunAnimationThreshold)
        {
            _sprite.FlipH = Velocity.X < 0f;
        }
        else if (Mathf.Abs(Velocity.X) <= RunAnimationThreshold && !Climbing.IsClimbing)
        {
            _sprite.FlipH = _facing < 0;
        }

        if (_hurtPoseLeft > 0f)
        {
            Play("hurt");
        }
        else if (Climbing.IsClimbing)
        {
            // No climb art in the pack: hold the jump pose, swapping frames as the player moves.
            Play("jump");
            _sprite.Frame = Mathf.Abs(Velocity.Y) > 1f && (int)(GlobalPosition.Y / 16f) % 2 == 0 ? 1 : 0;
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

    /// <summary>Copies of the sprite left along a dash, fading out quickly.</summary>
    private void LeaveDashGhosts(Vector2 from, Vector2 to)
    {
        Node? parent = GetParent();
        Texture2D? frame = _sprite.SpriteFrames?.GetFrameTexture(_sprite.Animation, _sprite.Frame);
        if (parent == null || frame == null)
        {
            return;
        }

        for (int i = 0; i < DashGhosts; i++)
        {
            float t = i / (float)DashGhosts;
            var ghost = new Sprite2D
            {
                Texture = frame,
                GlobalPosition = from.Lerp(to, t) + _sprite.Position,
                Scale = _sprite.Scale,
                FlipH = _sprite.FlipH,
                Modulate = DashGhostColor with { A = DashGhostColor.A * (0.4f + (0.6f * t)) },
            };
            parent.AddChild(ghost);
            Tween fade = ghost.CreateTween();
            fade.TweenProperty(ghost, "modulate:a", 0f, 0.25f);
            fade.TweenCallback(Callable.From(ghost.QueueFree));
        }
    }

    /// <summary>A small bar above the head that fills while the hub teleport channels.</summary>
    private void BuildChannelBar()
    {
        _channelBar = new ProgressBar
        {
            MinValue = 0,
            MaxValue = 1,
            Step = 0,
            ShowPercentage = false,
            Visible = false,
            Position = new Vector2(-24, -52),
            Size = new Vector2(48, 6),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _channelBar.AddThemeStyleboxOverride("background", new StyleBoxFlat { BgColor = new Color(0, 0, 0, 0.6f) });
        _channelBar.AddThemeStyleboxOverride("fill", new StyleBoxFlat { BgColor = ChannelColor });
        AddChild(_channelBar);
    }

    private void UpdateChannelBar()
    {
        _channelBar.Visible = HubTeleport.IsChanneling;
        _channelBar.Value = HubTeleport.ChannelProgress;
    }

    private void UpdateMelee(float delta)
    {
        Melee.Update(delta);

        if (FreshPress("attack"))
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
        _swingTargets = new HashSet<Node2D>();
        LaunchSwordWave();
        Tutorial.Report(TutorialAction.Attack);
        return true;
    }

    /// <summary>The wave from the last swing, or null if there was none. Used by checks and tests.</summary>
    public PlayerProjectile? LastSwordWave { get; private set; }

    /// <summary>
    /// Sends a small wave from the sword tip in the swing's aim direction. It deals half the swing's damage
    /// (<see cref="Shift.Core.SwordWave"/>) and flies a short way. It shares the swing's target list, so an enemy
    /// hit by the blade isn't hit again by the wave, and the other way round.
    /// </summary>
    private void LaunchSwordWave()
    {
        Node? parent = GetParent();
        LastSwordWave = null;
        if (SwordWaveScene == null || parent == null)
        {
            return;
        }

        Vector2 direction = Vector2.FromAngle(_aim);
        Vector2 tip = _swordPivot.GlobalPosition + (direction * Melee.Stats.Reach);
        HashSet<Node2D> targets = _swingTargets;

        var wave = SwordWaveScene.Instantiate<PlayerProjectile>();
        parent.AddChild(wave);
        wave.Launch(tip, direction, Shift.Core.SwordWave.StatsFor(MeleeDamage), (body, health, damage) =>
        {
            if (targets.Add(body))
            {
                ApplyHit(body, health, damage);
            }
        });
        LastSwordWave = wave;
    }

    private void UpdateRanged(float delta)
    {
        Ranged.Update(delta);

        if (FreshPress("ranged_attack"))
        {
            TryShootToward(GetGlobalMousePosition());
        }
    }

    /// <summary>
    /// Fires a projectile from the player's shoulder toward <paramref name="target"/> (a point in world space,
    /// such as the mouse). Aiming at the player's own shoulder shoots the way they face.
    /// Does nothing during the cooldown. Returns the new projectile, or null if nothing was fired.
    /// </summary>
    public PlayerProjectile? TryShootToward(Vector2 target)
    {
        Node? parent = GetParent();
        if (ProjectileScene == null || parent == null || !Ranged.TryFire())
        {
            return null;
        }

        Vector2 origin = _swordPivot.GlobalPosition;
        Vector2 direction = target - origin;
        if (direction.LengthSquared() < 1f)
        {
            direction = new Vector2(_facing, 0f);
        }

        direction = direction.Normalized();
        if (Mathf.Abs(direction.X) > 0.1f)
        {
            _facing = direction.X < 0f ? -1 : 1;
        }

        var projectile = ProjectileScene.Instantiate<PlayerProjectile>();
        parent.AddChild(projectile);
        RangedStats stats = Ranged.Stats with { Damage = RangedDamage };
        projectile.Launch(origin + (direction * ShotSpawnDistance), direction, stats, ApplyHit);
        return projectile;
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
            if (health == null || health.Health.IsDead || !Melee.TryRegisterHit(body) || !_swingTargets.Add(body))
            {
                continue;
            }

            ApplyHit(body, health, MeleeDamage);
        }
    }

    /// <summary>
    /// Deals <paramref name="damage"/> from a sword swing or a ranged shot and gives the Combat XP for it.
    /// Both attacks share this, so they reward the same way.
    /// </summary>
    private void ApplyHit(Node2D body, HealthComponent health, int damage)
    {
        if (health.Health.IsDead)
        {
            return;
        }

        health.Health.TakeDamage(damage);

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
        GD.Print($"+{gained} Combat XP. Combat {skill.Level}: {skill.Xp}/{skill.XpToNextLevel} XP, melee damage {MeleeDamage}, ranged damage {RangedDamage}");
    }

    /// <summary>
    /// Stretches the Sword rectangle so its tip sits <see cref="MeleeStats.Reach"/> pixels from the pivot, then sizes
    /// and places the hitbox to exactly cover it. Move the Sword's start or change its thickness in the editor and the
    /// hitbox follows on the next run.
    /// </summary>
    private void FitHitboxToSword()
    {
        _sword.Size = new Vector2(Mathf.Max(Melee.Stats.Reach - _sword.Position.X, 1f), _sword.Size.Y);
        _hitboxShape.Shape = new RectangleShape2D { Size = _sword.Size };
        _hitboxShape.Position = _sword.Position + _sword.Size / 2f;
    }
}
