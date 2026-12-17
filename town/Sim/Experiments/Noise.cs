namespace Town.Sim.Experiments;

/// <summary>
/// Stage 6.3: how much the results differ between seeds. Default seeds 1-10, 12 days. Name=value settings from the
/// command line apply as in every experiment. Per measure: mean, sample SD, and MDE = 3 × SD × √(2 / seeds).
/// </summary>
public sealed class Noise : IExperiment
{
    public string Name => "noise";
    public string Description => "Stage 6.3: seed-to-seed spread of the town measures (mean, SD, MDE).";
    public int[] DefaultSeeds => [1, 2, 3, 4, 5, 6, 7, 8, 9, 10];
    public int DefaultDays => 12;

    // Each measure: label, unit, and its value for one finished run (ticks = days × 1440).
    static readonly (string Label, string Unit, Func<TownSim, double, double> Value)[] Measures =
    [
        ("town % hungry", "%", (s, ticks) => 100 * s.People.Average(n => n.Stats.HungryTicks / ticks)),
        ("town % starving", "%", (s, ticks) => 100 * s.People.Average(n => n.Stats.StarvingTicks / ticks)),
        ("hungry gap: 20 smallest minus 20 largest memories", "pp",
            (s, ticks) => 100 * (s.People.Take(20).Average(n => n.Stats.HungryTicks / ticks) - s.People.TakeLast(20).Average(n => n.Stats.HungryTicks / ticks))),
        ("injuries per day", "", (s, ticks) => s.Injuries / (ticks / TownClock.TicksPerDay)),
        ("% who know every food shop", "%", (s, ticks) => 100 * s.People.Average(n => s.FoodShops.All(f => n.Mem.KnowsPlace(f)) ? 1.0 : 0.0)),
        ("deaths per run", "", (s, ticks) => s.Deaths.Count),
    ];

    public void Run(ExpArgs a)
    {
        double ticks = (double)a.Days * TownClock.TicksPerDay;
        int k = a.Seeds.Length;
        var table = new double[Measures.Length, k];
        for (int i = 0; i < k; i++)
        {
            int seed = a.Seeds[i];
            var sim = Experiments.RunTown(seed, a.Days);
            var line = new System.Text.StringBuilder($"  seed {seed,2}:");
            for (int m = 0; m < Measures.Length; m++)
            {
                table[m, i] = Measures[m].Value(sim, ticks);
                line.Append($"  {Measures[m].Label.Split(':')[0],-12} {table[m, i]:F2}");
            }
            Console.WriteLine(line.ToString());
        }
        Console.WriteLine();
        Console.WriteLine($"  {"measure",-52} {"mean",9} {"SD",9} {"MDE",9}");
        for (int m = 0; m < Measures.Length; m++)
        {
            double mean = 0;
            for (int i = 0; i < k; i++) mean += table[m, i];
            mean /= k;
            double ss = 0;
            for (int i = 0; i < k; i++) ss += (table[m, i] - mean) * (table[m, i] - mean);
            double sd = k > 1 ? Math.Sqrt(ss / (k - 1)) : double.NaN;
            double mde = 3 * sd * Math.Sqrt(2.0 / k);
            Console.WriteLine($"  {(Measures[m].Label + " " + Measures[m].Unit).Trim(),-52} {mean,9:F2} {sd,9:F2} {mde,9:F2}");
        }
    }
}
