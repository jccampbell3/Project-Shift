using System;
using Godot;
using Shift.Core;

/// <summary>
/// The in-world part of a gatherable resource, such as an ore rock. All the rules (gather time,
/// rewards, depletion, respawn) live in <see cref="Shift.Core.ResourceNode"/>; this script only
/// shows them: a placeholder block, an interact prompt while the player is close, a progress bar
/// while gathering, and a greyed-out look with a countdown while depleted.
/// The player starts a gather with <see cref="TryStartGather"/> when they press interact nearby.
/// Make a new kind of node by inheriting ResourceNode.tscn and changing the exported values.
/// </summary>
public partial class ResourceNodeView : Area2D
{
    /// <summary>Group every resource node joins, so the player can find the one in range.</summary>
    public const string GroupName = "resource_nodes";

    [ExportGroup("Yield")]
    [Export] public string ItemId { get; set; } = "resource";
    [Export] public string ItemName { get; set; } = "Resource";
    [Export] public int YieldAmount { get; set; } = 1;

    [ExportGroup("Gathering")]
    /// <summary>Name of the skill in the player's <see cref="SkillSet"/> that gathers this node.</summary>
    [Export] public string SkillName { get; set; } = MiningSkill.SkillName;
    /// <summary>Word shown in the prompt, such as "Mine".</summary>
    [Export] public string ActionVerb { get; set; } = "Gather";
    [Export] public float BaseGatherTime { get; set; } = 3f;
    [Export] public float RespawnTime { get; set; } = 10f;
    [Export] public int XpReward { get; set; } = 5;

    [ExportGroup("Look")]
    [Export] public Color ReadyColor { get; set; } = new(0.6f, 0.6f, 0.6f);
    [Export] public Color DepletedColor { get; set; } = new(0.25f, 0.25f, 0.28f);

    private CanvasItem _visual = null!;
    private Label _prompt = null!;
    private ProgressBar _progressBar = null!;
    private Skill? _gatheringSkill;

    /// <summary>The gathering rules for this node.</summary>
    public Shift.Core.ResourceNode Node { get; private set; } = null!;

    /// <summary>True while the player is close enough to interact.</summary>
    public bool PlayerInRange { get; private set; }

    /// <summary>Fires when a gather finishes, with the skill that earned XP and how many levels it gained.</summary>
    public event Action<Skill, int>? Gathered;

    public override void _Ready()
    {
        _visual = GetNode<CanvasItem>("Visual");
        _prompt = GetNode<Label>("Prompt");
        _progressBar = GetNode<ProgressBar>("ProgressBar");

        var item = new Item(ItemId, ItemName);
        Node = new Shift.Core.ResourceNode(item, YieldAmount, BaseGatherTime, RespawnTime, XpReward);
        Node.Gathered += OnGathered;
        Node.Respawned += () => GD.Print($"{Name} respawned");

        AddToGroup(GroupName);
        BodyEntered += OnBodyEntered;
        BodyExited += OnBodyExited;

        UpdateLook();
    }

    public override void _Process(double delta)
    {
        Node.Update((float)delta);
        UpdateLook();
    }

    /// <summary>
    /// Starts gathering with <paramref name="skill"/>, putting the yield in <paramref name="inventory"/>.
    /// <paramref name="toolSpeed"/> comes from the player's tools (1 = starting tools).
    /// Only works while the player is in range. Returns why it did or didn't start.
    /// </summary>
    public GatherStartResult TryStartGather(Skill skill, Inventory inventory, float toolSpeed = 1f)
    {
        GatherStartResult result = Node.StartGather(skill, inventory, toolSpeed);

        if (result == GatherStartResult.Started)
        {
            _gatheringSkill = skill;
        }

        return result;
    }

    private void OnGathered(int levelsGained)
    {
        Skill skill = _gatheringSkill!;
        _gatheringSkill = null;

        GD.Print($"Got {YieldAmount} {ItemName}. +{XpReward} {skill.Name} XP. " +
                 $"{skill.Name} {skill.Level}: {skill.Xp}/{skill.XpToNextLevel} XP");
        Gathered?.Invoke(skill, levelsGained);
    }

    private void OnBodyEntered(Node2D body)
    {
        if (body is Player)
        {
            PlayerInRange = true;
        }
    }

    private void OnBodyExited(Node2D body)
    {
        if (body is Player)
        {
            // Walking away stops the gather with no reward.
            PlayerInRange = false;
            Node.CancelGather();
            _gatheringSkill = null;
        }
    }

    private void UpdateLook()
    {
        ResourceNodeState state = Node.State;

        VisualTint.Set(_visual, state == ResourceNodeState.Depleted ? DepletedColor : ReadyColor);
        if (_visual is ResourceArt art)
        {
            art.Depleted = state == ResourceNodeState.Depleted;
        }

        _progressBar.Visible = state == ResourceNodeState.Gathering;
        _progressBar.Value = Node.Progress;

        switch (state)
        {
            case ResourceNodeState.Ready:
                _prompt.Visible = PlayerInRange;
                _prompt.Text = $"[E] {ActionVerb}";
                break;
            case ResourceNodeState.Gathering:
                _prompt.Visible = false;
                break;
            case ResourceNodeState.Depleted:
                _prompt.Visible = PlayerInRange;
                _prompt.Text = $"Depleted ({Mathf.CeilToInt(Node.RespawnTimeLeft)}s)";
                break;
        }
    }
}
