namespace Shift.Core;

/// <summary>
/// The small wave that flies off the tip of the sword on every swing. It deals part of the swing's damage
/// to the first target it hits and only travels a short way, so it helps at the edge of the sword's reach
/// without replacing the ranged weapon. It reuses <see cref="RangedStats"/> and <see cref="Projectile"/>.
/// </summary>
public static class SwordWave
{
    /// <summary>The share of the swing's damage the wave deals.</summary>
    public const float DamageFraction = 0.5f;

    /// <summary>How far the wave flies past the sword tip, in pixels.</summary>
    public const float Range = 120f;

    /// <summary>How fast the wave flies, in pixels per second.</summary>
    public const float Speed = 600f;

    /// <summary>
    /// The wave's damage for a swing that deals <paramref name="meleeDamage"/>: half, rounded up, so any swing
    /// that does damage gives a wave that does at least 1. A swing with 0 damage gives a 0 damage wave.
    /// </summary>
    public static int DamageFor(int meleeDamage)
    {
        if (meleeDamage < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(meleeDamage), meleeDamage, "Damage cannot be negative.");
        }

        return (int)MathF.Ceiling(meleeDamage * DamageFraction);
    }

    /// <summary>The projectile numbers for a wave from a swing that deals <paramref name="meleeDamage"/>.</summary>
    public static RangedStats StatsFor(int meleeDamage) => new()
    {
        Damage = DamageFor(meleeDamage),
        Speed = Speed,
        Lifetime = Range / Speed,
        Cooldown = 0f,
    };
}
