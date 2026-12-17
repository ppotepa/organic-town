namespace Town.Sim;

/// <summary>Stage 8b fields shared by its packets (lead).</summary>
public sealed partial class Npc
{
    /// SlowGrass: the tile (index) whose extra minute has been spent; −1 = none.
    public int SlowPaidTile = -1;
    /// The tick the current trip started (set when a trip starts from a building).
    public int TripStartTick = -1;
}

public sealed partial class TownSim
{
    /// Stage 8b measures, by day (index = day, 0-based), not part of the state: clean trips ended (from a building to
    /// the goal, the goal unchanged) and their minutes; steps taken on a remembered route, and those on grass or field.
    public readonly List<long> DayTrips = new(), DayTripMinutes = new(), DayRouteSteps = new(), DayRouteSlowSteps = new();

    /// SlowGrass: leaving a grass or field tile (not a trail) takes an extra minute. True = stand still this minute.
    /// The minute is paid once per tile (by index), so an interrupted walk or hunt never carries it to the next tile.
    bool SlowStall(Npc n)
    {
        if (!Cfg.SlowGrass) return false;
        int here = n.Y * Map.Width + n.X;
        if (n.SlowPaidTile == here || !(Map[n.X, n.Y] is Tile.Grass or Tile.Field) || Map.IsTrail(n.X, n.Y)) return false;
        n.SlowPaidTile = here;
        return true;
    }

    void DayBin(List<long> list, long add)
    {
        int d = Tick / TownClock.TicksPerDay;
        while (list.Count <= d) list.Add(0);
        list[d] += add;
    }

    /// Mean minutes per clean trip over days [from, to] (1-based, inclusive); NaN if none.
    public double MeanTripMinutes(int from, int to)
    {
        long t = 0, m = 0;
        for (int d = from - 1; d < to && d < DayTrips.Count; d++) { t += DayTrips[d]; m += DayTripMinutes[d]; }
        return t == 0 ? double.NaN : (double)m / t;
    }

    /// Share of remembered-route steps on grass or field over days [from, to] (1-based, inclusive); NaN if none.
    public double RouteSlowShare(int from, int to)
    {
        long s = 0, g = 0;
        for (int d = from - 1; d < to && d < DayRouteSteps.Count; d++) { s += DayRouteSteps[d]; g += d < DayRouteSlowSteps.Count ? DayRouteSlowSteps[d] : 0; }
        return s == 0 ? double.NaN : (double)g / s;
    }
}
