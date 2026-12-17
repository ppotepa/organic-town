namespace Town.Sim.Experiments;

/// <summary>Stage 10.3 dev check on seeds 1-10 (never the registered seeds), 24 days. Signposts off vs on, on the grid and
/// on the organic town: hunger of the smallest and largest memories, and the share who know both food shops on day 2 and
/// day 24. The parish book with LifeCycle Graves Legends: entries by kind, corrections and story date error, with and
/// without each NPC reading the book every day.</summary>
public sealed class RecordsDev : IExperiment
{
    public string Name => "records-dev";
    public string Description => "Dev check of signposts (off vs on, grid and organic: hunger of small and large memories, both food shops known on day 2 and 24) and the parish book (entries by kind, corrections, story date error, with and without reading); seeds 1-10.";
    public int[] DefaultSeeds => [1, 2, 3, 4, 5, 6, 7, 8, 9, 10];
    public int DefaultDays => 24;

    /// Death records each NPC reads on each day.
    const int ReadWindow = 20;

    public void Run(ExpArgs a)
    {
        SignpostTable(a);
        BookTable(a);
    }

    static void SignpostTable(ExpArgs a)
    {
        int k = a.Seeds.Length;
        int total = a.Days * TownClock.TicksPerDay, day2 = 2 * TownClock.TicksPerDay;
        Console.WriteLine("  Signposts  Organic  %hungry  hungry small20  hungry large20      gap  both food d2  both food d24  signs  reads");
        foreach (bool organic in new[] { false, true })
            foreach (bool on in new[] { false, true })
            {
                double hungry = 0, small = 0, large = 0, d2 = 0, d24 = 0, signs = 0, reads = 0;
                foreach (int seed in a.Seeds)
                {
                    double knowsD2 = 0;
                    var sim = Experiments.RunTown(seed, a.Days, c => { c.Signposts = on; c.Organic = organic; }, (s, t) =>
                    {
                        if (t == day2) knowsD2 = KnowsBothShare(s);   // end of day 2
                    });
                    // Hunger per NPC: share of minutes hungry. The 20 smallest and 20 largest memories (ties by id).
                    var byMemory = sim.People.OrderBy(n => n.Mem.Capacity).ThenBy(n => n.Id).ToList();
                    hungry += 100.0 * byMemory.Average(n => (double)n.Stats.HungryTicks) / total;
                    small += 100.0 * byMemory.Take(20).Average(n => (double)n.Stats.HungryTicks) / total;
                    large += 100.0 * byMemory.TakeLast(20).Average(n => (double)n.Stats.HungryTicks) / total;
                    d2 += knowsD2;
                    d24 += KnowsBothShare(sim);   // end of day 24
                    signs += sim.SignpostsCount;
                    reads += sim.SignpostReads;
                }
                Console.WriteLine($"  {(on ? "on " : "off"),-9}  {(organic ? "yes" : "no"),-7}  {hungry / k,7:F2}  {small / k,15:F2}  {large / k,15:F2}  {(small - large) / k,7:F2}  {d2 / k,11:F1}%  {d24 / k,12:F1}%  {signs / k,5:F1}  {reads / k,5:F0}");
            }
    }

    /// Share of the living who know both food shops, in percent.
    static double KnowsBothShare(TownSim s)
    {
        int live = 0, knows = 0;
        foreach (var n in s.People)
        {
            if (!n.Alive) continue;
            live++;
            if (s.FoodShops.All(b => n.Mem.KnowsPlace(b))) knows++;
        }
        return live == 0 ? 0 : 100.0 * knows / live;
    }

    static void BookTable(ExpArgs a)
    {
        int k = a.Seeds.Length;
        Console.WriteLine("  Parish book (ParishBook, LifeCycle Graves Legends), per run:");
        Console.WriteLine("  Reading  deaths  births  marriages  entries  corrections  | sim: deaths  births  couples  | story date error (mean |believed - true| days)");
        foreach (bool read in new[] { false, true })
        {
            long deaths = 0, births = 0, marriages = 0, entries = 0, corrections = 0, simDeaths = 0, simBirths = 0, simCouples = 0;
            double drift = 0;
            foreach (int seed in a.Seeds)
            {
                var sim = Experiments.RunTown(seed, a.Days, c => { c.ParishBook = true; c.Graves = true; c.Legends = true; }, (s, t) =>
                {
                    if (!read || t % TownClock.TicksPerDay != 0) return;
                    foreach (var n in s.People)
                        if (n.Alive) s.ReadParishBook(n, ReadWindow);
                });
                deaths += sim.Book.Count(r => r.Kind == "Death");
                births += sim.Book.Count(r => r.Kind == "Birth");
                marriages += sim.Book.Count(r => r.Kind == "Marriage");
                entries += sim.BookEntries;
                corrections += sim.BookCorrections;
                simDeaths += sim.Deaths.Count;
                simBirths += sim.Births;
                simCouples += sim.CouplesFormed;
                drift += sim.MeanDriftDays();
            }
            Console.WriteLine($"  {(read ? "on " : "off"),-7}  {(double)deaths / k,6:F2}  {(double)births / k,6:F2}  {(double)marriages / k,9:F2}  {(double)entries / k,7:F2}  {(double)corrections / k,11:F2}  | {(double)simDeaths / k,11:F2}  {(double)simBirths / k,6:F2}  {(double)simCouples / k,7:F2}  | {drift / k,8:F4}");
        }
    }
}
