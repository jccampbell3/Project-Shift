namespace Shift.Core;

/// <summary>The special trait an elite enemy has. Every elite has exactly one.</summary>
public enum EliteAffix
{
    /// <summary>Moves faster: patrol, chase, lunge and flight speeds are raised.</summary>
    Swift,

    /// <summary>Has double health.</summary>
    Tough,

    /// <summary>Bursts when it dies, hurting the player if they are close.</summary>
    Explosive,

    /// <summary>Heals itself by part of the damage it deals when it hits the player.</summary>
    Vampiric,
}

/// <summary>
/// What being an elite does to an enemy. Works on plain numbers, so it fits every enemy type
/// (walker, Spitter, Bat) without knowing their stats records.
/// </summary>
public sealed record EliteModifiers
{
    /// <summary>Speed multiplier for Swift elites.</summary>
    public const float SwiftSpeedMultiplier = 1.5f;

    /// <summary>Health multiplier for Tough elites.</summary>
    public const int ToughHealthMultiplier = 2;

    /// <summary>How far an Explosive elite's death burst reaches, in pixels.</summary>
    public const float ExplosionRadius = 60f;

    /// <summary>Damage an Explosive elite's death burst deals.</summary>
    public const int ExplosionDamage = 20;

    /// <summary>The part of the damage dealt that a Vampiric elite heals (0.5 = half).</summary>
    public const float VampiricHealFraction = 0.5f;

    /// <summary>Every elite gives this many times the normal kill XP.</summary>
    public const int XpMultiplier = 2;

    /// <summary>Every elite rolls its loot this many extra times.</summary>
    public const int ExtraLootRolls = 1;

    /// <summary>Creates the modifiers for one affix.</summary>
    /// <param name="affix">The elite's trait.</param>
    /// <param name="lootSeed">The seed for the extra loot roll (<see cref="RollExtraLoot"/>).</param>
    public EliteModifiers(EliteAffix affix, int lootSeed = 0)
    {
        if (!Enum.IsDefined(affix))
        {
            throw new ArgumentOutOfRangeException(nameof(affix), affix, "Unknown elite affix.");
        }

        Affix = affix;
        LootSeed = lootSeed;
    }

    /// <summary>The seed for the extra loot roll, so the same elite always drops the same thing.</summary>
    public int LootSeed { get; }

    /// <summary>The elite's affix.</summary>
    public EliteAffix Affix { get; }

    /// <summary>The name shown above the elite, such as "Tough".</summary>
    public string Name => Affix.ToString();

    /// <summary>How many times faster this elite moves (1 unless Swift).</summary>
    public float SpeedMultiplier => Affix == EliteAffix.Swift ? SwiftSpeedMultiplier : 1f;

    /// <summary>How many times more health this elite has (1 unless Tough).</summary>
    public int HealthMultiplier => Affix == EliteAffix.Tough ? ToughHealthMultiplier : 1;

    /// <summary>Whether this elite bursts when it dies.</summary>
    public bool Explodes => Affix == EliteAffix.Explosive;

    /// <summary>Whether this elite heals when it hits.</summary>
    public bool Heals => Affix == EliteAffix.Vampiric;

    /// <summary>The elite's max health from the enemy's normal max health.</summary>
    public int ScaleHealth(int maxHealth)
    {
        if (maxHealth <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxHealth), maxHealth, "Max health must be greater than 0.");
        }

        return checked(maxHealth * HealthMultiplier);
    }

    /// <summary>A speed (pixels per second) scaled for this elite.</summary>
    public float ScaleSpeed(float speed)
    {
        if (float.IsNaN(speed) || speed < 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(speed), speed, "Speed cannot be negative.");
        }

        return speed * SpeedMultiplier;
    }

    /// <summary>The kill XP for this elite from the enemy's normal kill XP.</summary>
    public int ScaleXp(int killXp)
    {
        if (killXp < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(killXp), killXp, "Kill XP cannot be negative.");
        }

        return checked(killXp * XpMultiplier);
    }

    /// <summary>How many times the elite's loot is rolled, from the enemy's normal number of rolls.</summary>
    public int LootRolls(int normalRolls = 1)
    {
        if (normalRolls < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(normalRolls), normalRolls, "Loot rolls cannot be negative.");
        }

        return normalRolls + ExtraLootRolls;
    }

    /// <summary>
    /// The extra loot this elite drops: <see cref="ExtraLootRolls"/> rolls of <paramref name="table"/>
    /// (<see cref="LootTables.Elite"/> if none is given), from <see cref="LootSeed"/>.
    /// </summary>
    public IReadOnlyList<LootDrop> RollExtraLoot(LootTable? table = null)
    {
        table ??= LootTables.Elite;
        var random = new Random(LootSeed);
        return Enumerable.Range(0, ExtraLootRolls).Select(_ => table.Roll(random)).ToArray();
    }

    /// <summary>
    /// How much health a hit heals the elite: half the damage (rounded up) for Vampiric, 0 otherwise.
    /// A hit for 0 damage heals nothing.
    /// </summary>
    public int HealFromHit(int damageDealt)
    {
        if (damageDealt < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(damageDealt), damageDealt, "Damage cannot be negative.");
        }

        return Heals ? (int)MathF.Ceiling(damageDealt * VampiricHealFraction) : 0;
    }

    /// <summary>
    /// The damage the death burst deals to something at offset (<paramref name="dx"/>, <paramref name="dy"/>) from
    /// the elite: <see cref="ExplosionDamage"/> inside <see cref="ExplosionRadius"/> (edge included), else 0.
    /// Always 0 unless Explosive.
    /// </summary>
    public int BlastDamageAt(float dx, float dy)
    {
        if (!Explodes)
        {
            return 0;
        }

        return (dx * dx) + (dy * dy) <= ExplosionRadius * ExplosionRadius ? ExplosionDamage : 0;
    }
}

/// <summary>
/// Decides which spawned enemies are elites, and with which affix, from the rift seed. The same seed and spawn
/// number always give the same answer, so a rift's elites don't change when it is reloaded.
/// </summary>
public static class EliteRoll
{
    /// <summary>The default chance (0 to 1) that a spawned enemy is an elite: about 1 in 10.</summary>
    public const double DefaultChance = 0.1;

    /// <summary>All affixes, each equally likely.</summary>
    public static IReadOnlyList<EliteAffix> Affixes { get; } = Enum.GetValues<EliteAffix>();

    /// <summary>
    /// Rolls one enemy. Returns its modifiers if it is an elite, or null for a normal enemy.
    /// </summary>
    /// <param name="riftSeed">The rift's seed.</param>
    /// <param name="spawnIndex">Which enemy of the rift this is (ground and air spawns use different numbers).</param>
    /// <param name="chance">The chance (0 to 1) that it is an elite.</param>
    public static EliteModifiers? Roll(int riftSeed, int spawnIndex, double chance = DefaultChance)
    {
        if (double.IsNaN(chance) || chance < 0 || chance > 1)
        {
            throw new ArgumentOutOfRangeException(nameof(chance), chance, "The elite chance must be between 0 and 1.");
        }

        var random = new Random(Seed(riftSeed, spawnIndex));
        bool elite = random.NextDouble() < chance;
        EliteAffix affix = Affixes[random.Next(Affixes.Count)];
        int lootSeed = random.Next();
        return elite ? new EliteModifiers(affix, lootSeed) : null;
    }

    /// <summary>Mixes the rift seed and spawn number into one seed, kept apart from the layout and spawn seeds.</summary>
    public static int Seed(int riftSeed, int spawnIndex)
    {
        unchecked
        {
            uint h = (uint)riftSeed * 2654435761u;
            h ^= (uint)spawnIndex * 2246822519u;
            h ^= h >> 15;
            h *= 3266489917u;
            h ^= h >> 13;
            return (int)h;
        }
    }
}
