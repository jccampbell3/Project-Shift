using Shift.Core;

namespace Shift.Tests;

public class SpawnClearanceTests
{
    // A 64 x 64 boss standing on a floor whose top is at y = 100, so its centre is at y = 68.
    private const float BossY = 68f;
    private const float BossSize = 64f;

    // The boss arena's floor and its two platforms (x 500-700 and 1100-1300, y 20-44).
    private static readonly Box Floor = new(0f, 100f, 1800f, 164f);
    private static readonly Box Platform1 = new(500f, 20f, 700f, 44f);
    private static readonly Box Platform2 = new(1100f, 20f, 1300f, 44f);
    private static readonly Box[] Arena = { Floor, Platform1, Platform2 };

    [Fact]
    public void Box_Overlaps_WhenAreasShare()
    {
        Assert.True(new Box(0, 0, 10, 10).Overlaps(new Box(5, 5, 15, 15)));
    }

    [Fact]
    public void Box_TouchingEdges_DoNotOverlap()
    {
        // A body standing exactly on the floor touches it but isn't inside it.
        Assert.False(Box.Centered(900, BossY, BossSize, BossSize).Overlaps(Floor));
    }

    [Fact]
    public void Box_Centered_IsAroundThePoint()
    {
        Assert.Equal(new Box(-32, 36, 32, 100), Box.Centered(0, BossY, BossSize, BossSize));
    }

    [Fact]
    public void BossUnderAPlatform_IsNotClear()
    {
        // The old marker at x = 1300: the boss's top (y 36) is inside the platform's underside (y 44).
        Assert.False(SpawnClearance.IsClear(Box.Centered(1300, BossY, BossSize, BossSize), Arena));
    }

    [Fact]
    public void ClearPreferredSpot_IsUsedAsIs()
    {
        bool found = SpawnClearance.TryFindClearX(1500, BossY, BossSize, BossSize, 64, 1736, Arena, 16, out float x);

        Assert.True(found);
        Assert.Equal(1500, x);
    }

    [Fact]
    public void BlockedPreferredSpot_MovesToTheNearestClearSpot()
    {
        bool found = SpawnClearance.TryFindClearX(1300, BossY, BossSize, BossSize, 64, 1736, Arena, 16, out float x);

        Assert.True(found);
        // Nearest clear spot to the right is when the boss's left edge (x - 32) reaches the platform's end at 1300.
        Assert.Equal(1332, x);
        Assert.True(SpawnClearance.IsClear(Box.Centered(x, BossY, BossSize, BossSize), Arena));
    }

    [Fact]
    public void Search_TriesLeftWhenRightIsBlocked()
    {
        var wall = new Box(1250, -200, 1800, 100);
        var blockers = new[] { Floor, Platform2, wall };

        bool found = SpawnClearance.TryFindClearX(1200, BossY, BossSize, BossSize, 64, 1736, blockers, 16, out float x);

        Assert.True(found);
        Assert.True(x <= 1068, $"expected a spot left of the platform, got {x}");
        Assert.True(SpawnClearance.IsClear(Box.Centered(x, BossY, BossSize, BossSize), blockers));
    }

    [Fact]
    public void PreferredOutsideRange_IsClampedIntoRange()
    {
        bool found = SpawnClearance.TryFindClearX(5000, BossY, BossSize, BossSize, 64, 1736, Arena, 16, out float x);

        Assert.True(found);
        Assert.Equal(1736, x);
    }

    [Fact]
    public void NoClearSpot_ReturnsFalse()
    {
        var ceiling = new Box(0, 0, 1800, 60);

        bool found = SpawnClearance.TryFindClearX(900, BossY, BossSize, BossSize, 64, 1736, new[] { Floor, ceiling }, 16, out _);

        Assert.False(found);
    }

    [Fact]
    public void EveryArenaSpot_FoundIsReallyClear()
    {
        for (float preferred = 0; preferred <= 1800; preferred += 25)
        {
            bool found = SpawnClearance.TryFindClearX(preferred, BossY, BossSize, BossSize, 64, 1736, Arena, 8, out float x);

            Assert.True(found);
            Assert.InRange(x, 64, 1736);
            Assert.True(SpawnClearance.IsClear(Box.Centered(x, BossY, BossSize, BossSize), Arena), $"x {x} from {preferred}");
        }
    }

    [Fact]
    public void BadArguments_Throw()
    {
        Assert.Throws<ArgumentNullException>(() => SpawnClearance.TryFindClearX(0, 0, 1, 1, 0, 1, null!, 1, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => SpawnClearance.TryFindClearX(0, 0, 0, 1, 0, 1, Arena, 1, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => SpawnClearance.TryFindClearX(0, 0, 1, 1, 0, 1, Arena, 0, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => SpawnClearance.TryFindClearX(0, 0, 1, 1, 5, 1, Arena, 1, out _));
    }
}
