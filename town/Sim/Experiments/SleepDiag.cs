namespace Town.Sim.Experiments;

/// <summary>Diagnostics after M3 failed (not preregistered): which part of sleep hurts the smallest memories?</summary>
public sealed class SleepDiag : IExperiment
{
    public string Name => "sleep-diag";
    public string Description => "After M3: sleep parts (replay by gain, replay, summary) for the smallest memories, scarce food.";
    public int[] DefaultSeeds => [21, 22, 23, 24, 25, 31, 32, 33, 34, 35];
    public int DefaultDays => 10;

    public void Run(ExpArgs a)
    {
        var rows = new (string, Action<TownConfig>)[]
        {
            ("sleep off", c => c.SleepConsolidation = false),
            ("sleep on (as registered)", c => { }),
            ("replay by clarity only", c => c.SleepReplayByGain = false),
            ("no replay", c => c.SleepReplayBoost = 0),
            ("no summary", c => c.SleepSummarise = false),
            ("summary only", c => { c.SleepReplayBoost = 0; }),
            ("sleep on, emotional memory off", c => c.EmotionalMemory = false),
            ("sleep off, emotional memory off", c => { c.SleepConsolidation = false; c.EmotionalMemory = false; }),
        };
        double ticks = (double)a.Days * TownClock.TicksPerDay;
        foreach (var (label, tw) in rows)
        {
            double small = 0, town = 0, shops = 0, stock = 0, rules = 0; int samples = 0;
            foreach (int seed in a.Seeds)
            {
                var sim = Experiments.RunTown(seed, a.Days, c =>
                {
                    c.EncodingAttention = c.UseConfidence = c.SourceMemory = c.SleepConsolidation = true;
                    c.BreadPerBakerTick *= 0.85; c.ProducePerFarmerTick *= 0.85;
                    tw(c);
                }, (s, t) =>
                {
                    if (t < 4 * 1440 || t % 120 != 0) return;
                    foreach (var p in s.People.Take(20))
                    {
                        samples++;
                        shops += (p.Mem.KnowsPlace(s.Bakery) ? 1 : 0) + (p.Mem.KnowsPlace(s.Market) ? 1 : 0);
                        for (int i = 0; i < p.Mem.Count; i++)
                        {
                            if (p.Mem.Items[i].Kind == MemoKind.Stock) stock++;
                            else if (p.Mem.Items[i].Kind == MemoKind.Rule) rules++;
                        }
                    }
                });
                small += sim.People.Take(20).Average(n => n.Stats.HungryTicks / ticks);
                town += sim.People.Average(n => n.Stats.HungryTicks / ticks);
            }
            int k = a.Seeds.Length;
            Console.WriteLine($"  {label,-34} hungry smallest20 {100 * small / k,5:F2}%  town {100 * town / k,5:F2}%   smallest 20 hold: food shops {shops / samples:F2}/2  stock {stock / samples:F2}  rules {rules / samples:F2}");
        }
    }
}
