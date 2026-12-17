namespace Town.Sim;

/// <summary>Packet 13.8: the big town works for 400 people. Jobs are spread over every workplace of a kind, production
/// goes into the worker's own shop. In the small town (one shop of each kind) all of this resolves to the old single shops.</summary>
public sealed partial class TownSim
{
    int[]? _marketOfFarm;   // by farm building id; -1 = not computed yet
    int[]? _markets;        // market ids, cached (MarketOf runs every working tick of every farmer)
    double[]? _shopCap;     // big town: stock cap per food shop, by building id (lead, after 13.8)

    /// <summary>Big town: each food shop's cap is the small town's cap per 100 people, times the people whose nearest shop
    /// of that kind it is. A district shop then serves its district as the one shop serves the small town; a fixed cap left
    /// the Old Town's shops (half the town) empty by evening.</summary>
    void SetBigShopCaps(int[] houses)
    {
        _shopCap = new double[Map.Buildings.Count];
        foreach (var kind in new[] { BuildingKind.Bakery, BuildingKind.Market, BuildingKind.Butcher })
        {
            var list = Map.OfKind(kind).Select(b => b.Id).ToArray();
            if (list.Length == 0) continue;
            var near = new int[Map.Buildings.Count];
            for (int i = 0; i < Cfg.People; i++)
            {
                var h = Map.Buildings[houses[i % houses.Length]];
                int best = list[0], bs = int.MaxValue;
                foreach (int p in list) { int st = Paths.Steps(p, h.DoorX, h.DoorY); if (st < bs) { bs = st; best = p; } }
                near[best]++;
            }
            double baseCap = kind == BuildingKind.Bakery ? Cfg.BakeryMax : kind == BuildingKind.Butcher ? Cfg.MarketMax / 2 : Cfg.MarketMax;   // butchers: 17.3
            foreach (int b in list) _shopCap[b] = Math.Max(baseCap / 4, Math.Round(baseCap * near[b] / 100.0));
        }
    }

    /// <summary>Job kinds for the big town: the small town's counts times People/100.</summary>
    static void AddBigJobs(List<(Job, int)> jobs, int people, bool goods = false, bool orchard = false, bool gatherers = false, int herders = 0, int butchers = 0, int carters = 0)
    {
        int s = Math.Max(1, people / 100);
        void Add(Job j, int n) { for (int k = 0; k < n * s; k++) jobs.Add((j, -1)); }
        if (goods)   // stage 15.4
        {
            Add(Job.Baker, 6); Add(Job.Farmer, 30); if (orchard) Add(Job.Orchardist, 4); if (gatherers) Add(Job.Gatherer, 8);
            Add(Job.Vendor, 4); Add(Job.Smith, 14); Add(Job.Barkeep, 4);
            TakeLivestockJobs(jobs, herders, butchers);
            TakeCarterJobs(jobs, carters);   // 17.4
            return;
        }
        Add(Job.Baker, 6); Add(Job.Farmer, 20); Add(Job.Vendor, 4); Add(Job.Smith, 30); Add(Job.Barkeep, 4);   // the small town's split
        TakeLivestockJobs(jobs, herders, butchers);
    }

    /// <summary>17.3: herders and butchers are taken from the Smith share (the list keeps its length).</summary>
    static void TakeLivestockJobs(List<(Job, int)> jobs, int herders, int butchers)
    {
        for (int k = 0; k < herders + butchers; k++)
        {
            int i = jobs.FindLastIndex(j => j.Item1 == Job.Smith);
            if (i < 0) return;
            jobs[i] = (k < herders ? Job.Herder : Job.Butcher, -1);
        }
    }

    /// <summary>In id order, everyone with a job gets the nearest workplace of their kind (steps from the home door) that has room.</summary>
    int[] AssignBigWorkplaces((Job, int)[] order, int[] houses)
    {
        int[] Of(BuildingKind k) => Map.OfKind(k).Select(b => b.Id).ToArray();
        int[] bakeries = Of(BuildingKind.Bakery), markets = Of(BuildingKind.Market), farms = Of(BuildingKind.Farm),
              workshops = Of(BuildingKind.Workshop),
              orchards = Of(BuildingKind.Orchard), huts = Of(BuildingKind.ForagerHut),
              pastures = Of(BuildingKind.Pasture), butchers = Of(BuildingKind.Butcher);
        var places = new Dictionary<Job, int[]>
        {
            [Job.Baker] = bakeries, [Job.Vendor] = markets, [Job.Barkeep] = Taverns, [Job.Farmer] = farms, [Job.Smith] = workshops,
            [Job.Orchardist] = orchards, [Job.Gatherer] = huts, [Job.Herder] = pastures, [Job.Butcher] = butchers, [Job.Carter] = Of(BuildingKind.Stable),
        };
        CraftPlaces(places);   // 18.7
        var kindCount = new Dictionary<Job, int>();
        foreach (var (j, _) in order) if (j != Job.None) kindCount[j] = kindCount.GetValueOrDefault(j) + 1;
        // Room per workplace follows the people who live nearest to it, so a crowded district gets more workers.
        var near = new Dictionary<Job, int[]>();
        foreach (var (job, list) in places)
        {
            var w = new int[Map.Buildings.Count];
            if (list.Length > 0)
                for (int i = 0; i < order.Length; i++)
                {
                    var h = Map.Buildings[houses[i % houses.Length]];
                    int best = list[0], bs = int.MaxValue;
                    foreach (int p in list) { int st = Paths.Steps(p, h.DoorX, h.DoorY); if (st < bs) { bs = st; best = p; } }
                    w[best]++;
                }
            near[job] = w;
        }
        var used = new int[Map.Buildings.Count];
        var work = new int[order.Length];
        for (int i = 0; i < order.Length; i++)
        {
            var (job, _) = order[i];
            work[i] = -1;
            if (job == Job.None || !places.TryGetValue(job, out var list) || list.Length == 0) continue;
            var h = Map.Buildings[houses[i % houses.Length]];
            int best = -1, bestSteps = int.MaxValue;
            foreach (int w in list)
            {
                int cap = (kindCount[job] * near[job][w] + order.Length - 1) / order.Length;
                if (used[w] >= cap) continue;
                int s = Paths.Steps(w, h.DoorX, h.DoorY);
                if (best < 0 || s < bestSteps) { best = w; bestSteps = s; }
            }
            if (best < 0) best = list[0];
            used[best]++;
            work[i] = best;
        }
        return work;
    }

    /// <summary>The market nearest a farm (cached); in the small town the Market.</summary>
    public int MarketOf(int farm)
    {
        var markets = _markets ??= Map.OfKind(BuildingKind.Market).Select(m => m.Id).ToArray();
        if (markets.Length <= 1) return Market;
        _marketOfFarm ??= Enumerable.Repeat(-1, Map.Buildings.Count).ToArray();
        if ((uint)farm >= (uint)_marketOfFarm.Length) return Market;
        if (_marketOfFarm[farm] >= 0) return _marketOfFarm[farm];
        var f = Map.Buildings[farm];
        int best = Market, bs = int.MaxValue;
        foreach (int m in markets)
        {
            int s = Paths.Steps(m, f.DoorX, f.DoorY);
            if (s < bs) { bs = s; best = m; }
        }
        return _marketOfFarm[farm] = best;
    }

    int[]? _marketOfHome;   // by house id; -1 = not computed yet
    object? _marketOfHomePaths;

    /// <summary>Big town: a farmer delivers to its own district's market (the one nearest its home). Lead, after 13.8: by
    /// the market nearest the farm, the Fieldside market got 45 of 80 farmers for 79 people and the Old Town's 20 for 201.
    /// Farmers live spread like everyone else, so this splits the produce by population.</summary>
    public int MarketForFarmerPublic(Npc n) => MarketForFarmer(n);
    int MarketForFarmer(Npc n)
    {
        var markets = _markets ??= Map.OfKind(BuildingKind.Market).Select(m => m.Id).ToArray();
        if (markets.Length <= 1 || n.Home < 0) return MarketOf(n.Work);
        if (!ReferenceEquals(_marketOfHomePaths, Paths) || _marketOfHome == null)
        {
            _marketOfHome = Enumerable.Repeat(-1, Map.Buildings.Count).ToArray();
            _marketOfHomePaths = Paths;
        }
        if ((uint)n.Home >= (uint)_marketOfHome.Length) return MarketOf(n.Work);
        if (_marketOfHome[n.Home] >= 0) return _marketOfHome[n.Home];
        var h = Map.Buildings[n.Home];
        int best = markets[0], bs = int.MaxValue;
        foreach (int m in markets) { int s = Paths.Steps(m, h.DoorX, h.DoorY); if (s < bs) { bs = s; best = m; } }
        return _marketOfHome[n.Home] = best;
    }

    /// <summary>The market nearest a field tile (deer eating crops): nearest by distance between the tile and market doors.</summary>
    int MarketNearTile(int x, int y)
    {
        int best = Market, bd = int.MaxValue;
        foreach (var m in Map.OfKind(BuildingKind.Market))
        {
            int d = Math.Abs(m.DoorX - x) + Math.Abs(m.DoorY - y);
            if (d < bd) { bd = d; best = m.Id; }
        }
        return best;
    }
}
