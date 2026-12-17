namespace Town.Sim.Experiments;

/// <summary>Stage 7.5 dev check on seeds 1-3: inheritance, evolution of memory size and the cost of a big brain, in a
/// hard world (food output x0.8) and an easy one (x1.25). (Not the registered test.)</summary>
public sealed class EvoDev : IExperiment
{
    public string Name => "evo-dev";
    public string Description => "Dev check of inheritance, evolution, brain cost (2-day years, cap 300): every 30 days living, mean log2 slots, births, deaths, inheritances, newcomers, % hungry; hard x0.8 and easy x1.25 food.";
    public int[] DefaultSeeds => [1, 2, 3];
    public int DefaultDays => 120;

    public void Run(ExpArgs a)
    {
        foreach (var (label, f) in new[] { ("hard (x0.8)", 0.8), ("easy (x1.25)", 1.25) })
        {
            Console.WriteLine($"{label}: mean over {a.Seeds.Length} seeds");
            Console.WriteLine("  day  living  log2slots  births  deaths  inherit  newcomers  hungry%");
            int periods = Math.Max(1, a.Days / 30);
            var live = new double[periods]; var lg = new double[periods]; var bi = new double[periods]; var de = new double[periods];
            var inh = new double[periods]; var nw = new double[periods]; var hu = new double[periods];
            var binHunger = new double[13]; var binN = new double[13];
            foreach (int seed in a.Seeds)
            {
                int pb = 0, pd = 0, pi = 0, ps = 0; double hungry = 0, samples = 0;
                Experiments.RunTown(seed, a.Days, c =>
                {
                    c.Sexes = c.Families = c.Births = c.Inheritance = c.Evolution = c.BrainCost = true;
                    c.LifeCycle = true; c.LifeYearDays = 2; c.PeopleCap = 300;
                    c.BreadPerBakerTick *= f; c.ProducePerFarmerTick *= f;
                }, (s, t) =>
                {
                    if (t % 60 == 0)
                        foreach (var n in s.People)
                        {
                            if (!n.Alive) continue;
                            samples++; if (n.Hunger >= s.Cfg.HungryAt) hungry++;
                            int b = (int)Math.Round(Math.Log2(n.Mem.Capacity)); binHunger[b] += n.Hunger; binN[b]++;
                        }
                    int day = t / TownClock.TicksPerDay;
                    if (t % TownClock.TicksPerDay != 0 || day % 30 != 0 || day / 30 > periods) return;
                    int k = day / 30 - 1;
                    var alive = s.People.Where(n => n.Alive).ToList();
                    live[k] += alive.Count; lg[k] += alive.Count == 0 ? 0 : alive.Average(n => Math.Log2(n.Mem.Capacity));
                    bi[k] += s.Births - pb; de[k] += s.Deaths.Count - pd; inh[k] += s.Inheritances - pi; nw[k] += (s.Deaths.Count - pd) - (s.NewcomersSkipped - ps);
                    hu[k] += samples == 0 ? 0 : 100 * hungry / samples;
                    pb = s.Births; pd = s.Deaths.Count; pi = s.Inheritances; ps = s.NewcomersSkipped; hungry = samples = 0;
                });
            }
            double K = a.Seeds.Length;
            for (int k = 0; k < periods; k++)
                Console.WriteLine($"  {30 * (k + 1),3}  {live[k] / K,6:F0}  {lg[k] / K,9:F2}  {bi[k] / K,6:F1}  {de[k] / K,6:F1}  {inh[k] / K,7:F1}  {nw[k] / K,9:F1}  {hu[k] / K,7:F1}");
            Console.Write("  mean hunger (0-100) by slots:");
            for (int b = 3; b <= 11; b++) if (binN[b] > 0) Console.Write($" {1 << b}:{binHunger[b] / binN[b]:F1}");
            Console.WriteLine();
        }
        Console.WriteLine($"BrainCostFactor: 8 slots {1 + 0.1 * Math.Log2(8 / 64.0):F2}, 64 slots 1.00, 1024 slots {1 + 0.1 * Math.Log2(1024 / 64.0):F2}");
    }
}
