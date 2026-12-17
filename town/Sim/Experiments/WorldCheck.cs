namespace Town.Sim.Experiments;

/// <summary>
/// The registered test of stage 5 (PREDICTIONS.md, "Predictions for the world", T1-T6).
/// Seeds 71-75, Minimal brain, 12 days (one year of four 3-day seasons).
/// </summary>
public sealed class WorldCheck : IExperiment
{
    public string Name => "world-check";
    public string Description => "Stage 5 predictions T1-T6: prices, seasons, board, animals, life cycle.";
    public int[] DefaultSeeds => [71, 72, 73, 74, 75];
    public int DefaultDays => 12;

    sealed class Result
    {
        public double Hungry, Jobless, Employed, Winter, Summer, KnowBoth, InjPerDay, Deaths;
        public int DeerOk; public string DeerRatios = "";
    }

    static Result Measure(ExpArgs a, bool prices, bool seasons, bool board, bool breed, bool warn, bool life)
    {
        var r = new Result();
        double ticks = (double)a.Days * TownClock.TicksPerDay;
        double winter = 0, summer = 0; long nw = 0, ns = 0;
        foreach (int seed in a.Seeds)
        {
            long prev = 0; int deer0 = -1;
            var sim = Experiments.RunTown(seed, a.Days, c =>
            {
                c.DynamicPrices = prices; c.Seasons = seasons; c.Board = board; c.Breeding = breed; c.WarnOnly = warn; c.LifeCycle = life;
            }, (s, t) =>
            {
                if (deer0 < 0) deer0 = s.Animals.Count(x => !x.Dead && x.Species == Species.Deer);
                if (t % TownClock.TicksPerDay != 0) return;
                long h = s.People.Sum(p => p.Stats.HungryTicks);
                double share = (h - prev) / (double)(s.People.Count * TownClock.TicksPerDay);
                prev = h;
                int day = t / TownClock.TicksPerDay - 1;
                var season = (Season)(day / Math.Max(1, s.Cfg.DaysPerSeason) % 4);
                if (season == Season.Winter) { winter += share; nw++; } else if (season == Season.Summer) { summer += share; ns++; }
            });
            var ppl = sim.People;
            r.Hungry += ppl.Average(n => n.Stats.HungryTicks / ticks);
            r.Jobless += ppl.Where(n => n.Job == Job.None).Select(n => n.Stats.HungryTicks / ticks).DefaultIfEmpty(0).Average();
            r.Employed += ppl.Where(n => n.Job != Job.None).Average(n => n.Stats.HungryTicks / ticks);
            r.KnowBoth += ppl.Average(n => n.Mem.KnowsPlace(sim.Bakery) && n.Mem.KnowsPlace(sim.Market) ? 1.0 : 0.0);
            r.InjPerDay += sim.Injuries / (double)a.Days;
            r.Deaths += sim.Deaths.Count;
            int deer = sim.Animals.Count(x => !x.Dead && x.Species == Species.Deer);
            double ratio = deer0 > 0 ? (double)deer / deer0 : double.NaN;
            if (ratio >= 0.5 && ratio <= 2) r.DeerOk++;
            r.DeerRatios += $"{ratio:F2} ";
        }
        int k = a.Seeds.Length;
        r.Hungry = 100 * r.Hungry / k; r.Jobless = 100 * r.Jobless / k; r.Employed = 100 * r.Employed / k;
        r.Winter = nw > 0 ? 100 * winter / nw : double.NaN; r.Summer = ns > 0 ? 100 * summer / ns : double.NaN;
        r.KnowBoth = 100 * r.KnowBoth / k; r.InjPerDay /= k; r.Deaths /= k;
        return r;
    }

    public void Run(ExpArgs a)
    {
        var on = Measure(a, true, true, true, true, true, true);
        var noPrices = Measure(a, false, true, true, true, true, true);
        var noBoard = Measure(a, true, true, false, true, true, true);
        var noWarn = Measure(a, true, true, true, true, false, true);
        var noLife = Measure(a, true, true, true, true, true, false);
        var off = Measure(a, false, false, false, false, false, false);
        void Row(string label, Result r) => Console.WriteLine(
            $"  {label,-18} hungry {r.Hungry,5:F2}%  jobless {r.Jobless,5:F2}% employed {r.Employed,5:F2}%  winter {r.Winter,5:F2}% summer {r.Summer,5:F2}%" +
            $"  know both shops {r.KnowBoth,5:F1}%  injuries/day {r.InjPerDay,5:F2}  deaths/run {r.Deaths,4:F1}  deer end/start {r.DeerRatios}");
        Row("all on", on); Row("prices off", noPrices); Row("board off", noBoard); Row("warn-only off", noWarn); Row("life cycle off", noLife); Row("all off", off);
        double t1 = (on.Jobless - on.Employed) - (noPrices.Jobless - noPrices.Employed), t2 = on.Winter - on.Summer, t3 = on.KnowBoth - noBoard.KnowBoth;
        double t4b = 1 - on.InjPerDay / noWarn.InjPerDay, t5h = on.Hungry - noLife.Hungry, t6 = on.Hungry - off.Hungry;
        Console.WriteLine();
        Console.WriteLine($"  T1 jobless-employed gap grows with prices by {t1:+0.00;-0.00} pp (needs >= 0.5)  -> {(t1 >= 0.5 ? "holds" : "fails")}");
        Console.WriteLine($"  T2 winter - summer hunger: {t2:+0.00;-0.00} pp (needs >= 1)  -> {(t2 >= 1 ? "holds" : "fails")}");
        Console.WriteLine($"  T3 know both shops, board on - off: {t3:+0.0;-0.0} pp (needs >= 5)  -> {(t3 >= 5 ? "holds" : "fails")}");
        Console.WriteLine($"  T4 (a) deer end/start within 0.5-2 in {on.DeerOk}/{a.Seeds.Length} runs; (b) injuries/day {noWarn.InjPerDay:F2} -> {on.InjPerDay:F2}, {t4b:P1} fewer (needs >= 15%)  -> {(on.DeerOk == a.Seeds.Length && t4b >= 0.15 ? "holds" : "fails")}");
        Console.WriteLine($"  T5 deaths/run {on.Deaths:F1} (needs >= 1), hunger life on - off {t5h:+0.00;-0.00} pp (needs |x| < 1.5)  -> {(on.Deaths >= 1 && Math.Abs(t5h) < 1.5 ? "holds" : "fails")}");
        Console.WriteLine($"  T6 town hunger all on - all off: {t6:+0.00;-0.00} pp (needs |x| < 2)  -> {(Math.Abs(t6) < 2 ? "holds" : "fails")}");
    }
}
