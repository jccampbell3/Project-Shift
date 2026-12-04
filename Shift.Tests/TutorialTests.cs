using Shift.Core;

namespace Shift.Tests;

public class TutorialTests
{
    private static void DoAllSteps(Tutorial tutorial)
    {
        foreach (TutorialStep step in tutorial.Steps)
        {
            if (step.Action == TutorialAction.Move)
            {
                tutorial.ReportMove(Tutorial.MoveSecondsNeeded);
            }
            else
            {
                tutorial.Report(step.Action);
            }
        }
    }

    [Fact]
    public void DefaultSteps_TeachMoveJumpAttackDashInteractAndTab_InThatOrder()
    {
        Assert.Equal(
            new[]
            {
                TutorialAction.Move, TutorialAction.Jump, TutorialAction.Attack,
                TutorialAction.Dash, TutorialAction.Interact, TutorialAction.ToggleDetails,
            },
            Tutorial.DefaultSteps.Select(s => s.Action));
        Assert.All(Tutorial.DefaultSteps, s =>
        {
            Assert.False(string.IsNullOrWhiteSpace(s.Name));
            Assert.False(string.IsNullOrWhiteSpace(s.Prompt));
        });
    }

    [Fact]
    public void ANewTutorial_ShowsTheFirstStep()
    {
        var tutorial = new Tutorial();

        Assert.True(tutorial.IsRunning);
        Assert.False(tutorial.IsDone);
        Assert.Equal(TutorialAction.Move, tutorial.CurrentStep!.Action);
        Assert.Equal(0, tutorial.CompletedCount);
        Assert.Equal("Tutorial 1 / 6", tutorial.ProgressText);
    }

    [Fact]
    public void ATutorialMadeDone_ShowsNothing()
    {
        var tutorial = new Tutorial(done: true);

        Assert.True(tutorial.IsDone);
        Assert.False(tutorial.IsRunning);
        Assert.Null(tutorial.CurrentStep);
    }

    [Fact]
    public void Steps_ShowOneAtATime_AndOnlyTheMatchingActionCompletesThem()
    {
        var tutorial = new Tutorial();
        tutorial.ReportMove(Tutorial.MoveSecondsNeeded);

        Assert.False(tutorial.Report(TutorialAction.Attack));
        Assert.False(tutorial.Report(TutorialAction.ToggleDetails));
        Assert.Equal(TutorialAction.Jump, tutorial.CurrentStep!.Action);

        Assert.True(tutorial.Report(TutorialAction.Jump));
        Assert.Equal(TutorialAction.Attack, tutorial.CurrentStep!.Action);
        Assert.Equal(2, tutorial.CompletedCount);
        Assert.True(tutorial.IsStepComplete(0));
        Assert.True(tutorial.IsStepComplete(1));
        Assert.False(tutorial.IsStepComplete(2));
        Assert.Equal("Tutorial 3 / 6", tutorial.ProgressText);
    }

    [Fact]
    public void Move_NeedsEnoughWalking_NotJustATap()
    {
        var tutorial = new Tutorial();

        Assert.False(tutorial.ReportMove(0.2f));
        Assert.False(tutorial.ReportMove(0.2f));
        Assert.Equal(TutorialAction.Move, tutorial.CurrentStep!.Action);
        Assert.True(tutorial.ReportMove(0.2f));
        Assert.Equal(TutorialAction.Jump, tutorial.CurrentStep!.Action);
    }

    [Fact]
    public void Move_CannotBeCompletedByReport_AndWalkingDoesNothingOnOtherSteps()
    {
        var tutorial = new Tutorial();

        Assert.False(tutorial.Report(TutorialAction.Move));
        tutorial.ReportMove(Tutorial.MoveSecondsNeeded);

        Assert.False(tutorial.ReportMove(10f));
        Assert.Equal(TutorialAction.Jump, tutorial.CurrentStep!.Action);
    }

    [Fact]
    public void Move_IgnoresZeroOrNegativeTime()
    {
        var tutorial = new Tutorial();

        Assert.False(tutorial.ReportMove(0f));
        Assert.False(tutorial.ReportMove(-5f));
        Assert.False(tutorial.ReportMove(0.4f));
    }

    [Fact]
    public void DoingEveryStep_FinishesTheTutorial_NotSkipped()
    {
        var tutorial = new Tutorial();
        var ended = new List<bool>();
        var completed = new List<TutorialAction>();
        tutorial.Ended += ended.Add;
        tutorial.StepCompleted += s => completed.Add(s.Action);

        DoAllSteps(tutorial);

        Assert.True(tutorial.IsDone);
        Assert.False(tutorial.WasSkipped);
        Assert.Null(tutorial.CurrentStep);
        Assert.Equal(tutorial.Steps.Count, tutorial.CompletedCount);
        Assert.Equal(new[] { false }, ended);
        Assert.Equal(tutorial.Steps.Select(s => s.Action), completed);
    }

    [Fact]
    public void AFinishedTutorial_IgnoresMoreActions()
    {
        var tutorial = new Tutorial();
        DoAllSteps(tutorial);
        int ends = 0;
        tutorial.Ended += _ => ends++;

        Assert.False(tutorial.Report(TutorialAction.Jump));
        Assert.False(tutorial.ReportMove(5f));
        Assert.False(tutorial.Skip());
        Assert.Equal(0, ends);
    }

    [Fact]
    public void Skip_EndsTheTutorialAtAnyStep()
    {
        var tutorial = new Tutorial();
        tutorial.ReportMove(Tutorial.MoveSecondsNeeded);
        var ended = new List<bool>();
        tutorial.Ended += ended.Add;

        Assert.True(tutorial.Skip());

        Assert.True(tutorial.IsDone);
        Assert.True(tutorial.WasSkipped);
        Assert.Null(tutorial.CurrentStep);
        Assert.Equal(new[] { true }, ended);
        Assert.False(tutorial.Report(TutorialAction.Jump));
    }

    [Fact]
    public void Skip_Twice_OnlyEndsOnce()
    {
        var tutorial = new Tutorial();
        int ends = 0;
        tutorial.Ended += _ => ends++;

        Assert.True(tutorial.Skip());
        Assert.False(tutorial.Skip());
        Assert.Equal(1, ends);
    }

    [Fact]
    public void Restart_StartsAgainFromTheFirstStep()
    {
        var tutorial = new Tutorial();
        tutorial.ReportMove(Tutorial.MoveSecondsNeeded);
        tutorial.ReportMove(0.3f);
        tutorial.Skip();

        tutorial.Restart();

        Assert.True(tutorial.IsRunning);
        Assert.False(tutorial.WasSkipped);
        Assert.Equal(0, tutorial.CompletedCount);
        Assert.Equal(TutorialAction.Move, tutorial.CurrentStep!.Action);
        Assert.False(tutorial.ReportMove(0.3f));
    }

    [Fact]
    public void Restore_Done_EndsWithoutFiringEnded()
    {
        var tutorial = new Tutorial();
        int ends = 0;
        tutorial.Ended += _ => ends++;

        tutorial.Restore(done: true);

        Assert.True(tutorial.IsDone);
        Assert.Null(tutorial.CurrentStep);
        Assert.Equal(0, ends);
    }

    [Fact]
    public void Restore_NotDone_StartsFromTheFirstStep()
    {
        var tutorial = new Tutorial(done: true);

        tutorial.Restore(done: false);

        Assert.True(tutorial.IsRunning);
        Assert.Equal(TutorialAction.Move, tutorial.CurrentStep!.Action);
    }

    [Fact]
    public void Changed_FiresForEachStepSkipAndRestart()
    {
        var tutorial = new Tutorial();
        int changes = 0;
        tutorial.Changed += () => changes++;

        tutorial.ReportMove(Tutorial.MoveSecondsNeeded);
        tutorial.Report(TutorialAction.Jump);
        tutorial.Skip();
        tutorial.Restart();

        Assert.Equal(4, changes);
    }

    [Fact]
    public void CustomSteps_AreUsed_AndAnEmptyListIsRejected()
    {
        var tutorial = new Tutorial(steps: new[] { new TutorialStep(TutorialAction.Dash, "Dash", "Dash!") });

        Assert.True(tutorial.Report(TutorialAction.Dash));
        Assert.True(tutorial.IsDone);
        Assert.Throws<ArgumentException>(() => new Tutorial(steps: Array.Empty<TutorialStep>()));
    }
}

public class TutorialSaveTests
{
    private sealed class Game
    {
        public SkillSet Skills { get; } = new();
        public Inventory Inventory { get; } = new();
        public Bank Bank { get; } = new();
        public KeepSlots KeepSlots { get; } = new();
        public Shop Shop { get; } = new(WeaponTiers.CreateTrack());
        public Tutorial Tutorial { get; } = new();

        public SaveData Capture() => SaveData.Capture(Skills, Inventory, Bank, KeepSlots, Shop, tutorial: Tutorial);

        public void Apply(SaveData data) =>
            data.ApplyTo(Skills, Inventory, Bank, KeepSlots, Shop, ItemCatalog.CreateDefault(), tutorial: Tutorial);
    }

    private static SaveData RoundTrip(SaveData data) => SaveSerializer.FromJson(SaveSerializer.ToJson(data)).Data!;

    [Fact]
    public void CurrentVersion_IsAtLeastFive()
    {
        Assert.True(SaveData.CurrentVersion >= 5);
    }

    [Fact]
    public void ABlankSave_HasTheTutorialToDo()
    {
        var game = new Game();
        game.Tutorial.Skip();

        SaveData blank = SaveData.Blank(game.Skills, game.Shop);
        game.Apply(blank);

        Assert.False(blank.TutorialIsDone);
        Assert.True(game.Tutorial.IsRunning);
    }

    [Fact]
    public void ASkippedTutorial_StaysDoneAfterSavingAndLoading()
    {
        var game = new Game();
        game.Tutorial.Skip();

        SaveData loaded = RoundTrip(game.Capture());
        var reloaded = new Game();
        reloaded.Apply(loaded);

        Assert.True(loaded.TutorialDone);
        Assert.True(reloaded.Tutorial.IsDone);
    }

    [Fact]
    public void AFinishedTutorial_StaysDoneAfterSavingAndLoading()
    {
        var game = new Game();
        game.Tutorial.ReportMove(Tutorial.MoveSecondsNeeded);
        foreach (TutorialStep step in game.Tutorial.Steps.Skip(1))
        {
            game.Tutorial.Report(step.Action);
        }

        var reloaded = new Game();
        reloaded.Apply(RoundTrip(game.Capture()));

        Assert.True(game.Tutorial.IsDone);
        Assert.True(reloaded.Tutorial.IsDone);
    }

    [Fact]
    public void AnUnfinishedTutorial_StartsAgainFromTheFirstStepAfterLoading()
    {
        var game = new Game();
        game.Tutorial.ReportMove(Tutorial.MoveSecondsNeeded);
        game.Tutorial.Report(TutorialAction.Jump);

        SaveData loaded = RoundTrip(game.Capture());
        var reloaded = new Game();
        reloaded.Tutorial.Skip();
        reloaded.Apply(loaded);

        Assert.False(loaded.TutorialDone);
        Assert.True(reloaded.Tutorial.IsRunning);
        Assert.Equal(0, reloaded.Tutorial.CompletedCount);
    }

    [Fact]
    public void ASaveFromBeforeTheTutorial_CountsAsDone()
    {
        SaveLoadResult result = SaveSerializer.FromJson("{\"Version\": 4, \"currentArea\": \"hub\"}");
        var game = new Game();
        game.Apply(result.Data!);

        Assert.Null(result.Data!.TutorialDone);
        Assert.True(result.Data.TutorialIsDone);
        Assert.True(game.Tutorial.IsDone);
    }

    [Fact]
    public void CaptureWithoutATutorial_SaysDone_AndApplyWithoutOneIgnoresIt()
    {
        var game = new Game();
        SaveData data = SaveData.Capture(game.Skills, game.Inventory, game.Bank, game.KeepSlots, game.Shop);
        data.TutorialDone = false;
        data.ApplyTo(game.Skills, game.Inventory, game.Bank, game.KeepSlots, game.Shop, ItemCatalog.CreateDefault());

        Assert.True(SaveData.Capture(game.Skills, game.Inventory, game.Bank, game.KeepSlots, game.Shop).TutorialIsDone);
        Assert.True(game.Tutorial.IsRunning);
    }

    [Fact]
    public void TheJson_StoresTheFlag()
    {
        var game = new Game();
        game.Tutorial.Skip();

        Assert.Contains("\"tutorialDone\": true", SaveSerializer.ToJson(game.Capture()));
    }
}
