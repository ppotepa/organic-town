namespace Town.Sim.Experiments;

/// <summary>Mechanism check for the P4 failure: what do the smallest memories hold, with and without emotional gain?</summary>
public sealed class P4Memory : IExperiment
{
    public string Name => "p4-memory";
    public string Description => "What the 20 smallest memories hold, with and without emotional memory (scarce food).";
    public int[] DefaultSeeds => [1, 2, 3, 4, 5];
    public int DefaultDays => 10;

    public void Run(ExpArgs a)
    {
        int T = a.Days * 1440;
        foreach (bool emo in new[] { false, true })
        {
            double shops = 0, stock = 0, place = 0, person = 0, route = 0, age = 0, forgets = 0; int n = 0, ages = 0;
            foreach (int seed in a.Seeds)
            {
                var cfg = new TownConfig { Seed = seed, Mode = BrainMode.Minimal, EmotionalMemory = emo };
                cfg.BreadPerBakerTick *= 0.85; cfg.ProducePerFarmerTick *= 0.85;
                var sim = new TownSim(cfg);
                for (int t = 1; t <= T; t++)
                {
                    sim.Step();
                    if (t < 4 * 1440 || t % 120 != 0) continue;
                    foreach (var p in sim.People.Take(20))
                    {
                        n++;
                        shops += (p.Mem.KnowsPlace(sim.Bakery) ? 1 : 0) + (p.Mem.KnowsPlace(sim.Market) ? 1 : 0);
                        for (int i = 0; i < p.Mem.Count; i++)
                        {
                            var m = p.Mem.Items[i];
                            switch (m.Kind) { case MemoKind.Stock: stock++; age += sim.Tick - m.ObservedAt; ages++; break; case MemoKind.Place: place++; break; case MemoKind.Person: person++; break; case MemoKind.Route: route++; break; }
                        }
                    }
                }
                foreach (var p in sim.People.Take(20)) forgets += p.Mem.Forgets;
            }
            Console.WriteLine($"emotional memory {(emo ? "on " : "off")}: smallest 20 hold on average  food shops known {shops / n:F2}/2   stock {stock / n:F1}  place {place / n:F1}  person {person / n:F1}  route {route / n:F1}   stock age {age / ages / 60:F1} h   forgets/NPC {forgets / (20.0 * a.Seeds.Length):F0}");
        }
    }
}
