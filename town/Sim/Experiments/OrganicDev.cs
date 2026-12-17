using System.Diagnostics;

namespace Town.Sim.Experiments;

/// <summary>
/// Stage 8b, O.1: the organic town against the grid town. Usage: exp organic-dev [--seeds 1-5] [--days 10] [MapScale=2].
/// Part 1 (map only, no simulation): road tiles, bridge tiles, generation ms, and the mean Paths.Cost from the houses to
/// the Bakery and to the Market, per seed, for both generators. Part 2 (simulation): town hunger (% of the time hungry,
/// living NPCs) per seed, grid against organic, both with the default settings otherwise.
/// </summary>
public sealed class OrganicDev : IExperiment
{
    public string Name => "organic-dev";
    public string Description => "Stage 8b O.1: organic vs grid town (roads, bridges, ms, house-to-shop path costs, hunger).";
    public int[] DefaultSeeds => [1, 2, 3, 4, 5];
    public int DefaultDays => 10;

    static (Map Map, double Ms) Generate(int w, int h, int seed, bool organic)
    {
        var sw = Stopwatch.StartNew();
        var m = Map.Generate(w, h, seed, null, organic, 0);
        sw.Stop();
        return (m, sw.Elapsed.TotalMilliseconds);
    }

    static (int Roads, int Bridges) Tiles(Map m)
    {
        int roads = 0, bridges = 0;
        for (int y = 0; y < m.Height; y++)
            for (int x = 0; x < m.Width; x++)
            {
                if (m[x, y] == Tile.Road) roads++;
                else if (m[x, y] == Tile.Bridge) bridges++;
            }
        return (roads, bridges);
    }

    /// Mean path cost from every house door to the Bakery and to the Market (houses with no path are counted apart).
    static (double Bakery, double Market, int Unreachable) PathCosts(Map m)
    {
        var paths = new Paths(m);
        int bakery = m.OfKind(BuildingKind.Bakery).First().Id, market = m.OfKind(BuildingKind.Market).First().Id;
        double sb = 0, sm = 0;
        int nb = 0, nm = 0, unreachable = 0;
        foreach (var h in m.OfKind(BuildingKind.House))
        {
            int cb = paths.Cost(bakery, h.DoorX, h.DoorY), cm = paths.Cost(market, h.DoorX, h.DoorY);
            if (cb == int.MaxValue) unreachable++; else { sb += cb; nb++; }
            if (cm == int.MaxValue) unreachable++; else { sm += cm; nm++; }
        }
        return (nb == 0 ? double.NaN : sb / nb, nm == 0 ? double.NaN : sm / nm, unreachable);
    }

    static double Hunger(int seed, int days, bool organic)
    {
        var sim = Experiments.RunTown(seed, days, c => c.Organic = organic);
        double ticks = (double)days * TownClock.TicksPerDay;
        var alive = sim.People.Where(p => p.Alive).ToList();
        return 100 * alive.Average(p => p.Stats.HungryTicks / ticks);
    }

    public void Run(ExpArgs a)
    {
        int scale = 1;
        foreach (var s in Experiments.Settings)
            if (s.StartsWith("MapScale=", StringComparison.Ordinal)) scale = int.Parse(s["MapScale=".Length..]);
        int w = 128 * scale, h = 80 * scale;

        // warm-up: JIT the generators before anything is timed
        Generate(w, h, 1, false);
        Generate(w, h, 1, true);

        Console.WriteLine($"  Part 1: map only, {w} x {h} tiles (MapScale {scale}). Path cost = Paths.Cost, mean over the houses.");
        Console.WriteLine($"  {"seed",-5} {"gen",-8} {"roads",6} {"bridges",8} {"ms",8} {"->Bakery",9} {"->Market",9} {"unreach",8}");
        var sums = new double[2 * 6];   // per generator: roads, bridges, ms, bakery, market, unreachable
        foreach (int seed in a.Seeds)
        {
            foreach (bool organic in new[] { false, true })
            {
                var (m, ms) = Generate(w, h, seed, organic);
                var (roads, bridges) = Tiles(m);
                var (bk, mk, unreach) = PathCosts(m);
                string label = organic ? "organic" : "grid";
                Console.WriteLine($"  {seed,-5} {label,-8} {roads,6} {bridges,8} {ms,8:F1} {bk,9:F2} {mk,9:F2} {unreach,8}");
                int o = organic ? 6 : 0;
                sums[o] += roads; sums[o + 1] += bridges; sums[o + 2] += ms; sums[o + 3] += bk; sums[o + 4] += mk; sums[o + 5] += unreach;
            }
        }
        double n = Math.Max(1, a.Seeds.Length);
        foreach (bool organic in new[] { false, true })
        {
            int o = organic ? 6 : 0;
            Console.WriteLine($"  mean {(organic ? "organic" : "grid"),-6} roads {sums[o] / n,6:F0}  bridges {sums[o + 1] / n,5:F1}  ms {sums[o + 2] / n,7:F1}  ->Bakery {sums[o + 3] / n,6:F2}  ->Market {sums[o + 4] / n,6:F2}  unreachable {sums[o + 5] / n,5:F1}");
        }

        // Part 2: hunger in the simulation, per seed.
        Console.WriteLine();
        Console.WriteLine($"  Part 2: town hungry % over {a.Days} days (living NPCs, Minimal brain, defaults otherwise)");
        Console.WriteLine($"  {"seed",-5} {"grid",8} {"organic",10} {"diff",8}");
        double sg = 0, so = 0;
        foreach (int seed in a.Seeds)
        {
            double hg = Hunger(seed, a.Days, false), ho = Hunger(seed, a.Days, true);
            sg += hg; so += ho;
            Console.WriteLine($"  {seed,-5} {hg,8:F2} {ho,10:F2} {ho - hg,+8:F2}");
        }
        Console.WriteLine($"  {"mean",-5} {sg / n,8:F2} {so / n,10:F2} {(so - sg) / n,+8:F2}");
    }
}
