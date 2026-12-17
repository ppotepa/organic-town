namespace Town.Sim.Experiments;

/// <summary>
/// Stage 9.6, the registered test of the crime town: predictions C1-C7 of PREDICTIONS.md, section "Predictions (seeds
/// 111-120, Minimal brain, 24 days)". Usage: exp crime-check [--seeds 111-120] [--days 24] [Name=value ...].
/// Conditions per seed: A base (stage 9 switches off); B crime town (Theft Fights Witnesses Police Court Conscience
/// TheoryOfMind); C B with Police off; D B with PoliceVisible off; E B + Dogs.
/// Thefts are incidents of a theft kind (pantry, shop, pickpocket); fights are not thefts. A theft is counted for the
/// NPC who did it (Id and Generation). Town hunger is EconomyCheck's measure. C4 reads trust from the TrustIn table
/// (as InstitutionsCheck does), since TownSim.TrustOf is private.
/// </summary>
public sealed class CrimeCheck : IExperiment
{
    public string Name => "crime-check";
    public string Description => "Stage 9 predictions C1-C7 of the crime town: thefts vs impatience and hunger, deterrence, testimony clarity, trust in thieves, hunger, feuds, dogs.";
    public int[] DefaultSeeds => [111, 112, 113, 114, 115, 116, 117, 118, 119, 120];
    public int DefaultDays => 24;

    // The thresholds of PREDICTIONS.md (stage 9).
    const double CorrMin = 0.15;         // C1: r must exceed this for both measures
    const double DeterrenceShare = 0.5;  // C2: invisible deterrence at most this share of visible
    const double ClarityRatio = 2.0;     // C3: wrong rate of low clarity over high clarity
    const int ClarityGroupMin = 20;      // C3: testimonies needed in each group
    const double TrustGap = 0.05;        // C4
    const double TownBand = 2.0;         // C5, pp
    const double FeudRatio = 1.5;        // C6
    const double DogMde = 5.3;           // C7, injuries a day: TownSim.Injuries (animal injuries), the measure exp noise took the MDE from

    /// The conditions, in the order of their enum values (the result table is indexed by them).
    enum Cond { A, B, C, D, E }
    const int CondCount = 5;
    static readonly Action<TownConfig>[] Conditions =
        [CrimeRuns.Base, CrimeRuns.Crime, CrimeRuns.NoPolice, CrimeRuns.Invisible, CrimeRuns.Dogs];

    static double Pearson(IEnumerable<(double X, double Y)> pts)
    {
        var a = pts.Where(p => double.IsFinite(p.X) && double.IsFinite(p.Y)).ToList();
        if (a.Count < 2) return double.NaN;
        double mx = a.Average(p => p.X), my = a.Average(p => p.Y);
        double sxy = 0, sxx = 0, syy = 0;
        foreach (var (x, y) in a)
        {
            sxy += (x - mx) * (y - my); sxx += (x - mx) * (x - mx); syy += (y - my) * (y - my);
        }
        return sxx == 0 || syy == 0 ? double.NaN : sxy / Math.Sqrt(sxx * syy);
    }

    static double MeanFinite(IEnumerable<double> xs)
    {
        var f = xs.Where(double.IsFinite).ToList();
        return f.Count == 0 ? double.NaN : f.Average();
    }

    static string Verdict(bool ok) => ok ? "holds" : "fails";

    public void Run(ExpArgs a)
    {
        int days = a.Days, n = a.Seeds.Length;
        var res = new CrimeRuns.RunOut[n, CondCount];
        // Each run writes only its own slot; the runs are independent and deterministic.
        Parallel.For(0, n * CondCount, i =>
        {
            int s = i / CondCount, c = i % CondCount;
            res[s, c] = CrimeRuns.Simulate(a.Seeds[s], days, Conditions[c]);
        });
        IEnumerable<CrimeRuns.RunOut> Col(Cond k) => Enumerable.Range(0, n).Select(i => res[i, (int)k]);

        // Per-seed table.
        Console.WriteLine("  seed | thefts: B     C     D     E | fights B | arrests B | convictions B (right/wrong) | town % hungry: A      B");
        for (int i = 0; i < n; i++)
        {
            var b = res[i, (int)Cond.B];
            Console.WriteLine(
                $"  {a.Seeds[i],4} | {b.Thefts,13} {res[i, (int)Cond.C].Thefts,5} {res[i, (int)Cond.D].Thefts,5} {res[i, (int)Cond.E].Thefts,5} | " +
                $"{b.Fights,8} | {b.Arrests,9} | {b.Convictions,10} ({b.ConvictionsRight}/{b.ConvictionsWrong}) | " +
                $"{res[i, (int)Cond.A].Hungry,20:F2} {b.Hungry,6:F2}");
        }
        Console.WriteLine();

        // Condition means.
        Console.WriteLine("  condition          town % hungry  thefts/run  fights/run  injuries/day  arrests/run  convictions/run (right/wrong)");
        foreach (var (k, name) in new[] { (Cond.A, "A base"), (Cond.B, "B crime"), (Cond.C, "C no police"), (Cond.D, "D invisible"), (Cond.E, "E + dogs") })
        {
            Console.WriteLine($"  {name,-18} {Col(k).Average(o => o.Hungry),13:F2}  {Col(k).Average(o => (double)o.Thefts),10:F2}  " +
                              $"{Col(k).Average(o => (double)o.Fights),10:F2}  {Col(k).Average(o => o.InjuriesPerDay),12:F2}  " +
                              $"{Col(k).Average(o => (double)o.Arrests),11:F2}  {Col(k).Average(o => (double)o.Convictions),15:F2} " +
                              $"({Col(k).Sum(o => o.ConvictionsRight)}/{Col(k).Sum(o => o.ConvictionsWrong)} pooled)");
        }
        Console.WriteLine($"  (B: convictions in total {Col(Cond.B).Sum(o => o.Convictions)}, testimonies in total {Col(Cond.B).Sum(o => o.Testimonies)})");
        Console.WriteLine();

        // Verdicts.
        // C1: one point per NPC alive at the end, pooled over B's runs.
        var pts = Col(Cond.B).SelectMany(o => o.Npcs).ToList();
        double rImp = Pearson(pts.Select(p => (p.Impatience, p.Thefts)));
        double rHun = Pearson(pts.Select(p => (p.HungryShare, p.Thefts)));
        bool c1 = rImp > CorrMin && rHun > CorrMin;
        Console.WriteLine($"  C1 thefts per NPC: vs impatience r = {rImp:F3}, vs share of time hungry r = {rHun:F3} " +
                          $"({pts.Count} NPCs alive at the end, pooled over B; both need r > {CorrMin})  -> {Verdict(c1)}");

        // C2: means per run.
        double thA = Col(Cond.A).Average(o => (double)o.Thefts);
        double thB = Col(Cond.B).Average(o => (double)o.Thefts), thC = Col(Cond.C).Average(o => (double)o.Thefts);
        double thD = Col(Cond.D).Average(o => (double)o.Thefts);
        double visible = thC - thB, invisible = thC - thD;
        bool c2 = visible > 0 && invisible <= DeterrenceShare * visible;
        Console.WriteLine($"  C2 deterrence per run: visible (C - B) {visible:F2} thefts, invisible (C - D) {invisible:F2} thefts " +
                          $"(thefts per run: A {thA:F2}, B {thB:F2}, C {thC:F2}, D {thD:F2}; needs visible > 0 and invisible <= 0.5 x visible)  -> {Verdict(c2)}");

        // C3: testimonies in B, pooled over runs.
        int lowN = Col(Cond.B).Sum(o => o.LowN), lowW = Col(Cond.B).Sum(o => o.LowWrong);
        int highN = Col(Cond.B).Sum(o => o.HighN), highW = Col(Cond.B).Sum(o => o.HighWrong);
        double rateLow = lowN == 0 ? double.NaN : (double)lowW / lowN;
        double rateHigh = highN == 0 ? double.NaN : (double)highW / highN;
        double ratio = !(highN > 0) || !(lowN > 0) ? double.NaN
                     : highW > 0 ? rateLow / rateHigh
                     : lowW > 0 ? double.PositiveInfinity : double.NaN;
        bool c3 = ratio >= ClarityRatio && lowN >= ClarityGroupMin && highN >= ClarityGroupMin;
        Console.WriteLine($"  C3 naming an innocent, pooled over B: clarity < 0.3: {lowW} wrong of {lowN} ({100 * rateLow:F1}%); " +
                          $"clarity >= 0.3: {highW} of {highN} ({100 * rateHigh:F1}%); ratio {ratio:F2} " +
                          $"(needs >= {ClarityRatio} and >= {ClarityGroupMin} in each group)  -> {Verdict(c3)}");

        // C4: day-N trust in living NPCs, pooled over B's runs: those who stole at least once against those who never did.
        var trust = Col(Cond.B).SelectMany(o => o.TrustPoints).Where(p => double.IsFinite(p.Trust)).ToList();
        int stoleN = trust.Count(p => p.Stole), neverN = trust.Count(p => !p.Stole);
        double trustStole = MeanFinite(trust.Where(p => p.Stole).Select(p => p.Trust));
        double trustNever = MeanFinite(trust.Where(p => !p.Stole).Select(p => p.Trust));
        double gap4 = trustNever - trustStole;
        bool c4 = gap4 >= TrustGap;
        Console.WriteLine($"  C4 trust in X on day {days}, pooled over B: stole at least once {trustStole:F3} (n {stoleN}), never stole {trustNever:F3} (n {neverN}); " +
                          $"never minus stole {gap4:+0.000;-0.000} (needs >= {TrustGap:F2})  -> {Verdict(c4)}");

        // C5.
        double hA = Col(Cond.A).Average(o => o.Hungry), hB = Col(Cond.B).Average(o => o.Hungry);
        double d5 = hB - hA;
        bool c5 = Math.Abs(d5) < TownBand;
        Console.WriteLine($"  C5 town % hungry B minus A {d5:+0.00;-0.00} pp (A {hA:F2}, B {hB:F2}; needs |d| < {TownBand} pp)  -> {Verdict(c5)}");

        // C6: pairs with mutual affinity below -0.5, pooled over B's runs, on day N/2 (day 12 of 24) and day N.
        long feud12 = Col(Cond.B).Sum(o => (long)o.FeudMid), feud24 = Col(Cond.B).Sum(o => (long)o.FeudEnd);
        bool c6 = feud12 == 0 ? feud24 == 0 : feud24 <= FeudRatio * feud12;
        int mid = days / 2;   // day 12 of 24
        string c6Note = feud12 == 0 ? $" (day {mid} is 0: holds only if day {days} is also 0)" : "";
        Console.WriteLine($"  C6 feud pairs (mutual affinity < -0.5), pooled over B: day {mid} {feud12}, day {days} {feud24} " +
                          $"(needs day {days} <= {FeudRatio} x day {mid}){c6Note}  -> {Verdict(c6)}");

        // C7.
        double injB = Col(Cond.B).Average(o => o.InjuriesPerDay), injE = Col(Cond.E).Average(o => o.InjuriesPerDay);
        double c7Value = injB - injE;
        bool c7 = c7Value >= DogMde;
        Console.WriteLine($"  C7 injuries per day: B {injB:F2}, E {injE:F2}, B minus E {c7Value:+0.00;-0.00} (needs >= {DogMde})  -> {Verdict(c7)}");
    }
}

/// <summary>Shared by crime-check and crime-diag: the conditions, one run, and what a run counts.</summary>
internal static class CrimeRuns
{
    /// Clarity below this is a poor encoding (C3).
    internal const double ClarityCut = 0.3;

    /// Stage 9 switches all off (the base).
    internal static void Base(TownConfig c)
    {
        c.Theft = c.Fights = c.Witnesses = c.Police = c.Court = c.Conscience = c.TheoryOfMind = false;
        c.Bribes = c.Vigilantes = c.Dogs = false;
        c.PoliceVisible = true;
    }

    /// The crime town: defaults plus Theft Fights Witnesses Police Court Conscience TheoryOfMind.
    internal static void Crime(TownConfig c)
    {
        Base(c);
        c.Theft = c.Fights = c.Witnesses = c.Police = c.Court = c.Conscience = c.TheoryOfMind = true;
    }

    internal static void NoPolice(TownConfig c) { Crime(c); c.Police = false; }
    internal static void Invisible(TownConfig c) { Crime(c); c.PoliceVisible = false; }
    internal static void Dogs(TownConfig c) { Crime(c); c.Dogs = true; }
    internal static void Bribes(TownConfig c) { Crime(c); c.Bribes = true; }
    internal static void Vigilantes(TownConfig c) { Crime(c); c.Vigilantes = true; }

    /// What one run counts. Thefts are the incidents of the theft kinds; the per-NPC and trust lists are for the living at the end.
    internal sealed class RunOut
    {
        public double Hungry;                                                  // town % hungry (EconomyCheck's measure)
        public int Thefts;
        public readonly int[] TheftsByKind = new int[3];                       // PantryTheft, ShopTheft, Pickpocket
        public long Fights, Injuries;
        public double InjuriesPerDay;
        public long Arrests, ArrestsRight, ArrestsWrong, Convictions, ConvictionsRight, ConvictionsWrong, Bribes;
        public long VigilanteActs, VigilanteWrong;
        public int Testimonies, WrongNamings, LowN, LowWrong, HighN, HighWrong;
        public int FeudMid, FeudEnd;                                           // pairs with mutual affinity below -0.5
        public readonly List<(double Impatience, double Thefts, double HungryShare)> Npcs = new();
        public readonly List<(bool Stole, double Trust)> TrustPoints = new();
    }

    /// Mean trust of the other living NPCs in x (Topic.Stock); the default is TrustStart for an unchecked entry.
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

    internal static RunOut Simulate(int seed, int days, Action<TownConfig> apply)
    {
        var r = new RunOut();
        double ticks = (double)days * TownClock.TicksPerDay;
        int midTick = (days / 2) * TownClock.TicksPerDay;   // day 12 of 24
        var alive = new Dictionary<(int, int), (long Alive, long Hungry)>();
        var sim = Experiments.RunTown(seed, days, apply, (s, t) =>
        {
            foreach (var p in s.People)
            {
                if (!p.Alive) continue;
                var key = (p.Id, p.Generation);
                alive.TryGetValue(key, out var v);
                alive[key] = (v.Alive + 1, v.Hungry + (p.Hunger >= s.Cfg.HungryAt ? 1 : 0));
            }
            if (t == midTick) r.FeudMid = s.FeudPairs();
        });
        var per = alive.Values.Where(v => v.Alive > 0).ToList();
        r.Hungry = per.Count == 0 ? 0 : 100 * per.Average(v => (double)v.Hungry / v.Alive);
        r.FeudEnd = sim.FeudPairs();

        // Thefts, by the culprit as (Id, Generation) at the time of the theft.
        var thefts = new Dictionary<(int, int), int>();
        foreach (var inc in sim.Incidents)
        {
            if (inc.Kind == IncidentKind.Fight) continue;
            r.Thefts++; r.TheftsByKind[(int)inc.Kind]++;
            var key = (inc.Culprit, inc.CulpritGen);
            thefts.TryGetValue(key, out int k);
            thefts[key] = k + 1;
        }

        var living = sim.People.Where(p => p.Alive).ToList();
        foreach (var x in living)
        {
            thefts.TryGetValue((x.Id, x.Generation), out int n);
            r.Npcs.Add((1 - x.Patience, n, x.Stats.HungryTicks / ticks));
            r.TrustPoints.Add((n > 0, MeanTrustIn(x, living)));
        }

        r.Fights = sim.Fights;
        r.Injuries = sim.Injuries;
        r.InjuriesPerDay = sim.Injuries / (double)days;
        r.Arrests = sim.Arrests; r.ArrestsRight = sim.ArrestsRight; r.ArrestsWrong = sim.ArrestsWrong;
        r.Convictions = sim.Convictions; r.ConvictionsRight = sim.ConvictionsRight; r.ConvictionsWrong = sim.ConvictionsWrong;
        r.Bribes = sim.Bribes;
        r.VigilanteActs = sim.VigilanteActs; r.VigilanteWrong = sim.VigilanteWrong;
        foreach (var t in sim.Testimonies)
        {
            r.Testimonies++;
            if (!t.Right) r.WrongNamings++;
            if (t.Clarity < ClarityCut) { r.LowN++; if (!t.Right) r.LowWrong++; }
            else { r.HighN++; if (!t.Right) r.HighWrong++; }
        }
        return r;
    }
}
