namespace Town.Sim.Experiments;

/// <summary>Stage 10.1 dev check on seeds 1-10 (never the registered seeds), 24 days: market day off, on, and on with
/// Calendar. Town hunger, Market purchases on market days and other days, market-day plans, merchant news, and the
/// hunger of the 20 smallest and the 20 largest memories.</summary>
public sealed class CalendarDev : IExperiment
{
    public string Name => "calendar-dev";
    public string Description => "Dev check of market day (seeds 1-10): off, MarketDay, MarketDay+Calendar; % hungry, Market buys per market day vs other days, plans, merchant news, hunger of the 20 smallest and largest memories.";
    public int[] DefaultSeeds => [1, 2, 3, 4, 5, 6, 7, 8, 9, 10];
    public int DefaultDays => 24;

    public void Run(ExpArgs a)
    {
        int k = a.Seeds.Length;
        int marketDays = 0;
        for (int d = 0; d < a.Days; d++) if (TownSim.IsMarketDay(d * TownClock.TicksPerDay)) marketDays++;
        int otherDays = a.Days - marketDays;
        Console.WriteLine($"  market days in {a.Days} days: {marketDays}, other days: {otherDays}");
        Console.WriteLine("  Condition        %hungry  buys/mkt day  buys/other day  plans/run  news/run  hunger 20 smallest  hunger 20 largest  gap (small-large)");
        var conditions = new (string Label, bool MarketDay, bool Calendar)[]
        {
            ("off", false, false), ("MarketDay", true, false), ("MarketDay+Calendar", true, true),
        };
        foreach (var (label, market, calendar) in conditions)
        {
            double hungry = 0, buysMarket = 0, buysOther = 0, plans = 0, news = 0, small = 0, large = 0;
            foreach (int seed in a.Seeds)
            {
                double hs = 0; long samples = 0;
                var sim = Experiments.RunTown(seed, a.Days, c => { c.MarketDay = market; c.Calendar = calendar; }, (s, t) =>
                {
                    if (t % 60 != 0) return;
                    int live = 0, hg = 0;
                    foreach (var n in s.People) if (n.Alive) { live++; if (n.Hunger >= s.Cfg.HungryAt) hg++; }
                    if (live > 0) { hs += 100.0 * hg / live; samples++; }
                });
                hungry += samples == 0 ? 0 : hs / samples;
                buysMarket += marketDays == 0 ? 0 : (double)sim.MarketDayBuys / marketDays;
                buysOther += otherDays == 0 ? 0 : (double)sim.MarketOtherBuys / otherDays;
                plans += sim.MarketDayPlans;
                news += sim.MerchantNews;

                // Hunger of an NPC: the share of its minutes spent hungry, over the whole run.
                var byMemory = sim.People.OrderBy(n => n.Mem.Capacity).ThenBy(n => n.Id).ToList();
                small += Hunger(byMemory.Take(20), a.Days);
                large += Hunger(byMemory.Skip(Math.Max(0, byMemory.Count - 20)), a.Days);
            }
            hungry /= k; buysMarket /= k; buysOther /= k; plans /= k; news /= k; small /= k; large /= k;
            Console.WriteLine($"  {label,-16} {hungry,7:F2}  {buysMarket,12:F2}  {buysOther,14:F2}  {plans,9:F1}  {news,8:F1}  {small,18:F2}  {large,17:F2}  {small - large,17:F2}");
        }
    }

    /// Mean share of minutes hungry (in %) over a group of NPCs, for a run of `days` days.
    static double Hunger(IEnumerable<Npc> group, int days)
    {
        double sum = 0; int count = 0;
        foreach (var n in group) { sum += 100.0 * n.Stats.HungryTicks / (days * TownClock.TicksPerDay); count++; }
        return count == 0 ? 0 : sum / count;
    }
}
