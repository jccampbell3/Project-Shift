using Shift.Core;

namespace Shift.Tests;

public class DialogueTests
{
    private static Dialogue ThreeLines() => new(new[]
    {
        new DialogueLine("A", "one"),
        new DialogueLine("B", "two"),
        new DialogueLine("", "three"),
    });

    [Fact]
    public void StartsOnTheFirstLine()
    {
        Dialogue d = ThreeLines();

        Assert.Equal("one", d.Current!.Text);
        Assert.Equal("A", d.Current.Speaker);
        Assert.Equal(0, d.Index);
        Assert.False(d.IsFinished);
        Assert.Equal("1 / 3", d.ProgressText);
        Assert.False(d.IsOnLastLine);
    }

    [Fact]
    public void Advance_ShowsEachLineInOrder_ThenFinishes()
    {
        Dialogue d = ThreeLines();
        var seen = new List<string>();
        var finished = new List<bool>();
        d.LineChanged += l => seen.Add(l.Text);
        d.Finished += finished.Add;

        Assert.True(d.Advance());
        Assert.Equal("2 / 3", d.ProgressText);
        Assert.True(d.Advance());
        Assert.True(d.IsOnLastLine);
        Assert.Empty(finished);
        Assert.True(d.Advance());

        Assert.Equal(new[] { "two", "three" }, seen);
        Assert.True(d.IsFinished);
        Assert.False(d.WasSkipped);
        Assert.Null(d.Current);
        Assert.False(d.IsOnLastLine);
        Assert.Equal(new[] { false }, finished);
    }

    [Fact]
    public void AFinishedDialogue_IgnoresAdvanceAndSkip()
    {
        Dialogue d = ThreeLines();
        d.Advance();
        d.Advance();
        d.Advance();
        int ends = 0;
        d.Finished += _ => ends++;

        Assert.False(d.Advance());
        Assert.False(d.Skip());
        Assert.Equal(0, ends);
    }

    [Fact]
    public void Skip_FinishesStraightAway()
    {
        Dialogue d = ThreeLines();
        d.Advance();
        var finished = new List<bool>();
        d.Finished += finished.Add;

        Assert.True(d.Skip());

        Assert.True(d.IsFinished);
        Assert.True(d.WasSkipped);
        Assert.Null(d.Current);
        Assert.Equal(new[] { true }, finished);
        Assert.False(d.Skip());
        Assert.Equal(1, finished.Count);
    }

    [Fact]
    public void OneLine_FinishesOnTheFirstAdvance()
    {
        var d = new Dialogue(new[] { new DialogueLine("A", "only") });

        Assert.True(d.IsOnLastLine);
        d.Advance();
        Assert.True(d.IsFinished);
    }

    [Fact]
    public void NeedsAtLeastOneLine()
    {
        Assert.Throws<ArgumentException>(() => new Dialogue(Array.Empty<DialogueLine>()));
        Assert.Throws<ArgumentNullException>(() => new Dialogue(null!));
    }

    [Fact]
    public void Narration_IsALineWithNoSpeaker()
    {
        Assert.True(new DialogueLine("", "x").IsNarration);
        Assert.True(new DialogueLine("  ", "x").IsNarration);
        Assert.False(new DialogueLine("Warden", "x").IsNarration);
    }
}

public class StoryFlagsTests
{
    [Fact]
    public void StartWithNothingDone()
    {
        var flags = new StoryFlags();

        Assert.False(flags.IntroSeen);
        Assert.False(flags.FirstBossBeaten);
    }

    [Fact]
    public void Marking_TurnsAFlagOnOnce_AndFiresChangedOnce()
    {
        var flags = new StoryFlags();
        int changes = 0;
        flags.Changed += () => changes++;

        Assert.True(flags.MarkIntroSeen());
        Assert.False(flags.MarkIntroSeen());
        Assert.True(flags.MarkBossBeaten());
        Assert.False(flags.MarkBossBeaten());

        Assert.True(flags.IntroSeen);
        Assert.True(flags.FirstBossBeaten);
        Assert.Equal(2, changes);
    }

    [Fact]
    public void Restore_SetsBothFlags_EvenBackToOff()
    {
        var flags = new StoryFlags();
        flags.MarkIntroSeen();
        flags.MarkBossBeaten();

        flags.Restore(introSeen: false, firstBossBeaten: false);
        Assert.False(flags.IntroSeen);
        Assert.False(flags.FirstBossBeaten);

        flags.Restore(introSeen: true, firstBossBeaten: true);
        Assert.True(flags.IntroSeen);
        Assert.True(flags.FirstBossBeaten);
    }
}

public class StoryTextTests
{
    [Fact]
    public void Intro_HasFourToSixPanels_AllNarration()
    {
        Assert.InRange(StoryText.Intro.Count, 4, 6);
        Assert.All(StoryText.Intro, l =>
        {
            Assert.True(l.IsNarration);
            Assert.False(string.IsNullOrWhiteSpace(l.Text));
        });
    }

    [Fact]
    public void Intro_ExplainsTheRiftsAndTheShift_AndPointsToTheWarden()
    {
        string all = string.Join(" ", StoryText.Intro.Select(l => l.Text));

        Assert.Contains("rift", all);
        Assert.Contains("the Shift", all);
        Assert.Contains("Warden", all);
    }

    [Fact]
    public void Warden_GivesTheFirstGoal_BeforeAnyBossIsBeaten()
    {
        IReadOnlyList<DialogueLine> lines = StoryText.WardenLines(new StoryFlags());

        Assert.Same(StoryText.WardenFirstGoal, lines);
        Assert.All(lines, l => Assert.Equal(StoryText.Warden, l.Speaker));
        Assert.Contains(lines, l => l.Text.Contains("step into a rift") && l.Text.Contains("guardian"));
    }

    [Fact]
    public void Warden_SaysSomethingNew_AfterABossIsBeaten()
    {
        var flags = new StoryFlags();
        flags.MarkBossBeaten();

        IReadOnlyList<DialogueLine> lines = StoryText.WardenLines(flags);

        Assert.Same(StoryText.WardenAfterBoss, lines);
        Assert.NotEqual(StoryText.WardenFirstGoal.Select(l => l.Text), lines.Select(l => l.Text));
        Assert.All(lines, l => Assert.Equal(StoryText.Warden, l.Speaker));
    }

    [Fact]
    public void WardenLines_NeedsFlags()
    {
        Assert.Throws<ArgumentNullException>(() => StoryText.WardenLines(null!));
    }
}

public class StorySaveTests
{
    private sealed class Game
    {
        public SkillSet Skills { get; } = new();
        public Inventory Inventory { get; } = new();
        public Bank Bank { get; } = new();
        public KeepSlots KeepSlots { get; } = new();
        public Shop Shop { get; } = new(WeaponTiers.CreateTrack());
        public StoryFlags Story { get; } = new();

        public SaveData Capture() => SaveData.Capture(Skills, Inventory, Bank, KeepSlots, Shop, story: Story);

        public void Apply(SaveData data) =>
            data.ApplyTo(Skills, Inventory, Bank, KeepSlots, Shop, ItemCatalog.CreateDefault(), story: Story);
    }

    private static SaveData RoundTrip(SaveData data) => SaveSerializer.FromJson(SaveSerializer.ToJson(data)).Data!;

    [Fact]
    public void CurrentVersion_IsSix()
    {
        Assert.Equal(6, SaveData.CurrentVersion);
    }

    [Fact]
    public void ABlankSave_HasNothingDone()
    {
        var game = new Game();
        game.Story.MarkIntroSeen();
        game.Story.MarkBossBeaten();

        game.Apply(SaveData.Blank(game.Skills, game.Shop));

        Assert.False(game.Story.IntroSeen);
        Assert.False(game.Story.FirstBossBeaten);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void TheFlags_SurviveSavingAndLoading(bool introSeen, bool bossBeaten)
    {
        var game = new Game();
        game.Story.Restore(introSeen, bossBeaten);

        var reloaded = new Game();
        reloaded.Story.Restore(!introSeen, !bossBeaten);
        reloaded.Apply(RoundTrip(game.Capture()));

        Assert.Equal(introSeen, reloaded.Story.IntroSeen);
        Assert.Equal(bossBeaten, reloaded.Story.FirstBossBeaten);
    }

    [Fact]
    public void ASaveFromBeforeTheStory_HasSeenTheIntro_ButBeatenNoBoss()
    {
        SaveData data = SaveSerializer.FromJson("{\"Version\": 5, \"tutorialDone\": true}").Data!;
        var game = new Game();
        game.Story.MarkBossBeaten();

        game.Apply(data);

        Assert.Null(data.Story);
        Assert.True(game.Story.IntroSeen);
        Assert.False(game.Story.FirstBossBeaten);
    }

    [Fact]
    public void CaptureWithoutFlags_LeavesTheStoryOut_AndApplyWithoutFlagsIgnoresIt()
    {
        var game = new Game();
        SaveData data = SaveData.Capture(game.Skills, game.Inventory, game.Bank, game.KeepSlots, game.Shop);
        Assert.Null(data.Story);

        data.Story = new StorySave { IntroSeen = true, FirstBossBeaten = true };
        data.ApplyTo(game.Skills, game.Inventory, game.Bank, game.KeepSlots, game.Shop, ItemCatalog.CreateDefault());
        Assert.False(game.Story.IntroSeen);
    }

    [Fact]
    public void TheJson_StoresTheFlags()
    {
        var game = new Game();
        game.Story.MarkIntroSeen();
        game.Story.MarkBossBeaten();

        string json = SaveSerializer.ToJson(game.Capture());

        Assert.Contains("\"introSeen\": true", json);
        Assert.Contains("\"firstBossBeaten\": true", json);
    }
}
