using System.Text.RegularExpressions;
using Shift.Core;
using Shift.Core.World;

namespace Shift.Tests;

public class RoomGridTests
{
    private static string[] Empty(int width = 75)
    {
        var rows = new string[RoomGrid.Rows];
        for (int y = 0; y < RoomGrid.Rows; y++)
        {
            rows[y] = y < RoomGrid.CeilingRows || y >= RoomGrid.FloorRow(0) ? new string('#', width) : new string('.', width);
        }

        // The shaft hole is stored open below the floor.
        for (int y = RoomGrid.FloorRow(0); y < RoomGrid.Rows; y++)
        {
            char[] r = rows[y].ToCharArray();
            for (int x = RoomGrid.ShaftLeftCol; x < RoomGrid.ShaftRightCol; x++) r[x] = '.';
            rows[y] = new string(r);
        }

        return rows;
    }

    [Fact]
    public void FloorRows_LineUpWithTheRoomHeights()
    {
        Assert.Equal(44, RoomGrid.FloorRow(0));
        Assert.Equal(40, RoomGrid.FloorRow(1));
        Assert.Equal(RoomGrid.GroundY, RoomGrid.TopY + (RoomGrid.FloorRow(0) * RoomGrid.CellSize));
    }

    [Fact]
    public void Apply_SealsClosedSideDoors_UpToTheirFloor()
    {
        string[] rows = RoomGrid.Apply(Empty(), 0, 1, 0, DoorSides.None);

        Assert.Equal('#', rows[10][0]);
        Assert.Equal('#', rows[RoomGrid.FloorRow(0) - 1][1]);
        Assert.Equal('.', rows[10][2]);
        Assert.Equal('#', rows[RoomGrid.FloorRow(1) - 1][74]);
    }

    [Fact]
    public void Apply_LeavesOpenSideDoorsOpen()
    {
        string[] rows = RoomGrid.Apply(Empty(), 0, 0, 0, DoorSides.Left | DoorSides.Right);

        Assert.Equal('.', rows[30][0]);
        Assert.Equal('.', rows[30][74]);
    }

    [Fact]
    public void Apply_PlugsTheShaft_WhenTheDownDoorIsClosed_AndHangsAVine_WhenOpen()
    {
        string[] closed = RoomGrid.Apply(Empty(), 0, 0, 0, DoorSides.None);
        string[] open = RoomGrid.Apply(Empty(), 0, 0, 0, DoorSides.Down);

        Assert.Equal('#', closed[RoomGrid.Rows - 1][37]);
        Assert.Equal('H', open[RoomGrid.Rows - 1][37]);
        Assert.Equal('.', open[RoomGrid.Rows - 1][RoomGrid.ShaftLeftCol]);
    }

    [Fact]
    public void Apply_OpensTheCeiling_AndHangsAVine_OnlyForAnUpDoor()
    {
        string[] closed = RoomGrid.Apply(Empty(), 0, 0, 0, DoorSides.None);
        string[] open = RoomGrid.Apply(Empty(), 0, 0, 0, DoorSides.Up);

        Assert.Equal('#', closed[0][37]);
        Assert.Equal('H', open[0][37]);
        Assert.Equal('H', open[RoomGrid.FloorRow(0) - 1][37]);
        Assert.Equal('.', open[0][RoomGrid.ShaftLeftCol]);
    }

    [Fact]
    public void Apply_NeedsAFullHeightGrid()
    {
        Assert.Throws<ArgumentException>(() => RoomGrid.Apply(new[] { "#" }, 0, 0, 0, DoorSides.None));
    }

    [Fact]
    public void Doors_ListOnlyTheRoomsDoors_AtTheirFloors()
    {
        IReadOnlyList<RoomDoor> doors = RoomGrid.Doors(75, 0, 1, 0, DoorSides.Left | DoorSides.Up);

        Assert.Equal(new[] { DoorSides.Left, DoorSides.Up }, doors.Select(d => d.Side));
        Assert.Equal(new Cell(1, 43), doors[0].Start);
    }

    [Fact]
    public void ATallBody_NeedsThreeFreeCells()
    {
        // A two-cell gap: fine for the 32 px body (2 cells), too low for the 16 px room body (3 cells).
        AreaMap map = AreaMap.FromGrid("t", new[]
        {
            "##########",
            "##########",
            "#.....####",
            "#.........",
            "#.........",
            "##########",
        });

        bool Reaches(NavigatorReach reach) =>
            new AreaNavigator(map, reach).ReachableFrom(new Cell(1, 4)).Any(s => s.X == 8);

        Assert.True(Reaches(new NavigatorReach { CanDash = false }));
        Assert.False(Reaches(new NavigatorReach { CanDash = false, BodyHeight = 3 }));
    }

    [Fact]
    public void FromGrid_RejectsNonTerrainSymbols_AndBadSlopes()
    {
        Assert.Throws<FormatException>(() => AreaMap.FromGrid("t", new[] { "#S#" }));
        Assert.Throws<FormatException>(() => AreaMap.FromGrid("t", new[] { "...", "./.", "/.." }));
        Assert.Throws<FormatException>(() => AreaMap.FromGrid("t", new[] { "##", "#" }));
    }
}

/// <summary>Reads every rift room scene and checks its terrain grid: it can be crossed between every pair of its doors.</summary>
public class RoomLibraryTests
{
    public sealed record RoomFile(string Id, string[] Rows, int Entry, int Exit, int Shaft, DoorSides Doors);

    private static string RepoRoot()
    {
        string? dir = AppContext.BaseDirectory;
        while (dir != null && !File.Exists(Path.Combine(dir, "Shift.sln")))
        {
            dir = Path.GetDirectoryName(dir);
        }

        return dir ?? throw new InvalidOperationException("Can't find the repository root.");
    }

    public static IEnumerable<RoomFile> Rooms()
    {
        string rooms = Path.Combine(RepoRoot(), "Game", "Rooms");
        foreach (string file in Directory.GetFiles(rooms, "*.tscn", SearchOption.AllDirectories).OrderBy(f => f))
        {
            string text = File.ReadAllText(file);
            Match terrain = Regex.Match(text, @"^Terrain = PackedStringArray\((.*)\)\s*$", RegexOptions.Multiline);
            if (!terrain.Success)
            {
                throw new InvalidOperationException($"{Path.GetFileName(file)} has no Terrain grid.");
            }

            string[] rows = Regex.Matches(terrain.Groups[1].Value, "\"((?:[^\"\\\\]|\\\\.)*)\"")
                .Select(m => m.Groups[1].Value.Replace("\\\\", "\\"))
                .ToArray();
            int Int(string name) => int.Parse(Regex.Match(text, $@"^{name} = (-?\d+)", RegexOptions.Multiline).Groups[1].Value);
            string id = Regex.Match(text, "^RoomId = \"([^\"]*)\"", RegexOptions.Multiline).Groups[1].Value;
            yield return new RoomFile(id, rows, Int("EntryHeight"), Int("ExitHeight"), Int("ShaftHeight"), (DoorSides)Int("Doors"));
        }
    }

    public static IEnumerable<object[]> RoomIds() => Rooms().Select(r => new object[] { r.Id });

    [Fact]
    public void EveryRoom_HasAFullHeightTerrainGrid()
    {
        List<RoomFile> rooms = Rooms().ToList();
        Assert.True(rooms.Count >= 30, $"Only {rooms.Count} rooms.");
        Assert.All(rooms, r => Assert.Equal(RoomGrid.Rows, r.Rows.Length));
    }

    [Theory]
    [MemberData(nameof(RoomIds))]
    public void EveryRoom_CanBeCrossed_BetweenEveryPairOfItsDoors(string id)
    {
        RoomFile room = Rooms().Single(r => r.Id == id);
        var problems = new List<string>();

        // With every door open, and with only the two side doors open (the common case).
        foreach (DoorSides open in new[] { room.Doors, room.Doors & (DoorSides.Left | DoorSides.Right) }.Distinct())
        {
            string[] rows = RoomGrid.Apply(room.Rows, room.Entry, room.Exit, room.Shaft, open);
            AreaMap map = AreaMap.FromGrid(id, rows);
            var navigator = new AreaNavigator(map, NavigatorReach.RoomCells);
            IReadOnlyList<RoomDoor> doors = RoomGrid.Doors(map.Width, room.Entry, room.Exit, room.Shaft, open);
            foreach (RoomDoor from in doors)
            {
                IReadOnlySet<NavState> reachable = navigator.ReachableFrom(from.Start);
                if (reachable.Count == 0)
                {
                    problems.Add($"[{open}] can't stand at the {from.Side} door start {from.Start}");
                    continue;
                }

                foreach (RoomDoor to in doors.Where(d => d != from))
                {
                    if (!AreaNavigator.Touches(reachable, to.Area))
                    {
                        problems.Add($"[{open}] {from.Side} -> {to.Side}: can't reach");
                    }
                }
            }
        }

        Assert.True(problems.Count == 0, $"{id}:\n" + string.Join("\n", problems));
    }
}
