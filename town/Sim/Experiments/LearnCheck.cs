using System.Diagnostics;

namespace Town.Sim.Experiments;

/// <summary>
/// The registered test of stage 6 (learning). Seeds 81-90, Minimal brain, 12 days.
/// Thresholds 1.22 pp (L1) and 4.63 pp (L3) are the MDEs from `exp noise Policy=Brain` on dev seeds 1-10 (12 days), recorded 2026-12-17.
/// </summary>
public sealed class LearnCheck : IExperiment
{
    public string Name => "learn-check";
    public string Description => "Stage 6 predictions L1-L5: learning, traces, imagination, bigger map, speed.";
    public int[] DefaultSeeds => [81, 82, 83, 84, 85, 86, 87, 88, 89, 90];
    public int DefaultDays => 12;

    sealed class Result { public double Hungry, Gap, Reward, QAbs, Ms; public readonly List<double> Pat = new(), Rpd = new(); }

    static Result Measure(ExpArgs a, Action<TownConfig> tweak)
    {
        var r = new Result();
        double ticks = (double)a.Days * TownClock.TicksPerDay; int steps = a.Days * TownClock.TicksPerDay;
        double reward = 0, qAbs = 0; int nr = 0;
        foreach (int seed in a.Seeds)
        {
            var sw = Stopwatch.StartNew();
            var sim = Experiments.RunTown(seed, a.Days, tweak);
            sw.Stop();
            r.Ms += sw.Elapsed.TotalMilliseconds / steps;
            var ppl = sim.People;
            double H(Npc n) => n.Stats.HungryTicks / ticks;
            r.Hungry += ppl.Average(H);
            r.Gap += ppl.Take(20).Average(H) - ppl.TakeLast(20).Average(H);
            double sRew = 0, sQ = 0; int sn = 0;
            foreach (var n in ppl) if (n.Brain is { Updates: > 0 } b)
            {
                double rpd = b.RewardSum / b.Updates; sRew += rpd; sn++;
                sQ += b.Q.Where(q => q != 0).DefaultIfEmpty(0).Average(Math.Abs);
                r.Pat.Add(n.Patience); r.Rpd.Add(rpd);
            }
            if (sn > 0) { reward += sRew / sn; qAbs += sQ / sn; nr++; }
        }
        int k = a.Seeds.Length;
        r.Hungry = 100 * r.Hungry / k; r.Gap = 100 * r.Gap / k; r.Ms /= k;
        r.Reward = nr > 0 ? reward / nr : 0; r.QAbs = nr > 0 ? qAbs / nr : 0;
        return r;
    }

    static double Pearson(List<double> x, List<double> y)
    {
        int n = x.Count; if (n < 2) return 0;
        double mx = x.Average(), my = y.Average(), sxy = 0, sxx = 0, syy = 0;
        for (int i = 0; i < n; i++) { sxy += (x[i] - mx) * (y[i] - my); sxx += (x[i] - mx) * (x[i] - mx); syy += (y[i] - my) * (y[i] - my); }
        return sxx > 0 && syy > 0 ? sxy / Math.Sqrt(sxx * syy) : 0;
    }

    public void Run(ExpArgs a)
    {
        var rules = Measure(a, c => c.Policy = PolicyKind.Rules);
        var noLearn = Measure(a, c => { c.Policy = PolicyKind.Brain; c.BrainLearning = false; });
        var brain = Measure(a, c => c.Policy = PolicyKind.Brain);
        var traces = Measure(a, c => { c.Policy = PolicyKind.Brain; c.BrainTraces = true; });
        var full = Measure(a, c => { c.Policy = PolicyKind.Brain; c.BrainTraces = true; c.BrainImagine = true; });
        var big = Measure(a, c => { c.Policy = PolicyKind.Brain; c.BrainTraces = true; c.BrainImagine = true; c.MapScale = 2; });
        void Row(string label, Result r) => Console.WriteLine(
            $"  {label,-20} hungry {r.Hungry,5:F2}%  gap small20-large20 {r.Gap,+6:F2} pp  reward/decision {r.Reward,7:F4}  mean |Q| {r.QAbs,6:F3}  ms/tick {r.Ms,6:F3}");
        Row("rules", rules); Row("no learning", noLearn); Row("brain", brain); Row("brain + traces", traces); Row("full brain", full); Row("full brain, map x2", big);
        double l1 = noLearn.Hungry - full.Hungry, l3 = big.Gap - full.Gap, r4 = Pearson(full.Pat, full.Rpd);
        Console.WriteLine();
        Console.WriteLine($"  L1 town hunger no learning - full brain: {l1:+0.00;-0.00} pp (needs >= 1.22)  -> {(l1 >= 1.22 ? "holds" : "fails")}");
        if (rules.Gap <= 0) Console.WriteLine($"  L2 gap full brain / gap rules: undefined (gap rules {rules.Gap:+0.00;-0.00} pp <= 0; needs >= 1.5)  -> fails");
        else { double l2 = full.Gap / rules.Gap; Console.WriteLine($"  L2 gap full brain / gap rules: {l2:F2} (needs >= 1.5)  -> {(l2 >= 1.5 ? "holds" : "fails")}"); }
        Console.WriteLine($"  L3 gap map x2 - map x1 (full brain): {l3:+0.00;-0.00} pp (needs >= 4.63)  -> {(l3 >= 4.63 ? "holds" : "fails")}");
        Console.WriteLine($"  L4 corr(patience, reward/decision), full brain, {full.Pat.Count} NPCs: r = {r4:+0.000;-0.000} (needs > 0.2)  -> {(r4 > 0.2 ? "holds" : "fails")}");
        Console.WriteLine($"  L5 full brain {full.Ms:F3} ms/tick (needs <= 0.12; fps is measured separately)  -> {(full.Ms <= 0.12 ? "holds" : "fails")}");
    }
}
