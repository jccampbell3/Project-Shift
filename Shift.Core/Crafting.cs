namespace Shift.Core;

/// <summary>
/// A skill level that unlocks a crafting recipe, such as Mining 5 unlocking the Iron Pickaxe.
/// </summary>
public sealed record Milestone
{
    public Milestone(string id, string skillName, int level, string recipeId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(skillName);
        ArgumentException.ThrowIfNullOrWhiteSpace(recipeId);
        if (level < XpCurve.MinLevel || level > XpCurve.MaxLevel)
        {
            throw new ArgumentOutOfRangeException(nameof(level), level, "A milestone level must be a level a skill can reach.");
        }

        Id = id;
        SkillName = skillName;
        Level = level;
        RecipeId = recipeId;
    }

    /// <summary>Key stored in the save, such as <c>"mining_5"</c>.</summary>
    public string Id { get; }

    /// <summary>The skill that has to reach <see cref="Level"/>.</summary>
    public string SkillName { get; }

    /// <summary>The level that unlocks it.</summary>
    public int Level { get; }

    /// <summary>The recipe this milestone unlocks.</summary>
    public string RecipeId { get; }

    /// <summary>A short label such as "Mining 5".</summary>
    public string Requirement => $"{SkillName} {Level}";

    /// <summary>True when the skill set has this skill at <see cref="Level"/> or higher.</summary>
    public bool IsReached(SkillSet skills)
    {
        ArgumentNullException.ThrowIfNull(skills);
        return skills.TryGet(SkillName, out Skill? skill) && skill is not null && skill.Level >= Level;
    }
}

/// <summary>
/// Tracks which skill milestones the player has unlocked. A milestone unlocks once, the first time its skill
/// reaches the level, and <see cref="Unlocked"/> fires only then. Unlocks are saved and never lost, not even on death
/// (the death penalty only takes XP toward the next level, so a level is never lost either).
/// This class has no Godot references.
/// </summary>
public sealed class Milestones
{
    /// <summary>The level every default milestone needs.</summary>
    public const int DefaultLevel = 5;

    private readonly Milestone[] _all;
    private readonly HashSet<string> _unlocked = new(StringComparer.Ordinal);

    public Milestones(params Milestone[] milestones)
    {
        ArgumentNullException.ThrowIfNull(milestones);
        if (milestones.Select(m => m.Id).Distinct().Count() != milestones.Length)
        {
            throw new ArgumentException("Each milestone id may appear only once.", nameof(milestones));
        }

        _all = milestones.ToArray();
    }

    /// <summary>One milestone per skill, each at level <see cref="DefaultLevel"/>.</summary>
    public static Milestones CreateDefault() => new(
        new Milestone("foraging_5", ForagingSkill.SkillName, DefaultLevel, Recipes.GlowcapTonicId),
        new Milestone("mining_5", MiningSkill.SkillName, DefaultLevel, Recipes.IronPickaxeId),
        new Milestone("combat_5", CombatSkill.SkillName, DefaultLevel, Recipes.WhetstoneId),
        new Milestone("agility_5", AgilitySkill.SkillName, DefaultLevel, Recipes.RiftBootsId));

    /// <summary>Fires once for each milestone, when it is unlocked.</summary>
    public event Action<Milestone>? Unlocked;

    /// <summary>Every milestone, in the order they were given.</summary>
    public IReadOnlyList<Milestone> All => _all;

    /// <summary>The ids of the unlocked milestones, in <see cref="All"/> order.</summary>
    public IReadOnlyList<string> UnlockedIds => _all.Where(m => _unlocked.Contains(m.Id)).Select(m => m.Id).ToList();

    /// <summary>True when the milestone with this id is unlocked.</summary>
    public bool IsUnlocked(string id) => _unlocked.Contains(id);

    /// <summary>Finds a milestone by id, or null.</summary>
    public Milestone? Get(string? id) => _all.FirstOrDefault(m => m.Id == id);

    /// <summary>The milestone that unlocks this recipe, or null when the recipe needs none.</summary>
    public Milestone? ForRecipe(string recipeId) => _all.FirstOrDefault(m => m.RecipeId == recipeId);

    /// <summary>
    /// Unlocks every milestone whose skill has reached its level and isn't unlocked yet, firing
    /// <see cref="Unlocked"/> for each. Returns the newly unlocked milestones (empty when nothing changed).
    /// </summary>
    public IReadOnlyList<Milestone> Check(SkillSet skills)
    {
        ArgumentNullException.ThrowIfNull(skills);

        var newlyUnlocked = new List<Milestone>();
        foreach (Milestone milestone in _all)
        {
            if (!_unlocked.Contains(milestone.Id) && milestone.IsReached(skills))
            {
                _unlocked.Add(milestone.Id);
                newlyUnlocked.Add(milestone);
            }
        }

        foreach (Milestone milestone in newlyUnlocked)
        {
            Unlocked?.Invoke(milestone);
        }

        return newlyUnlocked;
    }

    /// <summary>Checks for new milestones every time a skill in <paramref name="skills"/> levels up.</summary>
    public void Watch(SkillSet skills)
    {
        ArgumentNullException.ThrowIfNull(skills);
        skills.SkillLeveledUp += (_, _) => Check(skills);
    }

    /// <summary>
    /// Marks a milestone unlocked straight from a save, without firing <see cref="Unlocked"/>.
    /// Returns false for an unknown id.
    /// </summary>
    internal bool Restore(string? id)
    {
        if (Get(id) is not { } milestone)
        {
            return false;
        }

        _unlocked.Add(milestone.Id);
        return true;
    }

    /// <summary>Locks every milestone again, without firing anything. Used before loading a save.</summary>
    internal void Reset() => _unlocked.Clear();
}

/// <summary>
/// The permanent gear the player has crafted. Each piece is crafted once and is never lost, not even on death.
/// This class has no Godot references.
/// </summary>
public sealed class CraftedGear
{
    /// <summary>Iron Pickaxe: mining is 25% faster.</summary>
    public const string IronPickaxe = "iron_pickaxe";

    /// <summary>Whetstone: +2 melee and ranged damage.</summary>
    public const string Whetstone = "whetstone";

    /// <summary>Rift Boots: dash cooldown is 25% shorter.</summary>
    public const string RiftBoots = "rift_boots";

    /// <summary>Mining speed multiplier the Iron Pickaxe gives.</summary>
    public const float IronPickaxeMiningSpeed = 1.25f;

    /// <summary>Extra melee and ranged damage the Whetstone gives.</summary>
    public const int WhetstoneDamage = 2;

    /// <summary>Dash cooldown multiplier the Rift Boots give.</summary>
    public const float RiftBootsDashCooldown = 0.75f;

    /// <summary>Every gear id, in the order they are shown.</summary>
    public static IReadOnlyList<string> AllIds { get; } = new[] { IronPickaxe, Whetstone, RiftBoots };

    private readonly HashSet<string> _owned = new(StringComparer.Ordinal);

    /// <summary>Fires after a piece is crafted.</summary>
    public event Action? Changed;

    /// <summary>True when the player owns this piece.</summary>
    public bool Has(string id) => _owned.Contains(id);

    /// <summary>The ids of every owned piece, in <see cref="AllIds"/> order.</summary>
    public IReadOnlyList<string> OwnedIds => AllIds.Where(_owned.Contains).ToList();

    /// <summary>Mining speed multiplier: 1, or <see cref="IronPickaxeMiningSpeed"/> with the Iron Pickaxe.</summary>
    public float MiningSpeedMultiplier => Has(IronPickaxe) ? IronPickaxeMiningSpeed : 1f;

    /// <summary>Extra melee and ranged damage: 0, or <see cref="WhetstoneDamage"/> with the Whetstone.</summary>
    public int BonusDamage => Has(Whetstone) ? WhetstoneDamage : 0;

    /// <summary>Dash cooldown multiplier: 1, or <see cref="RiftBootsDashCooldown"/> with the Rift Boots.</summary>
    public float DashCooldownMultiplier => Has(RiftBoots) ? RiftBootsDashCooldown : 1f;

    /// <summary>Adds a piece. Returns false, and changes nothing, if it is unknown or already owned.</summary>
    public bool TryGrant(string id)
    {
        if (!AllIds.Contains(id) || !_owned.Add(id))
        {
            return false;
        }

        Changed?.Invoke();
        return true;
    }

    /// <summary>Adds a piece straight from a save, without firing <see cref="Changed"/>. False for an unknown id.</summary>
    internal bool Restore(string? id)
    {
        if (id is null || !AllIds.Contains(id))
        {
            return false;
        }

        _owned.Add(id);
        return true;
    }

    /// <summary>Removes every piece, without firing anything. Used before loading a save.</summary>
    internal void Reset() => _owned.Clear();
}

/// <summary>
/// Healing items made at the workbench. They go in the inventory like any item, so they are lost on death
/// unless kept in a keep slot. Q uses the strongest one carried.
/// </summary>
public static class Consumables
{
    /// <summary>Heals 25 health.</summary>
    public static readonly Item HealingSalve = new("healing_salve", "Healing Salve", maxStackSize: 10);

    /// <summary>Heals 60 health.</summary>
    public static readonly Item GlowcapTonic = new("glowcap_tonic", "Glowcap Tonic", maxStackSize: 10);

    /// <summary>Health a Healing Salve restores.</summary>
    public const int HealingSalveHeal = 25;

    /// <summary>Health a Glowcap Tonic restores.</summary>
    public const int GlowcapTonicHeal = 60;

    /// <summary>Every healing item, strongest first.</summary>
    public static IReadOnlyList<Item> Healing { get; } = new[] { GlowcapTonic, HealingSalve };

    /// <summary>How much this item heals, or 0 if it isn't a healing item.</summary>
    public static int HealAmount(Item item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (item == HealingSalve)
        {
            return HealingSalveHeal;
        }

        return item == GlowcapTonic ? GlowcapTonicHeal : 0;
    }

    /// <summary>The strongest healing item in the inventory, or null when it has none.</summary>
    public static Item? BestHealing(Inventory inventory)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        return Healing.FirstOrDefault(inventory.Contains);
    }

    /// <summary>
    /// Uses the strongest healing item carried: takes one from the inventory and heals by its amount.
    /// Nothing is used when health is already full, the player is dead or there is no healing item.
    /// Returns the item used, or null.
    /// </summary>
    public static Item? TryUseBestHealing(Inventory inventory, Health health)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(health);

        if (health.IsDead || health.CurrentHealth >= health.MaxHealth || BestHealing(inventory) is not { } item)
        {
            return null;
        }

        inventory.Remove(item, 1);
        health.Heal(HealAmount(item));
        return item;
    }
}

/// <summary>
/// One thing the workbench can make. It makes either an item (<see cref="Output"/>) that goes in the inventory,
/// or a piece of permanent gear (<see cref="GearId"/>) that is crafted once.
/// </summary>
public sealed record Recipe
{
    private Recipe(string id, string name, string description, Item? output, string? gearId, ItemCost[] cost)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(description);
        ArgumentNullException.ThrowIfNull(cost);
        if (cost.Length == 0)
        {
            throw new ArgumentException("A recipe must cost something.", nameof(cost));
        }

        if (cost.Select(c => c.Item.Id).Distinct().Count() != cost.Length)
        {
            throw new ArgumentException("Each item may appear only once in a cost.", nameof(cost));
        }

        Id = id;
        Name = name;
        Description = description;
        Output = output;
        GearId = gearId;
        Cost = cost.ToArray();
    }

    /// <summary>A recipe that makes one <paramref name="output"/> item.</summary>
    public static Recipe ForItem(string id, Item output, string description, params ItemCost[] cost)
    {
        ArgumentNullException.ThrowIfNull(output);
        return new Recipe(id, output.Name, description, output, null, cost);
    }

    /// <summary>A recipe that makes a piece of permanent gear.</summary>
    public static Recipe ForGear(string id, string name, string gearId, string description, params ItemCost[] cost)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gearId);
        return new Recipe(id, name, description, null, gearId, cost);
    }

    public string Id { get; }

    public string Name { get; }

    /// <summary>What it does, such as "Heals 25 health".</summary>
    public string Description { get; }

    /// <summary>The item made, or null for gear.</summary>
    public Item? Output { get; }

    /// <summary>The <see cref="CraftedGear"/> id made, or null for an item.</summary>
    public string? GearId { get; }

    /// <summary>True when this recipe makes permanent gear.</summary>
    public bool IsGear => GearId is not null;

    public IReadOnlyList<ItemCost> Cost { get; }

    /// <summary>True when the inventory holds every item in the cost.</summary>
    public bool IsAffordable(Inventory inventory)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        return Cost.All(c => inventory.Count(c.Item) >= c.Amount);
    }
}

/// <summary>Every recipe in the game.</summary>
public static class Recipes
{
    public const string HealingSalveId = "healing_salve";
    public const string GlowcapTonicId = "glowcap_tonic";
    public const string IronPickaxeId = "iron_pickaxe";
    public const string WhetstoneId = "whetstone";
    public const string RiftBootsId = "rift_boots";

    /// <summary>Healing Salve: 3 Herb + 1 Wood. Known from the start.</summary>
    public static readonly Recipe HealingSalve = Recipe.ForItem(
        HealingSalveId, Consumables.HealingSalve, $"Heals {Consumables.HealingSalveHeal} health (Q)",
        new ItemCost(ForagingSkill.Herb, 3), new ItemCost(ForagingSkill.Wood, 1));

    /// <summary>Glowcap Tonic: 2 Glowcap + 1 Herb. Unlocked at Foraging 5.</summary>
    public static readonly Recipe GlowcapTonic = Recipe.ForItem(
        GlowcapTonicId, Consumables.GlowcapTonic, $"Heals {Consumables.GlowcapTonicHeal} health (Q)",
        new ItemCost(ForagingSkill.Glowcap, 2), new ItemCost(ForagingSkill.Herb, 1));

    /// <summary>Iron Pickaxe: 5 Iron Ore + 3 Wood. Unlocked at Mining 5.</summary>
    public static readonly Recipe IronPickaxe = Recipe.ForGear(
        IronPickaxeId, "Iron Pickaxe", CraftedGear.IronPickaxe, "Mining is 25% faster. Kept forever",
        new ItemCost(MiningSkill.IronOre, 5), new ItemCost(ForagingSkill.Wood, 3));

    /// <summary>Whetstone: 3 Obsidian + 2 Copper Ore. Unlocked at Combat 5.</summary>
    public static readonly Recipe Whetstone = Recipe.ForGear(
        WhetstoneId, "Whetstone", CraftedGear.Whetstone,
        $"+{CraftedGear.WhetstoneDamage} melee and ranged damage. Kept forever",
        new ItemCost(MiningSkill.Obsidian, 3), new ItemCost(LootTables.CopperOre, 2));

    /// <summary>Rift Boots: 2 Rift Shard + 2 Ember Bloom. Unlocked at Agility 5.</summary>
    public static readonly Recipe RiftBoots = Recipe.ForGear(
        RiftBootsId, "Rift Boots", CraftedGear.RiftBoots, "Dash cooldown is 25% shorter. Kept forever",
        new ItemCost(LootTables.RiftShard, 2), new ItemCost(ForagingSkill.EmberBloom, 2));

    /// <summary>Every recipe, in the order the workbench shows them.</summary>
    public static IReadOnlyList<Recipe> All { get; } = new[] { HealingSalve, GlowcapTonic, IronPickaxe, Whetstone, RiftBoots };
}

/// <summary>Why a craft did or didn't happen.</summary>
public enum CraftResult
{
    Crafted,

    /// <summary>The recipe's milestone isn't unlocked yet.</summary>
    Locked,

    /// <summary>The gear is already owned.</summary>
    AlreadyOwned,

    NotEnoughResources,

    /// <summary>There's no room for the item made.</summary>
    InventoryFull,
}

/// <summary>
/// The crafting rules. Materials are paid from the inventory (not the bank), like the shop.
/// A recipe with a milestone needs that milestone unlocked; the rest are known from the start.
/// This class has no Godot references.
/// </summary>
public sealed class Workbench
{
    public Workbench(Milestones milestones, CraftedGear gear, IReadOnlyList<Recipe>? recipes = null)
    {
        ArgumentNullException.ThrowIfNull(milestones);
        ArgumentNullException.ThrowIfNull(gear);
        Milestones = milestones;
        Gear = gear;
        Recipes = recipes ?? Shift.Core.Recipes.All;
    }

    public Milestones Milestones { get; }

    public CraftedGear Gear { get; }

    public IReadOnlyList<Recipe> Recipes { get; }

    /// <summary>Fires after something is crafted.</summary>
    public event Action<Recipe>? Crafted;

    /// <summary>The milestone a recipe needs, or null when it is known from the start.</summary>
    public Milestone? RequiredMilestone(Recipe recipe) => Milestones.ForRecipe(recipe.Id);

    /// <summary>True when the recipe needs no milestone or its milestone is unlocked.</summary>
    public bool IsUnlocked(Recipe recipe)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        return RequiredMilestone(recipe) is not { } milestone || Milestones.IsUnlocked(milestone.Id);
    }

    /// <summary>What <see cref="TryCraft"/> would do right now, without changing anything.</summary>
    public CraftResult Check(Recipe recipe, Inventory inventory)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        ArgumentNullException.ThrowIfNull(inventory);

        if (!IsUnlocked(recipe))
        {
            return CraftResult.Locked;
        }

        if (recipe.IsGear && Gear.Has(recipe.GearId!))
        {
            return CraftResult.AlreadyOwned;
        }

        return recipe.IsAffordable(inventory) ? CraftResult.Crafted : CraftResult.NotEnoughResources;
    }

    /// <summary>
    /// Crafts the recipe: takes its cost from the inventory and gives the item or gear. Nothing changes unless
    /// the result is <see cref="CraftResult.Crafted"/>.
    /// </summary>
    public CraftResult TryCraft(Recipe recipe, Inventory inventory)
    {
        CraftResult result = Check(recipe, inventory);
        if (result != CraftResult.Crafted)
        {
            return result;
        }

        foreach (ItemCost cost in recipe.Cost)
        {
            inventory.Remove(cost.Item, cost.Amount);
        }

        if (recipe.Output is { } output)
        {
            // Paying may have freed a slot, so check for room only now, and give the cost back if there is none.
            if (!inventory.CanAdd(output, 1))
            {
                foreach (ItemCost cost in recipe.Cost)
                {
                    inventory.Add(cost.Item, cost.Amount);
                }

                return CraftResult.InventoryFull;
            }

            inventory.Add(output, 1);
        }
        else
        {
            Gear.TryGrant(recipe.GearId!);
        }

        Crafted?.Invoke(recipe);
        return CraftResult.Crafted;
    }
}
