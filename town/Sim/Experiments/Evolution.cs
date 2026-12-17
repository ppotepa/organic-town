using System.Diagnostics;

namespace Town.Sim.Experiments;

/// <summary>
/// The registered test of stage 7 (generations), prediction F4 of PREDICTIONS.md. Seeds 141-150, 600 days, the family
/// town with Evolution and BrainCost on, LifeYearDays 2, PeopleCap 1200. Hard world: bread per baker tick and produce per
/// farmer tick x 0.8; easy world: x 1.25. F4 holds if the mean log2 memory size of the living at the end is at least
/// 0.3 higher in the hard world.
/// </summary>
public sealed class Evolution : IExperiment
{
    public string Name => "evolution";
    public string Description => "Stage 7 prediction F4: memory size over generations, hard world (food x0.8) vs easy (x1.25).";
    public int[] DefaultSeeds => [141, 142, 143, 144, 145, 146, 147, 148, 149, 150];
    public int DefaultDays => 600;

    /// One run: the end state, and a sample every 100 days (day, mean log2 memory size of the living, living count).
    sealed class Trace
    {
        public double FinalLog2;
        public int Total, VacOpen; public bool AtCap;
        public int FinalLiving;
        public readonly List<(int Day, double Log2, int Living)> Points = new();
    }

    static (double Log2, int Living) Summary(TownSim s)
    {
        var living = s.People.Where(p => p.Alive).ToList();
        double log2 = living.Count == 0 ? 0 : living.Average(p => Math.Log2(p.Mem.Capacity));
        return (log2, living.Count);
    }

    static Trace Simulate(int seed, int days, double foodScale)
    {
        var tr = new Trace();
        const int every = 100 * TownClock.TicksPerDay;
        var sim = Experiments.RunTown(seed, days, c =>
        {
            c.Sexes = c.Families = c.Births = c.Graves = c.Mourning = c.Inheritance = c.Evolution = c.BrainCost = c.Legends = true;
            c.LifeYearDays = 2; c.PeopleCap = 1200;
            c.BreadPerBakerTick *= foodScale; c.ProducePerFarmerTick *= foodScale;
        }, (s, t) =>
        {
            if (t % every != 0) return;
            var (log2, living) = Summary(s);
            tr.Points.Add((t / TownClock.TicksPerDay, log2, living));
        });
        (tr.FinalLog2, tr.FinalLiving) = Summary(sim);
        tr.Total = sim.People.Count; tr.VacOpen = sim.VacanciesOpen;
        tr.AtCap = tr.Total >= 1200;
        return tr;
    }

    public void Run(ExpArgs a)
    {
        int n = a.Seeds.Length;
        var hard = new Trace[n]; var easy = new Trace[n];
        var msHard = new double[n]; var msEasy = new double[n];

        // Seeds in parallel: each simulation is independent and deterministic, so the results do not depend on the order.
        Parallel.For(0, n, i =>
        {
            var sw = Stopwatch.StartNew();
            hard[i] = Simulate(a.Seeds[i], a.Days, 0.8);
            msHard[i] = sw.Elapsed.TotalMilliseconds;
            sw.Restart();
            easy[i] = Simulate(a.Seeds[i], a.Days, 1.25);
            msEasy[i] = sw.Elapsed.TotalMilliseconds;
        });

        Console.WriteLine("  seed | hard: living  mean log2 | easy: living  mean log2 | seconds per run: hard  easy");
        for (int i = 0; i < n; i++)
            Console.WriteLine($"  {a.Seeds[i],4} | {hard[i].FinalLiving,13} {hard[i].FinalLog2,11:F3} | {easy[i].FinalLiving,13} {easy[i].FinalLog2,11:F3} | {msHard[i] / 1000,24:F2} {msEasy[i] / 1000,6:F2}");

        for (int i = 0; i < n; i++)
            foreach (var (name, t) in new[] { ("hard", hard[i]), ("easy", easy[i]) })
                if (t.AtCap || t.VacOpen > 0)
                    Console.WriteLine($"  WARNING seed {a.Seeds[i]} {name}: People.Count {t.Total} (cap 1200), vacancies open {t.VacOpen}");

        // Trajectory: every 100 days, averaged over the seeds (the same checkpoints in every run).
        double hardMean = hard.Average(t => t.FinalLog2), easyMean = easy.Average(t => t.FinalLog2);
        Console.WriteLine();
        Console.WriteLine("  trajectory (mean over seeds), every 100 days:");
        Console.WriteLine("    day | hard: mean log2  living | easy: mean log2  living");
        int points = hard[0].Points.Count;
        for (int j = 0; j < points; j++)
        {
            int day = hard[0].Points[j].Day;
            double hl = hard.Average(t => t.Points[j].Log2), el = easy.Average(t => t.Points[j].Log2);
            double hv = hard.Average(t => t.Points[j].Living), ev = easy.Average(t => t.Points[j].Living);
            Console.WriteLine($"    {day,3} | {hl,15:F3} {hv,7:F1} | {el,15:F3} {ev,7:F1}");
        }
        Console.WriteLine($"    end | {hardMean,15:F3} {hard.Average(t => t.FinalLiving),7:F1} | {easyMean,15:F3} {easy.Average(t => t.FinalLiving),7:F1}");

        double diff = hardMean - easyMean;
        Console.WriteLine();
        Console.WriteLine($"  F4 mean log2 memory size at the end, hard {hardMean:F3} - easy {easyMean:F3} = {diff:+0.000;-0.000} (needs >= 0.3)  -> {(diff >= 0.3 ? "holds" : "fails")}");
    }
}
