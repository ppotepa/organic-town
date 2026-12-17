namespace Town.Sim.Experiments;

/// <summary>Development check of multi-day projects (stage 8.6) on seeds 1-10 (never the registered seeds).</summary>
public sealed class ProjectsDev : IExperiment
{
    public string Name => "projects-dev";
    public string Description => "Dev check of projects (save for a plot, build my house) on seeds 1-10: agenda length, projects, plots, houses, r(patience, wealth), hunger, Save/Build shares.";
    public int[] DefaultSeeds => [1, 2, 3, 4, 5, 6, 7, 8, 9, 10];
    public int DefaultDays => 24;

    static double Pearson(List<(double X, double Y)> v)
    {
        if (v.Count < 3) return 0;
        double mx = v.Average(p => p.X), my = v.Average(p => p.Y), sxy = 0, sxx = 0, syy = 0;
        foreach (var (x, y) in v) { sxy += (x - mx) * (y - my); sxx += (x - mx) * (x - mx); syy += (y - my) * (y - my); }
        return sxx > 0 && syy > 0 ? sxy / Math.Sqrt(sxx * syy) : 0;
    }

    static void Row(ExpArgs a, string label, bool projects, bool brain)
    {
        int ticks = a.Days * TownClock.TicksPerDay;
        double agenda = 0, started = 0, done = 0, bought = 0, built = 0, help = 0, hungry = 0, wealth = 0;
        long save = 0, build = 0, decisions = 0;
        var pts = new List<(double, double)>();
        foreach (int seed in a.Seeds)
        {
            double sum = 0; int samples = 0;
            var sim = Experiments.RunTown(seed, a.Days, c =>
            {
                c.NewJobs = true; c.Plots = true; c.Construction = true; c.Bank = true; c.Projects = projects;
                if (brain) c.Policy = PolicyKind.Brain;
            }, (s, t) => { if (t % 60 == 0) { sum += s.MeanAgendaLength(); samples++; } });
            agenda += sum / Math.Max(1, samples);
            started += sim.ProjectsStarted; done += sim.ProjectsDone; bought += sim.PlotsBought; built += sim.HousesBuilt; help += sim.OwnerHelpTicks;
            hungry += sim.People.Average(n => (double)n.Stats.HungryTicks) / ticks * 100;
            foreach (var n in sim.People.Where(n => n.Alive))
            {
                double w = n.Money + n.Savings - n.Debt;
                pts.Add((n.Patience, w)); wealth += w / sim.People.Count(x => x.Alive);
                if (n.Brain is { } b) { save += b.Chosen[(int)Option.Save]; build += b.Chosen[(int)Option.Build]; decisions += b.Decisions; }
            }
        }
        int k = a.Seeds.Length;
        Console.WriteLine($"  {label,-14} agenda {agenda / k:F2}  projects started {started / k:F1} done {done / k:F1}  plots {bought / k:F1}  houses {built / k:F1}  owner help {help / k:F0} ticks");
        Console.WriteLine($"  {"",-14} r(patience, wealth) {Pearson(pts):F3}  mean wealth {wealth / k:F1}  hungry {hungry / k:F2}%" +
                          (brain ? $"  Save {(decisions > 0 ? 100.0 * save / decisions : 0):F2}%  Build {(decisions > 0 ? 100.0 * build / decisions : 0):F2}%" : ""));
    }

    public void Run(ExpArgs a)
    {
        Row(a, "rules off", false, false);
        Row(a, "rules on", true, false);
        Row(a, "brain on", true, true);
    }
}
