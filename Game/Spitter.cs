using Godot;
using Shift.Core;

/// <summary>
/// A ranged enemy. It patrols like a basic <see cref="Enemy"/>, but once it notices the player it keeps its distance
/// with <see cref="SpitterBrain"/>: it backs away when the player is close, steps in when they are far, glows during a
/// short wind-up and lobs an arcing <see cref="EnemyShot"/> at them. Health, hit flash, loot, contact damage and
/// Combat XP all come from <see cref="Enemy"/>, so the player rewards it like any other enemy.
/// </summary>
public partial class Spitter : Enemy
{
    /// <summary>Damage one shot deals.</summary>
    [Export] public int ShotDamage { get; set; } = SpitterStats.DefaultShotDamage;

    /// <summary>The shot scene to fire.</summary>
    [Export] public PackedScene? ShotScene { get; set; }

    /// <summary>Where shots start, relative to the Spitter's centre (+X is the way it faces).</summary>
    [Export] public Vector2 MouthOffset { get; set; } = new(10, -14);

    /// <summary>The ranged numbers, built from the exported values when the Spitter is ready.</summary>
    public SpitterStats SpitterStats { get; private set; } = new();

    /// <summary>The keep-away-and-shoot brain.</summary>
    public SpitterBrain Brain { get; private set; } = new();

    /// <summary>Shots fired so far. Handy for checks and tests.</summary>
    public int ShotsFired { get; private set; }

    protected override bool IsAggro => Brain.IsAggro;

    protected override int AggroDirection => Brain.Facing;

    protected override bool IsWindingUp => Brain.State == SpitterState.WindingUp;

    protected override int TouchDamage => SpitterStats.ContactDamage;

    protected override void SetUpBrain()
    {
        SpitterStats = new SpitterStats
        {
            MaxHealth = Stats.MaxHealth,
            ContactDamage = Stats.ContactDamage,
            PatrolSpeed = Stats.PatrolSpeed,
            KillXp = Stats.KillXp,
            ShotDamage = ShotDamage,
            RetreatSpeed = EliteSpeed(SpitterStats.DefaultRetreatSpeed),
        };
        Brain = new SpitterBrain(SpitterStats);
        Brain.WindupStarted += () => StartWindupGlow(SpitterStats.WindupTime);
        Brain.Fired += Fire;
    }

    protected override void UpdateBrain(float delta, bool hasTarget, Vector2 offset) =>
        Brain.Update(delta, hasTarget, offset.X, offset.Y);

    protected override float AggroVelocityX(int patrolDirection) => Brain.VelocityX(patrolDirection, TargetOffset.X);

    // Nothing to cancel: backing into a wall just stops it, and it keeps shooting.
    protected override void OnBlocked()
    {
    }

    /// <summary>Spawns a shot from the mouth, aimed to land on where the player is now.</summary>
    private void Fire(Offset2 toPlayer)
    {
        EndWindupGlow();
        if (ShotScene == null)
        {
            GD.PushWarning($"{Name} has no ShotScene.");
            return;
        }

        var mouth = new Vector2(MouthOffset.X * Brain.Facing, MouthOffset.Y);
        Vector2 start = GlobalPosition + mouth;
        var aim = new Offset2(toPlayer.X - mouth.X, toPlayer.Y - mouth.Y);

        var shot = ShotScene.Instantiate<EnemyShot>();
        GetParent().AddChild(shot);
        shot.Launch(ArcShot.Aimed(new Offset2(start.X, start.Y), aim, SpitterStats));

        // A Vampiric elite heals when its shot lands, even though the shot hits after it was fired.
        int damage = SpitterStats.ShotDamage;
        shot.Finished += hit =>
        {
            if (hit && IsInstanceValid(this))
            {
                OnHitPlayer(damage);
            }
        };
        ShotsFired++;
    }
}
