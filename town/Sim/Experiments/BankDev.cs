namespace Town.Sim.Experiments;

/// <summary>Development check of the bank on seeds 1-10 (never the registered seeds).</summary>
public sealed class BankDev : IExperiment
{
    public string Name => "bank-dev";
    public string Description => "Dev check of the bank on seeds 1-10: hunger, savings by patience, counters, Gini of wealth.";
    public int[] DefaultSeeds => [1, 2, 3, 4, 5, 6, 7, 8, 9, 10];
    public int DefaultDays => 12;

    /// Gini coefficient; values below zero are shifted up so that the least wealthy has zero.
    static double Gini(List<double> v)
    {
        double min = v.Min(); if (min < 0) for (int i = 0; i < v.Count; i++) v[i] -= min;
        v.Sort();
        double sum = v.Sum(); if (sum <= 0) return 0;
        double w = 0; for (int i = 0; i < v.Count; i++) w += (i + 1) * v[i];
        return 2 * w / (v.Count * sum) - (v.Count + 1.0) / v.Count;
    }

    static void Row(ExpArgs a, string label, bool bank, bool loans)
    {
        double hungry = 0, gini = 0; var third = new double[3]; var cnt = new int[3];
        long dep = 0, wd = 0, ln = 0, rp = 0, df = 0;
        foreach (int seed in a.Seeds)
        {
            var sim = Experiments.RunTown(seed, a.Days, c => { c.Bank = bank; c.Loans = loans; });
            var ppl = sim.People.Where(n => n.Alive).ToList();
            hungry += sim.People.Average(n => (double)n.Stats.HungryTicks) / (a.Days * TownClock.TicksPerDay);
            var ord = ppl.OrderBy(n => n.Patience).ThenBy(n => n.Id).ToList();
            for (int i = 0; i < ord.Count; i++) { int t = i * 3 / ord.Count; third[t] += ord[i].Savings; cnt[t]++; }
            gini += Gini(ppl.Select(n => n.Money + n.Savings - n.Debt).ToList());
            dep += sim.Deposits; wd += sim.Withdrawals; ln += sim.Loans; rp += sim.Repaid; df += sim.Defaults;
        }
        int k = a.Seeds.Length;
        Console.WriteLine($"  {label,-12} hungry {100 * hungry / k:F2}%  mean savings by patience third: low {third[0] / Math.Max(1, cnt[0]):F1} mid {third[1] / Math.Max(1, cnt[1]):F1} high {third[2] / Math.Max(1, cnt[2]):F1}  Gini {gini / k:F3}");
        Console.WriteLine($"  {"",-12} per run: deposits {(double)dep / k:F0} withdrawals {(double)wd / k:F0} loans {(double)ln / k:F0} repaid {(double)rp / k:F0} defaults {(double)df / k:F0}");
    }

    public void Run(ExpArgs a)
    {
        Row(a, "off", false, false);
        Row(a, "bank", true, false);
        Row(a, "bank+loans", true, true);
    }
}
