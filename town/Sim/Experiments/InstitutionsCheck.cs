namespace Town.Sim.Experiments;

/// <summary>
/// The registered test of stage 10 (faith, rituals and institutions): predictions R1-R5 of PREDICTIONS.md, section
/// "Predictions (seeds 121-130, Minimal brain, 24 days)". Usage: exp institutions-check [--seeds 121-130] [--days 24] [Name=value ...].
/// Conditions per seed: A base (stage 10 switches off); B institutions town (Church Calendar MarketDay ParishBook Signposts
/// Generalise); C A + Generalise; D crime town (Theft Witnesses Police Court); E D + Generalise.
/// Diagnostics (not preregistered): A + each stage 10 switch alone (Generalise alone is C, not run twice).
/// Town hunger is EconomyCheck's measure: per person, the share of living ticks hungry, averaged over people, x100.
/// Memory hunger: over the living at the end of the run, ordered by memory capacity (ties by id), the 20 smallest and 20
/// largest; hunger = share of all ticks hungry (as ChurchDev and GeneraliseDev measure it).
/// R3: on day 24, for each living NPC X, the mean over the other living NPCs o of o's trust in X (Topic.Stock). Housemates
/// are living NPCs, never convicted, with the Home of an NPC the court convicted; everyone else is the living, never
/// convicted, not housemates. The run's value is mean(everyone else) minus mean(housemates); runs without a conviction
/// have no value. Convicted NPCs are tracked by (Id, Generation) at the tick of the conviction, since slots are reused.
/// </summary>
public sealed class InstitutionsCheck : IExperiment
{
    public string Name => "institutions-check";
    public string Description => "Stage 10 predictions R1-R5 of the institutions town: hunger gap, Generalise, trust in housemates of the convicted, mass attendance, town hunger.";
    public int[] DefaultSeeds => [121, 122, 123, 124, 125, 126, 127, 128, 129, 130];
    public int DefaultDays => 24;

    static readonly int[] SundayIndex = [6, 13, 20];   // day index (0-based) of the Sundays within 24 days (as ChurchDev)

    // The thresholds of PREDICTIONS.md (stage 10).
    const double GapMde = 2.22;          // pp, the hunger gap MDE (also R2)
    const double TownBand = 2.0;         // pp, R5
    const double ReductionShare = 0.30;  // R1
    const double TrustGap = 0.05;        // R3
    const int MaxNoConviction = 5;       // R3: 5 or more runs of E without a conviction fail it
    const double MassGap = 5.0;          // R4, points

    /// The conditions, in the order of their enum values (the result table is indexed by them).
    enum Cond { A, B, C, D, E, Church, Calendar, MarketDay, ParishBook, Signposts }
    const int CondCount = 10;

    /// What one run counts.
    sealed class Outcome
    {
        public double Hungry;                                        // town % hungry (EconomyCheck's measure)
        public double Small, Large;                                  // hunger % of the 20 smallest / largest memories
        public double Gap => Small - Large;
        public long Convictions;
        public readonly List<(int Id, int Gen, int Home)> Convicted = new();
        public double Housemates = double.NaN, Others = double.NaN;  // trust in them, day 24 (NaN without a conviction)
        public double Drop => Others - Housemates;                   // R3: others' trust in everyone else minus in housemates
        public int HousemateCount, OtherCount;
        public readonly List<(double Sat, double Mon)> Sundays = new();   // B only: attendees who know both food shops, %
    }

    static void Apply(TownConfig c, Cond k)
    {
        // The stage 10 switches are set explicitly, so the base is off whatever the command line says.
        c.Church = c.Calendar = c.MarketDay = c.ParishBook = c.Signposts = c.Generalise = false;
        switch (k)
        {
            case Cond.B: c.Church = c.Calendar = c.MarketDay = c.ParishBook = c.Signposts = c.Generalise = true; break;
            case Cond.C: c.Generalise = true; break;
            case Cond.D: c.Theft = c.Witnesses = c.Police = c.Court = true; break;
            case Cond.E: c.Theft = c.Witnesses = c.Police = c.Court = c.Generalise = true; break;
            case Cond.Church: c.Church = true; break;
            case Cond.Calendar: c.Calendar = true; break;
            case Cond.MarketDay: c.MarketDay = true; break;
            case Cond.ParishBook: c.ParishBook = true; break;
            case Cond.Signposts: c.Signposts = true; break;
        }
    }

    static bool[] Knows(TownSim s) => s.People.Select(p => p.Alive && s.FoodShops.All(f => p.Mem.KnowsPlace(f))).ToArray();

    /// Mean trust of the other living NPCs in x (Topic.Stock); TrustOf's default is TrustStart for an unchecked entry.
    static double MeanTrustIn(Npc x, List<Npc> living)
    {
        double sum = 0; int n = 0;
        int at = x.Id * 2 + (int)Topic.Stock;
        foreach (var o in living)
        {
            if (o == x) continue;
            sum += o.TrustIn == null ? TownSim.TrustStart : o.TrustIn[at];
            n++;
        }
        return n == 0 ? double.NaN : sum / n;
    }

    static double MeanFinite(IEnumerable<double> xs)
    {
        var f = xs.Where(double.IsFinite).ToList();
        return f.Count == 0 ? double.NaN : f.Average();
    }

    static Outcome Simulate(int seed, int days, Cond k)
    {
        var r = new Outcome();
        double ticks = (double)days * TownClock.TicksPerDay;
        var sundays = SundayIndex.Where(d => d + 2 <= days).ToArray();
        var alive = new Dictionary<(int, int), (long Alive, long Hungry)>();
        var sat = new bool[sundays.Length][]; var mon = new bool[sundays.Length][];
        var satGen = new int[sundays.Length][];
        int logged = 0;
        var sim = Experiments.RunTown(seed, days, c => Apply(c, k), (s, t) =>
        {
            foreach (var p in s.People)
            {
                if (!p.Alive) continue;
                var key = (p.Id, p.Generation);
                alive.TryGetValue(key, out var v);
                alive[key] = (v.Alive + 1, v.Hungry + (p.Hunger >= s.Cfg.HungryAt ? 1 : 0));
            }
            // Convictions happen inside a Step: record who and which generation, now, before the slot can be reused.
            while (logged < s.ConvictedIds.Count)
            {
                var p = s.People[s.ConvictedIds[logged++]];
                r.Convicted.Add((p.Id, p.Generation, p.Home));
            }
            if (k == Cond.B)
                for (int i = 0; i < sundays.Length; i++)
                {
                    if (t == sundays[i] * TownClock.TicksPerDay) { sat[i] = Knows(s); satGen[i] = s.People.Select(p => p.Generation).ToArray(); }
                    else if (t == (sundays[i] + 1) * TownClock.TicksPerDay + 12 * 60) mon[i] = Knows(s);
                }
        });

        var per = alive.Values.Where(v => v.Alive > 0).ToList();
        r.Hungry = per.Count == 0 ? 0 : 100 * per.Average(v => (double)v.Hungry / v.Alive);

        var living = sim.People.Where(p => p.Alive).OrderBy(p => p.Mem.Capacity).ThenBy(p => p.Id).ToList();
        if (living.Count > 0)
        {
            r.Small = 100 * living.Take(20).Average(p => p.Stats.HungryTicks / ticks);
            r.Large = 100 * living.TakeLast(20).Average(p => p.Stats.HungryTicks / ticks);
        }
        else r.Small = r.Large = double.NaN;

        if (k == Cond.B)
            for (int i = 0; i < sundays.Length; i++)
            {
                if (sat[i] == null || mon[i] == null) continue;
                // The attendees of this Sunday (ChurchDev's definition), alive and the same person at the end.
                int j = sim.MassDays.IndexOf(sundays[i]);   // the mass held on that Sunday, if any
                int[] att = j >= 0 ? sim.MassPeople[j] : [];
                var ids = att.Where(id => id < satGen[i].Length && sim.People[id].Generation == satGen[i][id] && sim.People[id].Alive).ToArray();
                if (ids.Length == 0) continue;
                r.Sundays.Add((100.0 * ids.Count(id => sat[i][id]) / ids.Length, 100.0 * ids.Count(id => mon[i][id]) / ids.Length));
            }

        r.Convictions = sim.Convictions;
        if (r.Convicted.Count > 0)
        {
            var convictedKeys = new HashSet<(int, int)>(r.Convicted.Select(c => (c.Id, c.Gen)));
            var homes = r.Convicted.Select(c => c.Home).ToHashSet();
            var now = sim.People.Where(p => p.Alive).ToList();
            bool Convicted(Npc p) => convictedKeys.Contains((p.Id, p.Generation));
            var housemates = now.Where(x => !Convicted(x) && homes.Contains(x.Home)).ToList();
            var others = now.Where(x => !Convicted(x) && !homes.Contains(x.Home)).ToList();
            r.HousemateCount = housemates.Count; r.OtherCount = others.Count;
            r.Housemates = MeanFinite(housemates.Select(x => MeanTrustIn(x, now)));
            r.Others = MeanFinite(others.Select(x => MeanTrustIn(x, now)));
        }
        return r;
    }

    static string Pct(double x) => double.IsFinite(x) ? x.ToString("F2") : "  n/a";
    static string Trust(double x) => double.IsFinite(x) ? x.ToString("F3") : "  n/a";
    /// A number with an explicit sign ("+0.00" or "-0.81").
    static string Signed(double x, string fmt) => !double.IsFinite(x) ? "n/a" : (x < 0 ? "-" : "+") + Math.Abs(x).ToString(fmt);
    static string Verdict(bool ok) => ok ? "holds" : "fails";

    public void Run(ExpArgs a)
    {
        int days = a.Days, n = a.Seeds.Length;
        var res = new Outcome[n, CondCount];
        // Each run writes only its own slot; the runs are independent and deterministic.
        Parallel.For(0, n * CondCount, i =>
        {
            int s = i / CondCount, c = i % CondCount;
            res[s, c] = Simulate(a.Seeds[s], days, (Cond)c);
        });
        IEnumerable<Outcome> Col(Cond k) => Enumerable.Range(0, n).Select(i => res[i, (int)k]);

        // Per-seed table.
        Console.WriteLine("  seed | town % hungry: A      B      C      D      E    | gap: A      B    | convictions: D   E | R3 trust drop: D      E    | R4 % know both shops: Sat  Mon (B)");
        for (int i = 0; i < n; i++)
        {
            var b = res[i, (int)Cond.B];
            var sunSat = b.Sundays.Count == 0 ? double.NaN : b.Sundays.Average(x => x.Sat);
            var sunMon = b.Sundays.Count == 0 ? double.NaN : b.Sundays.Average(x => x.Mon);
            Console.WriteLine(
                $"  {a.Seeds[i],4} |                  {res[i, (int)Cond.A].Hungry,6:F2} {b.Hungry,6:F2} {res[i, (int)Cond.C].Hungry,6:F2} {res[i, (int)Cond.D].Hungry,6:F2} {res[i, (int)Cond.E].Hungry,6:F2} | " +
                $"{res[i, (int)Cond.A].Gap,7:F2} {b.Gap,7:F2} | {res[i, (int)Cond.D].Convictions,16} {res[i, (int)Cond.E].Convictions,3} | " +
                $"{Trust(res[i, (int)Cond.D].Drop),14} {Trust(res[i, (int)Cond.E].Drop),6} | {Pct(sunSat),25} {Pct(sunMon),5}");
        }
        Console.WriteLine();

        // Means over seeds (town hunger and gaps), pooled values for the verdicts.
        double hA = Col(Cond.A).Average(o => o.Hungry), hB = Col(Cond.B).Average(o => o.Hungry);
        double hC = Col(Cond.C).Average(o => o.Hungry), hD = Col(Cond.D).Average(o => o.Hungry), hE = Col(Cond.E).Average(o => o.Hungry);
        double gapA = Col(Cond.A).Average(o => o.Gap), gapB = Col(Cond.B).Average(o => o.Gap);
        double smallA = Col(Cond.A).Average(o => o.Small), largeA = Col(Cond.A).Average(o => o.Large);
        double smallC = Col(Cond.C).Average(o => o.Small), largeC = Col(Cond.C).Average(o => o.Large);
        var sundayPairs = Col(Cond.B).SelectMany(o => o.Sundays).ToList();
        double satMean = sundayPairs.Count == 0 ? double.NaN : sundayPairs.Average(x => x.Sat);
        double monMean = sundayPairs.Count == 0 ? double.NaN : sundayPairs.Average(x => x.Mon);
        int noConvD = Col(Cond.D).Count(o => o.Convictions == 0), noConvE = Col(Cond.E).Count(o => o.Convictions == 0);
        double dropD = MeanFinite(Col(Cond.D).Select(o => o.Drop)), dropE = MeanFinite(Col(Cond.E).Select(o => o.Drop));

        // Diagnostics (not preregistered).
        Console.WriteLine("  (not preregistered) each stage 10 switch alone, against A (Generalise alone is C):");
        Console.WriteLine("  switch       town % hungry  vs A    gap (pp)  vs A");
        Console.WriteLine($"  {"A (base)",-12} {hA,13:F2}  {"",-5}  {gapA,8:F2}");
        Console.WriteLine($"  {"Generalise",-12} {hC,13:F2}  {Signed(hC - hA, "0.00"),-5}  {Col(Cond.C).Average(o => o.Gap),8:F2}");
        foreach (var (k, name) in new[] { (Cond.Church, "Church"), (Cond.Calendar, "Calendar"), (Cond.MarketDay, "MarketDay"), (Cond.ParishBook, "ParishBook"), (Cond.Signposts, "Signposts") })
        {
            double h = Col(k).Average(o => o.Hungry), g = Col(k).Average(o => o.Gap);
            Console.WriteLine($"  {name,-12} {h,13:F2}  {Signed(h - hA, "0.00"),-5}  {g,8:F2}  {Signed(g - gapA, "0.00")}");
        }
        Console.WriteLine($"  (not preregistered) town % hungry: A {hA:F2}, B {hB:F2}, C {hC:F2}, D {hD:F2}, E {hE:F2}");
        Console.WriteLine($"  (not preregistered) D, crime town: mean convictions per run {Col(Cond.D).Average(o => (double)o.Convictions):F1}, runs with none {noConvD} of {n}; " +
                          $"trust drop (everyone else minus housemates) {Trust(dropD)}");
        Console.WriteLine();

        // Verdicts.
        double reduction = gapA - gapB;
        bool r1 = gapA > 0 && reduction >= ReductionShare * gapA && reduction >= GapMde;
        Console.WriteLine($"  R1 hunger gap (20 smallest minus 20 largest): A {gapA:F2} pp, B {gapB:F2} pp; reduction {reduction:F2} pp = {100 * reduction / gapA:F0}% of A's gap " +
                          $"(needs >= 30% and >= {GapMde} pp)  -> {Verdict(r1)}");

        double dS = smallA - smallC, dL = largeA - largeC, r2Value = dS - dL;
        bool r2 = r2Value >= GapMde;
        Console.WriteLine($"  R2 Generalise alone: drop of 20 smallest {dS:F2} pp, drop of 20 largest {dL:F2} pp, difference {r2Value:F2} pp (needs >= {GapMde})  -> {Verdict(r2)}");

        int runsWithHousemates = Col(Cond.E).Count(o => double.IsFinite(o.Drop));
        bool r3 = dropE >= TrustGap && noConvE < MaxNoConviction;
        Console.WriteLine($"  R3 trust in housemates of the convicted (E, day {days}): others' trust minus housemates' {Trust(dropE)} over {runsWithHousemates} runs with a conviction; " +
                          $"runs of E with no conviction {noConvE} (fails at {MaxNoConviction} or more) (needs >= {TrustGap:F2})  -> {Verdict(r3)}");

        double r4Value = monMean - satMean;
        bool r4 = r4Value >= MassGap;
        Console.WriteLine($"  R4 attendees knowing both food shops (B, {sundayPairs.Count} Sundays): Saturday {Pct(satMean)}%, Monday {Pct(monMean)}%, " +
                          $"Monday minus Saturday {Signed(r4Value, "0.0")} points (needs >= {MassGap})  -> {Verdict(r4)}");

        double d5 = hB - hA;
        bool r5 = Math.Abs(d5) < TownBand;
        Console.WriteLine($"  R5 town hunger B minus A {d5:+0.00;-0.00} pp (A {hA:F2}, B {hB:F2}; needs |d| < {TownBand} pp)  -> {Verdict(r5)}");
    }
}
