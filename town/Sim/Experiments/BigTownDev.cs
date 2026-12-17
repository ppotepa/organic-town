namespace Town.Sim.Experiments;

/// <summary>
/// Stage 13, development runs of the big town (dev seeds): the measures of big-town-check, plus where the hunger is.
/// Usage: exp big-town-dev [--seeds 1-10] [--days 12] [Name=value ...]. For each food shop: its stock at the end and
/// its workers; for each district (the home's own tavern): people, % hungry, steps.
/// </summary>
public sealed class BigTownDev : IExperiment
{
    public string Name => "big-town-dev";
    public string Description => "Stage 13 dev: the big town against the small one, with shops, jobs and hunger by district.";
    public int[] DefaultSeeds => [1, 2, 3, 4, 5, 6, 7, 8, 9, 10];
    public int DefaultDays => 12;

    static int NearestOfKind(TownSim sim, int home, BuildingKind kind)
    {
        var h = sim.Map.Buildings[home];
        int best = -1, bs = int.MaxValue;
        foreach (var b in sim.Map.OfKind(kind)) { int st = sim.Paths.Steps(b.Id, h.DoorX, h.DoorY); if (st < bs) { bs = st; best = b.Id; } }
        return best;
    }

    public void Run(ExpArgs a)
    {
        int n = a.Seeds.Length;
        var small = new BigTownRuns.RunOut[n];
        var big = new BigTownRuns.RunOut[n];
        Parallel.For(0, 2 * n, i =>
        {
            int s = i / 2;
            if (i % 2 == 0) small[s] = BigTownRuns.Simulate(a.Seeds[s], a.Days, false);
            else big[s] = BigTownRuns.Simulate(a.Seeds[s], a.Days, true);
        });
        double ticks = (double)a.Days * TownClock.TicksPerDay;
        Console.WriteLine($"  town % hungry: small {small.Average(o => o.Hungry):F2}, big {big.Average(o => o.Hungry):F2}");
        Console.WriteLine($"  steps per NPC per day: small {small.Average(o => o.StepsPerDay):F0}, big {big.Average(o => o.StepsPerDay):F0}");
        Console.WriteLine($"  memory gap pp: small {small.Average(o => o.Gap):F2}, big {big.Average(o => o.Gap):F2}");
        Console.WriteLine();

        // By memory size (fifths of the first generation's slots): hunger, failed trips, purchases, steps.
        foreach (var (name, runs) in new[] { ("small", small), ("big", big) })
        {
            Console.Write($"  {name,-5} by memory fifth (hungry% / failed trips a day / purchases a day / steps a day):");
            for (int q = 0; q < 5; q++)
            {
                var g = runs.SelectMany(o => { var f = o.Sim.People.Take(o.Sim.Cfg.People).ToList(); int k = f.Count / 5; return f.Skip(q * k).Take(k); }).ToList();
                Console.Write($"  {100 * g.Average(p => p.Stats.HungryTicks / ticks):F1}/{g.Average(p => (double)p.Stats.FailedTrips) / a.Days:F2}/{g.Average(p => (double)p.Stats.Purchases) / a.Days:F2}/{g.Average(p => (double)p.Stats.Steps) / a.Days:F0}");
            }
            Console.WriteLine();
        }
        Console.WriteLine();

        // Hunger and work by district and shop, seed by seed (the big town only).
        for (int s = 0; s < n; s++)
        {
            var sim = big[s].Sim;
            Console.WriteLine($"  seed {a.Seeds[s]}: {sim.Map.Buildings.Count(b => b.Placed && b.Kind == BuildingKind.House)} houses, {sim.People.Count(p => p.Alive)} alive");
            foreach (int t in sim.Taverns)
            {
                var folk = sim.People.Where(p => p.Alive && !p.IsStranger && sim.TavernOf(p) == t).ToList();
                if (folk.Count == 0) continue;
                Console.WriteLine($"    district of {sim.BName(t),-10} {folk.Count,4} people, {100 * folk.Average(p => p.Stats.HungryTicks / ticks),6:F2}% hungry, {folk.Average(p => (double)p.Stats.Steps) / a.Days,6:F0} steps/day");
            }
            foreach (int f in sim.FoodShops)
            {
                int workers = sim.People.Count(p => p.Alive && p.Work == f);
                int farmers = sim.People.Count(p => p.Alive && p.Job == Job.Farmer && sim.MarketForFarmerPublic(p) == f);
                int near = sim.People.Count(p => p.Alive && !p.IsStranger && p.Home >= 0 && NearestOfKind(sim, p.Home, sim.Map.Buildings[f].Kind) == f);
                Console.WriteLine($"    {sim.BName(f),-10} stock now {sim.Stock[f],5:F0}, cap {sim.ShopMax(f),4:F0}, workers {workers,3}, farmers in {farmers,3}, nearest for {near,3} people");
            }
            var byKind = sim.People.Where(p => p.Alive && p.Work >= 0).GroupBy(p => sim.Map.Buildings[p.Work].Kind).OrderBy(g => g.Key);
            Console.WriteLine("    jobs: " + string.Join(", ", byKind.Select(g => $"{g.Key} {g.Count()}")) + $", none {sim.People.Count(p => p.Alive && p.Work < 0)}");
        }
    }
}

/// <summary>Stage 13 dev: milliseconds per tick of the big town on one thread (dev seed), and of the small town for scale.
/// Usage: exp big-town-time [--seeds 1] [--days 3].</summary>
public sealed class BigTownTime : IExperiment
{
    public string Name => "big-town-time";
    public string Description => "Stage 13 dev: ms per tick, big town and small town, one thread.";
    public int[] DefaultSeeds => [1];
    public int DefaultDays => 3;

    public void Run(ExpArgs a)
    {
        foreach (int seed in a.Seeds)
        {
            double big = BigTownRuns.TimePerTick(seed, a.Days);
            var cfg = new TownConfig { Seed = seed, Mode = BrainMode.Minimal };
            BigTownRuns.Small(cfg);
            var sim = new TownSim(cfg);
            int total = a.Days * TownClock.TicksPerDay;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            for (int t = 0; t < total; t++) sim.Step();
            double small = sw.Elapsed.TotalMilliseconds / total;
            Console.WriteLine($"  seed {seed}: big {big:F3} ms/tick, small {small:F3} ms/tick, ratio {big / small:F2}");
        }
    }
}
