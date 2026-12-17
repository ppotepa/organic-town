namespace Town.Sim;

/// <summary>Packet 14.3: read-only indicators for the window, computed on demand from the public state. Nothing here draws
/// from an RNG or writes state, and the step never calls it.</summary>
public readonly record struct Indicators(
    int Residents, int Children, int StrangersHere, int Adults, int Jobless, int Hungry, int Sick,
    int CrimesToday, int Jailed, double Money, double Gini, int BirthsToday, int DeathsToday)
{
    /// <summary>Jobless adults (18-60) as a share of resident adults (18-60), in percent.</summary>
    public double UnemploymentPct => Adults > 0 ? 100.0 * Jobless / Adults : 0;
}

public sealed partial class TownSim
{
    static readonly string[] DistrictNamesBig = { "Old Town", "Riverside", "Fieldside" };

    /// <summary>Centres of the districts (the Markets, the Old Town first); one entry in the small town.</summary>
    public IReadOnlyList<(int X, int Y)> DistrictCentres()
    {
        var l = new List<(int, int)>();
        foreach (var b in Map.OfKind(BuildingKind.Market)) if (b.Placed) l.Add((b.X + b.W / 2, b.Y + b.H / 2));
        if (l.Count == 0) l.Add((Map.CentreX, Map.CentreY));
        return l;
    }

    /// <summary>Index of the nearest district centre to a tile.</summary>
    public int DistrictOfTile(int x, int y)
    {
        var c = DistrictCentres();
        int best = 0; long bd = long.MaxValue;
        for (int i = 0; i < c.Count; i++)
        {
            long dx = x - c[i].X, dy = y - c[i].Y, d = dx * dx + dy * dy;
            if (d < bd) { bd = d; best = i; }
        }
        return best;
    }

    public int DistrictOfBuilding(int b) => b < 0 || b >= Map.Buildings.Count ? 0 : DistrictOfTile(Map.Buildings[b].X, Map.Buildings[b].Y);

    /// <summary>Short district name; "" in the small town (one district).</summary>
    public string DistrictName(int d) => DistrictCentres().Count == 3 ? DistrictNamesBig[Math.Clamp(d, 0, 2)] : DistrictCentres().Count > 1 ? $"D{d + 1}" : "";

    /// <summary>Computes the indicators now (one pass over the people, the incidents and the deaths of today).</summary>
    public Indicators ComputeIndicators()
    {
        int dayStart = Tick / TownClock.TicksPerDay * TownClock.TicksPerDay;
        int res = 0, kids = 0, strangers = 0, adults = 0, jobless = 0, hungry = 0, sick = 0, jailed = 0, births = 0;
        double money = 0;
        var wealth = new List<double>();
        foreach (var n in People)
        {
            if (!n.Alive) continue;
            if (n.IsStranger) { strangers++; continue; }
            res++;
            if (n.BornTick >= 0 && n.Age < 16) kids++;
            if (n.Age < 0 || (n.Age >= 18 && n.Age <= 60)) { adults++; if (n.Job == Job.None) jobless++; }
            if (n.Hunger >= Cfg.HungryAt) hungry++;
            if (n.Sick || n.HState == HealthState.Sick) sick++;
            if (n.JailUntil > Tick) jailed++;
            if (n.BornTick >= dayStart) births++;
            money += n.Money + n.Savings;
            wealth.Add(n.Money + n.Savings - n.Debt);
        }
        int crimes = 0;
        for (int i = Incidents.Count - 1; i >= 0 && Incidents[i].Tick >= dayStart; i--) crimes++;
        int deaths = 0;
        for (int i = Deaths.Count - 1; i >= 0 && Deaths[i].Tick >= dayStart; i--) deaths++;
        return new Indicators(res, kids, strangers, adults, jobless, hungry, sick, crimes, jailed, money, GiniOf(wealth), births, deaths);
    }

    static double GiniOf(List<double> v)
    {
        v.Sort();
        int n = v.Count; double sum = 0, w = 0;
        for (int i = 0; i < n; i++) { sum += v[i]; w += (2 * (i + 1) - n - 1) * v[i]; }
        return sum > 0 ? w / (n * sum) : double.NaN;
    }
}
