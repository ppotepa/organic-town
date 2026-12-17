namespace Town.Sim.Experiments;

/// <summary>Stage 11.1 dev check: off / Contagion / +Doctor / +Remedies (Minimal brain): infections, peak sick and its day,
/// wave end day, town % hungry, pooled r(extraversion, ever infected), false-remedy share of the 20 smallest and 20 largest
/// memories on the last day. Not the registered test.</summary>
public sealed class ContagionDev : IExperiment
{
    public string Name => "contagion-dev";
    public string Description => "Stage 11.1: Contagion, Doctor, Remedies: infections, peak, wave end, hungry %, r(E, infected), false remedies.";
    public int[] DefaultSeeds => [1, 2, 3, 4, 5, 6, 7, 8, 9, 10];
    public int DefaultDays => 24;

    public void Run(ExpArgs a)
    {
        double ticks = (double)a.Days * TownClock.TicksPerDay;
        int k = a.Seeds.Length;
        string[] names = ["off", "Contagion", "+Doctor", "+Remedies"];
        Console.WriteLine("condition   infections (%town)  peak sick  peak day  wave end day (ended)  town % hungry  r(E,infected)  false remedy: 20 small  20 large  doctor visits  remedy tries");
        for (int c = 0; c < 4; c++)
        {
            double inf = 0, pct = 0, peak = 0, peakDay = 0, endDay = 0, hungry = 0, fs = 0, fl = 0, dv = 0, rt = 0; int ended = 0;
            var xs = new List<double>(); var ys = new List<double>();
            foreach (int seed in a.Seeds)
            {
                var sim = Experiments.RunTown(seed, a.Days, cfg => { cfg.Contagion = c >= 1; cfg.Doctor = c >= 2; cfg.Remedies = c >= 3; });
                var ppl = sim.People.Where(p => p.Alive).ToList();
                inf += sim.Infections; pct += 100.0 * sim.Infections / sim.People.Count;
                peak += sim.PeakSick; peakDay += sim.PeakSickDay;
                if (sim.WaveEndDay > 0) { endDay += sim.WaveEndDay; ended++; }
                hungry += 100 * ppl.Average(p => p.Stats.HungryTicks / ticks);
                foreach (var p in sim.People) { xs.Add(p.P.E); ys.Add(p.EverInfected ? 1 : 0); }
                var bySize = ppl.OrderBy(p => p.Mem.Capacity).ThenBy(p => p.Id).ToList();
                fs += TownSim.FalseRemedyShare(bySize.Take(20)); fl += TownSim.FalseRemedyShare(bySize.TakeLast(20));
                dv += sim.DoctorVisits; rt += sim.RemedyTries;
            }
            Console.WriteLine($"{names[c],-10}  {inf / k,10:F1} ({pct / k,4:F1}%)  {peak / k,9:F1}  {peakDay / k,8:F1}  {(ended > 0 ? endDay / ended : double.NaN),12:F1} ({ended,2}/{k})  {hungry / k,13:F2}  {Pearson(xs, ys),13:F3}  {100 * fs / k,22:F1}%  {100 * fl / k,7:F1}%  {dv / k,13:F1}  {rt / k,12:F1}");
        }
    }

    static double Pearson(List<double> x, List<double> y)
    {
        double mx = x.Average(), my = y.Average(), sxy = 0, sxx = 0, syy = 0;
        for (int i = 0; i < x.Count; i++) { sxy += (x[i] - mx) * (y[i] - my); sxx += (x[i] - mx) * (x[i] - mx); syy += (y[i] - my) * (y[i] - my); }
        return sxx > 0 && syy > 0 ? sxy / Math.Sqrt(sxx * syy) : double.NaN;
    }
}
