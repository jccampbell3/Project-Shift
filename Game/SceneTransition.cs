using System.Threading.Tasks;
using Godot;
using Shift.Core;
using Shift.Core.World;

/// <summary>
/// Always-loaded node (autoload) that moves the player between overworld areas and rift levels.
/// It fades the screen to black, swaps the scene, then fades back in. Which rift to load and
/// where to put the player afterwards come from <see cref="RiftTravel"/> in Shift.Core; which gate
/// they come out of after walking between areas comes from <see cref="AreaTravel"/>.
/// It also runs the hub teleport and sends the player home when they die anywhere outside the hub.
/// Skills and inventory are not touched here; they live in <see cref="GameState"/> and carry over.
/// </summary>
/// <remarks>
/// To add a new rift:
/// 1. Create its scene, for example by inheriting <c>res://RiftLevel.tscn</c> like <c>res://World/LavaRift.tscn</c>.
/// 2. Register it in <see cref="RegisterRifts"/>:
///    <c>Travel.Register(new RiftDefinition("lava_rift", "res://World/LavaRift.tscn"));</c>
/// 3. Put an <c>R</c> in an area map with <c>rift: lava_rift</c> in its header, or place a <c>Rift</c> in the hub.
/// </remarks>
public partial class SceneTransition : Node
{
    /// <summary>The ID of the placeholder rift level.</summary>
    public const string TestRiftId = "test_rift";

    /// <summary>The rifts out in the world, one per biome, each harder than the last.</summary>
    public const string ForestRiftId = "forest_rift";
    public const string CaveRiftId = "cave_rift";
    public const string LavaRiftId = "lava_rift";

    /// <summary>How long each half of the fade (to black, then back) takes, in seconds.</summary>
    private const float FadeSeconds = 0.35f;

    private ColorRect _fade = null!;

    /// <summary>The single SceneTransition, available from any script.</summary>
    public static SceneTransition Instance { get; private set; } = null!;

    /// <summary>The list of rifts, which one the player is in, and where they go back to.</summary>
    public RiftTravel Travel { get; } = new();

    /// <summary>Which gate the player comes out of after walking into another area.</summary>
    public AreaTravel Areas { get; } = new();

    /// <summary>True while a fade and scene swap is running. New requests are ignored until it ends.</summary>
    public bool IsTransitioning { get; private set; }

    public override void _EnterTree()
    {
        Instance = this;
        RegisterRifts();
    }

    public override void _Ready()
    {
        // A black rectangle over the whole screen, drawn above everything else. It starts clear.
        var layer = new CanvasLayer { Layer = 100 };
        AddChild(layer);
        _fade = new ColorRect
        {
            Color = new Color(0, 0, 0, 0),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _fade.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        layer.AddChild(_fade);
    }

    /// <summary>Add new rifts here.</summary>
    private void RegisterRifts()
    {
        Travel.Register(new RiftDefinition(TestRiftId, "res://RiftLevel.tscn"));
        Travel.Register(new RiftDefinition(ForestRiftId, "res://World/ForestRift.tscn"));
        Travel.Register(new RiftDefinition(CaveRiftId, "res://World/CaveRift.tscn"));
        Travel.Register(new RiftDefinition(LavaRiftId, "res://World/LavaRift.tscn"));
        Travel.Register(new RiftDefinition(SpecialRifts.RiftId, "res://World/SpecialRift.tscn"));
    }

    /// <summary>
    /// Fades out, loads the rift with this ID, and fades in. <paramref name="returnPosition"/> is
    /// where the player will stand, in the area they entered from, when they use the rift exit.
    /// </summary>
    public async void EnterRift(string riftId, Vector2 returnPosition)
    {
        if (IsTransitioning || Travel.IsInRift)
        {
            return;
        }

        RiftDefinition rift;
        try
        {
            string fromArea = AreaManager.Instance.CurrentAreaId;
            rift = Travel.Enter(riftId, new ReturnPoint(fromArea, returnPosition.X, returnPosition.Y));
        }
        catch (System.Exception e)
        {
            GD.PushError($"Could not enter rift '{riftId}': {e.Message}");
            return;
        }

        await RunTransition(() =>
        {
            Error result = GetTree().ChangeSceneToFile(rift.ScenePath);
            if (result != Error.Ok)
            {
                GD.PushError($"Could not load rift '{rift.Id}' from {rift.ScenePath}: {result}");
            }

            return result;
        });
    }

    /// <summary>Fades out, sends the player back to the area they entered the rift from, and fades in.</summary>
    public async void ExitRift()
    {
        if (IsTransitioning || !Travel.IsInRift)
        {
            return;
        }

        ReturnPoint back = Travel.Exit();
        await RunTransition(() =>
        {
            AreaManager.Instance.GoTo(back.AreaId);
            return Error.Ok;
        });
    }

    /// <summary>
    /// Fades out and loads <paramref name="areaId"/>, where the player comes out of gate <paramref name="gateName"/>.
    /// Used when the player walks into an <see cref="AreaGate"/>.
    /// </summary>
    public async void TravelThroughGate(string areaId, string gateName)
    {
        if (IsTransitioning || Travel.IsInRift || !AreaManager.Instance.Loader.Contains(areaId))
        {
            return;
        }

        GameState.Instance.HubTeleport.Cancel();
        Areas.SetArrival(areaId, gateName);
        await RunTransition(() =>
        {
            AreaManager.Instance.GoTo(areaId);
            return Error.Ok;
        });
    }

    /// <summary>
    /// Sends the player home to the hub spawn. Called when a hub teleport channel finishes.
    /// In the hub it is the unstuck: a quick fade and the player is moved back to the spawn point.
    /// Does nothing in a rift or during another transition.
    /// </summary>
    public async void TeleportToHub()
    {
        if (IsTransitioning || Travel.IsInRift)
        {
            return;
        }

        if (AreaManager.Instance.IsInHub)
        {
            GD.Print("Unstuck: back to the hub spawn.");
            await RunTransition(() =>
            {
                (GetTree().GetFirstNodeInGroup(Hub.GroupName) as Hub)?.RespawnPlayer();
                return Error.Ok;
            }, changesScene: false);
            return;
        }

        GD.Print("Teleported home to the hub.");
        Areas.Clear();
        await RunTransition(() =>
        {
            AreaManager.Instance.GoTo(AreaLoader.HubId);
            return Error.Ok;
        });
    }

    /// <summary>
    /// Called when the player dies anywhere except the hub: in a rift or out in the overworld, the rule is the same.
    /// Takes the death penalty, then fades out and sends the player to the hub. The hub builds a new Player, so
    /// they arrive with full health.
    /// </summary>
    public async void Die()
    {
        if (IsTransitioning)
        {
            return;
        }

        GameState.Instance.ApplyDeathPenalty();
        GameState.Instance.HubTeleport.Cancel();

        // A death always ends in the hub, not beside the rift or at a gate.
        if (Travel.IsInRift)
        {
            Travel.Exit();
            Travel.ForgetPendingSpawn();
        }

        Areas.Clear();
        AreaManager.Instance.Loader.ChangeArea(AreaLoader.HubId);

        // Save straight away, so quitting during the fade can't dodge the penalty.
        GameState.Instance.Save();
        await RunTransition(() =>
        {
            AreaManager.Instance.GoTo(AreaLoader.HubId);
            return Error.Ok;
        });
    }

    /// <summary>Fades to black, runs the scene swap, waits for the new scene, then fades back in.</summary>
    private async Task RunTransition(System.Func<Error> swapScene, bool changesScene = true)
    {
        IsTransitioning = true;
        // Block mouse clicks during the fade so a click can't land in the old scene.
        _fade.MouseFilter = Control.MouseFilterEnum.Stop;

        await FadeTo(1f);

        if (swapScene() == Error.Ok && changesScene)
        {
            // The swap happens at the end of the frame. Wait until the new scene is in the tree.
            await ToSignal(GetTree(), SceneTree.SignalName.SceneChanged);
        }

        await FadeTo(0f);

        _fade.MouseFilter = Control.MouseFilterEnum.Ignore;
        IsTransitioning = false;
    }

    private async Task FadeTo(float alpha)
    {
        Tween tween = CreateTween();
        tween.TweenProperty(_fade, "color:a", alpha, FadeSeconds);
        await ToSignal(tween, Tween.SignalName.Finished);
    }
}
