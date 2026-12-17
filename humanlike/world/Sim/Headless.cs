using System.Diagnostics;

namespace HumanLikeWorld.Sim;

/// <summary>Runs the world without a window and prints how each brain size fared.</summary>
public static class Headless
{
    public static void Run(Config cfg, int ticks)
    {
        var sim = new Simulation(cfg);
        var sw = Stopwatch.StartNew();
        double worstMs = 0;
        for (int t = 0; t < ticks; t++)
        {
            long t0 = sw.ElapsedTicks;
            sim.Step();
            worstMs = Math.Max(worstMs, (sw.ElapsedTicks - t0) * 1000.0 / Stopwatch.Frequency);
        }
        double msPerTick = sw.Elapsed.TotalMilliseconds / ticks;
        Console.WriteLine($"{ticks} ticks, {sim.Season + 1} seasons, {msPerTick:F3} ms/tick (worst {worstMs:F2} ms), {cfg.ThinkThreads} think threads");
        Console.WriteLine($"budget at 60 fps: 16.7 ms per frame -> up to {16.7 / msPerTick:F0} ticks per frame\n");
        Print(sim);
    }

    public static void Print(Simulation sim)
    {
        Console.WriteLine("  slots      molecules  deaths/10k  food/1k  poison/1k  tasted-unknown/1k  brain share  memory used  longest life");
        const int groups = 10;
        int per = sim.HumanLikes.Count / groups;
        for (int g = 0; g < groups; g++)
        {
            var grp = sim.HumanLikes.Skip(g * per).Take(per).ToList();
            double ticks = grp.Sum(a => (double)a.Stats.TicksAlive);
            double Rate(Func<HumanLike, double> f, double scale) => grp.Sum(f) / ticks * scale;
            double brainShare = grp.Sum(a => a.Stats.BrainEnergy) / grp.Sum(a => a.Stats.BrainEnergy + a.Stats.TicksAlive * sim.Cfg.BaseMetabolism);
            double used = grp.Average(a => (double)a.Brain.Count / a.Brain.Capacity);
            Console.WriteLine($"  {grp.First().Brain.Capacity,5}-{grp.Last().Brain.Capacity,-5}  {grp.First().Brain.Molecules,3}-{grp.Last().Brain.Molecules,-3}  "
                + $"{Rate(a => a.Stats.Deaths, 1e4),9:F2}  {Rate(a => a.Stats.Food, 1e3),7:F2}  {Rate(a => a.Stats.Poison, 1e3),9:F2}  "
                + $"{Rate(a => a.Stats.Unknown, 1e3),17:F2}  {brainShare,11:P0}  {used,11:P0}  {grp.Max(a => a.Stats.LongestLife),12}");
        }
    }
}

/// <summary>
/// Does the best brain size scale with the world? Same food per tick, more bushes to remember.
/// Prints deaths per 10 000 ticks by brain-size group for 3 worlds × 3 seeds.
/// </summary>
public static class Sweep
{
    public static void Run(int ticks = 30_000)
    {
        Console.WriteLine($"deaths per 10 000 ticks alive, by brain size (slots); {ticks} ticks per run\n");
        var worlds = new[] { (bushes: 150, regrow: 200), (300, 400), (600, 800) };
        string header = null!;
        foreach (var (bushes, regrow) in worlds)
            for (int seed = 1; seed <= 3; seed++)
            {
                var sim = new Simulation(new Config { BushCount = bushes, RegrowTicks = regrow, Seed = seed });
                for (int t = 0; t < ticks; t++) sim.Step();
                var groups = Enumerable.Range(0, 10).Select(g => sim.HumanLikes.Skip(g * 10).Take(10).ToList()).ToList();
                header ??= "  world        seed " + string.Join("", groups.Select(g => $"{g[0].Brain.Capacity + "-" + g[^1].Brain.Capacity,11}"));
                if (bushes == 150 && seed == 1) Console.WriteLine(header);
                var rates = groups.Select(g => g.Sum(a => (double)a.Stats.Deaths) / g.Sum(a => (double)a.Stats.TicksAlive) * 1e4).ToList();
                int best = rates.IndexOf(rates.Min());
                Console.WriteLine($"  {bushes,3} bushes   {seed,3}  " + string.Join("", rates.Select((r, k) => $"{(k == best ? "*" : "") + r.ToString("F2"),11}")));
            }
        Console.WriteLine("\n  * = fewest deaths. Food per tick is the same in every world; only the amount to remember grows.");
    }
}
