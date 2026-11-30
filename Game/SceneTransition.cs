using System.Threading.Tasks;
using Godot;
using Shift.Core;

/// <summary>
/// Always-loaded node (autoload) that moves the player between the hub and rift levels.
/// It fades the screen to black, swaps the scene, then fades back in. Which rift to load and
/// where to put the player afterwards come from <see cref="RiftTravel"/> in Shift.Core.
/// Skills and inventory are not touched here; they live in <see cref="GameState"/> and carry over.
/// </summary>
/// <remarks>
/// To add a new rift:
/// 1. Create its scene, for example <c>res://LavaRift.tscn</c>, with a <c>RiftExit</c> in it.
/// 2. Register it in <see cref="RegisterRifts"/>:
///    <c>Travel.Register(new RiftDefinition("lava_rift", "res://LavaRift.tscn"));</c>
/// 3. Place a <c>Rift</c> in the hub and set its Rift Id to "lava_rift".
/// </remarks>
public partial class SceneTransition : Node
{
    /// <summary>The ID of the placeholder rift level.</summary>
    public const string TestRiftId = "test_rift";

    /// <summary>How long each half of the fade (to black, then back) takes, in seconds.</summary>
    private const float FadeSeconds = 0.35f;

    private ColorRect _fade = null!;

    /// <summary>The single SceneTransition, available from any script.</summary>
    public static SceneTransition Instance { get; private set; } = null!;

    /// <summary>The list of rifts, which one the player is in, and where they go back to.</summary>
    public RiftTravel Travel { get; } = new();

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
    }

    /// <summary>
    /// Fades out, loads the rift with this ID, and fades in. <paramref name="returnPosition"/> is
    /// where the player will stand in the hub when they use the rift exit.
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
            rift = Travel.Enter(riftId, new ReturnPoint(AreaLoader.HubId, returnPosition.X, returnPosition.Y));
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
    /// Called when the player dies in a rift. Takes the death penalty, then fades out and sends the
    /// player back to the hub. The hub builds a new Player, so they arrive with full health.
    /// </summary>
    public async void DieInRift()
    {
        if (IsTransitioning || !Travel.IsInRift)
        {
            return;
        }

        GameState.Instance.ApplyDeathPenalty();

        // Save straight away, so quitting during the fade can't dodge the penalty.
        ReturnPoint back = Travel.Exit();
        GameState.Instance.Save();
        await RunTransition(() =>
        {
            AreaManager.Instance.GoTo(back.AreaId);
            return Error.Ok;
        });
    }

    /// <summary>Fades to black, runs the scene swap, waits for the new scene, then fades back in.</summary>
    private async Task RunTransition(System.Func<Error> swapScene)
    {
        IsTransitioning = true;
        // Block mouse clicks during the fade so a click can't land in the old scene.
        _fade.MouseFilter = Control.MouseFilterEnum.Stop;

        await FadeTo(1f);

        if (swapScene() == Error.Ok)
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
