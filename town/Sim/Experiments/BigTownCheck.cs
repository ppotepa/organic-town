using System.Diagnostics;

namespace Town.Sim.Experiments;

/// <summary>
/// Stage 13, the registered test of the big town: predictions B1-B4 of PREDICTIONS.md, section "Predictions for the big
/// town (stage 13)". Usage: exp big-town-check [--seeds 171-180] [--days 24] [Name=value ...].
/// Conditions per seed: S the small town (defaults + Organic, 100 people); B the big town (defaults + BigTown, 400 people).
/// Town hunger is the mean share of minutes hungry over everyone in the list (as in exp noise and exp pairs); the memory
/// gap is the hunger of the 20% smallest memories minus the 20% largest, over the people of the first generation's slots
/// (ids below People: memory sizes rise with the id). B4's window half (fps) is measured by hand and recorded with it.
/// </summary>
public sealed class BigTownCheck : IExperiment
{
    public string Name => "big-town-check";
    public string Description => "Stage 13 predictions B1-B4: the big town against the small one (hunger, steps, memory gap, speed).";
    public int[] DefaultSeeds => [171, 172, 173, 174, 175, 176, 177, 178, 179, 180];
    public int DefaultDays => 24;

    // The thresholds of PREDICTIONS.md (stage 13).
    const double TownBand = 2.0;      // B1, pp
    const double StepsMore = 0.30;    // B2: big at most 30% above small
    const double GapMde = 2.22;       // B3, pp
    const double MsPerTick = 0.3;     // B4, headless, one thread

    static string Verdict(bool ok) => ok ? "holds" : "fails";

    public void Run(ExpArgs a)
    {
        int n = a.Seeds.Length;
        var res = new BigTownRuns.RunOut[n, 2];
        Parallel.For(0, 2 * n, i => res[i / 2, i % 2] = BigTownRuns.Simulate(a.Seeds[i / 2], a.Days, i % 2 == 1));

        Console.WriteLine("  seed | town % hungry: S      B | steps/NPC/day: S      B | memory gap pp: S      B");
        for (int i = 0; i < n; i++)
        {
            var s = res[i, 0]; var b = res[i, 1];
            Console.WriteLine($"  {a.Seeds[i],4} | {s.Hungry,20:F2} {b.Hungry,6:F2} | {s.StepsPerDay,20:F0} {b.StepsPerDay,6:F0} | {s.Gap,20:F2} {b.Gap,6:F2}");
        }
        double Mean(int c, Func<BigTownRuns.RunOut, double> f) => Enumerable.Range(0, n).Average(i => f(res[i, c]));
        double hS = Mean(0, o => o.Hungry), hB = Mean(1, o => o.Hungry);
        double stS = Mean(0, o => o.StepsPerDay), stB = Mean(1, o => o.StepsPerDay);
        double gS = Mean(0, o => o.Gap), gB = Mean(1, o => o.Gap);
        Console.WriteLine($"  mean | {hS,20:F2} {hB,6:F2} | {stS,20:F0} {stB,6:F0} | {gS,20:F2} {gB,6:F2}");
        Console.WriteLine();

        // B4, headless half: one big run alone (no other runs in parallel), steps timed without the construction.
        double ms = BigTownRuns.TimePerTick(a.Seeds[0], a.Days);

        double d1 = hB - hS;
        Console.WriteLine($"  B1 town % hungry B minus S {d1:+0.00;-0.00} pp (S {hS:F2}, B {hB:F2}; needs |d| < {TownBand} pp)  -> {Verdict(Math.Abs(d1) < TownBand)}");
        double r2 = stS > 0 ? stB / stS - 1 : double.NaN;
        Console.WriteLine($"  B2 steps per NPC per day: S {stS:F0}, B {stB:F0}, B {100 * r2:+0.0;-0.0}% (needs <= +{100 * StepsMore:F0}%)  -> {Verdict(double.IsFinite(r2) && r2 <= StepsMore)}");
        double d3 = gB - gS;
        Console.WriteLine($"  B3 memory gap B minus S {d3:+0.00;-0.00} pp (S {gS:F2}, B {gB:F2}; needs >= {GapMde} pp)  -> {Verdict(d3 >= GapMde)}");
        Console.WriteLine($"  B4 (headless half) big town {ms:F3} ms per tick on one thread, seed {a.Seeds[0]} (needs <= {MsPerTick}); window fps is measured by hand  -> {Verdict(ms <= MsPerTick)}");
    }
}

/// <summary>Shared by big-town-check and big-town-dev: one run of the small or the big town and its measures.</summary>
internal static class BigTownRuns
{
    internal static void Small(TownConfig c) { c.Organic = true; }
    internal static void Big(TownConfig c) { c.BigTown = true; c.People = 400; }

    internal sealed class RunOut
    {
        public double Hungry, StepsPerDay, Gap;
        public TownSim Sim = null!;
    }

    internal static RunOut Simulate(int seed, int days, bool big, Action<TownConfig>? extra = null)
    {
        var sim = Experiments.RunTown(seed, days, c => { if (big) Big(c); else Small(c); extra?.Invoke(c); });
        double ticks = (double)days * TownClock.TicksPerDay;
        var first = sim.People.Take(sim.Cfg.People).ToList();   // the first generation's slots, by memory size
        int fifth = Math.Max(1, first.Count / 5);
        return new RunOut
        {
            Sim = sim,
            Hungry = 100 * sim.People.Average(p => p.Stats.HungryTicks / ticks),
            StepsPerDay = first.Average(p => (double)p.Stats.Steps) / days,
            Gap = 100 * (first.Take(fifth).Average(p => p.Stats.HungryTicks / ticks) - first.TakeLast(fifth).Average(p => p.Stats.HungryTicks / ticks)),
        };
    }

    /// Milliseconds per tick of the big town on one thread, the construction left out.
    internal static double TimePerTick(int seed, int days)
    {
        var cfg = new TownConfig { Seed = seed, Mode = BrainMode.Minimal };
        if (Experiments.Settings.Length > 0) StateHash.ApplySettings(cfg, Experiments.Settings);
        Big(cfg);
        var sim = new TownSim(cfg);
        int total = days * TownClock.TicksPerDay;
        var sw = Stopwatch.StartNew();
        for (int t = 0; t < total; t++) sim.Step();
        return sw.Elapsed.TotalMilliseconds / total;
    }
}
