namespace Town.Sim.Experiments;

/// <summary>
/// The registered test of stage 3 (PREDICTIONS.md, "Predictions for decisions by a brain instead of rules", B1-B5).
/// Seeds 51-55, Minimal brain, 10 days.
/// </summary>
public sealed class BrainCheck : IExperiment
{
    public string Name => "brain-check";
    public string Description => "Stage 3 predictions B1-B5: brain policy vs rules, habit growth, work, learning.";
    public int[] DefaultSeeds => [51, 52, 53, 54, 55];
    public int DefaultDays => 10;

    sealed class Result { public double HungryLate, SmallLate, LargeLate, HabitEarly, HabitLate, WorkTicks; }

    static Result Measure(ExpArgs a, PolicyKind pol, bool learn)
    {
        var r = new Result();
        int late0 = Math.Min(5, a.Days - 1) * TownClock.TicksPerDay, early1 = Math.Min(3, a.Days) * TownClock.TicksPerDay,
            late1 = Math.Max(0, a.Days - 3) * TownClock.TicksPerDay;
        double lateTicks = (double)a.Days * TownClock.TicksPerDay - late0;
        foreach (int seed in a.Seeds)
        {
            long[]? hungry0 = null; long dEarly = 0, hEarly = 0, dMid = 0, hMid = 0;
            var sim = Experiments.RunTown(seed, a.Days, c => { c.Policy = pol; c.BrainLearning = learn; }, (s, t) =>
            {
                if (t == late0) hungry0 = s.People.Select(p => p.Stats.HungryTicks).ToArray();
                if (t == early1) { dEarly = s.People.Sum(p => p.Brain?.Decisions ?? 0); hEarly = s.People.Sum(p => p.Brain?.HabitDecisions ?? 0); }
                if (t == late1) { dMid = s.People.Sum(p => p.Brain?.Decisions ?? 0); hMid = s.People.Sum(p => p.Brain?.HabitDecisions ?? 0); }
            });
            var ppl = sim.People;
            double Late(Npc n) => (n.Stats.HungryTicks - hungry0![n.Id]) / lateTicks;
            r.HungryLate += ppl.Average(Late); r.SmallLate += ppl.Take(20).Average(Late); r.LargeLate += ppl.TakeLast(20).Average(Late);
            long dEnd = ppl.Sum(p => p.Brain?.Decisions ?? 0), hEnd = ppl.Sum(p => p.Brain?.HabitDecisions ?? 0);
            r.HabitEarly += dEarly > 0 ? (double)hEarly / dEarly : 0;
            r.HabitLate += dEnd - dMid > 0 ? (double)(hEnd - hMid) / (dEnd - dMid) : 0;
            r.WorkTicks += ppl.Where(n => n.Job != Job.None).Average(n => (double)n.Stats.WorkTicks);
        }
        int k = a.Seeds.Length;
        r.HungryLate = 100 * r.HungryLate / k; r.SmallLate = 100 * r.SmallLate / k; r.LargeLate = 100 * r.LargeLate / k;
        r.HabitEarly /= k; r.HabitLate /= k; r.WorkTicks /= k;
        return r;
    }

    public void Run(ExpArgs a)
    {
        var rules = Measure(a, PolicyKind.Rules, true);
        var brain = Measure(a, PolicyKind.Brain, true);
        var noLearn = Measure(a, PolicyKind.Brain, false);
        void Row(string label, Result r) => Console.WriteLine(
            $"  {label,-22} hungry days 6-10: town {r.HungryLate,5:F2}%  smallest20 {r.SmallLate,5:F2}%  largest20 {r.LargeLate,5:F2}%" +
            $"  habit share days 1-3 {r.HabitEarly,6:P1} days 8-10 {r.HabitLate,6:P1}  work minutes/worker {r.WorkTicks,7:F0}");
        Row("rules", rules); Row("brain", brain); Row("brain, no learning", noLearn);
        double gapR = rules.SmallLate - rules.LargeLate, gapB = brain.SmallLate - brain.LargeLate;
        double b1 = brain.HungryLate - rules.HungryLate, b2 = gapB / gapR, b3 = brain.HabitLate / brain.HabitEarly,
               b4 = brain.WorkTicks / rules.WorkTicks, b5 = noLearn.HungryLate - brain.HungryLate;
        Console.WriteLine();
        Console.WriteLine($"  B1 town hunger brain - rules: {b1:+0.00;-0.00} pp (needs |x| < 1.5)  -> {(Math.Abs(b1) < 1.5 ? "holds" : "fails")}");
        Console.WriteLine($"  B2 gap smallest-largest: rules {gapR:F2} pp, brain {gapB:F2} pp, ratio {b2:F2} (needs >= 2)  -> {(gapR > 0 && b2 >= 2 ? "holds" : "fails")}");
        Console.WriteLine($"  B3 habit share late / early: {b3:F2} (needs >= 1.5)  -> {(b3 >= 1.5 ? "holds" : "fails")}");
        Console.WriteLine($"  B4 work minutes brain / rules: {b4:P1} (needs >= 80%)  -> {(b4 >= 0.8 ? "holds" : "fails")}");
        Console.WriteLine($"  B5 hunger without learning - with: {b5:+0.00;-0.00} pp (needs >= 0.5)  -> {(b5 >= 0.5 ? "holds" : "fails")}");
    }
}
