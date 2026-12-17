namespace Town.Sim.Experiments;

/// <summary>Development check of the new jobs and materials (stage 8.3) on seeds 1-10 (never the registered seeds).</summary>
public sealed class JobsDev : IExperiment
{
    public string Name => "jobs-dev";
    public string Description => "Dev check of the new jobs on seeds 1-10: jobs at the start, wood, stone, food, hunger gap.";
    public int[] DefaultSeeds => [1, 2, 3, 4, 5, 6, 7, 8, 9, 10];
    public int DefaultDays => 12;

    /// Hungry share of the ticks, in percent, averaged over the given people.
    static double HungryPct(IEnumerable<Npc> ppl, int ticks) => ppl.Average(n => (double)n.Stats.HungryTicks) / ticks * 100;

    static void Row(ExpArgs a, string label, bool on)
    {
        int ticks = a.Days * TownClock.TicksPerDay;
        var kinds = new SortedDictionary<string, double>(StringComparer.Ordinal);
        double wood = 0, stone = 0, woodCut = 0, stoneCut = 0, hungry = 0, bread = 0, produce = 0, gap = 0, first = 0, last = 0, jobless = 0;
        foreach (int seed in a.Seeds)
        {
            // Jobs at the start: a run of no days.
            var start = Experiments.RunTown(seed, 0, c => c.NewJobs = on);
            foreach (var n in start.People.Where(n => n.Alive)) { string kind = n.Job.ToString(); kinds[kind] = kinds.GetValueOrDefault(kind) + 1; }
            jobless += start.JoblessBeforeJobs;

            var sim = Experiments.RunTown(seed, a.Days, c => c.NewJobs = on);
            wood += sim.Wood; stone += sim.Stone; woodCut += sim.WoodCut; stoneCut += sim.StoneCut;
            hungry += HungryPct(sim.People, ticks);
            bread += sim.Stock[sim.Bakery]; produce += sim.Stock[sim.Market];
            first += HungryPct(sim.People.Take(20), ticks);
            last += HungryPct(sim.People.TakeLast(20), ticks);
            gap += HungryPct(sim.People.Take(20), ticks) - HungryPct(sim.People.TakeLast(20), ticks);
        }
        int k = a.Seeds.Length;
        string jobsText = string.Join("  ", kinds.Select(p => $"{p.Key} {p.Value / k:F1}"));
        Console.WriteLine($"  {label,-4} jobs at start (mean per run): {jobsText}" + (on ? $"  | jobless before: {(double)jobless / k:F1}" : ""));
        Console.WriteLine($"  {"",-4} wood {wood / k:F1} (cut {woodCut / k:F1})  stone {stone / k:F1} (cut {stoneCut / k:F1})  " +
                          $"food stock at end: bakery {bread / k:F1} market {produce / k:F1}");
        Console.WriteLine($"  {"",-4} hungry {hungry / k:F2}%  first 20 {first / k:F2}%  last 20 {last / k:F2}%  gap {gap / k:F2} points");
    }

    public void Run(ExpArgs a)
    {
        Row(a, "off", false);
        Row(a, "on", true);
    }
}
