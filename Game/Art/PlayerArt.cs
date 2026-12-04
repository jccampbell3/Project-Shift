using Godot;

/// <summary>The pose the player is drawn in, picked by <see cref="Player"/> from what the body is doing.</summary>
public enum PlayerPose
{
    Idle,
    Run,
    Rise,
    Fall,
    Climb,
    Hurt,
}

/// <summary>
/// The player, drawn in code: a Shift Works surveyor in a slate helmet with a glowing cyan visor, a warm copper coat
/// with a gold belt and a small lantern, dark trousers and boots, and a violet rift scarf that trails behind.
/// <see cref="Player"/> sets <see cref="Pose"/>, <see cref="RunAmount"/> and facing (by flipping <c>Scale.X</c>);
/// this only draws. The origin is the centre of the player's 32 x 48 body, so the feet stand on y = 24.
/// </summary>
public partial class PlayerArt : DrawnArt
{
    /// <summary>The y of the soles of the boots: the bottom of the collision body.</summary>
    public const float FeetY = 24f;

    private static readonly Color Coat = new(0.62f, 0.36f, 0.26f);
    private static readonly Color CoatDark = new(0.45f, 0.24f, 0.2f);
    private static readonly Color Trousers = ArtPalette.PurpleDark;
    private static readonly Color Boot = new(0.16f, 0.12f, 0.16f);
    private static readonly Color Skin = new(0.93f, 0.76f, 0.62f);

    private float _stride;
    private bool _frozen;

    /// <summary>The pose to draw.</summary>
    public PlayerPose Pose { get; set; } = PlayerPose.Idle;

    /// <summary>How fast the player runs, 0 to 1 of full speed. Drives the stride and the scarf.</summary>
    public float RunAmount { get; set; }

    /// <summary>True when facing left (the drawing is mirrored).</summary>
    public bool FacingLeft
    {
        get => Scale.X < 0f;
        set => Scale = new Vector2(value ? -1f : 1f, 1f);
    }

    public override void _Process(double delta)
    {
        if (_frozen)
        {
            return;
        }

        if (Pose == PlayerPose.Run || Pose == PlayerPose.Climb)
        {
            _stride += (float)delta * (Pose == PlayerPose.Climb ? 7f : 6f + (8f * RunAmount));
        }

        base._Process(delta);
    }

    /// <summary>
    /// A still copy of this drawing (same pose, stride and facing) that doesn't animate, for dash after-images.
    /// </summary>
    public PlayerArt MakeGhost()
    {
        var ghost = new PlayerArt { Pose = Pose, RunAmount = RunAmount, _stride = _stride, Scale = Scale, _frozen = true };
        return ghost;
    }

    public override void _Draw()
    {
        float t = Time + Offset;
        float swing = Mathf.Sin(_stride);

        // Body bob: breathing when idle, a bounce while running.
        float bob = Pose switch
        {
            PlayerPose.Idle => Mathf.Sin(t * 2.2f) * 0.8f,
            PlayerPose.Run => -Mathf.Abs(Mathf.Cos(_stride)) * 2.2f,
            _ => 0f,
        };
        float lean = Pose switch
        {
            PlayerPose.Run => 0.08f + (0.06f * RunAmount),
            PlayerPose.Hurt => -0.22f,
            _ => 0f,
        };

        var hip = new Vector2(0, 5 + bob);
        var neck = hip + new Vector2(Mathf.Sin(lean) * 19f, -19f);
        var head = neck + new Vector2((Mathf.Sin(lean) * 8f) + 1.5f, -9.5f);

        // Back leg and back arm first, a little darker, so the front ones overlap them.
        (Vector2 backFoot, Vector2 frontFoot) = Feet(hip, swing);
        (Vector2 backHand, Vector2 frontHand) = Hands(neck, swing);

        DrawScarf(neck, t);
        Leg(hip, backFoot, ArtDraw.Darker(Trousers, 0.3f));
        ArtDraw.Limb(this, neck + new Vector2(-2, 3), backHand, 5f, CoatDark);
        DrawCircle(backHand, 2.6f, ArtDraw.Darker(Skin, 0.2f));

        // Coat: a tapered shape from the shoulders to just below the hips.
        Vector2 across = new(Mathf.Cos(lean), Mathf.Sin(lean));
        Vector2 down = new(-Mathf.Sin(lean), Mathf.Cos(lean));
        Vector2 shoulder = neck + (down * 2f);
        ArtDraw.Shape(this, new[]
        {
            shoulder - (across * 9f), shoulder + (across * 9f),
            hip + (across * 11f) + (down * 8f), hip - (across * 11f) + (down * 8f),
        }, Coat);
        this.DrawLine(shoulder + (across * 2f), hip + (across * 3f) + (down * 5f), CoatDark, 1.5f);

        // Belt with a gold buckle and the little lantern hanging at the hip.
        Vector2 belt = hip + (down * 1f);
        DrawLine(belt - (across * 9.5f), belt + (across * 9.5f), ArtPalette.Outline, 3.5f);
        DrawRect(new Rect2(belt + (across * 2f) - new Vector2(2f, 2f), new Vector2(4f, 4f)), ArtPalette.Gold);
        Vector2 lantern = belt - (across * 9f) + (down * 3f) + new Vector2(Mathf.Sin(t * 3f) * 0.6f, 0f);
        ArtDraw.Glow(this, lantern, 6f, ArtPalette.Lantern, 1.2f, 6);
        ArtDraw.RoundRect(this, new Rect2(lantern - new Vector2(2f, 2.5f), new Vector2(4f, 5f)), 1.5f, ArtPalette.Lantern, 1f);

        Leg(hip, frontFoot, Trousers);

        // Front arm next, so a raised arm goes behind the helmet instead of across the face.
        ArtDraw.Limb(this, neck + new Vector2(2, 3), frontHand, 5f, Coat);
        DrawCircle(frontHand, 2.8f, Skin);

        // Neck.
        ArtDraw.Limb(this, neck + new Vector2(0, 2), head + new Vector2(-0.5f, 6f), 4.5f, Skin);

        // Head: slate helmet with a gold crest and a glowing visor across the front.
        ArtDraw.Circle(this, head, 8f, ArtPalette.StoneLight);
        DrawArc(head, 8f, Mathf.Pi * 1.05f, Mathf.Pi * 1.6f, 8, ArtDraw.Lighter(ArtPalette.StoneLight, 0.35f), 2f);
        ArtDraw.Limb(this, head + new Vector2(-5, -6), head + new Vector2(1, -8.5f), 2.5f, ArtPalette.Trim, false);
        var visor = new Rect2(head + new Vector2(0f, -3.5f), new Vector2(9.5f, 6f));
        ArtDraw.RoundRect(this, visor, 2.5f, ArtPalette.Outline, 0f);
        float flicker = 0.85f + (0.15f * Mathf.Sin(t * 5f));
        ArtDraw.Glow(this, head + new Vector2(6.5f, -0.5f), 7f, ArtPalette.Eye, 1.2f * flicker, 6);
        DrawLine(head + new Vector2(2f, -0.5f), head + new Vector2(8.5f, -0.5f), new Color(ArtPalette.Eye, flicker), 2f);

        if (Pose == PlayerPose.Hurt)
        {
            DrawArc(head, 15f, 0f, Mathf.Tau, 20, new Color(ArtPalette.Hurt, 0.6f), 2f);
        }
    }

    /// <summary>Where the back and front feet are for the pose.</summary>
    private (Vector2 Back, Vector2 Front) Feet(Vector2 hip, float swing)
    {
        float legDrop = FeetY - hip.Y;
        return Pose switch
        {
            PlayerPose.Run => (Foot(hip, -swing * 0.75f, legDrop), Foot(hip, swing * 0.75f, legDrop)),
            PlayerPose.Rise => (hip + new Vector2(-5, 13), hip + new Vector2(7, 9)),
            PlayerPose.Fall => (hip + new Vector2(-8, 17), hip + new Vector2(7, 15)),
            PlayerPose.Climb => (hip + new Vector2(-4, 12 + (swing * 4f)), hip + new Vector2(4, 12 - (swing * 4f))),
            PlayerPose.Hurt => (hip + new Vector2(-7, legDrop - 1), hip + new Vector2(5, legDrop)),
            _ => (hip + new Vector2(-4, legDrop), hip + new Vector2(4, legDrop)),
        };
    }

    private static Vector2 Foot(Vector2 hip, float angle, float length)
    {
        var foot = hip + (new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * length);

        // A lifted foot on the forward swing.
        return foot with { Y = Mathf.Min(foot.Y, FeetY) - Mathf.Max(0f, Mathf.Sin(angle)) * 3f };
    }

    /// <summary>Where the back and front hands are for the pose. Arms swing opposite to the legs.</summary>
    private (Vector2 Back, Vector2 Front) Hands(Vector2 neck, float swing) => Pose switch
    {
        PlayerPose.Run => (neck + new Vector2(swing * 8f, 15f), neck + new Vector2(-swing * 8f, 15f)),
        PlayerPose.Rise => (neck + new Vector2(-8, -6), neck + new Vector2(9, -4)),
        PlayerPose.Fall => (neck + new Vector2(-11, 2), neck + new Vector2(12, 0)),
        PlayerPose.Climb => (neck + new Vector2(-3, -12 - (swing * 3f)), neck + new Vector2(5, -12 + (swing * 3f))),
        PlayerPose.Hurt => (neck + new Vector2(-9, -9), neck + new Vector2(6, -11)),
        _ => (neck + new Vector2(-4, 15), neck + new Vector2(5, 15)),
    };

    private void Leg(Vector2 hip, Vector2 foot, Color color)
    {
        ArtDraw.Limb(this, hip, foot + new Vector2(0, -3), 6f, color);
        ArtDraw.Ellipse(this, foot + new Vector2(1.5f, -2f), new Vector2(4.5f, 2.6f), Boot, 1f);
    }

    /// <summary>The scarf: a ribbon from the neck that streams back further the faster the player moves.</summary>
    private void DrawScarf(Vector2 neck, float t)
    {
        float reach = Pose switch
        {
            PlayerPose.Run => 10f + (12f * RunAmount),
            PlayerPose.Rise => 6f,
            PlayerPose.Fall => 4f,
            _ => 3f,
        };
        float lift = Pose == PlayerPose.Fall ? -8f : Pose == PlayerPose.Rise ? 6f : 0f;
        var points = new Vector2[6];
        for (int i = 0; i < points.Length; i++)
        {
            float k = i / (float)(points.Length - 1);
            float wave = Mathf.Sin((t * 9f) - (k * 4f)) * 2.5f * k;
            // At rest the end hangs down behind the back; moving, it streams out behind.
            float hang = Pose == PlayerPose.Run ? 0f : 9f;
            points[i] = neck + new Vector2(-3f - (reach * k), 2f + (k * (4f + lift + hang)) + wave);
        }

        DrawPolyline(points, ArtPalette.Outline, 7f, true);
        DrawPolyline(points, ArtPalette.Rift, 5f, true);
        ArtDraw.Ellipse(this, neck + new Vector2(0, 2), new Vector2(6f, 3.5f), ArtPalette.Rift, 1f);
    }
}
