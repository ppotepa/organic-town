namespace Town.Sim.Experiments;

/// <summary>
/// The registered test of stage 7 (family and generations), predictions F1, F2, F3, F5 and F6 of PREDICTIONS.md.
/// Seeds 91-100, 24 days. "Family town" = all stage 7 switches on; "Base" = them off. Both: LifeYearDays 2, PeopleCap 200.
/// F4 is measured by `evolution`.
/// </summary>
public sealed class FamilyCheck : IExperiment
{
    public string Name => "family-check";
    public string Description => "Stage 7 predictions F1-F3, F5, F6: children vs newcomers, stories, grief, population, hunger.";
    public int[] DefaultSeeds => [91, 92, 93, 94, 95, 96, 97, 98, 99, 100];
    public int DefaultDays => 24;

    /// One person: an (Id, Generation) that holds a place in the town. Its ticks are counted while it lives there.
    sealed class Person
    {
        public int Id, Gen;
        public int Born = -1;                  // BornTick: >= 0 for children, -1 for founders and newcomers
        public int Seen = -1;                  // the first hourly sample at which it was seen (newcomers' arrival)
        public long AliveTicks, HungryTicks;
        public bool Known;                     // knows every food shop (checked hourly)
        public double HoursToKnow = double.PositiveInfinity;   // F1; +inf = never
    }

    /// Follows one run: every tick (alive and hungry ticks) and every hour (F1 knowledge; valence and generation by hour).
    sealed class Tracker
    {
        public readonly List<Person> People = new();     // every person seen in this run
        public readonly double[][] Valence;              // by hour index (tick / 60): everyone's Emo.V
        public readonly int[][] Gen;                     // by hour index: everyone's Generation
        Person?[] _current = [];                         // by slot id: the person who holds it now

        public Tracker(int days)
        {
            Valence = new double[days * 24 + 1][];
            Gen = new int[days * 24 + 1][];
        }

        /// Called after every tick (RunTown's everyTick).
        public void Observe(TownSim sim, int t)
        {
            if (_current.Length < sim.Cap) Array.Resize(ref _current, sim.Cap);
            bool hour = t % 60 == 0;
            if (hour)
            {
                int k = t / 60;
                Valence[k] = sim.People.Select(p => p.Emo.V).ToArray();
                Gen[k] = sim.People.Select(p => p.Generation).ToArray();
            }
            foreach (var n in sim.People)
            {
                if (!n.Alive) continue;
                var p = _current[n.Id];
                if (p is null || p.Gen != n.Generation)
                {
                    p = new Person { Id = n.Id, Gen = n.Generation, Born = n.BornTick };
                    _current[n.Id] = p;
                    People.Add(p);
                }
                p.AliveTicks++;
                if (n.Hunger >= sim.Cfg.HungryAt) p.HungryTicks++;
                if (!hour) continue;
                if (p.Seen < 0) p.Seen = t;
                if (!p.Known && sim.FoodShops.All(b => n.Mem.KnowsPlace(b)))
                {
                    p.Known = true;
                    p.HoursToKnow = (t - (p.Born >= 0 ? p.Born : p.Seen)) / 60.0;
                }
            }
        }
    }

    static (TownSim Sim, Tracker Tr) Simulate(int seed, int days, bool family)
    {
        var tr = new Tracker(days);
        var sim = Experiments.RunTown(seed, days, c =>
        {
            c.LifeYearDays = 2; c.PeopleCap = 200;
            if (family)
                c.Sexes = c.Families = c.Births = c.Graves = c.Mourning = c.Inheritance = c.Evolution = c.BrainCost = c.Legends = true;
        }, tr.Observe);
        return (sim, tr);
    }

    /// Town % hungry: for each person who lived, hungry ticks / ticks alive; the mean over people, times 100.
    static double HungryPercent(Tracker tr)
    {
        double sum = 0; int n = 0;
        foreach (var p in tr.People)
            if (p.AliveTicks > 0) { sum += (double)p.HungryTicks / p.AliveTicks; n++; }
        return n == 0 ? 0 : 100 * sum / n;
    }

    /// The same hunger, pooled: all hungry ticks over all alive ticks, in percent (for comparison only).
    static double HungryPooled(IEnumerable<Tracker> trs)
    {
        long hungry = 0, alive = 0;
        foreach (var tr in trs)
            foreach (var p in tr.People) { hungry += p.HungryTicks; alive += p.AliveTicks; }
        return alive == 0 ? 0 : 100.0 * hungry / alive;
    }

    static double Median(List<double> v)
    {
        if (v.Count == 0) return double.NaN;
        var s = v.OrderBy(x => x).ToList();
        return s.Count % 2 == 1 ? s[s.Count / 2] : (s[s.Count / 2 - 1] + s[s.Count / 2]) / 2;
    }

    static string Hours(double h) => double.IsInfinity(h) ? "inf" : h.ToString("F1");

    /// F3 for one run: per death, the mourners' mean valence over the 24 h after minus the 48 h before, and over the
    /// second day after minus the 48 h before; a mourner counts while it is the same person (generation) as before.
    static (double First, double Second, int Deaths, int Skipped) Grief(TownSim sim, Tracker tr, int hours)
    {
        var V = tr.Valence; var G = tr.Gen;
        double first = 0, second = 0; int deaths = 0, skipped = 0;
        foreach (var r in sim.GraveList)
        {
            int kd = (r.DiedTick + 59) / 60;                 // the first hourly sample at or after the death
            if (kd - 48 < 1 || kd + 47 > hours) { skipped++; continue; }
            double pre = 0, post1 = 0, post2 = 0; int np = 0, n1 = 0, n2 = 0;
            foreach (int m in r.Mourners)
            {
                if (m >= G[kd - 1].Length) continue;
                int gen0 = G[kd - 1][m];
                for (int k = kd - 48; k < kd; k++) if (m < G[k].Length && G[k][m] == gen0) { pre += V[k][m]; np++; }
                for (int k = kd; k < kd + 24; k++) if (m < G[k].Length && G[k][m] == gen0) { post1 += V[k][m]; n1++; }
                for (int k = kd + 24; k < kd + 48; k++) if (m < G[k].Length && G[k][m] == gen0) { post2 += V[k][m]; n2++; }
            }
            if (np == 0 || n1 == 0 || n2 == 0) { skipped++; continue; }
            first += post1 / n1 - pre / np;
            second += post2 / n2 - pre / np;
            deaths++;
        }
        return deaths == 0 ? (0, 0, 0, skipped) : (first / deaths, second / deaths, deaths, skipped);
    }

    public void Run(ExpArgs a)
    {
        int days = a.Days, hours = days * 24;
        var famHungry = new List<double>(); var baseHungry = new List<double>();
        var famLiving = new List<int>();
        var stories = new List<int>();
        var famRuns = new List<(TownSim Sim, Tracker Tr)>();
        var baseRuns = new List<Tracker>();

        Console.WriteLine("  seed | family town: living births deaths stories hungry% | base: living births deaths hungry%");
        foreach (int seed in a.Seeds)
        {
            var (fs, ft) = Simulate(seed, days, true);
            var (bs, bt) = Simulate(seed, days, false);
            famRuns.Add((fs, ft)); baseRuns.Add(bt);
            int fl = fs.People.Count(p => p.Alive), bl = bs.People.Count(p => p.Alive);
            int st = fs.StoriesOutlivingWitnesses();
            double fh = HungryPercent(ft), bh = HungryPercent(bt);
            famLiving.Add(fl); stories.Add(st); famHungry.Add(fh); baseHungry.Add(bh);
            Console.WriteLine($"  {seed,4} | {fl,17} {fs.Births,6} {fs.Deaths.Count,6} {st,7} {fh,7:F2} | {bl,5} {bs.Births,6} {bs.Deaths.Count,6} {bh,7:F2}");
        }

        // F1: children (BornTick >= 0) vs newcomers (BornTick < 0, Generation > 0), hours to know every food shop; pooled.
        var kids = new List<double>(); var newcomers = new List<double>(); int newUnseen = 0;
        foreach (var (_, tr) in famRuns)
            foreach (var p in tr.People)
            {
                if (p.Born >= 0) kids.Add(p.HoursToKnow);
                else if (p.Gen > 0) { if (p.Seen >= 0) newcomers.Add(p.HoursToKnow); else newUnseen++; }
            }
        double medKid = Median(kids), medNew = Median(newcomers);
        int neverKid = kids.Count(double.IsInfinity), neverNew = newcomers.Count(double.IsInfinity);
        bool f1 = kids.Count >= 5 && newcomers.Count >= 5 && medKid < medNew;

        // F2: stories still known after all their witnesses are dead, at the end of the run.
        int storyRuns = stories.Count(s => s > 0);

        // F3: grief, pooled over all deaths of all family runs.
        double g1 = 0, g2 = 0; int gDeaths = 0, gSkipped = 0;
        foreach (var (sim, tr) in famRuns)
        {
            var (f, s, d, k) = Grief(sim, tr, hours);
            g1 += f * d; g2 += s * d; gDeaths += d; gSkipped += k;
        }
        double shift1 = gDeaths > 0 ? g1 / gDeaths : 0, shift2 = gDeaths > 0 ? g2 / gDeaths : 0;
        bool f3 = gDeaths > 0 && shift1 <= -0.05 && shift2 < 0;

        // F5: living count at the end, every family run.
        bool f5 = famLiving.All(l => l >= 70 && l <= 160);

        // F6: town hunger, family minus base (pooled mean over runs).
        double hFam = famHungry.Count > 0 ? famHungry.Average() : 0, hBase = baseHungry.Count > 0 ? baseHungry.Average() : 0;
        double hDiff = hFam - hBase;
        bool f6 = Math.Abs(hDiff) < 2;

        Console.WriteLine();
        Console.WriteLine($"  children (born in town) n={kids.Count}, median hours to know all food shops {Hours(medKid)} (never {neverKid});"
            + $" newcomers n={newcomers.Count}, median {Hours(medNew)} (never {neverNew}; {newUnseen} unseen, excluded)");
        Console.WriteLine($"  mourners' valence, first day after minus 2 days before {shift1:+0.0000;-0.0000}; second day after minus 2 days before {shift2:+0.0000;-0.0000}; over {gDeaths} deaths ({gSkipped} skipped: window outside the run)");
        Console.WriteLine($"  town % hungry (F6 metric: hungry ticks / ticks alive per person, averaged over people, then over runs): family {hFam:F2}, base {hBase:F2}, difference {hDiff:+0.00;-0.00} pp");
        Console.WriteLine($"  same, pooled (all hungry ticks / all alive ticks, for comparison only): family {HungryPooled(famRuns.Select(r => r.Tr)):F2}, base {HungryPooled(baseRuns):F2}");
        Console.WriteLine();
        Console.WriteLine($"  F1 children's median {Hours(medKid)} h vs newcomers' median {Hours(medNew)} h (needs children < newcomers, both >= 5 people; n={kids.Count}, {newcomers.Count})  -> {(f1 ? "holds" : "fails")}");
        Console.WriteLine($"  F2 runs with a story outliving its witnesses: {storyRuns} of {stories.Count} (needs >= 7)  -> {(storyRuns >= 7 ? "holds" : "fails")}");
        Console.WriteLine($"  F3 first day {shift1:+0.0000;-0.0000} (needs <= -0.05), second day {shift2:+0.0000;-0.0000} (needs < 0)  -> {(f3 ? "holds" : "fails")}");
        Console.WriteLine($"  F5 living at end {string.Join(", ", famLiving)} (needs 70..160 in every run)  -> {(f5 ? "holds" : "fails")}");
        Console.WriteLine($"  F6 |family - base| hungry {Math.Abs(hDiff):F2} pp (needs < 2)  -> {(f6 ? "holds" : "fails")}");
    }
}
