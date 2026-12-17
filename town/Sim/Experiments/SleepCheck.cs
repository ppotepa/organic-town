namespace Town.Sim.Experiments;

/// <summary>Stage 1.4: does sleep consolidation (replay, prune, summarise into rules) help the smallest memories?</summary>
public sealed class SleepCheck : IExperiment
{
    public string Name => "sleep-check";
    public string Description => "Sleep consolidation off and on, scarce food: hunger, stock/rule/place counts, shops known, forgets (smallest 20).";
    public int[] DefaultSeeds => [21, 22, 23, 24, 25];
    public int DefaultDays => 10;

    public void Run(ExpArgs a)
    {
        double ticks = (double)a.Days * TownClock.TicksPerDay;
        foreach (bool on in new[] { false, true })
        {
            double hungSmall = 0, hungAll = 0, stock = 0, rules = 0, places = 0, shops = 0, forgets = 0, samples = 0;
            double made = 0, merged = 0, pruned = 0;
            foreach (int seed in a.Seeds)
            {
                var sim = Experiments.RunTown(seed, a.Days, c =>
                {
                    c.BreadPerBakerTick *= 0.85; c.ProducePerFarmerTick *= 0.85;
                    c.EncodingAttention = c.UseConfidence = c.SourceMemory = true;
                    c.SleepConsolidation = on;
                }, (s, t) =>
                {
                    if (t % 120 != 0 || t < 4 * TownClock.TicksPerDay) return;
                    foreach (var p in s.People.Take(20))
                    {
                        var m = p.Mem;
                        for (int i = 0; i < m.Count; i++)
                        {
                            if (m.Items[i].Kind == MemoKind.Stock) stock++;
                            else if (m.Items[i].Kind == MemoKind.Rule) rules++;
                            else if (m.Items[i].Kind == MemoKind.Place) places++;
                        }
                        shops += (m.KnowsPlace(s.Bakery) ? 1 : 0) + (m.KnowsPlace(s.Market) ? 1 : 0);
                        samples++;
                    }
                });
                hungAll += sim.People.Average(n => n.Stats.HungryTicks / ticks);
                hungSmall += sim.People.Take(20).Average(n => n.Stats.HungryTicks / ticks);
                forgets += sim.People.Take(20).Average(n => (double)n.Mem.Forgets);
                made += sim.People.Take(20).Average(n => (double)n.Mem.RulesMade);
                merged += sim.People.Take(20).Average(n => (double)n.Mem.Merged);
                pruned += sim.People.Take(20).Average(n => (double)n.Mem.Pruned);
            }
            int k = a.Seeds.Length;
            Console.WriteLine($"{(on ? "sleep on" : "sleep off"),-9} hungry% smallest20 {100 * hungSmall / k,5:F1} town {100 * hungAll / k,5:F1} | held: stock {stock / samples,5:F1} rules {rules / samples,4:F1} places {places / samples,4:F1} shops known {shops / samples,4:F2}/2 | forgets/NPC {forgets / k,6:F1} | rules made {made / k:F1} merged {merged / k:F1} pruned {pruned / k:F1}");
        }
    }
}
