namespace Town.Sim.Experiments;

/// <summary>Stage 7.1 dev check: sexes and names with Cfg.Sexes; the share of each sex in the smallest and largest memories. (Not the registered test.)</summary>
public sealed class SexDev : IExperiment
{
    public string Name => "sex-dev";
    public string Description => "Sexes with Sexes=true: F/M at start and end, 10 example names, F/M share in the 20 smallest and 20 largest memories.";
    public int[] DefaultSeeds => [1];
    public int DefaultDays => 12;

    public void Run(ExpArgs a)
    {
        foreach (int seed in a.Seeds)
        {
            var sim = Experiments.RunTown(seed, 0, c => c.Sexes = true);
            Console.WriteLine($"seed {seed} start: F {Count(sim, Sex.F)}  M {Count(sim, Sex.M)}");
            int total = a.Days * TownClock.TicksPerDay;
            for (int t = 1; t <= total; t++) sim.Step();
            Console.WriteLine($"seed {seed} end   (day {a.Days}): F {Count(sim, Sex.F)}  M {Count(sim, Sex.M)}");

            var alive = sim.People.Where(p => p.Alive).ToList();
            Console.WriteLine("example names: " + string.Join(", ", alive.Take(10).Select(p => $"{p.Name} ({(p.Sex == Sex.F ? "F" : "M")})")));

            var bySize = alive.OrderBy(p => p.Mem.Capacity).ThenBy(p => p.Id).ToList();
            Console.WriteLine($"20 smallest memories: F share {Share(bySize.Take(20))}");
            Console.WriteLine($"20 largest memories:  F share {Share(bySize.TakeLast(20))}");
        }
    }

    static int Count(TownSim sim, Sex s) => sim.People.Count(p => p.Alive && p.Sex == s);

    static string Share(IEnumerable<Npc> group)
    {
        var g = group.ToList();
        int f = g.Count(p => p.Sex == Sex.F);
        return $"{100.0 * f / g.Count:F0}% ({f} of {g.Count})";
    }
}
