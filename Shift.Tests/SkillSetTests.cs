using Shift.Core;

namespace Shift.Tests;

public class SkillSetTests
{
    [Fact]
    public void NewSkillSet_IsEmpty()
    {
        var skills = new SkillSet();

        Assert.Equal(0, skills.Count);
        Assert.Empty(skills);
    }

    [Fact]
    public void Add_ThenGet_ReturnsSameSkill()
    {
        var skills = new SkillSet();
        var melee = new Skill("Melee");

        skills.Add(melee);

        Assert.Equal(1, skills.Count);
        Assert.Same(melee, skills.Get("Melee"));
        Assert.True(skills.Contains("Melee"));
    }

    [Fact]
    public void Get_IgnoresCase()
    {
        var skills = new SkillSet();
        var melee = new Skill("Melee");
        skills.Add(melee);

        Assert.Same(melee, skills.Get("melee"));
        Assert.True(skills.Contains("MELEE"));
    }

    [Fact]
    public void Add_DuplicateName_Throws()
    {
        var skills = new SkillSet();
        skills.Add(new Skill("Melee"));

        Assert.Throws<ArgumentException>(() => skills.Add(new Skill("melee")));
    }

    [Fact]
    public void Add_Null_Throws()
    {
        var skills = new SkillSet();

        Assert.Throws<ArgumentNullException>(() => skills.Add(null!));
    }

    [Fact]
    public void Get_MissingSkill_Throws()
    {
        var skills = new SkillSet();

        Assert.Throws<KeyNotFoundException>(() => skills.Get("Melee"));
    }

    [Fact]
    public void TryGet_MissingSkill_ReturnsFalse()
    {
        var skills = new SkillSet();

        Assert.False(skills.TryGet("Melee", out Skill? skill));
        Assert.Null(skill);
    }

    [Fact]
    public void AddXp_ByName_LevelsTheRightSkill()
    {
        var skills = new SkillSet();
        skills.Add(new Skill("Melee"));
        skills.Add(new Skill("Mining"));

        int gained = skills.AddXp("melee", 225);

        Assert.Equal(2, gained);
        Assert.Equal(3, skills.Get("Melee").Level);
        Assert.Equal(1, skills.Get("Mining").Level);
    }

    [Fact]
    public void SkillLeveledUp_FiresForAnySkill_WithSkillAndNewLevel()
    {
        var skills = new SkillSet();
        var melee = new Skill("Melee");
        var mining = new Skill("Mining");
        skills.Add(melee);
        skills.Add(mining);
        var events = new List<(string Name, int Level)>();
        skills.SkillLeveledUp += (skill, level) => events.Add((skill.Name, level));

        melee.AddXp(225);
        mining.AddXp(100);

        Assert.Equal(new[] { ("Melee", 2), ("Melee", 3), ("Mining", 2) }, events);
    }

    [Fact]
    public void Enumerate_ReturnsEverySkill()
    {
        var skills = new SkillSet();
        skills.Add(new Skill("Melee"));
        skills.Add(new Skill("Mining"));

        Assert.Equal(new[] { "Melee", "Mining" }, skills.Select(s => s.Name).OrderBy(n => n));
    }

    // --- SkillChanged event (used by the HUD) ---

    [Fact]
    public void SkillChanged_FiresWithTheSkillWhoseXpChanged()
    {
        var skills = new SkillSet();
        var mining = new Skill("Mining");
        var combat = new Skill("Combat");
        skills.Add(mining);
        skills.Add(combat);
        var changed = new List<string>();
        skills.SkillChanged += skill => changed.Add(skill.Name);

        skills.AddXp("Combat", 3);
        mining.AddXp(1);

        Assert.Equal(new[] { "Combat", "Mining" }, changed);
    }
}
