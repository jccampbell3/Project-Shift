namespace Shift.Core;

/// <summary>
/// How far the player is in the story: whether the intro was seen and whether a rift guardian (boss) was beaten.
/// Flags only ever turn on during play; <see cref="Restore"/> sets them from a save. Saved in the save file.
/// This class has no Godot references.
/// </summary>
public sealed class StoryFlags
{
    /// <summary>True once the intro was shown (read to the end or skipped). It is never shown again.</summary>
    public bool IntroSeen { get; private set; }

    /// <summary>True once the player has beaten a rift guardian. The Warden says something new after it.</summary>
    public bool FirstBossBeaten { get; private set; }

    /// <summary>Fires whenever a flag changes.</summary>
    public event Action? Changed;

    /// <summary>Marks the intro as seen. Returns true if that changed anything.</summary>
    public bool MarkIntroSeen()
    {
        if (IntroSeen)
        {
            return false;
        }

        IntroSeen = true;
        Changed?.Invoke();
        return true;
    }

    /// <summary>Marks a guardian as beaten. Returns true the first time only.</summary>
    public bool MarkBossBeaten()
    {
        if (FirstBossBeaten)
        {
            return false;
        }

        FirstBossBeaten = true;
        Changed?.Invoke();
        return true;
    }

    /// <summary>Sets both flags, for loading a save or starting a new game. Fires <see cref="Changed"/>.</summary>
    public void Restore(bool introSeen, bool firstBossBeaten)
    {
        IntroSeen = introSeen;
        FirstBossBeaten = firstBossBeaten;
        Changed?.Invoke();
    }
}

/// <summary>The story's words: the intro panels and the Warden's dialogue.</summary>
public static class StoryText
{
    /// <summary>The Warden's name, shown as the speaker.</summary>
    public const string Warden = "The Warden";

    /// <summary>The intro shown once on a new game, one panel per line (narration, no speaker).</summary>
    public static IReadOnlyList<DialogueLine> Intro { get; } = Narration(
        "You were a surveyor for the Shift Works, mapping the deep places beneath the valley.",
        "Then the ground split. Tears of violet light opened across the land: rifts.",
        "Each rift leads into a world that shifts and rebuilds itself every time you step inside.",
        "Strange creatures pour out of them, and a guardian waits at the heart of every one.",
        "Stepping through a rift is called the Shift. Few who take it come back unchanged, or at all.",
        "The Warden keeps the last safe ground: the hub. Find her. She'll tell you where to begin.");

    /// <summary>What the Warden says before any guardian is beaten: the first goal.</summary>
    public static IReadOnlyList<DialogueLine> WardenFirstGoal { get; } = Spoken(
        "So the Shift Works sent someone after all. Good. This hub is the last safe ground in the valley.",
        "The rifts are spreading. Each one is held open by a guardian waiting at its far end.",
        "Your first task: step into a rift, fight your way to the guardian and beat it. Then come back here.",
        "Dying out there costs you what you carry and what's in the bank. Put your best things in the keep slots.",
        "Gather ore and plants out in the wilds, and trade them at the shop for better gear. Now go.");

    /// <summary>What the Warden says once a guardian has been beaten.</summary>
    public static IReadOnlyList<DialogueLine> WardenAfterBoss { get; } = Spoken(
        "You beat a guardian and walked back out. The rifts will remember that.",
        "Some rifts glow gold. They're shorter, with no guardian, and a shrine at the end that makes you stronger for good.",
        "Level your skills to unlock new recipes at the workbench. The deeper areas won't be kind to you.",
        "Keep pushing. Every guardian that falls is one less rift tearing at the valley.");

    /// <summary>The Warden's dialogue for where the story is now.</summary>
    public static IReadOnlyList<DialogueLine> WardenLines(StoryFlags flags)
    {
        ArgumentNullException.ThrowIfNull(flags);
        return flags.FirstBossBeaten ? WardenAfterBoss : WardenFirstGoal;
    }

    private static DialogueLine[] Narration(params string[] texts) =>
        texts.Select(t => new DialogueLine("", t)).ToArray();

    private static DialogueLine[] Spoken(params string[] texts) =>
        texts.Select(t => new DialogueLine(Warden, t)).ToArray();
}
