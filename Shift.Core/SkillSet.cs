using System.Collections;

namespace Shift.Core;

/// <summary>
/// All of the player's skills, looked up by name. Names ignore case, so "melee" finds "Melee".
/// <see cref="SkillLeveledUp"/> fires when any skill in the set levels up, so the game can
/// listen in one place instead of on every skill.
/// This class has no Godot references.
/// </summary>
public sealed class SkillSet : IEnumerable<Skill>
{
    private readonly Dictionary<string, Skill> _skills = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>How many skills are in the set.</summary>
    public int Count => _skills.Count;

    /// <summary>Fires when any skill in the set levels up, with that skill and its new level.</summary>
    public event Action<Skill, int>? SkillLeveledUp;

    /// <summary>
    /// Fires when any skill's XP, level or cap changes, with that skill.
    /// See <see cref="Skill.Changed"/>.
    /// </summary>
    public event Action<Skill>? SkillChanged;

    /// <summary>Adds a skill to the set.</summary>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="skill"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when a skill with the same name is already in the set.</exception>
    public void Add(Skill skill)
    {
        ArgumentNullException.ThrowIfNull(skill);

        if (!_skills.TryAdd(skill.Name, skill))
        {
            throw new ArgumentException($"A skill named '{skill.Name}' is already in the set.", nameof(skill));
        }

        skill.LeveledUp += newLevel => SkillLeveledUp?.Invoke(skill, newLevel);
        skill.Changed += () => SkillChanged?.Invoke(skill);
    }

    /// <summary>True if a skill with this name is in the set.</summary>
    public bool Contains(string name) => _skills.ContainsKey(name);

    /// <summary>Finds a skill by name.</summary>
    /// <exception cref="KeyNotFoundException">Thrown when no skill has that name.</exception>
    public Skill Get(string name) =>
        _skills.TryGetValue(name, out Skill? skill)
            ? skill
            : throw new KeyNotFoundException($"No skill named '{name}' is in the set.");

    /// <summary>Finds a skill by name without throwing. Returns false if it isn't in the set.</summary>
    public bool TryGet(string name, out Skill? skill) => _skills.TryGetValue(name, out skill);

    /// <summary>Adds XP to the named skill. Returns how many levels it gained.</summary>
    /// <exception cref="KeyNotFoundException">Thrown when no skill has that name.</exception>
    public int AddXp(string name, int amount) => Get(name).AddXp(amount);

    public IEnumerator<Skill> GetEnumerator() => _skills.Values.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
