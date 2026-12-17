namespace Town.Sim.Experiments;

/// <summary>
/// Stage 12.3, the registered test of the animals again: predictions A1-A4 of PREDICTIONS.md, section "Predictions for
/// the animals, again (stage 12.3)". Usage: exp animals-check [--seeds 161-170] [--days 24] [Name=value ...].
/// Conditions per seed: A animal town (defaults + Breeding WarnOnly PreyBreeding WolvesShy); B all four off;
/// C animal town with WarnOnly off; D animal town without WolvesShy.
/// Town hunger is the same measure as animals-dev (and EconomyCheck's); injuries are TownSim.Injuries per day.
/// </summary>
public sealed class AnimalsCheck : IExperiment
{
    public string Name => "animals-check";
    public string Description => "Stage 12.3 predictions A1-A4: deer and wolves in the animal town, hunger against all-off, WarnOnly and WolvesShy effects.";
    public int[] DefaultSeeds => [161, 162, 163, 164, 165, 166, 167, 168, 169, 170];
    public int DefaultDays => 24;

    // The thresholds of PREDICTIONS.md (stage 12.3).
    const double DeerLow = 0.5, DeerHigh = 2.0;   // A1
    const int WolvesAliveMin = 8;                  // A1: runs (of 10) with wolves alive; extinct in 3 or more fails
    const int ExtinctFail = 3;                     // A1
    const double TownBand = 2.0;                   // A2, pp
    const double WarnShare = 0.15;                 // A3
    const double HungerMde = 0.52;                 // A4, pp

    enum Cond { A, B, C, D }
    const int CondCount = 4;
    static readonly Action<TownConfig>[] Conditions =
    [
        AnimalRuns.Town,
        AnimalRuns.Off,
        c => { AnimalRuns.Town(c); c.WarnOnly = false; },
        c => { AnimalRuns.Town(c); c.WolvesShy = false; },
    ];

    static string Verdict(bool ok) => ok ? "holds" : "fails";

    public void Run(ExpArgs a)
    {
        int days = a.Days, n = a.Seeds.Length;
        var res = new AnimalRuns.RunOut[n, CondCount];
        Parallel.For(0, n * CondCount, i => res[i / CondCount, i % CondCount] = AnimalRuns.Simulate(a.Seeds[i / CondCount], days, Conditions[i % CondCount]));
        IEnumerable<AnimalRuns.RunOut> Col(Cond k) => Enumerable.Range(0, n).Select(i => res[i, (int)k]);

        Console.WriteLine("  seed | animal town: deer end/start  wolves | town % hungry: A      B      C      D | injuries/day: A     C");
        for (int i = 0; i < n; i++)
        {
            var o = res[i, (int)Cond.A];
            Console.WriteLine($"  {a.Seeds[i],4} | {o.DeerRatio,24:F2}  {o.Wolves,6} | {o.Hungry,20:F2} {res[i, 1].Hungry,6:F2} {res[i, 2].Hungry,6:F2} {res[i, 3].Hungry,6:F2} | " +
                              $"{o.InjuriesPerDay,18:F2} {res[i, 2].InjuriesPerDay,5:F2}");
        }
        Console.WriteLine();
        Console.WriteLine("  condition             town % hungry  injuries/day  hunts joined/day  deer end/start  runs with wolves");
        foreach (var (k, name) in new[] { (Cond.A, "A animal town"), (Cond.B, "B all four off"), (Cond.C, "C WarnOnly off"), (Cond.D, "D no WolvesShy") })
            Console.WriteLine($"  {name,-20} {Col(k).Average(o => o.Hungry),13:F2}  {Col(k).Average(o => o.InjuriesPerDay),12:F2}  " +
                              $"{Col(k).Average(o => o.HuntsPerDay),16:F2}  {Col(k).Average(o => o.DeerRatio),14:F2}  {Col(k).Count(o => o.Wolves > 0)}/{n}");
        Console.WriteLine();

        // A1.
        var cA = Col(Cond.A).ToList();
        int outside = cA.Count(o => o.DeerRatio < DeerLow || o.DeerRatio > DeerHigh);
        int extinct = cA.Count(o => o.Wolves == 0);
        bool a1 = outside == 0 && extinct < ExtinctFail;
        Console.WriteLine($"  A1 animal town: {outside} of {n} runs outside {DeerLow}-{DeerHigh}x deer; wolves alive in {n - extinct} of {n} runs, extinct in {extinct} " +
                          $"(needs no run outside, extinct in fewer than {ExtinctFail}, i.e. alive in at least {WolvesAliveMin} of 10)  -> {Verdict(a1)}");

        // A2.
        double hA = cA.Average(o => o.Hungry), hB = Col(Cond.B).Average(o => o.Hungry);
        double d2 = hA - hB;
        bool a2 = Math.Abs(d2) < TownBand;
        Console.WriteLine($"  A2 town % hungry A minus B {d2:+0.00;-0.00} pp (A {hA:F2}, B {hB:F2}; needs |d| < {TownBand} pp)  -> {Verdict(a2)}");

        // A3.
        double iA = cA.Average(o => o.InjuriesPerDay), iC = Col(Cond.C).Average(o => o.InjuriesPerDay);
        double red = iC > 0 ? (iC - iA) / iC : double.NaN;
        bool a3 = double.IsFinite(red) && red >= WarnShare;
        Console.WriteLine($"  A3 injuries per day: A {iA:F2}, C (WarnOnly off) {iC:F2}, reduction {100 * red:F1}% (needs >= {100 * WarnShare:F0}%)  -> {Verdict(a3)}");

        // A4.
        double hD = Col(Cond.D).Average(o => o.Hungry);
        double d4 = hD - hA;
        bool a4 = d4 >= HungerMde;
        Console.WriteLine($"  A4 town % hungry D (no WolvesShy) {hD:F2} minus A {hA:F2} = {d4:+0.00;-0.00} pp (needs >= {HungerMde} pp)  -> {Verdict(a4)}");
    }
}
