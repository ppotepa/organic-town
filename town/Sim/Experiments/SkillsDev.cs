namespace Town.Sim.Experiments;

/// <summary>Development check of skills (stage 8.4) on seeds 1-10 (never the registered seeds): hunger with and without
/// Cfg.Skills, the hunger gap between the first and last 20 people, mean skill over the days, food stock at the end.</summary>
public sealed class SkillsDev : IExperiment
{
    public string Name => "skills-dev";
    public string Description => "Dev check of skills on seeds 1-10: hungry share, hunger gap, mean skill on days 1, 6, 12, food stock.";
    public int[] DefaultSeeds => [1, 2, 3, 4, 5, 6, 7, 8, 9, 10];
    public int DefaultDays => 12;

    /// Hungry share of the ticks, in percent, averaged over the given people.
    static double HungryPct(IEnumerable<Npc> ppl, int ticks) => ppl.Average(n => (double)n.Stats.HungryTicks) / ticks * 100;

    static void Row(ExpArgs a, string label, bool on)
    {
        int ticks = a.Days * TownClock.TicksPerDay;
        int lastDay = a.Days;
        double hungry = 0, gap = 0, bread = 0, produce = 0;
        double skillDay1 = 0, skillDay6 = 0, skillLast = 0;
        foreach (int seed in a.Seeds)
        {
            var sim = Experiments.RunTown(seed, a.Days, c => c.Skills = on, (s, t) =>
            {
                if (t % TownClock.TicksPerDay != 0) return;
                int day = t / TownClock.TicksPerDay;
                if (day == 1) skillDay1 += s.MeanSkill();
                if (day == 6) skillDay6 += s.MeanSkill();
                if (day == lastDay) skillLast += s.MeanSkill();
            });
            hungry += HungryPct(sim.People, ticks);
            gap += HungryPct(sim.People.Take(20), ticks) - HungryPct(sim.People.TakeLast(20), ticks);
            bread += sim.Stock[sim.Bakery]; produce += sim.Stock[sim.Market];
        }
        int k = a.Seeds.Length;
        string skills = on
            ? $"  mean skill day 1 {skillDay1 / k:F3}  day 6 {skillDay6 / k:F3}  day {lastDay} {skillLast / k:F3}"
            : "  (no skills)";
        Console.WriteLine($"  {label,-4} town hungry {hungry / k:F2}%  gap {gap / k:F2} points" + skills);
        Console.WriteLine($"  {"",-4} food stock at end: bakery {bread / k:F1} market {produce / k:F1}");
    }

    public void Run(ExpArgs a)
    {
        Row(a, "off", false);
        Row(a, "on", true);
    }
}
