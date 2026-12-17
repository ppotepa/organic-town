namespace Town.Sim.Experiments;

/// <summary>Development check of rent, taxes and the treasury on seeds 1-10 (never the registered seeds).</summary>
public sealed class TreasuryDev : IExperiment
{
    public string Name => "treasury-dev";
    public string Description => "Dev check of rent, taxes and the treasury on seeds 1-10: hunger, first vs last 20 people, Gini of money, treasury, counters.";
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

    static void Row(ExpArgs a, string label, bool rent, bool taxes)
    {
        double hungry = 0, hungryFirst = 0, hungryLast = 0, gini = 0, treasury = 0;
        double rentPaid = 0, rentMissed = 0, tax = 0, relief = 0, reliefCount = 0;
        double minutes = a.Days * TownClock.TicksPerDay;
        foreach (int seed in a.Seeds)
        {
            var sim = Experiments.RunTown(seed, a.Days, c => { c.Rent = rent; c.Taxes = taxes; });
            hungry += sim.People.Average(n => n.Stats.HungryTicks / minutes);
            hungryFirst += sim.People.Take(20).Average(n => n.Stats.HungryTicks / minutes);
            hungryLast += sim.People.TakeLast(20).Average(n => n.Stats.HungryTicks / minutes);
            gini += Gini(sim.People.Where(n => n.Alive).Select(n => n.Money).ToList());
            treasury += sim.Treasury;
            rentPaid += sim.RentPaid; rentMissed += sim.RentMissed; tax += sim.TaxCollected;
            relief += sim.ReliefPaid; reliefCount += sim.ReliefCount;
        }
        int k = a.Seeds.Length;
        Console.WriteLine($"  {label,-8} hungry {100 * hungry / k:F2}%  gap (first 20 - last 20) {100 * (hungryFirst - hungryLast) / k:+0.00;-0.00} pts  Gini {gini / k:F3}  treasury {treasury / k:F1}");
        Console.WriteLine($"  {"",-8} per run: rent paid {rentPaid / k:F0} missed {rentMissed / k:F0}  tax {tax / k:F1}  relief {relief / k:F1} in {reliefCount / k:F1} payments");
    }

    public void Run(ExpArgs a)
    {
        Row(a, "off", false, false);
        Row(a, "Rent", true, false);
        Row(a, "Taxes", false, true);
        Row(a, "both", true, true);
    }
}
