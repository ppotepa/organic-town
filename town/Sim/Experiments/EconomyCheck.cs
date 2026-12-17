
namespace Town.Sim.Experiments;

/// <summary>
/// The registered test of stage 8 (property and economy), predictions E1-E6 of PREDICTIONS.md.
/// Seeds 101-110, 24 days. "Economy town" = defaults plus Bank Loans Plots Construction NewJobs Skills Rent Taxes Projects.
/// "Base" = defaults. "No bank" = the economy town with Bank and Loans off.
/// Wealth = Money + Savings - Debt + price paid for the plots owned. Gini convention (fixed): the standard formula on
/// max(0, wealth), so debt beyond all holdings counts as zero.
/// </summary>
public sealed class EconomyCheck : IExperiment
{
    public string Name => "economy-check";
    public string Description => "Stage 8 predictions E1-E6: agenda, patience and wealth, inequality, bank, houses, hunger.";
    public int[] DefaultSeeds => [101, 102, 103, 104, 105, 106, 107, 108, 109, 110];
    public int DefaultDays => 24;

    enum Kind { Economy, Base, NoBank }

    sealed class Result
    {
        public double Hungry;                    // town % hungry: per person hungry/alive ticks, mean over people, x100
        public double GiniDay1, GiniEnd;
        public double MeanAgenda;                // mean over hourly samples of (agenda items per living adult)
        public int Houses, Plots;
        public double Treasury;
        public List<(double Patience, double Wealth)> Final = new();   // living adults at the end
    }

    static double PlotsValue(TownSim sim, int id)
    {
        var paid = sim.PlotPricePaid;
        double v = 0;
        for (int b = 0; b < sim.Owner.Length && b < paid.Length; b++) if (sim.Owner[b] == id) v += paid[b];
        return v;
    }

    static bool IsAdult(Npc n) => n.Age < 0 || n.Age >= 18;

    static double Wealth(TownSim sim, Npc n) => n.Money + n.Savings - n.Debt + PlotsValue(sim, n.Id);

    /// Standard Gini on max(0, w): sum of |xi - xj| over all pairs / (2 n^2 mean). 0 for an empty or all-zero set.
    static double Gini(IReadOnlyList<double> w)
    {
        var x = w.Select(v => Math.Max(0, v)).OrderBy(v => v).ToArray();
        int n = x.Length; double sum = x.Sum();
        if (n == 0 || sum <= 0) return 0;
        double acc = 0;
        for (int i = 0; i < n; i++) acc += (2.0 * (i + 1) - n - 1) * x[i];
        return acc / (n * sum);
    }

    static List<double> AdultWealth(TownSim sim) =>
        sim.People.Where(n => n.Alive && IsAdult(n)).Select(n => Wealth(sim, n)).ToList();

    static Result Simulate(int seed, int days, Kind kind)
    {
        var r = new Result();
        var alive = new Dictionary<(int, int), (long Alive, long Hungry)>();
        double agendaSum = 0; int agendaN = 0;
        int dayTicks = TownClock.TicksPerDay;
        var sim = Experiments.RunTown(seed, days, c =>
        {
            if (kind == Kind.Base) return;
            c.Bank = c.Loans = kind == Kind.Economy;
            c.Plots = c.Construction = c.NewJobs = c.Skills = c.Rent = c.Taxes = c.Projects = true;
        }, (s, t) =>
        {
            foreach (var n in s.People)
            {
                if (!n.Alive) continue;
                var k = (n.Id, n.Generation);
                alive.TryGetValue(k, out var v);
                alive[k] = (v.Alive + 1, v.Hungry + (n.Hunger >= s.Cfg.HungryAt ? 1 : 0));
            }
            if (t % 60 == 0)
            {
                var ad = s.People.Where(n => n.Alive && IsAdult(n)).ToList();
                if (ad.Count > 0) { agendaSum += ad.Average(n => (double)n.Agenda.Count); agendaN++; }
            }
            if (t == dayTicks) r.GiniDay1 = Gini(AdultWealth(s));
        });
        r.GiniEnd = Gini(AdultWealth(sim));
        r.MeanAgenda = agendaN == 0 ? 0 : agendaSum / agendaN;
        r.Houses = sim.HousesBuilt; r.Plots = sim.PlotsBought; r.Treasury = sim.Treasury;
        var per = alive.Values.Where(v => v.Alive > 0).ToList();
        r.Hungry = per.Count == 0 ? 0 : 100 * per.Average(v => (double)v.Hungry / v.Alive);
        foreach (var n in sim.People.Where(n => n.Alive && IsAdult(n)))
            r.Final.Add((n.Patience, Wealth(sim, n)));
        return r;
    }

    static double Pearson(List<(double X, double Y)> p)
    {
        if (p.Count < 3) return 0;
        double mx = p.Average(a => a.X), my = p.Average(a => a.Y), sxy = 0, sxx = 0, syy = 0;
        foreach (var (x, y) in p) { sxy += (x - mx) * (y - my); sxx += (x - mx) * (x - mx); syy += (y - my) * (y - my); }
        return sxx <= 0 || syy <= 0 ? 0 : sxy / Math.Sqrt(sxx * syy);
    }

    public void Run(ExpArgs a)
    {
        int days = a.Days, n = a.Seeds.Length;
        var eco = new Result[n]; var bas = new Result[n]; var nob = new Result[n];
        Parallel.For(0, n * 3, i =>
        {
            int s = i / 3; var kind = (Kind)(i % 3);
            var r = Simulate(a.Seeds[s], days, kind);
            if (kind == Kind.Economy) eco[s] = r; else if (kind == Kind.Base) bas[s] = r; else nob[s] = r;
        });

        Console.WriteLine("  seed | hungry% eco  base | Gini day1  day24 | no bank | houses plots | agenda | treasury");
        for (int i = 0; i < n; i++)
            Console.WriteLine($"  {a.Seeds[i],4} | {eco[i].Hungry,10:F2} {bas[i].Hungry,5:F2} | {eco[i].GiniDay1,9:F3} {eco[i].GiniEnd,6:F3} | {nob[i].GiniEnd,7:F3} | {eco[i].Houses,6} {eco[i].Plots,5} | {eco[i].MeanAgenda,6:F2} | {eco[i].Treasury,8:F1}");

        double e1 = eco.Average(r => r.MeanAgenda);
        double e2 = Pearson(eco.SelectMany(r => r.Final).ToList());
        double e3 = eco.Average(r => r.GiniEnd - r.GiniDay1);
        double e4 = Enumerable.Range(0, n).Average(i => eco[i].GiniEnd - nob[i].GiniEnd);
        int e5 = eco.Count(r => r.Houses >= 1);
        double e6 = eco.Average(r => r.Hungry) - bas.Average(r => r.Hungry);
        int adults = eco.Sum(r => r.Final.Count);

        Console.WriteLine();
        Console.WriteLine("  Gini convention: standard formula on max(0, wealth); wealth = Money + Savings - Debt + price paid for owned plots");
        Console.WriteLine($"  E1 mean agenda items per living adult {e1:F3} (needs >= 1)  -> {(e1 >= 1 ? "holds" : "fails")}");
        Console.WriteLine($"  E2 r(patience, wealth at end) {e2:F3} over {adults} adults (needs > 0.2)  -> {(e2 > 0.2 ? "holds" : "fails")}");
        Console.WriteLine($"  E3 Gini day 24 minus day 1 {e3:+0.000;-0.000} (needs >= 0.05)  -> {(e3 >= 0.05 ? "holds" : "fails")}");
        Console.WriteLine($"  E4 Gini with bank minus without {e4:+0.000;-0.000} (needs |d| >= 0.03)  -> {(Math.Abs(e4) >= 0.03 ? "holds" : "fails")}");
        Console.WriteLine($"  E5 runs with a finished house {e5} of {n} (needs >= 8 of 10)  -> {(e5 >= Math.Ceiling(0.8 * n) ? "holds" : "fails")}");
        Console.WriteLine($"  E6 hungry economy minus base {e6:+0.00;-0.00} pp (needs |d| < 2)  -> {(Math.Abs(e6) < 2 ? "holds" : "fails")}");
    }
}
