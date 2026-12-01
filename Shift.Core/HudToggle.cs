namespace Shift.Core;

/// <summary>
/// Whether the HUD's detail panels (skills, inventory and keep slots) are shown. Health and the ability
/// timers are always shown; Tab toggles the rest. Hidden by default, so the screen stays clear.
/// This class has no Godot references.
/// </summary>
public sealed class HudToggle
{
    public HudToggle(bool detailsShown = false)
    {
        DetailsShown = detailsShown;
    }

    /// <summary>True while the skills, inventory and keep slots are on screen.</summary>
    public bool DetailsShown { get; private set; }

    /// <summary>Fires with the new value whenever <see cref="DetailsShown"/> changes.</summary>
    public event Action<bool>? Changed;

    /// <summary>Shows the details if they are hidden, or hides them if they are shown. Returns the new value.</summary>
    public bool Toggle()
    {
        Set(!DetailsShown);
        return DetailsShown;
    }

    /// <summary>Shows or hides the details. Does nothing (and fires nothing) if it is already that way.</summary>
    public void Set(bool shown)
    {
        if (DetailsShown == shown)
        {
            return;
        }

        DetailsShown = shown;
        Changed?.Invoke(shown);
    }
}
