using Godot;
using Shift.Core;

/// <summary>
/// A flying enemy. It hovers around the spot it spawned at, ignoring gravity and ledges but not walls, using
/// <see cref="BatBrain"/>: once it notices the player it follows them, glows red while winding up, swoops at where
/// the player was when the glow started, then flies back up to hover height. A swoop hits harder than touching it.
/// Health, hit flash, contact damage, loot and Combat XP come from <see cref="Enemy"/>; the loot falls to the
/// floor under the Bat so the player can pick it up.
/// </summary>
public partial class Bat : Enemy
{
    // How far down to look for a floor to drop the loot on, in pixels.
    private const float LootSearchDepth = 1200f;

    // How high above the floor the loot is placed, in pixels.
    private const float LootAboveFloor = 8f;

    // Wing flaps per second, normally and while swooping.
    private const float FlapRate = 9f;
    private const float SwoopFlapRate = 4f;

    /// <summary>Damage a swoop deals.</summary>
    [Export] public int SwoopDamage { get; set; } = BatStats.DefaultSwoopDamage;

    /// <summary>The flying numbers, built from the exported values when the Bat is ready.</summary>
    public BatStats BatStats { get; private set; } = new();

    /// <summary>The hover-and-swoop brain.</summary>
    public BatBrain Brain { get; private set; } = new();

    /// <summary>Where the Bat spawned. Hover height is this point's Y.</summary>
    public Vector2 Home { get; private set; }

    /// <summary>Swoops started so far. Handy for checks and tests.</summary>
    public int Swoops { get; private set; }

    private Node2D? _wings;
    private float _flapTime;

    public override int Direction => Brain.Facing;

    protected override bool Flies => true;

    protected override bool IsAggro => Brain.IsAggro;

    protected override int AggroDirection => Brain.Facing;

    protected override bool IsWindingUp => Brain.State == BatState.WindingUp;

    protected override int TouchDamage => Brain.CurrentDamage;

    public override void _Ready()
    {
        base._Ready();
        _wings = GetNodeOrNull<Node2D>("Visual/Wings");
    }

    public override void _Process(double delta)
    {
        // The art faces right; mirror it to face left.
        var visual = GetNode<Node2D>("Visual");
        visual.Scale = new Vector2(Direction, 1f);

        if (_wings != null)
        {
            _flapTime += (float)delta * (Brain.IsSwooping ? SwoopFlapRate : FlapRate);
            _wings.Scale = new Vector2(1f, 0.35f + (0.65f * Mathf.Abs(Mathf.Sin(_flapTime * Mathf.Pi))));
        }
    }

    protected override void SetUpBrain()
    {
        BatStats = new BatStats
        {
            MaxHealth = Stats.MaxHealth,
            ContactDamage = Stats.ContactDamage,
            HoverSpeed = Stats.PatrolSpeed,
            KillXp = Stats.KillXp,
            SwoopDamage = SwoopDamage,
            SwoopSpeed = EliteSpeed(BatStats.DefaultSwoopSpeed),
            ReturnSpeed = EliteSpeed(BatStats.DefaultReturnSpeed),
        };
        Brain = new BatBrain(BatStats, StartDirection);
        Home = GlobalPosition;
        Brain.WindupStarted += () => StartWindupGlow(BatStats.WindupTime);
        Brain.SwoopStarted += () =>
        {
            EndWindupGlow();
            Swoops++;
        };
    }

    protected override void UpdateBrain(float delta, bool hasTarget, Vector2 offset) =>
        Brain.Update(delta, hasTarget, ToHome(GlobalPosition + offset), ToHome(GlobalPosition));

    protected override Vector2 FlightVelocity()
    {
        Offset2 v = Brain.Velocity(ToHome(GlobalPosition + TargetOffset), ToHome(GlobalPosition));
        return new Vector2(v.X, v.Y);
    }

    protected override void OnBlocked() => Brain.Blocked();

    /// <summary>Puts the loot on the floor below the Bat, then dies as usual.</summary>
    protected override void OnDied()
    {
        var query = PhysicsRayQueryParameters2D.Create(GlobalPosition, GlobalPosition + new Vector2(0, LootSearchDepth), 1);
        var hit = GetWorld2D().DirectSpaceState.IntersectRay(query);
        if (hit.Count > 0)
        {
            Vector2 floor = (Vector2)hit["position"];
            LootOffset = new Vector2(0, floor.Y - GlobalPosition.Y - LootAboveFloor);
        }

        base.OnDied();
    }

    private Offset2 ToHome(Vector2 point) => new(point.X - Home.X, point.Y - Home.Y);
}
