namespace Town.Sim.Experiments;

/// <summary>
/// Stage 11.6, the registered test of the health town: predictions Z1-Z6 of PREDICTIONS.md, section "Predictions (seeds
/// 131-140, Minimal brain, 24 days)". Usage: exp health-check [--seeds 131-140] [--days 24] [Name=value ...].
/// Conditions per seed: A base (stage 11 switches off); H health town (Contagion Doctor Remedies Alcohol Nightmares
/// Strangers; Bandits Fires Floods off); N H with Nightmares off (Z4); X H + the crime town of stage 9 (Z3).
/// Diagnostics (not preregistered): A + each stage 11 switch alone.
/// PeopleCap is 110 in every condition: Strangers need room in the people pool.
/// Z1 pools all NPCs of H (as ContagionDev does; strangers excluded). Z2 is the share holding a
/// false remedy belief in the pooled 20 smallest and 20 largest memories alive on day N (FalseRemedyShare on the pooled
/// sets). Z4 is NightmareDev's measure. Town hunger is EconomyCheck's measure. Z5 reads the visits of 11.4 (StrangerVisits).
/// </summary>
public sealed class HealthCheck : IExperiment
{
    public string Name => "health-check";
    public string Description => "Stage 11 predictions Z1-Z6 of the health town: infection and extraversion, false remedies, drunk witnesses, nightmares, trust in strangers, hunger.";
    public int[] DefaultSeeds => [131, 132, 133, 134, 135, 136, 137, 138, 139, 140];
    public int DefaultDays => 24;

    // The thresholds of PREDICTIONS.md (stage 11).
    const double ExtraversionR = 0.15;   // Z1: r must exceed this
    const double FalseRemedyPoints = 10; // Z2, percentage points
    const double DrunkRatio = 1.5;       // Z3: wrong-naming rate of drunk over sober witnesses
    const int DrunkGroupMin = 20;        // Z3: testimonies needed in each group
    const double DrunkCut = 0.3;         // Z3: intoxication above this is drunk
    const double FearPoints = 5;         // Z4: fear at 7:00 (0-100), NightmareDev's measure
    const double HungerBand = 2.0;       // Z6, pp

    /// Strangers need room in the people pool (PeopleCap); set in every condition so that only the switches differ.
    const int PeopleCapHealth = 110;

    /// The stage 11 switches, for the diagnostics.
    static readonly (string Name, Action<TownConfig> On)[] Stage11 =
    [
        ("Contagion", c => c.Contagion = true),
        ("Doctor", c => c.Doctor = true),
        ("Remedies", c => c.Remedies = true),
        ("Alcohol", c => c.Alcohol = true),
        ("Nightmares", c => c.Nightmares = true),
        ("Strangers", c => c.Strangers = true),
        ("Bandits", c => c.Bandits = true),
        ("Fires", c => c.Fires = true),
        ("Floods", c => c.Floods = true),
    ];

    /// The conditions, in order; the indices below are used by Run.
    const int CondA = 0, CondH = 1, CondN = 2, CondX = 3;
    static readonly List<(string Label, Action<TownConfig> Apply)> Conditions = BuildConditions();

    static List<(string Label, Action<TownConfig> Apply)> BuildConditions()
    {
        var list = new List<(string Label, Action<TownConfig> Apply)>
        {
            ("A base", Stage11Off),
            ("H health", HealthTown),
            ("N health, no nightmares", HealthNoNightmares),
            ("X health + crime", HealthCrime),
        };
        foreach (var (name, on) in Stage11)
            list.Add(($"A + {name}", c => { Stage11Off(c); on(c); }));
        return list;
    }

    /// Stage 11 switches all off, the same PeopleCap as the health town.
    static void Stage11Off(TownConfig c)
    {
        c.Contagion = c.Doctor = c.Remedies = c.Alcohol = c.Nightmares = c.Strangers = false;
        c.Bandits = c.Fires = c.Floods = false;
        c.PeopleCap = PeopleCapHealth;
    }

    /// The health town: defaults plus Contagion Doctor Remedies Alcohol Nightmares Strangers.
    static void HealthTown(TownConfig c)
    {
        Stage11Off(c);
        c.Contagion = c.Doctor = c.Remedies = c.Alcohol = c.Nightmares = c.Strangers = true;
    }

    static void HealthNoNightmares(TownConfig c) { HealthTown(c); c.Nightmares = false; }

    /// The health town plus the crime town of stage 9 (CrimeRuns.Crime).
    static void HealthCrime(TownConfig c) { HealthTown(c); CrimeRuns.Crime(c); }

    /// One run, as the measures need it.
    sealed class RunOut
    {
        public double Hungry;                                                    // town % hungry (EconomyCheck's measure)
        public long Infections, DoctorVisits, RemedyTries, Drinks, Nightmares;
        public int PeakSick;
        public readonly List<(double E, bool Infected)> Ext = new();             // Z1: every NPC at the end
        public List<Npc>? Small, Large;                                          // Z2: 20 smallest and largest memories alive at the end (H only)
        public double FearSum;                                                   // Z4: fear at 7:00 on victim-mornings
        public long FearN;
        public readonly List<(bool Drunk, bool Wrong)> Testimonies = new();      // Z3 (X only): drunk at the testimony, wrong naming
        public readonly List<(int Stranger, int Visit, double Trust)> Visits = new();   // Z5: townsfolk's mean trust at each visit's start
    }

    static RunOut Simulate(int seed, int days, Action<TownConfig> apply, bool keepNpcs)
    {
        var r = new RunOut();
        double ticks = (double)days * TownClock.TicksPerDay;
        var alive = new Dictionary<(int, int), (long Alive, long Hungry)>();
        // Z4 as in NightmareDev: per NPC, the injury count seen and the tick of the last injury (any cause).
        var seen = new Dictionary<Npc, (long Injuries, int Hurt)>();
        int seenTestimonies = 0;
        var sim = Experiments.RunTown(seed, days, apply, (s, t) =>
        {
            bool morning = t % TownClock.TicksPerDay == 7 * 60;
            foreach (var p in s.People)
            {
                if (!seen.TryGetValue(p, out var v)) v = (0, int.MinValue / 2);
                if (p.Stats.Injuries > v.Injuries) v.Hurt = t;
                v.Injuries = p.Stats.Injuries;
                seen[p] = v;
                if (!p.Alive || !IsTownsfolk(p)) continue;
                var key = (p.Id, p.Generation);
                alive.TryGetValue(key, out var h);
                alive[key] = (h.Alive + 1, h.Hungry + (p.Hunger >= s.Cfg.HungryAt ? 1 : 0));
                if (!morning) continue;
                if (t - v.Hurt <= TownClock.TicksPerDay) { r.FearSum += p.D.Safety; r.FearN++; }
            }
            // Z3: each new testimony, with the witness's intoxication at the tick it was added.
            for (; seenTestimonies < s.Testimonies.Count; seenTestimonies++)
            {
                var tm = s.Testimonies[seenTestimonies];
                var witness = s.People[tm.Witness];   // Npc.Id is the index in People
                r.Testimonies.Add((witness.Intox > DrunkCut, !tm.Right));
            }
        });

        var per = alive.Values.Where(v => v.Alive > 0).ToList();
        r.Hungry = per.Count == 0 ? 0 : 100 * per.Average(v => (double)v.Hungry / v.Alive);
        r.Infections = sim.Infections;
        r.PeakSick = sim.PeakSick;
        r.DoctorVisits = sim.DoctorVisits;
        r.RemedyTries = sim.RemedyTries;
        r.Drinks = sim.DrinksMinutes;
        r.Nightmares = sim.NightmaresHad;
        r.Visits.AddRange(sim.StrangerVisits);
        foreach (var p in sim.People)
            if (IsTownsfolk(p)) r.Ext.Add((p.P.E, p.EverInfected));
        if (keepNpcs)
        {
            var ppl = sim.People.Where(p => p.Alive && IsTownsfolk(p)).OrderBy(p => p.Mem.Capacity).ThenBy(p => p.Id).ToList();
            r.Small = ppl.Take(20).ToList();
            r.Large = ppl.TakeLast(20).ToList();
        }
        return r;
    }

    /// The town's own people: not the visiting strangers of 11.4 (they are left out of every town measure).
    static bool IsTownsfolk(Npc n) => !n.IsStranger;

    static double Pearson(IReadOnlyList<(double X, double Y)> pts)
    {
        if (pts.Count < 2) return double.NaN;
        double mx = pts.Average(p => p.X), my = pts.Average(p => p.Y);
        double sxy = 0, sxx = 0, syy = 0;
        foreach (var (x, y) in pts)
        {
            sxy += (x - mx) * (y - my); sxx += (x - mx) * (x - mx); syy += (y - my) * (y - my);
        }
        return sxx == 0 || syy == 0 ? double.NaN : sxy / Math.Sqrt(sxx * syy);
    }

    static string Verdict(bool ok) => ok ? "holds" : "fails";

    const double StrangerTrustGain = 0.05;   // Z5
    const int StrangersMin = 20;              // Z5: strangers with three visits needed, pooled

    /// Z5: the townsfolk's mean trust in a stranger at the start of its third visit minus at its first, pooled over the
    /// strangers of all H runs that came three times (each stranger once per run).
    static void Z5(List<RunOut> hs)
    {
        double sum1 = 0, sum3 = 0; int n = 0;
        foreach (var o in hs)
            foreach (int s in o.Visits.Select(v => v.Stranger).Distinct().OrderBy(x => x))
            {
                var v1 = o.Visits.Where(v => v.Stranger == s && v.Visit == 1).Select(v => v.Trust).ToList();
                var v3 = o.Visits.Where(v => v.Stranger == s && v.Visit == 3).Select(v => v.Trust).ToList();
                if (v1.Count == 0 || v3.Count == 0) continue;
                sum1 += v1[0]; sum3 += v3[0]; n++;
            }
        double d = n > 0 ? (sum3 - sum1) / n : double.NaN;
        bool z5 = n >= StrangersMin && d >= StrangerTrustGain;
        Console.WriteLine($"  Z5 trust in a stranger, third visit minus first: {(n > 0 ? sum3 / n : double.NaN):F3} - {(n > 0 ? sum1 / n : double.NaN):F3} = {d:+0.000;-0.000} " +
                          $"over {n} strangers with three visits (needs >= {StrangerTrustGain} and >= {StrangersMin} strangers)  -> {Verdict(z5)}");
    }

    public void Run(ExpArgs a)
    {
        int days = a.Days, n = a.Seeds.Length, k = Conditions.Count;
        var res = new RunOut[n, k];
        // Each run writes only its own slot; the runs are independent and deterministic.
        Parallel.For(0, n * k, i =>
        {
            int s = i / k, c = i % k;
            res[s, c] = Simulate(a.Seeds[s], days, Conditions[c].Apply, c == CondH);
        });
        IEnumerable<RunOut> Col(int c) => Enumerable.Range(0, n).Select(i => res[i, c]);

        Console.WriteLine($"  PeopleCap = {PeopleCapHealth} in every condition: Strangers need room in the people pool, so it is set for all of them.");
        Console.WriteLine();

        // Condition means.
        Console.WriteLine("  condition                  infections  peak sick  doctor visits  remedy tries  drinks/run  nightmares/run  town % hungry");
        for (int c = 0; c < k; c++)
        {
            var col = Col(c).ToList();
            Console.WriteLine($"  {Conditions[c].Label,-26} {col.Average(o => (double)o.Infections),10:F1} {col.Average(o => (double)o.PeakSick),10:F1} " +
                              $"{col.Average(o => (double)o.DoctorVisits),14:F1} {col.Average(o => (double)o.RemedyTries),13:F1} " +
                              $"{col.Average(o => (double)o.Drinks),11:F0} {col.Average(o => (double)o.Nightmares),15:F1} {col.Average(o => o.Hungry),14:F2}");
        }
        Console.WriteLine();

        // Z1: extraversion against ever infected, pooled over H's NPCs.
        var hs = Col(CondH).ToList();
        var pts1 = hs.SelectMany(o => o.Ext).Select(p => (p.E, p.Infected ? 1.0 : 0.0)).ToList();
        double r1 = Pearson(pts1);
        bool z1 = r1 > ExtraversionR;
        Console.WriteLine($"  Z1 extraversion vs ever infected, pooled over H ({pts1.Count} NPCs, {pts1.Count(p => p.Item2 > 0)} infected): " +
                          $"r = {r1:F3} (needs > {ExtraversionR})  -> {Verdict(z1)}");

        // Z2: false remedy share on day N, pooled 20 smallest minus 20 largest memories over H's runs.
        var small = hs.Where(o => o.Small != null).SelectMany(o => o.Small!).ToList();
        var large = hs.Where(o => o.Large != null).SelectMany(o => o.Large!).ToList();
        double shareSmall = TownSim.FalseRemedyShare(small), shareLarge = TownSim.FalseRemedyShare(large);
        double gap2 = 100 * (shareSmall - shareLarge);
        bool z2 = gap2 >= FalseRemedyPoints;
        Console.WriteLine($"  Z2 false remedy share on day {days}, pooled over H: 20 smallest {100 * shareSmall:F1}%, 20 largest {100 * shareLarge:F1}%, " +
                          $"small minus large {gap2:+0.0;-0.0} points (needs >= {FalseRemedyPoints})  -> {Verdict(z2)}");

        // Z3: drunk against sober witnesses' wrong namings, pooled over X's runs.
        var tm = Col(CondX).SelectMany(o => o.Testimonies).ToList();
        int drunkN = tm.Count(t => t.Drunk), soberN = tm.Count(t => !t.Drunk);
        int drunkW = tm.Count(t => t.Drunk && t.Wrong), soberW = tm.Count(t => !t.Drunk && t.Wrong);
        double rateD = drunkN == 0 ? double.NaN : (double)drunkW / drunkN;
        double rateS = soberN == 0 ? double.NaN : (double)soberW / soberN;
        double ratio3 = !(drunkN > 0) || !(soberN > 0) ? double.NaN
                      : soberW > 0 ? rateD / rateS
                      : drunkW > 0 ? double.PositiveInfinity : double.NaN;
        bool z3 = ratio3 >= DrunkRatio && drunkN >= DrunkGroupMin && soberN >= DrunkGroupMin;
        Console.WriteLine($"  Z3 naming an innocent, pooled over X: drunk (intoxication > {DrunkCut}) {drunkW} wrong of {drunkN} ({100 * rateD:F1}%); " +
                          $"sober {soberW} of {soberN} ({100 * rateS:F1}%); ratio {ratio3:F2} " +
                          $"(needs >= {DrunkRatio} and >= {DrunkGroupMin} in each group)  -> {Verdict(z3)}");

        // Z4: fear at 7:00 on victim-mornings, H minus N.
        var nh = Col(CondN).ToList();
        double fearH = hs.Sum(o => o.FearSum) / Math.Max(1, hs.Sum(o => o.FearN));
        double fearN = nh.Sum(o => o.FearSum) / Math.Max(1, nh.Sum(o => o.FearN));
        double gap4 = fearH - fearN;
        bool z4 = gap4 >= FearPoints;
        Console.WriteLine($"  Z4 fear at 7:00 on victim-mornings: with Nightmares (H) {fearH:F2} ({hs.Sum(o => o.FearN)} mornings), " +
                          $"without (N) {fearN:F2} ({nh.Sum(o => o.FearN)}); H minus N {gap4:+0.00;-0.00} (needs >= {FearPoints})  -> {Verdict(z4)}");

        Z5(hs);

        // Z6: town hunger, H minus A.
        double hA = Col(CondA).Average(o => o.Hungry), hH = hs.Average(o => o.Hungry);
        double d6 = hH - hA;
        bool z6 = Math.Abs(d6) < HungerBand;
        Console.WriteLine($"  Z6 town % hungry H minus A {d6:+0.00;-0.00} pp (A {hA:F2}, H {hH:F2}; needs |d| < {HungerBand} pp)  -> {Verdict(z6)}");
    }
}
