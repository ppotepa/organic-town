namespace Town.Sim.Experiments;

/// <summary>
/// Stage 16.6 dev check (seeds 1-5, never the registered ones): a barter world (Preset=Full, Goods, Gatherers, Spoilage,
/// Barter, no coins) day by day, mean over seeds: trades that day, share of them indirect, the leading medium of
/// exchange so far and its share of all trades, hungry and starving residents (per tick). Extra Name=value settings apply.
/// </summary>
public sealed class BarterDev : IExperiment
{
    public string Name => "barter-dev";
    public string Description => "stage 16.6: a world without coins, day by day: trades, indirect share, leading medium, hunger (dev seeds)";
    public int[] DefaultSeeds => [1, 2, 3, 4, 5];
    public int DefaultDays => 24;

    sealed class Day
    {
        public double Hungry, Starving, Ticks, Trades, Indirect;
        public long[] IndirectBy = new long[TownSim.GoodCount];
        public double MediumShare;
    }

    static void Barter(TownConfig c) { Presets.ApplyFull(c); c.Goods = true; c.Gatherers = true; c.Spoilage = true; c.Barter = true; }

    public void Run(ExpArgs a)
    {
        var days = new Day[a.Days];
        for (int d = 0; d < a.Days; d++) days[d] = new Day();
        foreach (int seed in a.Seeds)
        {
            long lastT = 0, lastI = 0;
            Experiments.RunTown(seed, a.Days, Barter, (s, t) =>
            {
                int day = (t - 1) / TownClock.TicksPerDay;
                if (day >= a.Days) return;
                var D = days[day];
                foreach (var n in s.People)
                {
                    if (!n.Alive || n.IsStranger) continue;
                    D.Ticks++;
                    if (n.Hunger >= s.Cfg.HungryAt) D.Hungry++;
                    if (n.Hunger >= s.Cfg.StarvingAt) D.Starving++;
                }
                if (t % TownClock.TicksPerDay != TownClock.TicksPerDay - 1) return;
                D.Trades += s.BarterTrades - lastT; D.Indirect += s.BarterIndirect - lastI;
                lastT = s.BarterTrades; lastI = s.BarterIndirect;
                for (int g = 0; g < TownSim.GoodCount; g++) D.IndirectBy[g] += s.BarterIndirectBy[g];
                D.MediumShare += s.BarterMedium().Share;
            });
            Console.Write($" {seed}");
        }
        Console.WriteLine();
        int k = a.Seeds.Length;
        Console.WriteLine("day | trades | indirect% | leading medium (cum. indirect trades) | medium share of all trades% | hungry% | starving%");
        double hs = 0;
        for (int d = 0; d < a.Days; d++)
        {
            var D = days[d];
            int best = -1;
            for (int g = 0; g < TownSim.GoodCount; g++) if (D.IndirectBy[g] > 0 && (best < 0 || D.IndirectBy[g] > D.IndirectBy[best])) best = g;
            string medium = best < 0 ? "-" : $"{(Good)best} ({D.IndirectBy[best] / (double)k:F0})";
            double hp = 100 * D.Hungry / Math.Max(1, D.Ticks);
            hs += hp;
            Console.WriteLine($"{d + 1,3} | {D.Trades / k,6:F0} | {(D.Trades > 0 ? 100 * D.Indirect / D.Trades : 0),8:F1} | {medium,-30} | {100 * D.MediumShare / k,6:F1} | {hp,6:F2} | {100 * D.Starving / Math.Max(1, D.Ticks),6:F2}");
        }
        Console.WriteLine($"mean hungry%: {hs / a.Days:F2}");
    }
}
