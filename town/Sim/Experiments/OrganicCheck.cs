namespace Town.Sim.Experiments;

/// <summary>
/// Stage 8b, the registered test of the organic town: predictions O1-O4 of PREDICTIONS.md, section "Predictions for the
/// organic town (stage 8b)". Usage: exp organic-check [--seeds 151-160] [--days 24] [Name=value ...] [--mde-days 24].
/// --mde-days is a hidden option for smoke runs only: it sets the length of the trip-time MDE run on dev seeds 1-10.
/// Conditions per seed: A grid; B Organic; C Organic SlowGrass; D Organic SlowGrass RoadBuilding; E the organic town
/// (Organic SlowGrass RoadBuilding RoadDecay Growth). Diagnostics (not preregistered): G = SlowGrass on the grid, and the
/// houses' path steps to the Bakery on day 1 for A and B.
/// Windows at 24 days, as registered: trips on days 13-24; route shares on days 1-6 and 19-24. For shorter runs the
/// windows move with the run length (trips from Days/2+1, late route days from Days-5).
/// Town hunger is EconomyCheck's measure: per person, the share of living ticks hungry, averaged over people, x100.
/// </summary>
public sealed class OrganicCheck : IExperiment
{
    public string Name => "organic-check";
    public string Description => "Stage 8b predictions O1-O4 of the organic town: hunger, trip time, stale roads, stale routes.";
    public int[] DefaultSeeds => [151, 152, 153, 154, 155, 156, 157, 158, 159, 160];
    public int DefaultDays => 24;

    static readonly int[] DevSeeds = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10];
    const int MdeDays = 24;

    /// The conditions, in the order of their enum values (the result table is indexed by them).
    enum Cond { A, B, C, D, E, G }
    const int CondCount = 6;

    /// What one run counts.
    sealed class Outcome
    {
        public double Hungry;                                   // town % hungry (EconomyCheck's measure)
        public double TripMinutes;                              // mean minutes per clean trip in the trip window; NaN if none
        public int Paved, Faded, StartOutside, StartGone, Lots;
        public long EarlySteps, EarlySlow, LateSteps, LateSlow; // remembered-route steps, and those on grass or field
        public double StepsToBakery = double.NaN;               // day 1 (A and B only): mean path steps, houses to Bakery
        public int Unreachable;                                 // day 1: houses with no path to the Bakery
    }

    static void Apply(TownConfig c, Cond k)
    {
        if (k is Cond.B or Cond.C or Cond.D or Cond.E) c.Organic = true;
        if (k is Cond.C or Cond.D or Cond.E or Cond.G) c.SlowGrass = true;
        if (k is Cond.D or Cond.E) c.RoadBuilding = true;
        if (k == Cond.E) c.RoadDecay = c.Growth = true;
    }

    /// The windows, in days (1-based, inclusive): trips from TripFrom to TripTo; early route days 1 to EarlyTo; late route
    /// days LateFrom to the last day. At 24 days: 13-24, 1-6 and 19-24.
    static (int TripFrom, int TripTo, int EarlyTo, int LateFrom) Windows(int days) =>
        (days / 2 + 1, days, Math.Min(6, days), Math.Max(1, days - 5));

    static (long Steps, long Slow) RouteCounts(TownSim s, int from, int to)
    {
        long steps = 0, slow = 0;
        for (int d = from - 1; d < to && d < s.DayRouteSteps.Count; d++)
        {
            steps += s.DayRouteSteps[d];
            if (d < s.DayRouteSlowSteps.Count) slow += s.DayRouteSlowSteps[d];
        }
        return (steps, slow);
    }

    /// Mean Paths.Steps from the houses' doors to the Bakery, over the houses that can reach it, and the number that cannot.
    static (double Mean, int Unreachable) StepsToBakery(TownSim s)
    {
        var paths = new Paths(s.Map);
        int bakery = s.Map.OfKind(BuildingKind.Bakery).First().Id;
        double sum = 0; int n = 0, unreachable = 0;
        foreach (var h in s.Map.OfKind(BuildingKind.House))
        {
            int k = paths.Steps(bakery, h.DoorX, h.DoorY);
            if (k == int.MaxValue) unreachable++;
            else { sum += k; n++; }
        }
        return (n == 0 ? double.NaN : sum / n, unreachable);
    }

    static Outcome Simulate(int seed, int days, Cond k)
    {
        var r = new Outcome();
        var w = Windows(days);
        bool diagPaths = k is Cond.A or Cond.B;
        var alive = new Dictionary<(int, int), (long Alive, long Hungry)>();
        var sim = Experiments.RunTown(seed, days, c => Apply(c, k), (s, t) =>
        {
            foreach (var p in s.People)
            {
                if (!p.Alive) continue;
                var key = (p.Id, p.Generation);
                alive.TryGetValue(key, out var v);
                alive[key] = (v.Alive + 1, v.Hungry + (p.Hunger >= s.Cfg.HungryAt ? 1 : 0));
            }
            if (diagPaths && t == TownClock.TicksPerDay) (r.StepsToBakery, r.Unreachable) = StepsToBakery(s);
        });
        var per = alive.Values.Where(v => v.Alive > 0).ToList();
        r.Hungry = per.Count == 0 ? 0 : 100 * per.Average(v => (double)v.Hungry / v.Alive);
        r.TripMinutes = sim.MeanTripMinutes(w.TripFrom, w.TripTo);
        r.Paved = sim.RoadsPaved;
        r.Faded = sim.RoadsFaded;
        r.StartOutside = sim.StartRoadsOutsidePlaza;
        r.StartGone = sim.StartRoadsGone();
        r.Lots = sim.Map.Buildings.Count(b => b.Placed && b.Name.StartsWith("Lot ", StringComparison.Ordinal));
        (r.EarlySteps, r.EarlySlow) = RouteCounts(sim, 1, w.EarlyTo);
        (r.LateSteps, r.LateSlow) = RouteCounts(sim, w.LateFrom, days);
        return r;
    }

    static double MeanFinite(IEnumerable<double> xs)
    {
        var f = xs.Where(double.IsFinite).ToList();
        return f.Count == 0 ? double.NaN : f.Average();
    }

    static double SampleSd(IEnumerable<double> xs)
    {
        var f = xs.Where(double.IsFinite).ToArray();
        if (f.Length < 2) return double.NaN;
        double m = f.Average();
        return Math.Sqrt(f.Sum(x => (x - m) * (x - m)) / (f.Length - 1));
    }

    static double Share(long slow, long steps) => steps == 0 ? double.NaN : 100.0 * slow / steps;

    /// A number with an explicit sign ("+0.00" or "-0.81").
    static string Signed(double x, string fmt) => (x < 0 ? "-" : "+") + Math.Abs(x).ToString(fmt);

    public void Run(ExpArgs a)
    {
        int days = a.Days, n = a.Seeds.Length, mdeDays = MdeDays;
        for (int i = 0; i + 1 < a.Rest.Length; i++)
            if (a.Rest[i] == "--mde-days") mdeDays = int.Parse(a.Rest[i + 1]);
        var w = Windows(days);
        var wm = Windows(mdeDays);

        // Trip-time MDE first: condition C on dev seeds 1-10, before the registered seeds are run.
        var dev = new double[DevSeeds.Length];
        Parallel.For(0, DevSeeds.Length, i => dev[i] = Simulate(DevSeeds[i], mdeDays, Cond.C).TripMinutes);
        double devSd = SampleSd(dev);
        double mde = 3 * devSd * Math.Sqrt(2.0 / DevSeeds.Length);
        Console.WriteLine($"  Trip-time MDE from dev seeds 1-10 (not registered): condition Organic SlowGrass, {mdeDays} days, trips on days {wm.TripFrom}-{wm.TripTo}");
        Console.WriteLine($"  minutes per trip by seed: {string.Join(" ", dev.Select(x => x.ToString("F2")))}");
        Console.WriteLine($"  mean {MeanFinite(dev):F2}, sample SD {devSd:F2} over {DevSeeds.Length} seeds -> MDE = 3 x SD x sqrt(2/10) = {mde:F2} minutes");
        Console.WriteLine();

        // The registered runs: every seed under every condition, in parallel. Each run writes only its own slot.
        var res = new Outcome[n, CondCount];
        Parallel.For(0, n * CondCount, i =>
        {
            int s = i / CondCount, c = i % CondCount;
            res[s, c] = Simulate(a.Seeds[s], days, (Cond)c);
        });
        IEnumerable<Outcome> Col(Cond k) => Enumerable.Range(0, n).Select(i => res[i, (int)k]);

        // Per-seed rows.
        Console.WriteLine($"  Registered seeds, {days} days: hungry % per condition; trips on days {w.TripFrom}-{w.TripTo}; E roads and routes (route shares: days 1-{w.EarlyTo} and {w.LateFrom}-{days})");
        Console.WriteLine("  seed |     A      B      C      D      E   G(diag) | trip C  trip D | E paved  faded  gone%  lots | E slow% early  late");
        for (int i = 0; i < n; i++)
        {
            var e = res[i, (int)Cond.E];
            double gone = e.StartOutside == 0 ? double.NaN : 100.0 * e.StartGone / e.StartOutside;
            Console.WriteLine(
                $"  {a.Seeds[i],4} | {res[i, (int)Cond.A].Hungry,6:F2} {res[i, (int)Cond.B].Hungry,6:F2} {res[i, (int)Cond.C].Hungry,6:F2} {res[i, (int)Cond.D].Hungry,6:F2} {e.Hungry,6:F2} {res[i, (int)Cond.G].Hungry,9:F2} | " +
                $"{res[i, (int)Cond.C].TripMinutes,7:F2} {res[i, (int)Cond.D].TripMinutes,7:F2} | {e.Paved,7} {e.Faded,6} {gone,6:F1} {e.Lots,5} | {Share(e.EarlySlow, e.EarlySteps),11:F1} {Share(e.LateSlow, e.LateSteps),6:F1}");
        }
        Console.WriteLine();

        // Means over seeds and pooled values for the verdicts.
        double hA = Col(Cond.A).Average(o => o.Hungry);
        double hB = Col(Cond.B).Average(o => o.Hungry);
        double hD = Col(Cond.D).Average(o => o.Hungry);
        double hE = Col(Cond.E).Average(o => o.Hungry);
        double tC = MeanFinite(Col(Cond.C).Select(o => o.TripMinutes));
        double tD = MeanFinite(Col(Cond.D).Select(o => o.TripMinutes));
        long goneE = Col(Cond.E).Sum(o => (long)o.StartGone), startE = Col(Cond.E).Sum(o => (long)o.StartOutside);
        double goneShare = startE == 0 ? double.NaN : (double)goneE / startE;
        double earlyE = Share(Col(Cond.E).Sum(o => o.EarlySlow), Col(Cond.E).Sum(o => o.EarlySteps)) / 100;
        double lateE = Share(Col(Cond.E).Sum(o => o.LateSlow), Col(Cond.E).Sum(o => o.LateSteps)) / 100;

        // Diagnostics (not preregistered).
        double hG = Col(Cond.G).Average(o => o.Hungry);
        Console.WriteLine($"  (not preregistered) grid + SlowGrass {hG:F2} % vs grid {hA:F2} %: {Signed(hG - hA, "0.00")} pp, the cost of slow grass on the grid");
        Console.WriteLine($"  (not preregistered) mean path steps, house to Bakery, day 1: grid {MeanFinite(Col(Cond.A).Select(o => o.StepsToBakery)):F2} (unreachable {Col(Cond.A).Sum(o => o.Unreachable)}), organic {MeanFinite(Col(Cond.B).Select(o => o.StepsToBakery)):F2} (unreachable {Col(Cond.B).Sum(o => o.Unreachable)})");
        Console.WriteLine();

        // Verdicts.
        double d1 = hB - hA;
        bool o1 = Math.Abs(d1) < 2;
        Console.WriteLine($"  O1 hunger Organic minus grid {Signed(d1, "0.00")} pp (A {hA:F2}, B {hB:F2}, mean over seeds; needs |d| < 2 pp)  -> {(o1 ? "holds" : "fails")}");

        double rel = (tC - tD) / tC;
        double gap = tC - tD;
        bool o2 = rel >= 0.03 && gap >= mde;
        Console.WriteLine($"  O2 trip minutes days {w.TripFrom}-{w.TripTo}: C {tC:F2}, D {tD:F2}, drop {Signed(gap, "0.00")} min = {Signed(100 * rel, "0.0")}% (needs >= 3% and >= MDE {mde:F2})  -> {(o2 ? "holds" : "fails")}");

        double d3 = hE - hD;
        bool o3 = goneShare >= 0.10 && d3 < 1;
        Console.WriteLine($"  O3 start roads gone in E {goneE} of {startE} = {100 * goneShare:F1}% (needs >= 10%); hunger E minus D {Signed(d3, "0.00")} pp (needs < 1)  -> {(o3 ? "holds" : "fails")}");

        double d4 = lateE - earlyE;
        bool o4 = d4 >= 0.05;
        Console.WriteLine($"  O4 route slow share E: days {w.LateFrom}-{days} {100 * lateE:F1}% minus days 1-{w.EarlyTo} {100 * earlyE:F1}% = {Signed(100 * d4, "0.0")} points (needs >= 5)  -> {(o4 ? "holds" : "fails")}");
    }
}
