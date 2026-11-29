namespace Shift.Core;

/// <summary>
/// Small helpers for health values. The full Health system is built in issue #4.
/// </summary>
public static class HealthMath
{
    /// <summary>
    /// Clamps a health value so it never drops below 0 or rises above <paramref name="maxHealth"/>.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="maxHealth"/> is negative.</exception>
    public static int Clamp(int health, int maxHealth)
    {
        if (maxHealth < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxHealth), maxHealth, "Max health cannot be negative.");
        }

        return Math.Clamp(health, 0, maxHealth);
    }
}
