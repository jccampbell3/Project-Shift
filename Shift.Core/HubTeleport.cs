namespace Shift.Core;

/// <summary>Why <see cref="HubTeleport.TryStart"/> did or didn't start channelling.</summary>
public enum HubTeleportStart
{
    /// <summary>Channelling started. The player goes home when it finishes.</summary>
    Started,

    /// <summary>The teleport was used too recently. <see cref="HubTeleport.CooldownLeft"/> says how long is left.</summary>
    OnCooldown,

    /// <summary>The teleport doesn't work inside a rift. Use a rift exit.</summary>
    InRift,

    /// <summary>A channel is already running.</summary>
    AlreadyChanneling,
}

/// <summary>
/// The hub teleport: from anywhere in the overworld, hold still in a short channel and get sent back to the hub.
/// Taking damage cancels the channel, so it can't be used to escape the middle of a fight. It has a long cooldown
/// that starts when a teleport finishes, keeps counting everywhere (rifts included), and is saved.
/// It doesn't work inside rifts. In the hub it works as an unstuck: the same channel, but it ignores the
/// cooldown and doesn't start one, and the game moves the player back to the hub spawn.
/// This class has no Godot references.
/// </summary>
public sealed class HubTeleport
{
    public const float DefaultCooldown = 300f;
    public const float DefaultChannelTime = 1.5f;

    public HubTeleport(float cooldown = DefaultCooldown, float channelTime = DefaultChannelTime)
    {
        if (float.IsNaN(cooldown) || cooldown < 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(cooldown), cooldown, "The cooldown cannot be negative.");
        }

        if (float.IsNaN(channelTime) || channelTime < 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(channelTime), channelTime, "The channel time cannot be negative.");
        }

        Cooldown = cooldown;
        ChannelTime = channelTime;
    }

    /// <summary>Seconds between teleports.</summary>
    public float Cooldown { get; }

    /// <summary>Seconds the player has to channel before the teleport happens.</summary>
    public float ChannelTime { get; }

    /// <summary>Seconds until the teleport can be used again. 0 means ready.</summary>
    public float CooldownLeft { get; private set; }

    /// <summary>True when the cooldown is over.</summary>
    public bool IsReady => CooldownLeft <= 0f;

    /// <summary>True when the current (or last finished) channel was started in the hub as an unstuck.</summary>
    public bool IsUnstuck { get; private set; }

    /// <summary>True while a channel is running.</summary>
    public bool IsChanneling { get; private set; }

    /// <summary>Seconds channelled so far.</summary>
    public float ChannelElapsed { get; private set; }

    /// <summary>How far the channel is, from 0 to 1.</summary>
    public float ChannelProgress => ChannelTime <= 0f ? 1f : Math.Clamp(ChannelElapsed / ChannelTime, 0f, 1f);

    /// <summary>Fires when a channel finishes. The game then sends the player to the hub.</summary>
    public event Action? Completed;

    /// <summary>Fires when a channel is cancelled, for example by damage.</summary>
    public event Action? Cancelled;

    /// <summary>Starts channelling if the teleport is allowed here and ready.</summary>
    public HubTeleportStart TryStart(bool inRift, bool inHub)
    {
        if (IsChanneling)
        {
            return HubTeleportStart.AlreadyChanneling;
        }

        if (inRift)
        {
            return HubTeleportStart.InRift;
        }

        // In the hub it's the unstuck: always allowed, even while the cooldown is running.
        if (!inHub && !IsReady)
        {
            return HubTeleportStart.OnCooldown;
        }

        IsUnstuck = inHub;
        IsChanneling = true;
        ChannelElapsed = 0f;
        return HubTeleportStart.Started;
    }

    /// <summary>
    /// Moves the channel and the cooldown on by <paramref name="delta"/> seconds. Returns true on the update the
    /// channel finishes; the cooldown starts then, unless it was an unstuck in the hub.
    /// </summary>
    public bool Update(float delta)
    {
        if (delta <= 0f || float.IsNaN(delta))
        {
            delta = 0f;
        }

        CooldownLeft = Math.Max(CooldownLeft - delta, 0f);

        if (!IsChanneling)
        {
            return false;
        }

        ChannelElapsed += delta;
        if (ChannelElapsed < ChannelTime)
        {
            return false;
        }

        IsChanneling = false;
        ChannelElapsed = 0f;
        if (!IsUnstuck)
        {
            CooldownLeft = Cooldown;
        }

        Completed?.Invoke();
        return true;
    }

    /// <summary>Stops a running channel with no teleport and no cooldown. Returns true if one was running.</summary>
    public bool Cancel()
    {
        if (!IsChanneling)
        {
            return false;
        }

        IsChanneling = false;
        ChannelElapsed = 0f;
        Cancelled?.Invoke();
        return true;
    }

    /// <summary>Sets the cooldown from a save. Out-of-range values are clamped. Returns false if it had to clamp.</summary>
    public bool RestoreCooldown(float secondsLeft)
    {
        float clamped = float.IsNaN(secondsLeft) ? 0f : Math.Clamp(secondsLeft, 0f, Cooldown);
        CooldownLeft = clamped;
        return clamped == secondsLeft;
    }

    /// <summary>Formats seconds as a short countdown such as "4:59" or "0:07". Ready (0 or less) shows "Ready".</summary>
    public static string FormatCooldown(float seconds)
    {
        if (float.IsNaN(seconds) || seconds <= 0f)
        {
            return "Ready";
        }

        int whole = (int)MathF.Ceiling(seconds);
        return $"{whole / 60}:{whole % 60:00}";
    }
}
