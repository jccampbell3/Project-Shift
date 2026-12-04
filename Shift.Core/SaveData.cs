namespace Shift.Core;

/// <summary>One skill in a save file.</summary>
public sealed class SkillSave
{
    public string? Name { get; set; }

    public int Level { get; set; }

    public int Xp { get; set; }

    public int LevelCap { get; set; }
}

/// <summary>An amount of one item in a save file, stored by item id.</summary>
public sealed class StackSave
{
    public string? ItemId { get; set; }

    public int Count { get; set; }
}

/// <summary>A filled slot in a save file (inventory or keep slots). Empty slots are not stored.</summary>
public sealed class SlotSave
{
    public int Slot { get; set; }

    public string? ItemId { get; set; }

    public int Count { get; set; }
}

/// <summary>How many tiers of one upgrade track have been bought.</summary>
public sealed class UpgradeSave
{
    public string? TrackId { get; set; }

    public int Level { get; set; }
}

/// <summary>How many power-ups of one kind the player has earned from special rifts.</summary>
public sealed class PowerUpSave
{
    /// <summary>The kind's name, such as "Health".</summary>
    public string? Kind { get; set; }

    public int Count { get; set; }
}

/// <summary>The story flags in a save file.</summary>
public sealed class StorySave
{
    public bool IntroSeen { get; set; }

    public bool FirstBossBeaten { get; set; }
}

/// <summary>What <see cref="SaveData.ApplyTo"/> did. Warnings list anything in the save it skipped or fixed.</summary>
public sealed record SaveApplyReport(IReadOnlyList<string> Warnings);

/// <summary>
/// Everything that is kept between play sessions: skills, inventory, bank, keep slots and upgrade tiers.
/// It is a plain data object so it can be turned into JSON by <see cref="SaveSerializer"/>.
/// <see cref="Capture"/> copies the live game objects into it and <see cref="ApplyTo"/> copies it back.
/// This class has no Godot references.
/// </summary>
public sealed class SaveData
{
    /// <summary>The save format version this code writes. Bump it when the format changes.</summary>
    /// <remarks>
    /// Version 2 added <see cref="CurrentArea"/> and <see cref="HubTeleportCooldown"/>; version 3 added
    /// <see cref="PowerUps"/>; version 4 added <see cref="Milestones"/> and <see cref="CraftedGear"/>; version 5 added
    /// <see cref="TutorialDone"/>; version 6 added <see cref="Story"/>. Older saves still load.
    /// </remarks>
    public const int CurrentVersion = 6;

    public int Version { get; set; } = CurrentVersion;

    public List<SkillSave?> Skills { get; set; } = new();

    /// <summary>How many slots the inventory had, so bag upgrades survive a reload.</summary>
    public int InventorySlotCount { get; set; }

    public List<SlotSave?> Inventory { get; set; } = new();

    public List<StackSave?> Bank { get; set; } = new();

    public List<SlotSave?> KeepSlots { get; set; } = new();

    public List<UpgradeSave?> Upgrades { get; set; } = new();

    /// <summary>The overworld area the player was in, such as "forest_edge". Null (old saves) means the hub.</summary>
    public string? CurrentArea { get; set; }

    /// <summary>Seconds left on the hub teleport's cooldown.</summary>
    public float HubTeleportCooldown { get; set; }

    /// <summary>Permanent power-ups from special rifts. Empty in saves older than version 3.</summary>
    public List<PowerUpSave?> PowerUps { get; set; } = new();

    /// <summary>Ids of the unlocked skill milestones. Empty in saves older than version 4.</summary>
    public List<string?> Milestones { get; set; } = new();

    /// <summary>Ids of the permanent gear crafted at the workbench. Empty in saves older than version 4.</summary>
    public List<string?> CraftedGear { get; set; } = new();

    /// <summary>
    /// True once the mini tutorial was finished or skipped, so it never shows again. Null in saves older than
    /// version 5: those players already know the game, so it counts as done (<see cref="TutorialIsDone"/>).
    /// </summary>
    public bool? TutorialDone { get; set; }

    /// <summary>Whether this save's tutorial is over. A save without the flag (older than version 5) counts as done.</summary>
    public bool TutorialIsDone => TutorialDone ?? true;

    /// <summary>
    /// The story flags (intro seen, first guardian beaten). Null in saves older than version 6: those players are
    /// past the start, so the intro counts as seen and no guardian as beaten.
    /// </summary>
    public StorySave? Story { get; set; }

    /// <summary>
    /// A save for a brand-new game with these skills and upgrade tracks: every skill at level 1 with no XP and the
    /// starting level cap, every upgrade at tier 0, the starting number of empty inventory slots, an empty bank and
    /// keep slots, no power-ups, milestones or crafted gear, no hub teleport cooldown, and the hub as the area.
    /// Applying it with <see cref="ApplyTo"/> (after <see cref="Inventory.ResetSlots"/>) wipes progress in place.
    /// </summary>
    public static SaveData Blank(SkillSet skills, Shop shop)
    {
        ArgumentNullException.ThrowIfNull(skills);
        ArgumentNullException.ThrowIfNull(shop);

        return new SaveData
        {
            Skills = skills
                .Select(s => (SkillSave?)new SkillSave { Name = s.Name, Level = XpCurve.MinLevel, Xp = 0, LevelCap = XpCurve.DefaultLevelCap })
                .ToList(),
            InventorySlotCount = Shift.Core.Inventory.DefaultSlotCount,
            Upgrades = shop.Tracks
                .Select(t => (UpgradeSave?)new UpgradeSave { TrackId = t.Id, Level = 0 })
                .ToList(),
            CurrentArea = AreaLoader.HubId,
            HubTeleportCooldown = 0f,
            TutorialDone = false,
            Story = new StorySave(),
        };
    }

    /// <summary>
    /// Copies the current game state into a new save. <paramref name="currentArea"/> is the overworld area the player
    /// is in, <paramref name="hubTeleportCooldown"/> the seconds left on the hub teleport and
    /// <paramref name="powerUps"/> the power-ups earned from special rifts, <paramref name="milestones"/> the unlocked
    /// skill milestones, <paramref name="gear"/> the crafted permanent gear and <paramref name="tutorial"/> the mini
    /// tutorial (only whether it is done is kept; without one the save says it is done) and <paramref name="story"/> the
    /// story flags (left out of the save when not given).
    /// </summary>
    public static SaveData Capture(
        SkillSet skills, Inventory inventory, Bank bank, KeepSlots keepSlots, Shop shop,
        string? currentArea = null, float hubTeleportCooldown = 0f, PowerUps? powerUps = null,
        Milestones? milestones = null, CraftedGear? gear = null, Tutorial? tutorial = null, StoryFlags? story = null)
    {
        ArgumentNullException.ThrowIfNull(skills);
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(bank);
        ArgumentNullException.ThrowIfNull(keepSlots);
        ArgumentNullException.ThrowIfNull(shop);

        return new SaveData
        {
            Skills = skills
                .Select(s => (SkillSave?)new SkillSave { Name = s.Name, Level = s.Level, Xp = s.Xp, LevelCap = s.LevelCap })
                .ToList(),
            InventorySlotCount = inventory.SlotCount,
            Inventory = CaptureSlots(inventory.Slots),
            Bank = bank.Items
                .Select(s => (StackSave?)new StackSave { ItemId = s.Item.Id, Count = s.Count })
                .ToList(),
            KeepSlots = CaptureSlots(keepSlots.Slots),
            Upgrades = shop.Tracks
                .Select(t => (UpgradeSave?)new UpgradeSave { TrackId = t.Id, Level = t.Level })
                .ToList(),
            CurrentArea = currentArea,
            HubTeleportCooldown = hubTeleportCooldown,
            PowerUps = powerUps is null
                ? new()
                : Shift.Core.PowerUps.AllKinds
                    .Select(k => (PowerUpSave?)new PowerUpSave { Kind = Shift.Core.PowerUps.NameOf(k), Count = powerUps.Count(k) })
                    .ToList(),
            Milestones = milestones?.UnlockedIds.Select(id => (string?)id).ToList() ?? new(),
            CraftedGear = gear?.OwnedIds.Select(id => (string?)id).ToList() ?? new(),
            TutorialDone = tutorial?.IsDone ?? true,
            Story = story is null ? null : new StorySave { IntroSeen = story.IntroSeen, FirstBossBeaten = story.FirstBossBeaten },
        };
    }

    /// <summary>
    /// Replaces the game state with this save. The inventory, bank and keep slots are emptied first.
    /// Anything in the save that doesn't fit the game (an unknown item, skill or upgrade, a bad slot or
    /// an out-of-range number) is skipped or clamped and listed in the report, so a damaged save never
    /// throws. Skills and upgrades the save doesn't mention keep their current values. When
    /// <paramref name="powerUps"/> is given, its counts are reset and then read from the save. The same goes for
    /// <paramref name="milestones"/> and <paramref name="gear"/>. When <paramref name="tutorial"/> is given it is
    /// marked done or started from the first step, following <see cref="TutorialIsDone"/>. When <paramref name="story"/>
    /// is given its flags are set from <see cref="Story"/> (a save without it: intro seen, no guardian beaten).
    /// </summary>
    public SaveApplyReport ApplyTo(
        SkillSet skills, Inventory inventory, Bank bank, KeepSlots keepSlots, Shop shop, ItemCatalog catalog,
        PowerUps? powerUps = null, Milestones? milestones = null, CraftedGear? gear = null, Tutorial? tutorial = null,
        StoryFlags? story = null)
    {
        ArgumentNullException.ThrowIfNull(skills);
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(bank);
        ArgumentNullException.ThrowIfNull(keepSlots);
        ArgumentNullException.ThrowIfNull(shop);
        ArgumentNullException.ThrowIfNull(catalog);

        var warnings = new List<string>();

        ApplySkills(skills, warnings);
        ApplyUpgrades(shop, warnings);
        if (powerUps is not null)
        {
            ApplyPowerUps(powerUps, warnings);
        }

        if (milestones is not null)
        {
            milestones.Reset();
            foreach (string? id in Milestones ?? new())
            {
                if (!milestones.Restore(id))
                {
                    warnings.Add($"Skipped unknown milestone '{id}'.");
                }
            }
        }

        if (gear is not null)
        {
            gear.Reset();
            foreach (string? id in CraftedGear ?? new())
            {
                if (!gear.Restore(id))
                {
                    warnings.Add($"Skipped unknown crafted gear '{id}'.");
                }
            }
        }

        tutorial?.Restore(TutorialIsDone);
        story?.Restore(Story?.IntroSeen ?? true, Story?.FirstBossBeaten ?? false);

        inventory.Clear();
        if (InventorySlotCount > inventory.SlotCount)
        {
            inventory.AddSlots(InventorySlotCount - inventory.SlotCount);
        }

        inventory.Restore(ReadSlots(Inventory, inventory.SlotCount, catalog, "inventory", warnings));

        bank.Clear();
        bank.Restore(ReadBank(catalog, warnings));

        keepSlots.Restore(ReadSlots(KeepSlots, keepSlots.SlotCount, catalog, "keep slot", warnings));

        return new SaveApplyReport(warnings);
    }

    private void ApplySkills(SkillSet skills, List<string> warnings)
    {
        foreach (var save in Skills ?? new())
        {
            if (save?.Name is null || !skills.TryGet(save.Name, out Skill? skill) || skill is null)
            {
                warnings.Add($"Skipped unknown skill '{save?.Name}'.");
                continue;
            }

            if (!skill.Restore(save.Level, save.Xp, save.LevelCap))
            {
                warnings.Add($"Fixed out-of-range values for skill '{skill.Name}'.");
            }
        }
    }

    private void ApplyUpgrades(Shop shop, List<string> warnings)
    {
        foreach (var save in Upgrades ?? new())
        {
            if (save?.TrackId is null || shop.Get(save.TrackId) is not { } track)
            {
                warnings.Add($"Skipped unknown upgrade '{save?.TrackId}'.");
                continue;
            }

            if (!track.Restore(save.Level))
            {
                warnings.Add($"Fixed out-of-range level for upgrade '{track.Id}'.");
            }
        }
    }

    private void ApplyPowerUps(PowerUps powerUps, List<string> warnings)
    {
        powerUps.Reset();
        var seen = new HashSet<PowerUpKind>();
        foreach (var save in PowerUps ?? new())
        {
            if (!Shift.Core.PowerUps.TryParse(save?.Kind, out PowerUpKind kind) || !seen.Add(kind))
            {
                warnings.Add($"Skipped unknown or repeated power-up '{save?.Kind}'.");
                continue;
            }

            if (!powerUps.Restore(kind, save!.Count))
            {
                warnings.Add($"Fixed out-of-range count for power-up '{kind}'.");
            }
        }
    }

    private List<ItemStack> ReadBank(ItemCatalog catalog, List<string> warnings)
    {
        var stacks = new List<ItemStack>();
        foreach (var save in Bank ?? new())
        {
            if (TryReadStack(save?.ItemId, save?.Count ?? 0, int.MaxValue, catalog, "bank", warnings) is { } stack)
            {
                stacks.Add(stack);
            }
        }

        return stacks;
    }

    private static ItemStack?[] ReadSlots(
        List<SlotSave?>? saves, int slotCount, ItemCatalog catalog, string where, List<string> warnings)
    {
        var slots = new ItemStack?[slotCount];
        foreach (var save in saves ?? new())
        {
            if (save is null || save.Slot < 0 || save.Slot >= slotCount || slots[save.Slot] is not null)
            {
                warnings.Add($"Skipped a bad {where} slot ({save?.Slot}).");
                continue;
            }

            slots[save.Slot] = TryReadStack(save.ItemId, save.Count, null, catalog, where, warnings);
        }

        return slots;
    }

    /// <summary>
    /// Turns a stored id and count into a stack, or null if it can't be used. A count above the limit
    /// (the item's stack size when <paramref name="maxCount"/> is null) is clamped.
    /// </summary>
    private static ItemStack? TryReadStack(
        string? itemId, int count, int? maxCount, ItemCatalog catalog, string where, List<string> warnings)
    {
        if (!catalog.TryGet(itemId, out Item? item) || item is null)
        {
            warnings.Add($"Skipped unknown item '{itemId}' in the {where}.");
            return null;
        }

        if (count <= 0)
        {
            warnings.Add($"Skipped {item.Name} with a count of {count} in the {where}.");
            return null;
        }

        int limit = maxCount ?? item.MaxStackSize;
        if (count > limit)
        {
            warnings.Add($"Reduced {item.Name} from {count} to {limit} in the {where}.");
            count = limit;
        }

        return new ItemStack(item, count);
    }

    private static List<SlotSave?> CaptureSlots(IReadOnlyList<ItemStack?> slots)
    {
        var saves = new List<SlotSave?>();
        for (int i = 0; i < slots.Count; i++)
        {
            if (slots[i] is { } stack)
            {
                saves.Add(new SlotSave { Slot = i, ItemId = stack.Item.Id, Count = stack.Count });
            }
        }

        return saves;
    }
}
