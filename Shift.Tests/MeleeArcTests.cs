using Shift.Core;

namespace Shift.Tests;

public class MeleeArcTests
{
    private const float Half = MeleeArc.DefaultHalfArc;
    private const float Right = 0f;
    private const float Left = MathF.PI;
    private const int Precision = 4;

    // --- Aiming right ---

    [Fact]
    public void AimRight_StartsAbove_AndEndsBelow()
    {
        // Negative angles point upward in Godot 2D.
        Assert.Equal(Right - Half, MeleeArc.AngleAt(Right, 0f), Precision);
        Assert.Equal(Right + Half, MeleeArc.AngleAt(Right, 1f), Precision);
    }

    [Fact]
    public void Swing_EasesOut_PastTheMiddleAtHalfProgress()
    {
        // With ease-out, half the time covers three quarters of the arc.
        float expected = Right - Half + 2f * Half * 0.75f;

        Assert.Equal(expected, MeleeArc.AngleAt(Right, 0.5f), Precision);
    }

    // --- Aiming left mirrors the swing ---

    [Fact]
    public void AimLeft_StartsAbove_AndEndsBelow()
    {
        // Left + Half points up-left; Left - Half points down-left.
        Assert.Equal(Left + Half, MeleeArc.AngleAt(Left, 0f), Precision);
        Assert.Equal(Left - Half, MeleeArc.AngleAt(Left, 1f), Precision);
    }

    [Fact]
    public void AimLeft_StartPoint_IsMirrorOfAimRight()
    {
        float rightAngle = MeleeArc.AngleAt(Right, 0f);
        float leftAngle = MeleeArc.AngleAt(Left, 0f);

        // Mirroring across the vertical axis flips X and keeps Y.
        Assert.Equal(-MathF.Cos(rightAngle), MathF.Cos(leftAngle), Precision);
        Assert.Equal(MathF.Sin(rightAngle), MathF.Sin(leftAngle), Precision);
    }

    // --- Any aim direction ---

    [Theory]
    [InlineData(0.5f)]   // down-right
    [InlineData(-0.5f)]  // up-right
    [InlineData(2.5f)]   // down-left
    [InlineData(-2.5f)]  // up-left
    public void Swing_IsCentredOnTheAim(float aim)
    {
        // Ignoring the easing, the arc's two ends sit evenly either side of the aim.
        float start = MeleeArc.AngleAt(aim, 0f);
        float end = MeleeArc.AngleAt(aim, 1f);

        Assert.Equal(aim, (start + end) / 2f, Precision);
    }

    [Theory]
    [InlineData(0f, 1)]
    [InlineData(1f, 1)]
    [InlineData(-MathF.PI / 2f, 1)] // straight up counts as right
    [InlineData(MathF.PI / 2f, 1)]  // straight down counts as right
    [InlineData(MathF.PI, -1)]
    [InlineData(2.5f, -1)]
    public void SweepDirection_DependsOnWhichSideTheAimIs(float aim, int expected)
    {
        Assert.Equal(expected, MeleeArc.SweepDirection(aim));
    }

    [Fact]
    public void Progress_OutsideZeroToOne_IsClamped()
    {
        Assert.Equal(MeleeArc.AngleAt(Right, 0f), MeleeArc.AngleAt(Right, -1f), Precision);
        Assert.Equal(MeleeArc.AngleAt(Right, 1f), MeleeArc.AngleAt(Right, 2f), Precision);
    }

    [Fact]
    public void CustomHalfArc_IsUsed()
    {
        Assert.Equal(-1f, MeleeArc.AngleAt(Right, 0f, halfArc: 1f), Precision);
        Assert.Equal(1f, MeleeArc.AngleAt(Right, 1f, halfArc: 1f), Precision);
    }
}
