namespace Town.Sim.Experiments;

/// <summary>Stage 10.4 dev check: Generalise off against on (Minimal brain): town % hungry, hunger of the 20 smallest and 20 largest
/// memories, category recalls per NPC, categories formed. Then Theft Witnesses Police Court Trust with and without Generalise:
/// prejudice hits and day-end trust in housemates of ever-jailed NPCs against others. Not the registered test.</summary>
public sealed class GeneraliseDev : IExperiment
{
    public string Name => "generalise-dev";
    public string Description => "Stage 10.4: Generalise off/on: hungry %, small/large memory gap, category recalls, prejudice.";
    public int[] DefaultSeeds => [1, 2, 3, 4, 5, 6, 7, 8, 9, 10];
    public int DefaultDays => 24;

    public void Run(ExpArgs a)
    {
        double ticks = (double)a.Days * TownClock.TicksPerDay;
        int k = a.Seeds.Length;
        double[] hungry = new double[2], small = new double[2], large = new double[2], recSmall = new double[2], recLarge = new double[2], formed = new double[2];
        foreach (int seed in a.Seeds)
            foreach (bool on in new[] { false, true })
            {
                int sw = on ? 1 : 0;
                var sim = Experiments.RunTown(seed, a.Days, c => c.Generalise = on);
                var ppl = sim.People.Where(p => p.Alive).ToList();
                hungry[sw] += 100 * ppl.Average(p => p.Stats.HungryTicks / ticks);
                var bySize = ppl.OrderBy(p => p.Mem.Capacity).ThenBy(p => p.Id).ToList();
                var sm = bySize.Take(20).ToList(); var lg = bySize.TakeLast(20).ToList();
                small[sw] += 100 * sm.Average(p => p.Stats.HungryTicks / ticks);
                large[sw] += 100 * lg.Average(p => p.Stats.HungryTicks / ticks);
                recSmall[sw] += sm.Average(p => (double)p.Mem.CategoryRecalls);
                recLarge[sw] += lg.Average(p => (double)p.Mem.CategoryRecalls);
                formed[sw] += sim.CategoriesFormed;
            }
        Console.WriteLine("switch  town % hungry  hungry 20 small  20 large  gap (pp)  cat.recalls/NPC small  large  categories formed/seed");
        foreach (bool on in new[] { false, true })
        {
            int sw = on ? 1 : 0;
            Console.WriteLine($"{(on ? "on" : "off"),-6}  {hungry[sw] / k,13:F2}  {small[sw] / k,15:F2}  {large[sw] / k,8:F2}  {(small[sw] - large[sw]) / k,8:F2}  {recSmall[sw] / k,21:F1}  {recLarge[sw] / k,5:F1}  {formed[sw] / k,22:F0}");
        }

        // Prejudice: needs Incident memos from Witnesses (Sim/Witness.cs, packet 9.3).
        Console.WriteLine("-- Theft Witnesses Police Court Trust --");
        Console.WriteLine("switch  prejudice hits/seed  convictions/seed  trust in housemates of ever-jailed  others  (day " + a.Days + ")");
        foreach (bool on in new[] { false, true })
        {
            double hits = 0, conv = 0, tJ = 0, tO = 0; int nJ = 0, nO = 0;
            foreach (int seed in a.Seeds)
            {
                var jailed = new HashSet<int>();
                var sim = Experiments.RunTown(seed, a.Days, c => { c.Theft = c.Witnesses = c.Police = c.Court = c.Trust = true; c.Generalise = on; },
                    (s, t) => { if (t % 60 == 0) foreach (var p in s.People) if (p.Alive && p.JailUntil >= 0) jailed.Add(p.Id); });
                hits += sim.PrejudiceHits; conv += sim.Convictions;
                var jailHouses = jailed.Select(id => sim.People[id].Home).ToHashSet();
                foreach (var obs in sim.People.Where(p => p.Alive && p.TrustIn != null))
                    foreach (var p in sim.People.Where(q => q.Alive && q.Id != obs.Id))
                    {
                        double t = (obs.TrustIn![p.Id * 2] + obs.TrustIn[p.Id * 2 + 1]) / 2;
                        if (jailHouses.Contains(p.Home) && !jailed.Contains(p.Id)) { tJ += t; nJ++; } else if (!jailed.Contains(p.Id)) { tO += t; nO++; }
                    }
            }
            Console.WriteLine($"{(on ? "on" : "off"),-6}  {hits / k,18:F1}  {conv / k,16:F1}  {(nJ > 0 ? tJ / nJ : double.NaN),34:F4}  {(nO > 0 ? tO / nO : double.NaN),6:F4}");
        }
    }
}
