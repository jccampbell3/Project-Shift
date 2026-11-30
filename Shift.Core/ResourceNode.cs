namespace Shift.Core;

/// <summary>What a resource node is doing right now.</summary>
public enum ResourceNodeState
{
    /// <summary>Can be gathered from.</summary>
    Ready,

    /// <summary>Someone is gathering from it and the timer is running.</summary>
    Gathering,

    /// <summary>Used up. It comes back after <see cref="ResourceNode.RespawnTime"/>.</summary>
    Depleted,
}

/// <summary>Why <see cref="ResourceNode.StartGather"/> did or didn't start.</summary>
public enum GatherStartResult
{
    Started,
    AlreadyGathering,
    Depleted,
    InventoryFull,
}

/// <summary>
/// Something in the world the player gathers from over time, such as an ore rock.
/// Gathering takes <see cref="GatherTimeFor"/> seconds, which gets shorter as the gathering skill
/// levels up. When it finishes, the node adds its item to the inventory, gives skill XP, and is
/// depleted until <see cref="RespawnTime"/> passes.
/// The game calls <see cref="Update"/> every frame. This class has no Godot references, so any
/// gathering skill (Mining now, others later) can use it.
/// </summary>
public sealed class ResourceNode
{
    private Skill? _skill;
    private Inventory? _inventory;
    private float _gatherTime;
    private float _gatherElapsed;
    private float _respawnLeft;

    /// <param name="yield">The item gathering gives, such as copper ore.</param>
    /// <param name="yieldAmount">How many of the item one gather gives.</param>
    /// <param name="baseGatherTime">Seconds to gather at level 1. Must be greater than 0.</param>
    /// <param name="respawnTime">Seconds the node stays depleted.</param>
    /// <param name="xpReward">Skill XP for one finished gather. Keep it small; see the XP design notes.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="yield"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a number is out of range or NaN.</exception>
    public ResourceNode(Item yield, int yieldAmount, float baseGatherTime, float respawnTime, int xpReward)
    {
        ArgumentNullException.ThrowIfNull(yield);

        if (yieldAmount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(yieldAmount), yieldAmount, "Yield amount must be greater than 0.");
        }

        if (float.IsNaN(baseGatherTime) || float.IsInfinity(baseGatherTime) || baseGatherTime <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(baseGatherTime), baseGatherTime, "Base gather time must be greater than 0.");
        }

        if (float.IsNaN(respawnTime) || float.IsInfinity(respawnTime) || respawnTime < 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(respawnTime), respawnTime, "Respawn time cannot be negative.");
        }

        if (xpReward < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(xpReward), xpReward, "XP reward cannot be negative.");
        }

        Yield = yield;
        YieldAmount = yieldAmount;
        BaseGatherTime = baseGatherTime;
        RespawnTime = respawnTime;
        XpReward = xpReward;
    }

    public Item Yield { get; }

    public int YieldAmount { get; }

    /// <summary>Seconds to gather at level 1, before the skill bonus.</summary>
    public float BaseGatherTime { get; }

    public float RespawnTime { get; }

    public int XpReward { get; }

    public ResourceNodeState State { get; private set; } = ResourceNodeState.Ready;

    /// <summary>How far the current gather is, from 0 to 1. 0 when not gathering.</summary>
    public float Progress => State == ResourceNodeState.Gathering ? Math.Min(_gatherElapsed / _gatherTime, 1f) : 0f;

    /// <summary>Seconds until the node is ready again. 0 unless depleted.</summary>
    public float RespawnTimeLeft => State == ResourceNodeState.Depleted ? _respawnLeft : 0f;

    /// <summary>Fires when a gather finishes, with how many skill levels it gave.</summary>
    public event Action<int>? Gathered;

    /// <summary>Fires when a depleted node becomes ready again.</summary>
    public event Action? Respawned;

    /// <summary>
    /// Seconds a gather takes for this skill: the base time divided by the skill's bonus and by
    /// <paramref name="toolSpeed"/> (1 = starting tools, see <see cref="ToolTiers"/>).
    /// With the default bonus and starting tools, level 1 takes the full time and level 15 takes half.
    /// </summary>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="skill"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="toolSpeed"/> is 0 or less.</exception>
    public float GatherTimeFor(Skill skill, float toolSpeed = 1f)
    {
        ArgumentNullException.ThrowIfNull(skill);
        if (!(toolSpeed > 0f))
        {
            throw new ArgumentOutOfRangeException(nameof(toolSpeed), toolSpeed, "Tool speed must be greater than 0.");
        }

        return (float)(BaseGatherTime / (skill.GetBonus() * toolSpeed));
    }

    /// <summary>
    /// Starts gathering. The gather time is locked in now, from the skill's current level and the
    /// tool speed. It won't start if the node is busy, depleted, or the yield wouldn't fit in the inventory.
    /// </summary>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="skill"/> or <paramref name="inventory"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="toolSpeed"/> is 0 or less.</exception>
    public GatherStartResult StartGather(Skill skill, Inventory inventory, float toolSpeed = 1f)
    {
        ArgumentNullException.ThrowIfNull(skill);
        ArgumentNullException.ThrowIfNull(inventory);
        float gatherTime = GatherTimeFor(skill, toolSpeed);

        if (State == ResourceNodeState.Gathering)
        {
            return GatherStartResult.AlreadyGathering;
        }

        if (State == ResourceNodeState.Depleted)
        {
            return GatherStartResult.Depleted;
        }

        if (!inventory.CanAdd(Yield, YieldAmount))
        {
            return GatherStartResult.InventoryFull;
        }

        _skill = skill;
        _inventory = inventory;
        _gatherTime = gatherTime;
        _gatherElapsed = 0f;
        State = ResourceNodeState.Gathering;
        return GatherStartResult.Started;
    }

    /// <summary>Stops the current gather with no reward, for example when the player walks away.</summary>
    public void CancelGather()
    {
        if (State == ResourceNodeState.Gathering)
        {
            ResetToReady();
        }
    }

    /// <summary>
    /// Moves the gather or respawn timer forward by <paramref name="delta"/> seconds.
    /// </summary>
    /// <returns>True on the frame a gather finishes and pays out.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="delta"/> is negative or NaN.</exception>
    public bool Update(float delta)
    {
        if (float.IsNaN(delta) || delta < 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(delta), delta, "Delta cannot be negative.");
        }

        switch (State)
        {
            case ResourceNodeState.Gathering:
                _gatherElapsed += delta;
                return _gatherElapsed >= _gatherTime && FinishGather();

            case ResourceNodeState.Depleted:
                _respawnLeft = Math.Max(_respawnLeft - delta, 0f);
                if (_respawnLeft <= 0f)
                {
                    State = ResourceNodeState.Ready;
                    Respawned?.Invoke();
                }

                return false;

            default:
                return false;
        }
    }

    private bool FinishGather()
    {
        Skill skill = _skill!;
        Inventory inventory = _inventory!;

        // The inventory could have filled up during the gather. Then nothing is paid and the node stays ready.
        if (!inventory.CanAdd(Yield, YieldAmount))
        {
            ResetToReady();
            return false;
        }

        inventory.Add(Yield, YieldAmount);
        int levelsGained = skill.AddXp(XpReward);

        _skill = null;
        _inventory = null;
        _gatherElapsed = 0f;
        _respawnLeft = RespawnTime;
        State = ResourceNodeState.Depleted;
        Gathered?.Invoke(levelsGained);

        // A respawn time of 0 means the node is ready again right away.
        if (_respawnLeft <= 0f)
        {
            State = ResourceNodeState.Ready;
            Respawned?.Invoke();
        }

        return true;
    }

    private void ResetToReady()
    {
        _skill = null;
        _inventory = null;
        _gatherElapsed = 0f;
        State = ResourceNodeState.Ready;
    }
}
