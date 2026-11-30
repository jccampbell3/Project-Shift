using Shift.Core.World;

namespace Shift.Tests;

public class AreaNavigatorTests
{
    private static AreaMap Map(params string[] rows) =>
        AreaMap.Parse("id: t\nname: T\nbiome: forest\n---\n" + string.Join("\n", rows));

    private static IReadOnlySet<NavState> From(AreaMap map, NavigatorReach? reach = null) =>
        new AreaNavigator(map, reach).ReachableFrom(map.Spawn);

    private static bool Reaches(AreaMap map, int x, int y, NavigatorReach? reach = null) =>
        AreaNavigator.CanUse(From(map, reach), new Cell(x, y));

    [Fact]
    public void Walking_ReachesTheWholeFloor()
    {
        AreaMap map = Map(
            "########",
            "#......#",
            "#......#",
            "#S.....#",
            "########");
        Assert.True(Reaches(map, 6, 3));
    }

    [Fact]
    public void Jumping_ClimbsTwoCellSteps_ButNotFour()
    {
        AreaMap two = Map(
            "#########",
            "#.......#",
            "#.......#",
            "#.......#",
            "#....####",
            "#S...####",
            "#########");
        Assert.True(Reaches(two, 4, 3, new NavigatorReach { CanDash = false }));

        AreaMap four = Map(
            "#########",
            "#.......#",
            "#.......#",
            "#.......#",
            "#....####",
            "#....####",
            "#....####",
            "#S...####",
            "#########");
        Assert.False(Reaches(four, 5, 3, new NavigatorReach { CanDash = false }));
        Assert.True(Reaches(four, 5, 3)); // an upward dash gets there
    }

    [Fact]
    public void LongGaps_NeedTheDash()
    {
        AreaMap map = Map(
            "##################",
            "#................#",
            "#................#",
            "#................#",
            "#S..#.......#...##",
            "#####.......######",
            "#####LLLLLLL######",
            "##################");
        Assert.False(Reaches(map, 14, 4, new NavigatorReach { CanDash = false }));
        Assert.True(Reaches(map, 14, 4));
    }

    [Fact]
    public void Lava_CantBeCrossedOnFoot()
    {
        AreaMap map = Map(
            "##########",
            "#........#",
            "#........#",
            "#S.LLL...#",
            "##########");
        // A 3-wide pool is a short jump, but walking into it is never counted.
        Assert.True(Reaches(map, 7, 3));
        IReadOnlySet<NavState> reachable = From(map);
        Assert.DoesNotContain(reachable, s => s.X is 3 or 4 or 5 && s.Y == 3);
    }

    [Fact]
    public void ClimbableWalls_LeadUpToLedges()
    {
        AreaMap map = Map(
            "#########",
            "#.......#",
            "#.......#",
            "#...H####",
            "#...H####",
            "#...H####",
            "#...H####",
            "#...H####",
            "#S..H####",
            "#########");
        var noDash = new NavigatorReach { CanDash = false };
        Assert.True(Reaches(map, 6, 2, noDash));
        Assert.False(Reaches(map, 6, 2, noDash with { CanClimb = false }));
    }

    [Fact]
    public void Falling_CanGrabAClimbableWallOnTheWayDown()
    {
        AreaMap map = Map(
            "#####",
            "#...#",
            "#S..#",
            "###H#",
            "###H#",
            "###H#",
            "#...#",
            "#####");
        IReadOnlySet<NavState> reachable = From(map);
        Assert.Contains(reachable, s => s.Climbing && s.X == 3);
        Assert.Contains(new NavState(3, 6, false), reachable);
    }

    [Fact]
    public void OneWayPlatforms_CanBeJumpedOnto_AndStoodOn()
    {
        AreaMap map = Map(
            "#######",
            "#.....#",
            "#.....#",
            "#.....#",
            "#..==.#",
            "#S....#",
            "#######");
        Assert.Contains(new NavState(3, 3, false), From(map, new NavigatorReach { CanDash = false }));
    }

    [Fact]
    public void Touches_CountsTheHeadCellToo()
    {
        var reachable = new HashSet<NavState> { new(4, 5, false) };
        Assert.True(AreaNavigator.Touches(reachable, new CellRect(4, 4, 1, 1)));
        Assert.False(AreaNavigator.Touches(reachable, new CellRect(4, 2, 1, 1)));
    }

    [Fact]
    public void ReachableFrom_ASolidCell_IsEmpty()
    {
        AreaMap map = Map("####", "#S.#", "####");
        Assert.Empty(new AreaNavigator(map).ReachableFrom(new Cell(0, 0)));
    }
}
