using System.Diagnostics;

namespace Town.Sim.Experiments;

/// <summary>
/// Stage 6.6: a bigger world for the same town. MapScale 1 (128 x 80 tiles) against 2 (256 x 160), same 100 people,
/// same buildings. Default seeds 1-10, 12 days, Minimal brain. Per scale: town % hungry, the hungry gap (20 smallest
/// minus 20 largest), steps per trip, % of people who know every food shop, ms per tick (whole run, map generation
/// included), and the time to build the walking paths.
/// </summary>
public sealed class MapScaleDev : IExperiment
{
    public string Name => "map-scale";
    public string Description => "Stage 6.6: MapScale 1 vs 2 (hungry %, gap, steps per trip, shop knowledge, ms per tick, paths).";
    public int[] DefaultSeeds => [1, 2, 3, 4, 5, 6, 7, 8, 9, 10];
    public int DefaultDays => 12;

    public void Run(ExpArgs a)
    {
        double ticks = (double)a.Days * TownClock.TicksPerDay;
        Console.WriteLine("  scale  map       hungry%   gap pp  steps/trip  know-shops%  ms/tick  paths ms  work min/worker  failed/npc/day");
        foreach (int scale in new[] { 1, 2 })
        {
            double work = 0, failed = 0, hungry = 0, gap = 0, known = 0, paths = 0;
            long trips = 0, tripSteps = 0;
            double runMs = 0;
            string layout = "";
            foreach (int seed in a.Seeds)
            {
                var sw = Stopwatch.StartNew();
                var sim = Experiments.RunTown(seed, a.Days, c => c.MapScale = scale);
                runMs += sw.Elapsed.TotalMilliseconds;

                var ppl = sim.People;
                hungry += 100 * ppl.Average(n => n.Stats.HungryTicks / ticks);
                gap += 100 * (ppl.Take(20).Average(n => n.Stats.HungryTicks / ticks) - ppl.TakeLast(20).Average(n => n.Stats.HungryTicks / ticks));
                known += 100 * ppl.Average(n => sim.FoodShops.All(f => n.Mem.KnowsPlace(f)) ? 1.0 : 0.0);
                var workers = ppl.Where(n => n.Stats.WorkTicks > 0).ToList();
                work += workers.Count == 0 ? 0 : workers.Average(n => (double)n.Stats.WorkTicks);
                failed += ppl.Average(n => n.Stats.FailedTrips / (double)a.Days);
                trips += ppl.Sum(n => n.Stats.Trips);
                tripSteps += ppl.Sum(n => n.Stats.TripSteps);

                // Paths are built in the TownSim constructor and again after a bridge change or a trail update: time a fresh build.
                const int reps = 3;
                var pw = Stopwatch.StartNew();
                for (int r = 0; r < reps; r++) _ = new Paths(sim.Map);
                paths += pw.Elapsed.TotalMilliseconds / reps;

                if (seed == a.Seeds[0])
                {
                    var kinds = sim.Map.Buildings.GroupBy(b => b.Kind).ToDictionary(g => g.Key, g => g.Count());
                    int Count(BuildingKind k) => kinds.GetValueOrDefault(k);
                    layout = $"{sim.Map.Width}x{sim.Map.Height}: {Count(BuildingKind.House)} houses, {Count(BuildingKind.Farm)} farms, " +
                             $"{Count(BuildingKind.Workshop)} workshops, {Count(BuildingKind.Bakery)} bakery, {Count(BuildingKind.Market)} market, {Count(BuildingKind.Tavern)} tavern";
                }
            }
            int nSeeds = a.Seeds.Length;
            double msTick = runMs / (nSeeds * ticks);
            Console.WriteLine($"  {scale,5}  {(scale == 1 ? "128x80" : "256x160"),-8}  {hungry / nSeeds,7:F2}  {gap / nSeeds,7:F2}  {(trips == 0 ? 0 : (double)tripSteps / trips),10:F1}  " +
                              $"{known / nSeeds,11:F1}  {msTick,7:F4}  {paths / nSeeds,8:F2}  {work / nSeeds,15:F0}  {failed / nSeeds,14:F2}");
            Console.WriteLine($"         {layout}");
        }
        Console.WriteLine($"  (means over seeds {string.Join(",", a.Seeds)}; steps/trip = all trips pooled; ms/tick includes map generation and setup)");
    }
}
