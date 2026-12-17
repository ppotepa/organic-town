namespace Town.Sim.Experiments;

/// <summary>
/// Stage 8.2 diagnosis: why does Construction alone raise town hunger by about 1.7 pp?
/// Usage: exp extras-diag [--seeds 1-10] [--days 24]. Part 1: town hunger per condition (base, Plots, NewJobs,
/// Construction), with paired per-seed differences. Part 2: the map with each set of extras (tiles changed, walkable
/// tiles lost, house-to-shop path costs at generation). Part 3: what the plots do in the sim: strolls redirected to a
/// home, failed buys (sold out, cannot pay, other), plot purchases and the buyers' money, and the hunger of plot owners.
/// </summary>
public sealed class ExtrasDiag : IExperiment
{
    public string Name => "extras-diag";
    public string Description => "Diagnosis: why Construction raises town hunger (map detours, plot buys, failed buys, strolls).";
    public int[] DefaultSeeds => [1, 2, 3, 4, 5, 6, 7, 8, 9, 10];
    public int DefaultDays => 24;

    static readonly (string Label, Action<TownConfig> Set)[] Conditions =
    [
        ("base (all off)", c => { }),
        ("Plots", c => c.Plots = true),
        ("NewJobs", c => c.NewJobs = true),
        ("Construction", c => c.Construction = true),
    ];

    /// The extras each layout adds, in the order ExtrasFor adds them (Yard before plots).
    static List<ExtraBuilding> Layout(string which)
    {
        var list = new List<ExtraBuilding>();
        if (which is "yard" or "construction") list.Add(new ExtraBuilding(BuildingKind.Yard, 9, 6, "Yard", ExtraZone.Mid));
        if (which is "plots" or "construction")
            for (int k = 1; k <= 6; k++) list.Add(new ExtraBuilding(BuildingKind.Plot, 6, 5, "Plot " + k, ExtraZone.Mid));
        return list;
    }

    /// What one run counted.
    sealed class Counts
    {
        public double Hungry, OwnersHungry, OthersHungry, DropSum, AfterSum;
        public long Trips, TripSteps, StrollStarts, StrollHome, SoldOut, CantPay, OtherFail, PlotBuys, Sites, Owners, Purchases;
    }

    static Counts Measure(int seed, int days, Action<TownConfig> set)
    {
        var r = new Counts();
        double ticks = (double)days * TownClock.TicksPerDay;
        double[] lastMoney = [];
        Goal[] lastGoal = [];
        long[] lastFail = [];
        int[] lastOwner = [];
        bool first = true;
        var sim = Experiments.RunTown(seed, days, set, (s, t) =>
        {
            if (first)   // the state after the first tick is the baseline for the counts
            {
                first = false;
                lastMoney = s.People.Select(p => p.Money).ToArray();
                lastGoal = s.People.Select(p => p.Goal).ToArray();
                lastFail = s.People.Select(p => p.Stats.FailedTrips).ToArray();
                lastOwner = s.Owner.ToArray();
                return;
            }
            // A plot that gained an owner this tick: the buyer's money before (last tick) and after.
            for (int i = 0; i < s.Owner.Length; i++)
            {
                if (s.Owner[i] == lastOwner[i] || s.Owner[i] < 0 || s.Map.Buildings[i].Kind != BuildingKind.Plot) continue;
                var buyer = s.People[s.Owner[i]];
                r.DropSum += lastMoney[buyer.Id] - buyer.Money;
                r.AfterSum += buyer.Money;
            }
            foreach (var p in s.People)
            {
                if (!p.Alive) continue;
                // A stroll that starts with the goal building = the home (a plot was drawn and redirected, Plan.cs Stroll).
                if (p.Goal == Goal.Stroll && lastGoal[p.Id] != Goal.Stroll)
                {
                    r.StrollStarts++;
                    if (p.GoalBuilding == p.Home) r.StrollHome++;
                }
                // A failed food buy: how it failed (TownSim.Inside.cs Shop: can = min(want, stock, money / price)).
                if (p.Stats.FailedTrips > lastFail[p.Id])
                {
                    int shop = p.Inside;
                    if (shop >= 0 && s.Stock[shop] < 1) r.SoldOut++;
                    else if (p.Money < s.Cfg.Price) r.CantPay++;
                    else r.OtherFail++;
                }
                lastGoal[p.Id] = p.Goal;
                lastFail[p.Id] = p.Stats.FailedTrips;
                lastMoney[p.Id] = p.Money;
            }
            lastOwner = s.Owner.ToArray();
        });

        r.Hungry = 100 * sim.People.Average(p => p.Stats.HungryTicks / ticks);
        r.PlotBuys = sim.PlotsBought;
        r.Sites = sim.SitesOpened;
        r.Trips = sim.People.Sum(p => p.Stats.Trips);
        r.TripSteps = sim.People.Sum(p => p.Stats.TripSteps);
        r.Purchases = sim.People.Sum(p => p.Stats.Purchases);

        var ownerIds = new HashSet<int>();
        for (int i = 0; i < sim.Owner.Length; i++)
            if (sim.Owner[i] >= 0 && sim.Map.Buildings[i].Kind == BuildingKind.Plot) ownerIds.Add(sim.Owner[i]);
        r.Owners = ownerIds.Count;
        var owners = sim.People.Where(p => ownerIds.Contains(p.Id)).ToList();
        var others = sim.People.Where(p => !ownerIds.Contains(p.Id)).ToList();
        r.OwnersHungry = owners.Count == 0 ? double.NaN : 100 * owners.Average(p => p.Stats.HungryTicks / ticks);
        r.OthersHungry = others.Count == 0 ? double.NaN : 100 * others.Average(p => p.Stats.HungryTicks / ticks);
        return r;
    }

    static (double Mean, double Se) MeanSe(IEnumerable<double> xs)
    {
        var a = xs.ToArray();
        double m = a.Average();
        double v = a.Length < 2 ? 0 : a.Sum(x => (x - m) * (x - m)) / (a.Length - 1);
        return (m, Math.Sqrt(v / a.Length));
    }

    public void Run(ExpArgs a)
    {
        // Part 1: hunger and trips per condition.
        var runs = new Dictionary<string, List<Counts>>();
        foreach (var (label, set) in Conditions)
        {
            var list = new List<Counts>();
            foreach (int seed in a.Seeds) list.Add(Measure(seed, a.Days, set));
            runs[label] = list;
        }
        double[] H(string label) => runs[label].Select(r => r.Hungry).ToArray();
        double[] Diff(string x, string y) => H(x).Zip(H(y), (p, q) => p - q).ToArray();

        Console.WriteLine("  Part 1: town % hungry (mean over seeds), paired Δ vs base and Construction vs Plots");
        Console.WriteLine($"  {"condition",-16} {"% hungry",9} {"Δ vs base",16} {"steps/trip",11} {"strolls",8} {"to home",8} {"sold out",9} {"can't pay",10} {"other",6} {"plot buys",10} {"sites",6}");
        foreach (var (label, _) in Conditions)
        {
            var rs = runs[label];
            var (hm, _) = MeanSe(H(label));
            var (dm, ds) = MeanSe(Diff(label, "base (all off)"));
            double steps = rs.Sum(r => (double)r.TripSteps) / Math.Max(1, rs.Sum(r => r.Trips));
            Console.WriteLine($"  {label,-16} {hm,9:F2} {dm,+7:F2} ± {ds,5:F2} {steps,11:F2} {rs.Sum(r => r.StrollStarts) / (double)rs.Count,8:F0} {rs.Sum(r => r.StrollHome) / (double)rs.Count,8:F1} {rs.Sum(r => r.SoldOut) / (double)rs.Count,9:F1} {rs.Sum(r => r.CantPay) / (double)rs.Count,10:F1} {rs.Sum(r => r.OtherFail) / (double)rs.Count,6:F1} {rs.Sum(r => r.PlotBuys) / (double)rs.Count,10:F1} {rs.Sum(r => r.Sites) / (double)rs.Count,6:F1}");
        }
        foreach (var (label, _) in Conditions)
        {
            var rs = runs[label];
            double fails = rs.Sum(r => (double)(r.SoldOut + r.CantPay + r.OtherFail));
            double bought = rs.Sum(r => (double)r.Purchases);
            Console.WriteLine($"  {label,-16} failed food buys {fails / rs.Count,7:F0} per run = {100 * fails / Math.Max(1, fails + bought):F1}% of attempts; sold out share {100 * rs.Sum(r => (double)r.SoldOut) / Math.Max(1, fails):F0}%");
        }
        var (cpm, cps) = MeanSe(Diff("Construction", "Plots"));
        var (cjm, cjs) = MeanSe(Diff("Construction", "NewJobs"));
        Console.WriteLine($"  Construction - Plots: {cpm:+0.00;-0.00} ± {cps:F2} pp (paired over {a.Seeds.Length} seeds)");
        Console.WriteLine($"  Construction - NewJobs: {cjm:+0.00;-0.00} ± {cjs:F2} pp");
        Console.WriteLine($"  per seed, Construction - base: {string.Join(" ", Diff("Construction", "base (all off)").Select(x => x.ToString("+0.0;-0.0")))}");
        Console.WriteLine($"  per seed, Plots - base:        {string.Join(" ", Diff("Plots", "base (all off)").Select(x => x.ToString("+0.0;-0.0")))}");

        // Part 2: the map with each set of extras, at generation (no simulation).
        Console.WriteLine();
        Console.WriteLine("  Part 2: map at generation vs base map (per seed means; costs are Paths.Cost, houses to the shop door)");
        Console.WriteLine($"  {"extras",-14} {"tiles changed",14} {"walkable lost",14} {"road/bridge lost",17} {"house->Bakery",20} {"house->Market",20} {"houses longer",14}");
        foreach (var lay in new[] { "yard", "plots", "construction" })
        {
            var acc = new double[8];   // changed, walkable lost, road lost, bakery base, bakery now, market base, market now, houses longer
            int nSeeds = 0;
            foreach (int seed in a.Seeds)
            {
                var baseMap = Map.Generate(128, 80, seed, null);
                var basePaths = new Paths(baseMap);
                var m = Map.Generate(128, 80, seed, Layout(lay));
                var p = new Paths(m);
                int bakery = baseMap.OfKind(BuildingKind.Bakery).First().Id;
                int market = baseMap.OfKind(BuildingKind.Market).First().Id;
                var houses = baseMap.Buildings.Where(b => b.Kind == BuildingKind.House).ToList();
                for (int y = 0; y < baseMap.Height; y++)
                    for (int x = 0; x < baseMap.Width; x++)
                    {
                        var t0 = baseMap[x, y]; var t1 = m[x, y];
                        if (t0 == t1) continue;
                        acc[0]++;
                        if (baseMap.Walkable(x, y) && !m.Walkable(x, y)) acc[1]++;
                        if (t0 is Tile.Road or Tile.Bridge) acc[2]++;
                    }
                int longer = 0;
                double sb0 = 0, sb1 = 0, sm0 = 0, sm1 = 0;   // this seed's sums over the houses
                foreach (var h in houses)
                {
                    int b0 = basePaths.Cost(bakery, h.DoorX, h.DoorY), b1 = p.Cost(bakery, h.DoorX, h.DoorY);
                    int m0 = basePaths.Cost(market, h.DoorX, h.DoorY), m1 = p.Cost(market, h.DoorX, h.DoorY);
                    if (b0 != int.MaxValue && b1 != int.MaxValue) { sb0 += b0; sb1 += b1; }
                    if (m0 != int.MaxValue && m1 != int.MaxValue) { sm0 += m0; sm1 += m1; }
                    if ((b1 > b0 && b0 != int.MaxValue) || (m1 > m0 && m0 != int.MaxValue)) longer++;
                }
                double nh = Math.Max(1, houses.Count);
                acc[3] += sb0 / nh; acc[4] += sb1 / nh; acc[5] += sm0 / nh; acc[6] += sm1 / nh;
                acc[7] += longer;
                nSeeds++;
            }
            double n = Math.Max(1, nSeeds);
            Console.WriteLine($"  {lay,-14} {acc[0] / n,14:F0} {acc[1] / n,14:F1} {acc[2] / n,17:F1} {acc[3] / n,9:F2} -> {acc[4] / n,-7:F2} {acc[5] / n,9:F2} -> {acc[6] / n,-7:F2} {acc[7] / n,14:F1}");
        }

        // Part 3: what the plots do in the sim (Construction runs only have buys).
        Console.WriteLine();
        Console.WriteLine("  Part 3: Construction, per run: plot buys, buyer money before -> after, hunger of plot owners vs others");
        var cons = runs["Construction"];
        long buys = cons.Sum(r => r.PlotBuys);
        double drop = cons.Sum(r => r.DropSum), after = cons.Sum(r => r.AfterSum);
        Console.WriteLine($"  plot buys {buys} over {cons.Count} runs (owners {cons.Sum(r => r.Owners)}), money before {(buys == 0 ? 0 : (drop + after) / buys):F1} -> after {(buys == 0 ? 0 : after / buys):F1} coins");
        var ownH = cons.Where(r => !double.IsNaN(r.OwnersHungry)).Select(r => r.OwnersHungry).ToArray();
        var othH = cons.Select(r => r.OthersHungry).ToArray();
        Console.WriteLine($"  hunger: plot owners {(ownH.Length == 0 ? 0 : ownH.Average()):F2}%  everyone else {othH.Average():F2}%");
        Console.WriteLine($"  strolls to home where a plot was drawn: Construction {cons.Average(r => r.StrollHome):F1} of {cons.Average(r => r.StrollStarts):F0} stroll starts per run; Plots {runs["Plots"].Average(r => r.StrollHome):F1} of {runs["Plots"].Average(r => r.StrollStarts):F0}; base {runs["base (all off)"].Average(r => r.StrollHome):F1} of {runs["base (all off)"].Average(r => r.StrollStarts):F0}");
    }
}
