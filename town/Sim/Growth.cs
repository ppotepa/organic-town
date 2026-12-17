namespace Town.Sim;

/// <summary>
/// Stage 8b, O.3: the town grows (Cfg.Growth). Once a day at most one of the reserved lots (BuildingKind.Lot, made by the
/// generator) goes on the map: a plot, a house or a workshop. Plots and houses stand on a road at the edge of the built
/// area; a workshop stands 16-45 tiles from the centre, and six jobless adults start there as smiths. Nothing is added at
/// runtime: the lots exist from the start, so every array sized by the building count already has room for them.
/// </summary>
public sealed partial class TownSim
{
    /// Placements so far: all, and by kind. PlacedLots holds the ids of the placed lots, in placement order.
    public int LotsPlaced, LotHouses, LotPlots, LotWorkshops;
    public readonly List<int> PlacedLots = new();
    Random? _growthRng;

    const double HousePressure = 3.0;             // mean living residents per house above which a house is built
    const int JoblessForWorkshop = 8, SmithsPerWorkshop = 6, GrownUpAge = 16;
    const int GrowthMargin = 2;                   // road tiles this close to the map border are not used
    const int BuildingCoins = 30;                 // a house or a workshop costs the treasury this much (with Rent or Taxes)

    /// Once a day (Cfg.Growth, from TownSim.Step): place one lot if the town needs one and can pay for it.
    partial void GrowthDay(ref bool placed)
    {
        var rng = _growthRng ??= new Random(Cfg.Seed * 198491317 + 83);
        int lot = FreeLot();
        if (lot < 0) return;                       // every reserved lot is on the map
        _growCentre = null;
        if (Cfg.BigTown) _growCentre = PickGrowthCentre(rng);   // 14.1: grow around one district centre, drawn by population

        // What the town needs today, in this order: plots, housing, a workshop for the jobless.
        BuildingKind? kind = null;
        if ((Cfg.Plots || Cfg.Construction) && FreePlots() < 2) kind = BuildingKind.Plot;
        else if (HousingPressure()) kind = BuildingKind.House;
        else if (Cfg.NewJobs && JoblessGrownUps().Count >= JoblessForWorkshop) kind = BuildingKind.Workshop;   // lead: workshops only with the job economy (NewJobs); the stage 8b model grows plots and houses
        if (kind is null) return;

        int cost = kind == BuildingKind.Plot ? 0 : BuildingCoins;
        if (cost > 0 && (Cfg.Rent || Cfg.Taxes) && Treasury < cost) return;   // not enough coins: no placement today

        Building? b;
        if (kind == BuildingKind.Plot)
            b = PlaceAtEdge(lot, BuildingKind.Plot, 6, 5, "Plot " + NextNumber("Plot "), rng);
        else if (kind == BuildingKind.House)
        {
            int w = 4 + rng.Next(3), h = 4 + rng.Next(2);   // 4-6 by 4-5
            b = PlaceAtEdge(lot, BuildingKind.House, w, h, "House " + NextNumber("House "), rng);
        }
        else
            b = Map.PlaceLot(lot, BuildingKind.Workshop, 8, 6, (x, y) => GrowthDist(x, y) is var d && d >= 16 && d <= 45 && Growable(x, y),
                             rng, "Workshop " + NextNumber("Workshop "));
        if (b is null) return;                     // no room on the roads: the lot stays reserved

        if (cost > 0 && (Cfg.Rent || Cfg.Taxes)) { Treasury -= cost; if (Cfg.ClosedMoney) ToYard(cost); }   // stage 16.1: materials and builders: the Yard's till
        LotsPlaced++;
        PlacedLots.Add(b.Id);
        if (kind == BuildingKind.Plot) LotPlots++;
        else if (kind == BuildingKind.House) LotHouses++;
        else { LotWorkshops++; HireSmiths(b); }
        placed = true;
    }

    /// A road tile at the edge of the built area: distance from the centre from 4 tiles inside to 10 outside the edge
    /// radius; if no room, 8 inside to 20 outside; if still none, any road tile outside the plaza.
    Building? PlaceAtEdge(int lot, BuildingKind kind, int w, int h, string name, Random rng)
    {
        double r = EdgeRadius();
        foreach (var (inner, outer) in new[] { (4.0, 10.0), (8.0, 20.0) })
        {
            var b = Map.PlaceLot(lot, kind, w, h, (x, y) => GrowthDist(x, y) is var d && d >= r - inner && d <= r + outer && Growable(x, y), rng, name);
            if (b != null) return b;
        }
        return Map.PlaceLot(lot, kind, w, h, (x, y) => !Map.InPlaza(x, y), rng, name);
    }

    /// The edge radius R: the 80th percentile (nearest rank) of the distances of the placed houses' doors from the centre.
    /// Zero when there is no house.
    double EdgeRadius()
    {
        var ds = new List<double>();
        var cs = _growCentre is null ? null : GrowthCentres();
        int mine = cs is null ? -1 : cs.IndexOf(_growCentre!.Value);
        foreach (var b in Map.Buildings)
            if (b.Kind == BuildingKind.House && b.Placed && (cs is null || NearestCentre(cs, b.DoorX, b.DoorY) == mine)) ds.Add(GrowthDist(b.DoorX, b.DoorY));
        if (ds.Count == 0) return 0;
        ds.Sort();
        return ds[(int)Math.Ceiling(0.8 * ds.Count) - 1];
    }

    /// A tile a building may use: outside the plaza and inside the map margin.
    bool Growable(int x, int y) =>
        !Map.InPlaza(x, y) && x >= GrowthMargin && y >= GrowthMargin && x < Map.Width - GrowthMargin && y < Map.Height - GrowthMargin;

    double GrowthDist(int x, int y)
    {
        double cx = _growCentre?.X ?? Map.CentreX, cy = _growCentre?.Y ?? Map.CentreY;
        double dx = x - cx, dy = y - cy;
        return Math.Sqrt(dx * dx + dy * dy);
    }

    (double X, double Y)? _growCentre;   // big town: the district centre today's lot grows around; null = the map centre

    /// District centres of the big town: the Old Town (map centre) and every other tavern's door.
    List<(double X, double Y)> GrowthCentres()
    {
        var c = new List<(double X, double Y)> { (Map.CentreX, Map.CentreY) };
        foreach (int t in Taverns) if (t != Tavern) c.Add((Map.Buildings[t].DoorX, Map.Buildings[t].DoorY));
        return c;
    }

    int NearestCentre(List<(double X, double Y)> cs, int x, int y)
    {
        int best = 0; double bd = double.MaxValue;
        for (int i = 0; i < cs.Count; i++)
        {
            double d = (x - cs[i].X) * (x - cs[i].X) + (y - cs[i].Y) * (y - cs[i].Y);
            if (d < bd) { bd = d; best = i; }
        }
        return best;
    }

    /// One centre with probability proportional to the living people whose home is nearest to it (always one draw).
    (double X, double Y)? PickGrowthCentre(Random rng)
    {
        var cs = GrowthCentres();
        double roll = rng.NextDouble();
        if (cs.Count <= 1) return null;
        var w = new int[cs.Count]; int total = 0;
        foreach (var n in People)
        {
            if (!n.Alive || n.Home < 0) continue;
            var h = Map.Buildings[n.Home];
            w[NearestCentre(cs, h.DoorX, h.DoorY)]++; total++;
        }
        if (total == 0) return null;
        double r = roll * total; double acc = 0;
        for (int i = 0; i < cs.Count; i++) { acc += w[i]; if (r < acc) return cs[i]; }
        return cs[^1];
    }

    /// The lowest-id reserved lot, or −1.
    int FreeLot()
    {
        foreach (var b in Map.Buildings) if (b.Kind == BuildingKind.Lot) return b.Id;
        return -1;
    }

    /// Plots that nobody owns and no site is building on.
    int FreePlots()
    {
        int c = 0;
        foreach (var b in Map.Buildings)
            if (b.Kind == BuildingKind.Plot && Owner[b.Id] < 0 && !Sites.Any(s => s.Plot == b.Id)) c++;
        return c;
    }

    /// Housing pressure: the mean living residents per house is above HousePressure, or a living NPC has no house.
    /// (A home is always a building id here, so "no home" means a home that is not a house.)
    bool HousingPressure()
    {
        int houses = 0;
        foreach (var b in Map.Buildings) if (b.Kind == BuildingKind.House) houses++;
        int housed = 0;
        bool homeless = false;
        foreach (var n in People)
        {
            if (!n.Alive) continue;
            if (IsHouse(n.Home)) housed++; else homeless = true;
        }
        return homeless || (houses > 0 && (double)housed / houses > HousePressure);
    }

    bool IsHouse(int b) => (uint)b < (uint)Map.Buildings.Count && Map.Buildings[b].Kind == BuildingKind.House;

    /// Living adults without a job: age 16 or more, or unknown (Age < 0).
    List<Npc> JoblessGrownUps() =>
        People.Where(n => n.Alive && n.Job == Job.None && (n.Age < 0 || n.Age >= GrownUpAge)).ToList();

    /// The first six of those, in id order, start as smiths at the new workshop.
    void HireSmiths(Building workshop)
    {
        int hired = 0;
        foreach (var n in JoblessGrownUps())
        {
            if (hired == SmithsPerWorkshop) break;
            SetJob(n, Job.Smith, workshop.Id);
            n.AddEvent(new NpcEvent(Tick, EventKind.Felt, $"took a job as smith at {workshop.Name}", -1, workshop.Id));
            hired++;
        }
    }

    /// 1 + the highest number after the prefix among the placed buildings' names ("House " gives 41 after House 40).
    int NextNumber(string prefix)
    {
        int max = 0;
        foreach (var b in Map.Buildings)
            if (b.Placed && b.Name.StartsWith(prefix, StringComparison.Ordinal) && int.TryParse(b.Name[prefix.Length..], out int k))
                max = Math.Max(max, k);
        return max + 1;
    }
}
