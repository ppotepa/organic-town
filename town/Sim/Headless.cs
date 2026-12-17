using System.Diagnostics;

namespace Town.Sim;

/// <summary>Runs the town without a window and prints how memory size and brain mode matter.</summary>
public static class Headless
{
    public static void Run(int days, int seed)
    {
        foreach (var mode in new[] { BrainMode.Chemical, BrainMode.Minimal })
        {
            var sim = new TownSim(new TownConfig { Seed = seed, Mode = mode });
            var sw = Stopwatch.StartNew();
            for (int t = 0; t < days * TownClock.TicksPerDay; t++) sim.Step();
            Console.WriteLine($"\n=== {mode} brain, seed {seed}, {days} days, {sw.Elapsed.TotalMilliseconds / (days * TownClock.TicksPerDay):F3} ms/tick ===");
            Print(sim, days);
        }
    }

    public static void Print(TownSim sim, int days)
    {
        Console.WriteLine("  slots      starving  hungry  failed trips/day  meals/day  gossip heard/day  places known  memory used");
        var alive = sim.People.Where(n => n.Alive).ToList();
        int groups = 5, per = alive.Count / groups;
        double ticks = (double)days * TownClock.TicksPerDay;
        for (int g = 0; g < groups; g++)
        {
            var grp = alive.Skip(g * per).Take(per).ToList();
            double Avg(Func<Npc, double> f) => grp.Average(f);
            Console.WriteLine($"  {grp[0].Mem.Capacity,4}-{grp[^1].Mem.Capacity,-5}  {Avg(n => n.Stats.StarvingTicks / ticks),8:P1}  {Avg(n => n.Stats.HungryTicks / ticks),6:P0}"
                + $"  {Avg(n => n.Stats.FailedTrips / (double)days),16:F2}  {Avg(n => n.Stats.Meals / (double)days),9:F2}  {Avg(n => n.Stats.GossipHeard / (double)days),16:F2}"
                + $"  {Avg(n => Enumerable.Range(0, sim.Map.Buildings.Count).Count(b => n.Mem.KnowsPlace(b))),12:F1}  {Avg(n => (double)n.Mem.Count / n.Mem.Capacity),11:P0}");
        }
        int knowBoth = alive.Count(n => sim.FoodShops.All(b => n.Mem.KnowsPlace(b)));
        Console.WriteLine($"  know both food shops: {knowBoth}/{alive.Count}   stock now: bakery {sim.Stock[sim.Bakery]:F0}, market {sim.Stock[sim.Market]:F0}");
        if (sim.Cfg.Illness)
        {
            var parts = new List<string>();
            for (int g = 0; g < groups; g++)
            {
                var grp = alive.Skip(g * per).Take(per).ToList();
                parts.Add($"{grp[0].Mem.Capacity}-{grp[^1].Mem.Capacity}: {grp.Average(n => (double)n.Stats.Illnesses):F2} falls, {grp.Average(n => n.Stats.SickTicks / ticks):P1} sick");
            }
            Console.WriteLine("  illness per NPC over the run (falls, time sick) by slots: " + string.Join(" | ", parts));
        }
    }
}
