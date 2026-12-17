namespace Town.Sim.Experiments;

/// <summary>
/// The registered test of stage 2 (PREDICTIONS.md, "Predictions for the body, drives and working memory", D1-D5).
/// Seeds 41-45, Minimal brain, 10 days. "All on" = UseDrives, WorkingMemory, Illness (stage 1 defaults stay on).
/// </summary>
public sealed class BodyCheck : IExperiment
{
    public string Name => "body-check";
    public string Description => "Stage 2 predictions D1-D5: drives, working memory, illness.";
    public int[] DefaultSeeds => [41, 42, 43, 44, 45];
    public int DefaultDays => 10;

    sealed class Result
    {
        public double HungryTown, InjOutsidePerDay, SickSmall, SickLarge;
        public long Added3, Forgot3, Added6, Forgot6;
        public double BedDiff; public int BedNpcs;   // mean (bedtime on days with a hunt or flight − other days), minutes
    }

    static Result Measure(ExpArgs a, bool drives, bool wm, bool ill)
    {
        var r = new Result();
        double ticks = (double)a.Days * TownClock.TicksPerDay, diffSum = 0;
        foreach (int seed in a.Seeds)
        {
            int N = 0;
            // Per NPC and day (a "day" runs from 12:00 to 12:00): first minute asleep after 16:00, and whether it hunted or fled since 06:00.
            int[,]? bed = null; bool[,]? active = null;
            var sim = Experiments.RunTown(seed, a.Days, c => { c.UseDrives = drives; c.WorkingMemory = wm; c.Illness = ill; },
                (s, t) =>
                {
                    if (bed == null) { N = s.People.Count; bed = new int[N, a.Days + 1]; active = new bool[N, a.Days + 1]; for (int i = 0; i < N; i++) for (int d = 0; d <= a.Days; d++) bed[i, d] = -1; }
                    int day = (t - 720) / TownClock.TicksPerDay, mod = ((t - 720) % TownClock.TicksPerDay + TownClock.TicksPerDay) % TownClock.TicksPerDay;
                    if (t < 720 || day > a.Days) return;
                    foreach (var p in s.People)
                    {
                        if (p.Activity is Activity.Hunting or Activity.Fleeing || p.Fleeing) active![p.Id, day] = true;
                        if (mod >= 240 && bed![p.Id, day] < 0 && p.Activity == Activity.Sleeping) bed[p.Id, day] = mod;
                    }
                });
            var ppl = sim.People;
            r.HungryTown += ppl.Average(n => n.Stats.HungryTicks / ticks);
            r.InjOutsidePerDay += ppl.Sum(n => n.Stats.InjuriesOutsideHunt) / (double)a.Days;
            r.SickSmall += ppl.Take(20).Average(n => n.Stats.SickTicks / ticks);
            r.SickLarge += ppl.TakeLast(20).Average(n => n.Stats.SickTicks / ticks);
            foreach (var n in ppl)
            {
                if (n.Agenda.Capacity == 3) { r.Added3 += n.Stats.IntentsAdded; r.Forgot3 += n.Stats.IntentsForgotten; }
                if (n.Agenda.Capacity == 6) { r.Added6 += n.Stats.IntentsAdded; r.Forgot6 += n.Stats.IntentsForgotten; }
                double sa = 0, so = 0; int ka = 0, ko = 0;
                for (int d = 0; d < a.Days; d++)
                {
                    if (bed![n.Id, d] < 0) continue;
                    if (active![n.Id, d]) { sa += bed[n.Id, d]; ka++; } else { so += bed[n.Id, d]; ko++; }
                }
                if (ka > 0 && ko > 0) { diffSum += sa / ka - so / ko; r.BedNpcs++; }
            }
        }
        int k = a.Seeds.Length;
        r.HungryTown = 100 * r.HungryTown / k; r.InjOutsidePerDay /= k;
        r.SickSmall = 100 * r.SickSmall / k; r.SickLarge = 100 * r.SickLarge / k;
        r.BedDiff = r.BedNpcs > 0 ? diffSum / r.BedNpcs : double.NaN;
        return r;
    }

    public void Run(ExpArgs a)
    {
        var on = Measure(a, true, true, true);
        var drivesOff = Measure(a, false, true, true);
        var off = Measure(a, false, false, false);
        void Row(string label, Result r) => Console.WriteLine(
            $"  {label,-22} hungry town {r.HungryTown,5:F2}%  injuries outside hunts/day {r.InjOutsidePerDay,6:F2}  sick smallest20 {r.SickSmall,5:F2}% largest20 {r.SickLarge,5:F2}%" +
            $"  intents forgotten/added k=3 {r.Forgot3}/{r.Added3} k=6 {r.Forgot6}/{r.Added6}  bedtime active−other {r.BedDiff,6:F1} min (n={r.BedNpcs})");
        Row("all on", on); Row("drives off", drivesOff); Row("all off", off);

        double f3 = on.Added3 > 0 ? (double)on.Forgot3 / on.Added3 : double.NaN, f6 = on.Added6 > 0 ? (double)on.Forgot6 / on.Added6 : double.NaN;
        double ratio = f3 / f6, inj = 1 - on.InjOutsidePerDay / drivesOff.InjOutsidePerDay, dh = on.HungryTown - off.HungryTown;
        Console.WriteLine();
        Console.WriteLine($"  D1 forgotten share k=3 {f3:P1} vs k=6 {f6:P1}: ratio {ratio:F2} (needs >= 1.5)  -> {(ratio >= 1.5 ? "holds" : "fails")}");
        Console.WriteLine($"  D2 bedtime after a hunt or flight: {on.BedDiff:F1} min vs other days (needs <= -30)  -> {(on.BedDiff <= -30 ? "holds" : "fails")}");
        Console.WriteLine($"  D3 injuries outside hunts: {drivesOff.InjOutsidePerDay:F2} -> {on.InjOutsidePerDay:F2}/day, {inj:P1} fewer (needs >= 15%)  -> {(inj >= 0.15 ? "holds" : "fails")}");
        Console.WriteLine($"  D4 sick share smallest20 {on.SickSmall:F2}% vs largest20 {on.SickLarge:F2}%  -> {(on.SickSmall > on.SickLarge ? "holds" : "fails")}");
        Console.WriteLine($"  D5 town hungry all on vs all off: {dh:+0.00;-0.00} pp (needs |x| < 1.5)  -> {(Math.Abs(dh) < 1.5 ? "holds" : "fails")}");
    }
}
