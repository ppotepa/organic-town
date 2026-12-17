namespace Town.Sim.Experiments;

/// <summary>Development check of theft on seeds 1-10 (never the registered seeds).</summary>
public sealed class TheftDev : IExperiment
{
    public string Name => "theft-dev";
    public string Description => "Dev check of theft on seeds 1-10: thefts per day by kind, r with impatience and hunger, steal share.";
    public int[] DefaultSeeds => [1, 2, 3, 4, 5, 6, 7, 8, 9, 10];
    public int DefaultDays => 24;

    static double Corr(List<double> x, List<double> y)
    {
        int n = x.Count; if (n < 2) return 0;
        double mx = x.Average(), my = y.Average(), sxy = 0, sxx = 0, syy = 0;
        for (int i = 0; i < n; i++) { sxy += (x[i] - mx) * (y[i] - my); sxx += (x[i] - mx) * (x[i] - mx); syy += (y[i] - my) * (y[i] - my); }
        return sxx <= 0 || syy <= 0 ? 0 : sxy / Math.Sqrt(sxx * syy);
    }

    static void Row(ExpArgs a, string label, bool theft, bool conscience, bool brain)
    {
        double hungry = 0, pan = 0, shop = 0, pick = 0, steal = 0, decisions = 0;
        var imp = new List<double>(); var th = new List<double>(); var hs = new List<double>();
        foreach (int seed in a.Seeds)
        {
            var sim = Experiments.RunTown(seed, a.Days, c => { c.Theft = theft; c.Conscience = conscience; if (brain) c.Policy = PolicyKind.Brain; });
            double ticks = a.Days * TownClock.TicksPerDay;
            hungry += sim.People.Average(n => n.Stats.HungryTicks / ticks);
            pan += sim.PantryThefts; shop += sim.ShopThefts; pick += sim.Pickpockets;
            foreach (var n in sim.People)
            {
                imp.Add(1 - n.Patience); th.Add(n.Thefts); hs.Add(n.Stats.HungryTicks / ticks);
                if (n.Brain is { } b) { steal += b.Chosen[(int)Option.Steal]; decisions += b.Decisions; }
            }
        }
        int k = a.Seeds.Length; double d = k * a.Days;
        Console.WriteLine($"  {label,-18} thefts/day: pantry {pan / d:F2} shop {shop / d:F2} pocket {pick / d:F2}  hungry {100 * hungry / k:F2}%  r(thefts,1-patience) {Corr(th, imp):F2}  r(thefts,hungry share) {Corr(th, hs):F2}"
            + (brain ? $"  steal share {(decisions > 0 ? 100 * steal / decisions : 0):F2}%" : ""));
    }

    public void Run(ExpArgs a)
    {
        Row(a, "off", false, false, false);
        Row(a, "Theft", true, false, false);
        Row(a, "Theft+Conscience", true, true, false);
        Row(a, "Theft, Brain", true, false, true);
    }
}
