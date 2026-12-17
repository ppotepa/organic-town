using System.Diagnostics;

namespace Town.Sim.Experiments;

/// <summary>
/// Stage 13.7: the big town map (Cfg.BigTown, Sim/Map.Big.cs). Usage: exp big-map-dev [--seeds 1-10].
/// Per seed: the buildings by kind, the bridges, the share of houses within 25 tiles of their district centre, the
/// generation time, and the mean path steps from a house door to its nearest food shop, against the small organic town.
/// Then one day headless with each town, to check that nothing crashes (jobs are not scaled yet, so odd behaviour is expected).
/// </summary>
public sealed class BigMapDev : IExperiment
{
    public string Name => "big-map-dev";
    public string Description => "Stage 13.7: big three-district map (counts, bridges, house spread, ms, house-to-food steps, 1-day smoke).";
    public int[] DefaultSeeds => [1, 2, 3, 4, 5, 6, 7, 8, 9, 10];
    public int DefaultDays => 1;

    static int Bridges(Map m)
    {
        var seen = new bool[m.Width * m.Height];
        int count = 0;
        for (int y = 0; y < m.Height; y++)
            for (int x = 0; x < m.Width; x++)
            {
                if (m[x, y] != Tile.Bridge || seen[y * m.Width + x]) continue;
                count++;
                var st = new Stack<(int, int)>(); st.Push((x, y)); seen[y * m.Width + x] = true;
                while (st.Count > 0)
                {
                    var (ux, uy) = st.Pop();
                    foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                    {
                        int vx = ux + dx, vy = uy + dy;
                        if (m[vx, vy] == Tile.Bridge && !seen[vy * m.Width + vx]) { seen[vy * m.Width + vx] = true; st.Push((vx, vy)); }
                    }
                }
            }
        return count;
    }

    /// Mean steps from each house door to the nearest food shop (bakery or market).
    static double FoodSteps(Map m)
    {
        var paths = new Paths(m);
        var shops = m.OfKind(BuildingKind.Bakery).Concat(m.OfKind(BuildingKind.Market)).Select(b => b.Id).ToArray();
        double sum = 0; int n = 0;
        foreach (var h in m.OfKind(BuildingKind.House))
        {
            int best = int.MaxValue;
            foreach (int s in shops) best = Math.Min(best, paths.Steps(s, h.DoorX, h.DoorY));
            if (best is > 0 and < 60000) { sum += best; n++; }
        }
        return n == 0 ? double.NaN : sum / n;
    }

    /// Share of houses within 25 tiles of the nearest district centre (a Bakery's door stands for each centre).
    static double Within25(Map m)
    {
        var centres = m.OfKind(BuildingKind.Bakery).ToList();
        int near = 0, total = 0;
        foreach (var h in m.OfKind(BuildingKind.House))
        {
            total++;
            if (centres.Any(c => Math.Sqrt((c.DoorX - h.DoorX) * (c.DoorX - h.DoorX) + (c.DoorY - h.DoorY) * (c.DoorY - h.DoorY)) <= 25)) near++;
        }
        return total == 0 ? 0 : 100.0 * near / total;
    }

    static int Count(Map m, BuildingKind k) => m.OfKind(k).Count();

    public void Run(ExpArgs a)
    {
        // warm-up
        Map.Generate(256, 160, 1, null, false, 0, true);
        Console.WriteLine($"  {"seed",-4} {"houses",6} {"farms",5} {"works",5} {"bak",3} {"mkt",3} {"tav",3} {"brg",3} {"in25%",6} {"ms",7} {"big steps",9} {"org steps",9}");
        double sb = 0, so = 0, sms = 0;
        foreach (int seed in a.Seeds)
        {
            var sw = Stopwatch.StartNew();
            var m = Map.Generate(256, 160, seed, null, false, 0, true);
            sw.Stop();
            var org = Map.Generate(128, 80, seed, null, true, 0);
            double big = FoodSteps(m), small = FoodSteps(org);
            sb += big; so += small; sms += sw.Elapsed.TotalMilliseconds;
            Console.WriteLine($"  {seed,-4} {Count(m, BuildingKind.House),6} {Count(m, BuildingKind.Farm),5} {Count(m, BuildingKind.Workshop),5} {Count(m, BuildingKind.Bakery),3} {Count(m, BuildingKind.Market),3} {Count(m, BuildingKind.Tavern),3} {Bridges(m),3} {Within25(m),6:F1} {sw.Elapsed.TotalMilliseconds,7:F1} {big,9:F1} {small,9:F1}");
        }
        double n = Math.Max(1, a.Seeds.Length);
        Console.WriteLine($"  mean: ms {sms / n:F1}, house-to-food steps big {sb / n:F1} vs organic {so / n:F1}");

        Console.WriteLine();
        Console.WriteLine($"  1-day smoke run (BigTown, 400 people; Organic, default people):");
        foreach (int seed in a.Seeds)
        {
            string r1, r2;
            try { var s = new TownSim(new TownConfig { Seed = seed, BigTown = true, People = 400, Mode = BrainMode.Minimal }); for (int t = 0; t < TownClock.TicksPerDay; t++) s.Step(); r1 = "ok " + s.People.Count(p => p.Alive) + " alive"; }
            catch (Exception e) { r1 = "CRASH " + e.GetType().Name + ": " + e.Message; }
            try { var s = new TownSim(new TownConfig { Seed = seed, Organic = true, Mode = BrainMode.Minimal }); for (int t = 0; t < TownClock.TicksPerDay; t++) s.Step(); r2 = "ok " + s.People.Count(p => p.Alive) + " alive"; }
            catch (Exception e) { r2 = "CRASH " + e.GetType().Name + ": " + e.Message; }
            Console.WriteLine($"  {seed,-4} big: {r1}   organic: {r2}");
        }
    }
}
