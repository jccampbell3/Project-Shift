namespace Shift.Core.World;

/// <summary>
/// How far the player can get in cells, kept a little below what the real movement can do, so a map that passes
/// the check is always playable.
/// </summary>
/// <remarks>
/// The real numbers (32 px cells): a jump rises about 84 px (2.6 cells) and travels about 7 cells across flat ground.
/// A jump plus a sideways dash covers about 12 cells; a jump plus an upward dash rises about 7.6 cells.
/// </remarks>
public sealed record NavigatorReach
{
    /// <summary>Cells a plain jump can rise.</summary>
    public int JumpRise { get; init; } = 2;

    /// <summary>Cells a plain jump can travel sideways at the top of its rise.</summary>
    public int JumpAcross { get; init; } = 4;

    /// <summary>Cells a jump followed by a sideways dash can travel.</summary>
    public int DashAcross { get; init; } = 9;

    /// <summary>Cells a jump followed by an upward dash can rise.</summary>
    public int DashRise { get; init; } = 6;

    /// <summary>Cells the player can drift sideways at the top of an upward dash.</summary>
    public int DashRiseDrift { get; init; } = 2;

    /// <summary>When false, dashing isn't counted at all, to check what needs the dash.</summary>
    public bool CanDash { get; init; } = true;

    /// <summary>When false, climbable walls are ignored, to check what needs climbing.</summary>
    public bool CanClimb { get; init; } = true;

    /// <summary>How many cells tall the body is: 2 on the 32 px area grid, 3 on the 16 px rift room grid.</summary>
    public int BodyHeight { get; init; } = 2;

    /// <summary>
    /// The reach on the 16 px rift room grid (<see cref="RoomGrid"/>): every distance doubled, and a body three cells tall.
    /// </summary>
    public static NavigatorReach RoomCells { get; } = new()
    {
        JumpRise = 4, JumpAcross = 8, DashAcross = 18, DashRise = 12, DashRiseDrift = 4, BodyHeight = 3,
    };
}

/// <summary>Where the player is in the reachability search: standing on a floor, or holding a climbable wall.</summary>
public readonly record struct NavState(int X, int Y, bool Climbing);

/// <summary>
/// Works out every place the player can get to in an <see cref="AreaMap"/> from a starting cell, using walking,
/// falling, jumping, dashing and climbing. Used by tests to prove every gate, rift and resource in every area can be
/// reached from every way in, so the world never traps the player.
/// </summary>
/// <remarks>
/// The player is one cell wide and two cells tall; a position is the cell their feet are in. Lava cells can't be
/// touched. Ceiling slopes count as walls. Floor slopes can be walked into and stood in, and walking along a slope
/// steps up or down a row, so a ramp can be climbed without jumping. The moves are simpler than real physics and a
/// little weaker, so anything this finds is really reachable.
/// </remarks>
public sealed class AreaNavigator
{
    private readonly AreaMap _map;
    private readonly NavigatorReach _reach;

    public AreaNavigator(AreaMap map, NavigatorReach? reach = null)
    {
        _map = map ?? throw new ArgumentNullException(nameof(map));
        _reach = reach ?? new NavigatorReach();
    }

    /// <summary>Every position reachable from <paramref name="start"/>. Empty if the start itself isn't a safe place.</summary>
    public IReadOnlySet<NavState> ReachableFrom(Cell start)
    {
        var seen = new HashSet<NavState>();
        var queue = new Queue<NavState>();

        foreach (NavState state in Settle(start.X, start.Y))
        {
            if (seen.Add(state))
            {
                queue.Enqueue(state);
            }
        }

        while (queue.Count > 0)
        {
            NavState state = queue.Dequeue();
            foreach (NavState next in Moves(state))
            {
                if (seen.Add(next))
                {
                    queue.Enqueue(next);
                }
            }
        }

        return seen;
    }

    /// <summary>True if some reachable position overlaps any cell of <paramref name="rect"/>.</summary>
    public static bool Touches(IReadOnlySet<NavState> reachable, CellRect rect) =>
        reachable.Any(s => rect.Contains(s.X, s.Y) || rect.Contains(s.X, s.Y - 1));

    /// <summary>True if the player can stand (or hold a wall) right next to <paramref name="cell"/>, close enough to interact.</summary>
    public static bool CanUse(IReadOnlySet<NavState> reachable, Cell cell) =>
        reachable.Any(s => Math.Abs(s.X - cell.X) <= 1 && s.Y == cell.Y);

    // ---- cell tests ----

    private bool Blocked(int x, int y) => _map.TileAt(x, y) is TileKind.Solid or TileKind.CeilingLeft or TileKind.CeilingRight;

    private bool OnSlope(int x, int y) => AreaMap.IsFloorSlope(_map.TileAt(x, y));

    private bool Hurts(int x, int y) => _map.TileAt(x, y) == TileKind.Lava;

    /// <summary>Every cell of the body (from the feet up) is open and not lava.</summary>
    private bool BodyFree(int x, int y)
    {
        for (int k = 0; k < _reach.BodyHeight; k++)
        {
            if (Blocked(x, y - k) || Hurts(x, y - k))
            {
                return false;
            }
        }

        return true;
    }

    private bool IsFloor(int x, int y) =>
        _map.TileAt(x, y) is TileKind.Solid or TileKind.OneWay or TileKind.SlopeUp or TileKind.SlopeDown;

    private bool CanStand(int x, int y) => BodyFree(x, y) && (IsFloor(x, y + 1) || OnSlope(x, y));

    private bool CanHold(int x, int y) =>
        _reach.CanClimb && BodyFree(x, y)
        && (_map.TileAt(x, y) == TileKind.Climb || _map.TileAt(x, y - 1) == TileKind.Climb);

    // ---- moves ----

    private readonly Dictionary<Cell, NavState[]> _settleCache = new();

    /// <summary>Where a body that is in the air at (x, y) ends up: it falls, and can grab any wall on the way down.</summary>
    private NavState[] Settle(int x, int y)
    {
        var key = new Cell(x, y);
        if (!_settleCache.TryGetValue(key, out NavState[]? result))
        {
            result = Fall(x, y).ToArray();
            _settleCache[key] = result;
        }

        return result;
    }

    private IEnumerable<NavState> Fall(int x, int y)
    {
        if (!BodyFree(x, y))
        {
            yield break;
        }

        for (int yy = y; yy < _map.Height + 1; yy++)
        {
            if (!BodyFree(x, yy))
            {
                yield break; // fell into lava
            }

            if (CanHold(x, yy))
            {
                yield return new NavState(x, yy, true);
            }

            if (CanStand(x, yy))
            {
                yield return new NavState(x, yy, false);
                yield break;
            }
        }
    }

    private IEnumerable<NavState> Moves(NavState s)
    {
        IEnumerable<NavState> moves = s.Climbing ? ClimbMoves(s) : StandMoves(s);
        return moves.Concat(Jumps(s.X, s.Y));
    }

    private IEnumerable<NavState> StandMoves(NavState s)
    {
        foreach (int dir in Directions)
        {
            foreach (NavState next in Settle(s.X + dir, s.Y))
            {
                yield return next;
            }

            // Walking up a slope: the ground ahead is a row higher, so step up on to it.
            if (OnSlope(s.X, s.Y) && !BodyFree(s.X + dir, s.Y))
            {
                foreach (NavState next in Settle(s.X + dir, s.Y - 1))
                {
                    yield return next;
                }
            }
        }

        if (CanHold(s.X, s.Y))
        {
            yield return s with { Climbing = true };
        }
    }

    private IEnumerable<NavState> ClimbMoves(NavState s)
    {
        // Up the wall, or off the top with a small hop, stepping on to a ledge either side.
        if (CanHold(s.X, s.Y - 1))
        {
            yield return new NavState(s.X, s.Y - 1, true);
        }
        else if (BodyFree(s.X, s.Y - 1))
        {
            foreach (int dir in Directions)
            {
                if (BodyFree(s.X + dir, s.Y - 1))
                {
                    foreach (NavState next in Settle(s.X + dir, s.Y - 1))
                    {
                        yield return next;
                    }
                }
            }
        }

        // Down the wall, on to the floor, or let go.
        if (CanHold(s.X, s.Y + 1))
        {
            yield return new NavState(s.X, s.Y + 1, true);
        }

        if (CanStand(s.X, s.Y))
        {
            yield return s with { Climbing = false };
        }
        else
        {
            foreach (NavState next in Settle(s.X, s.Y + 1))
            {
                yield return next;
            }
        }

        // Sideways along the wall, or off it.
        foreach (int dir in Directions)
        {
            if (CanHold(s.X + dir, s.Y))
            {
                yield return new NavState(s.X + dir, s.Y, true);
            }
            else
            {
                foreach (NavState next in Settle(s.X + dir, s.Y))
                {
                    yield return next;
                }
            }
        }
    }

    /// <summary>
    /// Jumps from a floor or a wall: rise straight up, then move sideways at that height and fall. With the dash, the
    /// sideways move can be longer, and an upward dash can rise higher before drifting to one side.
    /// </summary>
    private IEnumerable<NavState> Jumps(int x, int y)
    {
        int rise = RiseLimit(x, y, _reach.JumpRise);
        for (int h = 0; h <= rise; h++)
        {
            int across = _reach.CanDash ? _reach.DashAcross : _reach.JumpAcross;
            foreach (NavState next in Across(x, y - h, across))
            {
                yield return next;
            }
        }

        if (!_reach.CanDash)
        {
            yield break;
        }

        int dashRise = RiseLimit(x, y, _reach.DashRise);
        for (int h = rise + 1; h <= dashRise; h++)
        {
            foreach (NavState next in Settle(x, y - h))
            {
                yield return next;
            }

            foreach (NavState next in Across(x, y - h, _reach.DashRiseDrift))
            {
                yield return next;
            }
        }
    }

    /// <summary>How many cells straight up the body can go from (x, y), up to <paramref name="limit"/>.</summary>
    private int RiseLimit(int x, int y, int limit)
    {
        int h = 0;
        while (h < limit && BodyFree(x, y - h - 1))
        {
            h++;
        }

        return h;
    }

    /// <summary>Moves sideways from (x, y) up to <paramref name="distance"/> cells each way, landing or falling at each step.</summary>
    private IEnumerable<NavState> Across(int x, int y, int distance)
    {
        foreach (int dir in Directions)
        {
            for (int d = 1; d <= distance; d++)
            {
                int xx = x + (dir * d);
                if (!BodyFree(xx, y))
                {
                    break;
                }

                foreach (NavState next in Settle(xx, y))
                {
                    yield return next;
                }
            }
        }
    }

    private static readonly int[] Directions = { -1, 1 };
}
