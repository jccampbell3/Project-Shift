using Shift.Core;

namespace Shift.Tests;

/// <summary>A small room pool shaped like the game's: plain middles at two heights, junctions, side rooms and a 2-cell boss.</summary>
internal static class GridPool
{
    public static RoomDefinition Room(string id, int entry, int exit, DoorSides doors, params string[] tags) =>
        new(id, entry, exit, tags) { Doors = doors };

    public static readonly DoorSides LR = DoorSides.Left | DoorSides.Right;

    public static List<RoomDefinition> Default(bool junctions = true, bool sideRooms = true)
    {
        var rooms = new List<RoomDefinition>
        {
            Room("start", 0, 0, LR, RoomTags.Start),
            Room("flat", 0, 0, LR, RoomTags.Middle),
            Room("step_up", 0, 1, LR, RoomTags.Middle),
            Room("step_down", 1, 0, LR, RoomTags.Middle),
            Room("high", 1, 1, LR, RoomTags.Middle),
            Room("exit", 0, 0, LR, RoomTags.Exit),
            new("boss", 0, 0, RoomTags.Boss) { WidthCells = 2 },
        };

        if (junctions)
        {
            rooms.Add(Room("cross", 0, 0, DoorSides.All, RoomTags.Middle));
            rooms.Add(Room("cross_high", 1, 1, DoorSides.All, RoomTags.Middle));
        }

        if (sideRooms)
        {
            rooms.Add(Room("nook", 0, 0, DoorSides.All, RoomTags.Side));
        }

        return rooms;
    }

    public static IEnumerable<int> Seeds(int count = 300) => Enumerable.Range(0, count);
}

public class BranchingRiftGeneratorTests
{
    private static readonly BranchingRiftGenerator Generator = new(GridPool.Default());

    [Fact]
    public void EverySeed_GivesAValidLayout()
    {
        foreach (int seed in GridPool.Seeds())
        {
            GridRiftLayout layout = Generator.Generate(seed);
            IReadOnlyList<string> problems = GridRiftLayoutValidator.Validate(layout);
            Assert.True(problems.Count == 0, $"Seed {seed}: {string.Join("; ", problems)}");
        }
    }

    [Fact]
    public void SameSeed_GivesTheSameLayout()
    {
        foreach (int seed in new[] { 0, 7, 12345, -99 })
        {
            GridRiftLayout a = Generator.Generate(seed);
            GridRiftLayout b = new BranchingRiftGenerator(GridPool.Default()).Generate(seed);
            Assert.Equal(Describe(a), Describe(b));
            Assert.Equal(seed, a.Seed);
        }
    }

    [Fact]
    public void DifferentSeeds_GiveManyDifferentShapes()
    {
        int shapes = GridPool.Seeds(100).Select(s => Shape(Generator.Generate(s))).Distinct().Count();
        Assert.True(shapes >= 50, $"Only {shapes} different shapes in 100 seeds.");
    }

    [Fact]
    public void MainPath_NeverGoesLeft()
    {
        foreach (int seed in GridPool.Seeds())
        {
            GridRiftLayout layout = Generator.Generate(seed);
            for (int i = 1; i < layout.MainPath.Count; i++)
            {
                Assert.True(layout.Rooms[layout.MainPath[i]].Cell.X >= layout.Rooms[layout.MainPath[i - 1]].Cell.X, $"Seed {seed} goes left.");
            }
        }
    }

    [Fact]
    public void SomeRifts_TurnUpAndSomeTurnDown()
    {
        var layouts = GridPool.Seeds().Select(Generator.Generate).ToList();
        Assert.Contains(layouts, l => l.Rooms.Any(r => r.Cell.Y < 0));
        Assert.Contains(layouts, l => l.Rooms.Take(l.MainPath.Count).Any(r => r.Cell.Y > 0));
    }

    [Fact]
    public void RoomsStayWithinTheRowLimit()
    {
        foreach (int seed in GridPool.Seeds())
        {
            var (_, _, minY, maxY) = Generator.Generate(seed).Bounds;
            Assert.InRange(minY, -BranchingRiftGenerator.MaxRowOffset, 0);
            Assert.InRange(maxY, 0, BranchingRiftGenerator.MaxRowOffset);
        }
    }

    [Fact]
    public void MainPath_NeverClimbsMoreThanTwoRowsInARow()
    {
        foreach (int seed in GridPool.Seeds())
        {
            GridRiftLayout layout = Generator.Generate(seed);
            int run = 0;
            for (int i = 1; i < layout.MainPath.Count; i++)
            {
                bool vertical = layout.Rooms[layout.MainPath[i]].Cell.Y != layout.Rooms[layout.MainPath[i - 1]].Cell.Y;
                run = vertical ? run + 1 : 0;
                Assert.True(run <= BranchingRiftGenerator.MaxVerticalRun, $"Seed {seed} has {run} vertical steps in a row.");
            }
        }
    }

    [Fact]
    public void MiddleAndBranchCounts_StayInRange()
    {
        foreach (int seed in GridPool.Seeds())
        {
            GridRiftLayout layout = Generator.Generate(seed);
            Assert.InRange(layout.Rooms.Count(r => r.Role == CellRole.Middle), 3, 6);
            Assert.InRange(layout.BranchCount, 1, 3);
            Assert.All(layout.Rooms.Where(r => r.Role is CellRole.Branch or CellRole.DeadEnd), r => Assert.False(layout.MainPath.Contains(layout.Rooms.ToList().IndexOf(r))));
        }
    }

    [Fact]
    public void Branches_AreAtMostTwoRoomsLong_AndEndInADeadEnd()
    {
        foreach (int seed in GridPool.Seeds())
        {
            GridRiftLayout layout = Generator.Generate(seed);
            int branchRooms = layout.Rooms.Count(r => r.Role is CellRole.Branch or CellRole.DeadEnd);
            Assert.InRange(branchRooms, layout.BranchCount, layout.BranchCount * 2);

            // A dead end opens onto exactly one room.
            for (int i = 0; i < layout.Rooms.Count; i++)
            {
                if (layout.Rooms[i].Role == CellRole.DeadEnd)
                {
                    Assert.Single(layout.Neighbours(i));
                }
            }
        }
    }

    [Fact]
    public void DeadEnds_UseSideRooms_WhenThereAreAny()
    {
        foreach (int seed in GridPool.Seeds(100))
        {
            Assert.All(Generator.Generate(seed).Rooms.Where(r => r.Role == CellRole.DeadEnd), r => Assert.True(r.Room.HasTag(RoomTags.Side)));
        }
    }

    [Fact]
    public void DeadEnds_UseMiddleRooms_WhenNoneAreTaggedSide()
    {
        var generator = new BranchingRiftGenerator(GridPool.Default(sideRooms: false));
        foreach (int seed in GridPool.Seeds(100))
        {
            GridRiftLayout layout = generator.Generate(seed);
            Assert.True(GridRiftLayoutValidator.IsValid(layout));
            Assert.All(layout.Rooms.Where(r => r.Role == CellRole.DeadEnd), r => Assert.True(r.Room.HasTag(RoomTags.Middle)));
        }
    }

    [Fact]
    public void StartExitsAndBoss_JoinLeftToRight()
    {
        foreach (int seed in GridPool.Seeds())
        {
            GridRiftLayout layout = Generator.Generate(seed);
            GridRoom start = layout.Rooms[layout.MainPath[0]];
            Assert.Equal(new GridCell(0, 0), start.Cell);
            Assert.Equal(DoorSides.Right, start.OpenDoors);

            GridRoom exit = layout.Rooms[layout.ExitBeforeBossIndex];
            GridRoom boss = layout.Rooms[layout.BossIndex];
            GridRoom final = layout.Rooms[layout.FinalExitIndex];
            Assert.Equal(DoorSides.Left | DoorSides.Right, exit.OpenDoors);
            Assert.Equal(DoorSides.Left | DoorSides.Right, boss.OpenDoors);
            Assert.Equal(DoorSides.Left, final.OpenDoors);
            Assert.Equal(new GridCell(exit.Cell.X + 1, exit.Cell.Y), boss.Cell);
            Assert.Equal(new GridCell(boss.Cell.X + 2, boss.Cell.Y), final.Cell);
        }
    }

    [Fact]
    public void Boss_CoversTwoCells()
    {
        GridRiftLayout layout = Generator.Generate(3);
        GridRoom boss = layout.Rooms[layout.BossIndex];
        Assert.Equal(2, boss.Cells.Count());
        Assert.Equal(layout.BossIndex, layout.RoomAt(new GridCell(boss.Cell.X + 1, boss.Cell.Y)));
    }

    [Fact]
    public void Junctions_AreOnlyUsedWhereThePathTurnsOrBranches()
    {
        foreach (int seed in GridPool.Seeds())
        {
            foreach (GridRoom room in Generator.Generate(seed).Rooms.Where(r => r.Room.Id.StartsWith("cross")))
            {
                Assert.True((room.OpenDoors & (DoorSides.Up | DoorSides.Down)) != 0 || CountDoors(room.OpenDoors) >= 3,
                    $"Seed {seed} used {room.Room.Id} as a plain corridor.");
            }
        }
    }

    [Fact]
    public void StraightMode_HasNoTurnsAndNoBranches()
    {
        var generator = new BranchingRiftGenerator(GridPool.Default(), minMiddleRooms: 2, maxMiddleRooms: 3,
            includeBoss: false, minBranches: 0, maxBranches: 0, turnChance: 0f);
        foreach (int seed in GridPool.Seeds(100))
        {
            GridRiftLayout layout = generator.Generate(seed);
            Assert.True(GridRiftLayoutValidator.IsValid(layout));
            Assert.All(layout.Rooms, r => Assert.Equal(0, r.Cell.Y));
            Assert.Equal(0, layout.BranchCount);
            Assert.False(layout.HasBoss);
            Assert.Equal(-1, layout.BossIndex);
            Assert.Equal(layout.MainPath[^1], layout.FinalExitIndex);
            Assert.InRange(layout.Rooms.Count, 4, 5);
        }
    }

    [Fact]
    public void NoJunctions_StillMakesStraightRifts_WhenNoBranchesAreNeeded()
    {
        var generator = new BranchingRiftGenerator(GridPool.Default(junctions: false, sideRooms: false), minBranches: 0, maxBranches: 0);
        foreach (int seed in GridPool.Seeds(100))
        {
            Assert.True(GridRiftLayoutValidator.IsValid(generator.Generate(seed)));
        }
    }

    [Fact]
    public void NoJunctions_ButBranchesNeeded_FailsWithAClearMessage()
    {
        var generator = new BranchingRiftGenerator(GridPool.Default(junctions: false, sideRooms: false));
        Assert.False(generator.TryGenerate(1, out GridRiftLayout? layout));
        Assert.Null(layout);
        var error = Assert.Throws<InvalidOperationException>(() => generator.Generate(1));
        Assert.Contains("up and down doors", error.Message);
    }

    [Fact]
    public void BadPools_AreRejected()
    {
        List<RoomDefinition> pool = GridPool.Default();
        Assert.Throws<ArgumentException>(() => new BranchingRiftGenerator(Array.Empty<RoomDefinition>()));
        Assert.Throws<ArgumentException>(() => new BranchingRiftGenerator(pool.Append(GridPool.Room("flat", 0, 0, GridPool.LR, RoomTags.Middle))));
        Assert.Throws<ArgumentException>(() => new BranchingRiftGenerator(pool.Where(r => !r.HasTag(RoomTags.Start))));
        Assert.Throws<ArgumentException>(() => new BranchingRiftGenerator(pool.Where(r => !r.HasTag(RoomTags.Exit))));
        Assert.Throws<ArgumentException>(() => new BranchingRiftGenerator(pool.Where(r => !r.HasTag(RoomTags.Boss))));
        Assert.Throws<ArgumentException>(() => new BranchingRiftGenerator(pool.Where(r => !r.HasTag(RoomTags.Middle))));
        Assert.Throws<ArgumentException>(() => new BranchingRiftGenerator(pool.Append(new RoomDefinition("wide", 0, 0, RoomTags.Middle) { WidthCells = 2 })));
        Assert.Throws<ArgumentException>(() => new BranchingRiftGenerator(pool.Append(new RoomDefinition("boss3", 0, 0, RoomTags.Boss) { WidthCells = 3 })));
    }

    [Fact]
    public void BossIsOptional_WhenThePoolHasNoBoss()
    {
        var generator = new BranchingRiftGenerator(GridPool.Default().Where(r => !r.HasTag(RoomTags.Boss)), includeBoss: false);
        GridRiftLayout layout = generator.Generate(5);
        Assert.False(layout.HasBoss);
        Assert.Equal(-1, layout.ExitBeforeBossIndex);
        Assert.True(GridRiftLayoutValidator.IsValid(layout));
    }

    [Theory]
    [InlineData(-1, 3, 0, 1, 0.3f)]
    [InlineData(4, 3, 0, 1, 0.3f)]
    [InlineData(3, 6, -1, 1, 0.3f)]
    [InlineData(3, 6, 2, 1, 0.3f)]
    [InlineData(1, 6, 2, 3, 0.3f)]
    [InlineData(3, 6, 1, 3, -0.1f)]
    [InlineData(3, 6, 1, 3, 1.5f)]
    public void BadSettings_AreRejected(int minMiddle, int maxMiddle, int minBranches, int maxBranches, float turnChance)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new BranchingRiftGenerator(GridPool.Default(), minMiddle, maxMiddle, true, minBranches, maxBranches, turnChance));
    }

    [Fact]
    public void ZeroBranchLength_IsRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new BranchingRiftGenerator(GridPool.Default(), maxBranchLength: 0));
    }

    [Fact]
    public void FitsRole_KeepsBossRoomsForTheBoss()
    {
        var boss = new RoomDefinition("b", 0, 0, RoomTags.Boss, RoomTags.Middle);
        Assert.True(BranchingRiftGenerator.FitsRole(boss, CellRole.Boss));
        Assert.False(BranchingRiftGenerator.FitsRole(boss, CellRole.Middle));
        var side = GridPool.Room("s", 0, 0, DoorSides.Left, RoomTags.Side);
        Assert.True(BranchingRiftGenerator.FitsRole(side, CellRole.DeadEnd));
        Assert.False(BranchingRiftGenerator.FitsRole(side, CellRole.Branch));
    }

    private static int CountDoors(DoorSides doors) => DoorSidesExtensions.Singles.Count(s => (doors & s) != 0);

    private static string Shape(GridRiftLayout layout) => string.Join(";", layout.Rooms.Select(r => $"{r.Cell}{r.Role}"));

    private static string Describe(GridRiftLayout layout) =>
        string.Join(";", layout.Rooms.Select(r => $"{r.Room.Id}{r.Cell}{r.Role}{r.OpenDoors}")) + "|" + string.Join(",", layout.MainPath);
}

public class GridRiftLayoutTests
{
    private static GridRoom Place(string id, int x, int y, CellRole role, DoorSides open, DoorSides doors = DoorSides.All, int entry = 0, int exit = 0, int width = 1) =>
        new(new RoomDefinition(id, entry, exit, "middle") { Doors = doors, WidthCells = width }, new GridCell(x, y), role, open);

    // start(0,0) -> mid(1,0) -> up to top(1,-1); mid -> final(2,0)
    private static GridRiftLayout Small() => new(1, new[]
    {
        Place("start", 0, 0, CellRole.Start, DoorSides.Right),
        Place("mid", 1, 0, CellRole.Middle, DoorSides.Left | DoorSides.Right | DoorSides.Up),
        Place("final", 2, 0, CellRole.FinalExit, DoorSides.Left),
        Place("top", 1, -1, CellRole.DeadEnd, DoorSides.Down),
    }, new[] { 0, 1, 2 });

    [Fact]
    public void ValidSmallLayout_HasNoProblems()
    {
        Assert.Empty(GridRiftLayoutValidator.Validate(Small()));
    }

    [Fact]
    public void Lookups_FindRoomsNeighboursAndBounds()
    {
        GridRiftLayout layout = Small();
        Assert.Equal(3, layout.RoomAt(new GridCell(1, -1)));
        Assert.Equal(-1, layout.RoomAt(new GridCell(5, 5)));
        Assert.Equal(new[] { 0, 2, 3 }, layout.Neighbours(1).OrderBy(i => i));
        Assert.Equal((0, 2, -1, 0), layout.Bounds);
        Assert.Equal(1, layout.BranchCount);
        Assert.Equal(2, layout.FinalExitIndex);
        Assert.False(layout.HasBoss);
        Assert.Equal(DoorSides.Left | DoorSides.Right | DoorSides.Up, layout.Rooms[3].SealedDoors);
    }

    [Fact]
    public void ToMap_DrawsRoomsAndJoins()
    {
        Assert.Equal("  d\n  |\nS-M-F", Small().ToMap());
    }

    [Fact]
    public void ToMap_DrawsTheBossAcrossTwoCells()
    {
        GridRiftLayout layout = new BranchingRiftGenerator(GridPool.Default(), includeBoss: true).Generate(4);
        Assert.Contains("E-B=B-F", layout.ToMap());
    }

    [Fact]
    public void OverlappingRooms_AreReported()
    {
        var rooms = Small().Rooms.ToList();
        rooms.Add(Place("clash", 2, 0, CellRole.Branch, DoorSides.None));
        Assert.Contains(GridRiftLayoutValidator.Validate(new GridRiftLayout(1, rooms, new[] { 0, 1, 2 })), p => p.Contains("both cover"));
    }

    [Fact]
    public void DoorIntoNothing_IsReported()
    {
        var rooms = Small().Rooms.ToList();
        rooms[3] = rooms[3] with { OpenDoors = DoorSides.Down | DoorSides.Up };
        Assert.Contains(GridRiftLayoutValidator.Validate(new GridRiftLayout(1, rooms, new[] { 0, 1, 2 })), p => p.Contains("empty cell"));
    }

    [Fact]
    public void OneWayDoor_IsReported()
    {
        var rooms = Small().Rooms.ToList();
        rooms[3] = rooms[3] with { OpenDoors = DoorSides.None };
        IReadOnlyList<string> problems = GridRiftLayoutValidator.Validate(new GridRiftLayout(1, rooms, new[] { 0, 1, 2 }));
        Assert.Contains(problems, p => p.Contains("doesn't open back"));
        Assert.Contains(problems, p => p.Contains("can't be reached"));
    }

    [Fact]
    public void DoorTheRoomDoesNotHave_IsReported()
    {
        var rooms = Small().Rooms.ToList();
        rooms[1] = Place("mid", 1, 0, CellRole.Middle, DoorSides.Left | DoorSides.Right | DoorSides.Up, doors: DoorSides.Left | DoorSides.Right);
        Assert.Contains(GridRiftLayoutValidator.Validate(new GridRiftLayout(1, rooms, new[] { 0, 1, 2 })), p => p.Contains("doesn't have"));
    }

    [Fact]
    public void MismatchedHeights_AreReported()
    {
        var rooms = Small().Rooms.ToList();
        rooms[0] = Place("start", 0, 0, CellRole.Start, DoorSides.Right, exit: 1);
        Assert.Contains(GridRiftLayoutValidator.Validate(new GridRiftLayout(1, rooms, new[] { 0, 1, 2 })), p => p.Contains("height"));
    }

    [Fact]
    public void BrokenMainPath_IsReported()
    {
        IReadOnlyList<string> problems = GridRiftLayoutValidator.Validate(new GridRiftLayout(1, Small().Rooms, new[] { 0, 2 }));
        Assert.Contains(problems, p => p.Contains("aren't joined"));
        Assert.Contains(GridRiftLayoutValidator.Validate(new GridRiftLayout(1, Small().Rooms, new[] { 1, 2 })), p => p.Contains("main path must run"));
    }

    [Fact]
    public void MissingStartOrFinal_IsReported()
    {
        var rooms = Small().Rooms.ToList();
        rooms[2] = rooms[2] with { Role = CellRole.Middle };
        Assert.Contains(GridRiftLayoutValidator.Validate(new GridRiftLayout(1, rooms, new[] { 0, 1, 2 })), p => p.Contains("FinalExit"));
    }

    [Fact]
    public void BossWithExtraDoors_IsReported()
    {
        var rooms = new[]
        {
            Place("start", 0, 0, CellRole.Start, DoorSides.Right),
            Place("exit", 1, 0, CellRole.ExitBeforeBoss, DoorSides.Left | DoorSides.Right),
            Place("boss", 2, 0, CellRole.Boss, DoorSides.Left | DoorSides.Right | DoorSides.Up, width: 2),
            Place("final", 4, 0, CellRole.FinalExit, DoorSides.Left),
            Place("over", 2, -1, CellRole.DeadEnd, DoorSides.Down),
        };
        IReadOnlyList<string> problems = GridRiftLayoutValidator.Validate(new GridRiftLayout(1, rooms, new[] { 0, 1, 2, 3 }));
        Assert.Contains(problems, p => p.Contains("boss room must open only left and right"));
        Assert.Single(problems);
    }

    [Fact]
    public void EmptyLayout_IsReported()
    {
        Assert.Contains("no rooms", GridRiftLayoutValidator.Validate(new GridRiftLayout(1, Array.Empty<GridRoom>(), Array.Empty<int>()))[0]);
    }
}

public class GridBasicsTests
{
    [Theory]
    [InlineData(DoorSides.Left, DoorSides.Right, -1, 0)]
    [InlineData(DoorSides.Right, DoorSides.Left, 1, 0)]
    [InlineData(DoorSides.Up, DoorSides.Down, 0, -1)]
    [InlineData(DoorSides.Down, DoorSides.Up, 0, 1)]
    public void Sides_HaveOppositesAndSteps(DoorSides side, DoorSides opposite, int dx, int dy)
    {
        Assert.Equal(opposite, side.Opposite());
        Assert.Equal((dx, dy), side.Step());
        Assert.Equal(new GridCell(3 + dx, 4 + dy), new GridCell(3, 4).Through(side));
    }

    [Fact]
    public void CombinedSides_HaveNoOpposite()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => DoorSides.All.Opposite());
        Assert.Throws<ArgumentOutOfRangeException>(() => DoorSides.None.Step());
    }

    [Fact]
    public void RoomDefinition_DefaultsToLeftRightAndOneCell()
    {
        var room = new RoomDefinition("r", 0, 0, RoomTags.Middle);
        Assert.Equal(DoorSides.Left | DoorSides.Right, room.Doors);
        Assert.Equal(1, room.WidthCells);
        Assert.True(room.HasDoors(DoorSides.Left));
        Assert.False(room.HasDoors(DoorSides.Up));
        Assert.True(room.HasDoors(DoorSides.None));
    }

    [Fact]
    public void RoomDefinition_RejectsBadDoorsAndWidths()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new RoomDefinition("r", 0, 0, RoomTags.Middle) { Doors = DoorSides.None });
        Assert.Throws<ArgumentOutOfRangeException>(() => new RoomDefinition("r", 0, 0, RoomTags.Middle) { Doors = (DoorSides)32 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new RoomDefinition("r", 0, 0, RoomTags.Middle) { WidthCells = 0 });
    }

    [Fact]
    public void GridRoom_DoorCell_UsesTheRightEdgeOfWideRooms()
    {
        var boss = new GridRoom(new RoomDefinition("b", 0, 0, RoomTags.Boss) { WidthCells = 2 }, new GridCell(4, 1), CellRole.Boss, DoorSides.Left | DoorSides.Right);
        Assert.Equal(new GridCell(5, 1), boss.DoorCell(DoorSides.Right));
        Assert.Equal(new GridCell(4, 1), boss.DoorCell(DoorSides.Left));
        Assert.Equal(new[] { new GridCell(4, 1), new GridCell(5, 1) }, boss.Cells);
    }
}

/// <summary>
/// The game's real room pools (the same IDs, doors and heights as Game/Rooms), so a room change that breaks
/// generation fails here instead of in a play session.
/// </summary>
public class GameRoomPoolTests
{
    private static readonly DoorSides LR = DoorSides.Left | DoorSides.Right;

    private static readonly DoorSides UD = DoorSides.Up | DoorSides.Down;

    private static RoomDefinition Room(string id, int entry, int exit, DoorSides doors, params string[] tags) =>
        new(id, entry, exit, tags) { Doors = doors };

    private static RoomDefinition Wide(string id, string tag, int width) =>
        new(id, 0, 0, tag) { WidthCells = width };

    public static List<RoomDefinition> NormalPool() => new()
    {
        Room("start_flat", 0, 0, LR, RoomTags.Start),
        Room("middle_flat", 0, 0, LR, RoomTags.Middle),
        Room("middle_gap", 0, 0, LR, RoomTags.Middle),
        Room("middle_high", 1, 1, LR, RoomTags.Middle),
        Room("middle_step_up", 0, 1, LR, RoomTags.Middle),
        Room("middle_step_down", 1, 0, LR, RoomTags.Middle),
        Room("exit_flat", 0, 0, LR, RoomTags.Exit),
        Wide("boss_arena", RoomTags.Boss, 2),
        Room("junction_cross", 0, 0, DoorSides.All, RoomTags.Middle),
        Room("junction_cross_high", 1, 1, DoorSides.All, RoomTags.Middle),
        Room("junction_ledges", 0, 0, DoorSides.All, RoomTags.Middle),
        Room("dead_end_cache", 0, 0, DoorSides.All, RoomTags.Side),
        // Added in #67: shafts, corners, T-junctions, a drop, hazards, treasure and ambushes.
        Room("shaft_vertical", 0, 0, UD, RoomTags.Middle, RoomTags.Vertical),
        Room("shaft_ledges", 0, 0, UD, RoomTags.Middle, RoomTags.Vertical),
        Room("corner_left_up", 0, 0, DoorSides.Left | DoorSides.Up, RoomTags.Middle, RoomTags.Vertical),
        Room("corner_left_down", 0, 0, DoorSides.Left | DoorSides.Down, RoomTags.Middle, RoomTags.Vertical),
        Room("corner_up_right", 0, 0, DoorSides.Up | DoorSides.Right, RoomTags.Middle, RoomTags.Vertical),
        Room("corner_down_right", 0, 0, DoorSides.Down | DoorSides.Right, RoomTags.Middle, RoomTags.Vertical),
        Room("t_up", 0, 0, LR | DoorSides.Up, RoomTags.Middle, RoomTags.Vertical),
        Room("t_down", 0, 0, LR | DoorSides.Down, RoomTags.Middle, RoomTags.Vertical),
        Room("drop_chute", 0, 0, LR | DoorSides.Down, RoomTags.Middle, RoomTags.Vertical),
        Room("hazard_spikes", 0, 0, LR, RoomTags.Middle, RoomTags.Hazard),
        Room("hazard_lava", 0, 0, LR, RoomTags.Middle, RoomTags.Hazard),
        Room("treasure_vault", 0, 0, DoorSides.All, RoomTags.Side, RoomTags.Treasure),
        Room("treasure_alcove", 0, 0, DoorSides.All, RoomTags.Side, RoomTags.Treasure),
        Room("ambush_hall", 0, 0, LR, RoomTags.Middle, RoomTags.Ambush),
        Room("ambush_high", 1, 1, LR, RoomTags.Middle, RoomTags.Ambush),
    };

    public static List<RoomDefinition> SpecialPool() => new()
    {
        Room("special_start", 0, 0, LR, RoomTags.Start),
        Room("special_flat", 0, 0, LR, RoomTags.Middle),
        Room("special_high", 1, 1, LR, RoomTags.Middle),
        Room("special_step_up", 0, 1, LR, RoomTags.Middle),
        Room("special_step_down", 1, 0, LR, RoomTags.Middle),
        Room("special_shrine", 0, 0, LR, RoomTags.Exit),
    };

    [Fact]
    public void NormalRifts_AlwaysBuild_AndAreValid()
    {
        var generator = new BranchingRiftGenerator(NormalPool());
        for (int seed = 0; seed < 1000; seed++)
        {
            GridRiftLayout layout = generator.Generate(seed);
            IReadOnlyList<string> problems = GridRiftLayoutValidator.Validate(layout);
            Assert.True(problems.Count == 0, $"Seed {seed}: {string.Join("; ", problems)}");
            Assert.InRange(layout.BranchCount, 1, 3);
            Assert.All(layout.Rooms.Where(r => r.Role == CellRole.DeadEnd), r => Assert.True(r.Room.HasTag(RoomTags.Side), r.Room.Id));
        }
    }

    [Fact]
    public void NormalRifts_UseEveryRoom_AndOftenTurn()
    {
        var generator = new BranchingRiftGenerator(NormalPool());
        var layouts = Enumerable.Range(0, 300).Select(generator.Generate).ToList();
        var used = layouts.SelectMany(l => l.Rooms.Select(r => r.Room.Id)).ToHashSet();
        Assert.Equal(NormalPool().Select(r => r.Id).OrderBy(x => x), used.OrderBy(x => x));
        int turning = layouts.Count(l => l.MainPath.Any(i => l.Rooms[i].Cell.Y != 0));
        Assert.True(turning >= 100, $"Only {turning} of 300 rifts leave the starting row.");
    }

    [Fact]
    public void SpecialRifts_AlwaysBuild_Straight()
    {
        var generator = new BranchingRiftGenerator(SpecialPool(), SpecialRifts.MinMiddleRooms, SpecialRifts.MaxMiddleRooms,
            includeBoss: false, minBranches: 0, maxBranches: 0, turnChance: 0f);
        for (int seed = 0; seed < 500; seed++)
        {
            GridRiftLayout layout = generator.Generate(seed);
            Assert.True(GridRiftLayoutValidator.IsValid(layout));
            Assert.All(layout.Rooms, r => Assert.Equal(0, r.Cell.Y));
        }
    }
}
