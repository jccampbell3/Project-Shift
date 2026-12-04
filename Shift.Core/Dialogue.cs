namespace Shift.Core;

/// <summary>One line of dialogue: who says it (empty for narration, such as the intro panels) and the text.</summary>
public sealed record DialogueLine(string Speaker, string Text)
{
    /// <summary>True when nobody speaks the line (narration).</summary>
    public bool IsNarration => string.IsNullOrWhiteSpace(Speaker);
}

/// <summary>
/// A run of dialogue lines shown one at a time. <see cref="Advance"/> (E or a click in the game) moves to the next
/// line and, after the last one, finishes it. <see cref="Skip"/> finishes it straight away. Finished dialogue
/// ignores everything. This class has no Godot references.
/// </summary>
public sealed class Dialogue
{
    /// <summary>Dialogue made of <paramref name="lines"/>, showing the first one. It needs at least one line.</summary>
    public Dialogue(IReadOnlyList<DialogueLine> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        if (lines.Count == 0)
        {
            throw new ArgumentException("Dialogue needs at least one line.", nameof(lines));
        }

        Lines = lines;
    }

    /// <summary>All the lines, in order.</summary>
    public IReadOnlyList<DialogueLine> Lines { get; }

    /// <summary>The index of the line showing now. Equals the line count once finished.</summary>
    public int Index { get; private set; }

    /// <summary>True once the last line was advanced past or the dialogue was skipped.</summary>
    public bool IsFinished { get; private set; }

    /// <summary>True when it finished by being skipped.</summary>
    public bool WasSkipped { get; private set; }

    /// <summary>The line to show, or null once finished.</summary>
    public DialogueLine? Current => IsFinished ? null : Lines[Index];

    /// <summary>True while the last line is showing, so the game can say "close" instead of "next".</summary>
    public bool IsOnLastLine => !IsFinished && Index == Lines.Count - 1;

    /// <summary>Where the dialogue is, such as "2 / 6".</summary>
    public string ProgressText => $"{Math.Min(Index + 1, Lines.Count)} / {Lines.Count}";

    /// <summary>Fires with the new line each time <see cref="Advance"/> moves to one.</summary>
    public event Action<DialogueLine>? LineChanged;

    /// <summary>Fires once when the dialogue ends: true when skipped, false when every line was read.</summary>
    public event Action<bool>? Finished;

    /// <summary>
    /// Moves to the next line, or finishes after the last one. Returns false when the dialogue was already finished.
    /// </summary>
    public bool Advance()
    {
        if (IsFinished)
        {
            return false;
        }

        Index++;
        if (Index >= Lines.Count)
        {
            Finish(skipped: false);
        }
        else
        {
            LineChanged?.Invoke(Lines[Index]);
        }

        return true;
    }

    /// <summary>Finishes the dialogue straight away. Returns false when it was already finished.</summary>
    public bool Skip()
    {
        if (IsFinished)
        {
            return false;
        }

        Index = Lines.Count;
        Finish(skipped: true);
        return true;
    }

    private void Finish(bool skipped)
    {
        IsFinished = true;
        WasSkipped = skipped;
        Finished?.Invoke(skipped);
    }
}
