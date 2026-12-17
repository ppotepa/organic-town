namespace Town.Sim.Experiments;

/// <summary>Routes: does remembering the way shorten trips, by memory size? Then close a bridge and watch recovery.</summary>
public sealed class Routes : IExperiment
{
    public string Name => "routes";
    public string Description => "Steps per trip by memory size over days; bridge 0 closed on day 6.";
    public int[] DefaultSeeds => [1];
    public int DefaultDays => 10;

    public void Run(ExpArgs a)
    {
        foreach (int seed in a.Seeds) RunSeed(seed, a.Days);
    }

    static void RunSeed(int seed, int days)
    {
        var sim = new TownSim(new TownConfig { Seed = seed, Mode = BrainMode.Minimal });
        void Report(string label, Func<Npc, (long trips, long steps)> sel)
        {
            var parts = Enumerable.Range(0, 5).Select(g =>
            {
                var grp = sim.People.Skip(g * 20).Take(20).ToList();
                long t = grp.Sum(n => sel(n).trips), st = grp.Sum(n => sel(n).steps);
                return $"{(t == 0 ? 0 : (double)st / t),6:F1}";
            });
            Console.WriteLine($"{label,-28} " + string.Join(" ", parts));
        }
        Console.WriteLine($"-- seed {seed}");
        for (int day = 1; day <= days; day++)
        {
            var snap = sim.People.ToDictionary(n => n.Id, n => (n.Stats.Trips, n.Stats.TripSteps));
            if (day == 6) { sim.SetBridgeClosed(0, true); Console.WriteLine($"-- day 6: bridge 0 closed ({sim.BridgeTiles(0).Length} tiles); {sim.BridgeCount} bridges total"); }
            for (int t = 0; t < TownClock.TicksPerDay; t++) sim.Step();
            Report($"day {day,2} steps/trip by memory", n => (n.Stats.Trips - snap[n.Id].Item1, n.Stats.TripSteps - snap[n.Id].Item2));
        }
        Console.WriteLine("(groups: 8-20, 21-54, 57-144, 151-384, 404-1024 slots)");
        var all = sim.People;
        Console.WriteLine($"route trips {all.Sum(n => n.Stats.RouteTrips)}, wayfinding trips {all.Sum(n => n.Stats.WayfindingTrips)}, wrong turns {all.Sum(n => n.Stats.WrongTurns)}, blocked {all.Sum(n => n.Stats.Blocked)}, routes learned {all.Sum(n => n.Stats.RoutesLearned)}");
        Console.WriteLine("routes in memory by group: " + string.Join(" ", Enumerable.Range(0, 5).Select(g => sim.People.Skip(g * 20).Take(20).Average(n => Enumerable.Range(0, n.Mem.Count).Count(i => n.Mem.Items[i].Kind == MemoKind.Route)).ToString("F1"))));
    }
}
