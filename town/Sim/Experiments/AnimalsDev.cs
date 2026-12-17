namespace Town.Sim.Experiments;

/// <summary>
/// Stage 12.3 dev: the animal switches on dev seeds. Usage: exp animals-dev [--seeds 1-10] [--days 24].
/// Conditions: off (all four off); old (Breeding + WarnOnly, the stage 5 failure); +prey (+ PreyBreeding);
/// +shy (+ WolvesShy); all four.
/// </summary>
public sealed class AnimalsDev : IExperiment
{
    public string Name => "animals-dev";
    public string Description => "Stage 12.3: animal switches (Breeding WarnOnly PreyBreeding WolvesShy): town hunger, injuries per day, deer end/start, wolves alive, hunts joined.";
    public int[] DefaultSeeds => [1, 2, 3, 4, 5, 6, 7, 8, 9, 10];
    public int DefaultDays => 24;

    static readonly (string Name, Action<TownConfig> Apply)[] Conditions =
    [
        ("all four off", AnimalRuns.Off),
        ("Breeding+WarnOnly", AnimalRuns.Old),
        ("+ PreyBreeding", c => { AnimalRuns.Old(c); c.PreyBreeding = true; }),
        ("+ WolvesShy", c => { AnimalRuns.Old(c); c.WolvesShy = true; }),
        ("all four", AnimalRuns.Town),
    ];

    public void Run(ExpArgs a)
    {
        int n = a.Seeds.Length, k = Conditions.Length;
        var res = new AnimalRuns.RunOut[n, k];
        Parallel.For(0, n * k, i => res[i / k, i % k] = AnimalRuns.Simulate(a.Seeds[i / k], a.Days, Conditions[i % k].Apply));
        Console.WriteLine("  condition          town % hungry  injuries/day  hunts joined/day  deer end/start (mean)  wolves alive (runs with >=1 / total, mean)");
        for (int c = 0; c < k; c++)
        {
            var col = Enumerable.Range(0, n).Select(i => res[i, c]).ToList();
            Console.WriteLine($"  {Conditions[c].Name,-18} {col.Average(o => o.Hungry),13:F2}  {col.Average(o => o.InjuriesPerDay),12:F2}  " +
                              $"{col.Average(o => o.HuntsPerDay),16:F2}  {col.Average(o => o.DeerRatio),21:F2}  {col.Count(o => o.Wolves > 0)}/{n}, {col.Average(o => (double)o.Wolves):F1}");
        }
        Console.WriteLine();
        Console.WriteLine("  deer end/start per seed (columns as the conditions above); wolves alive in brackets");
        for (int i = 0; i < n; i++)
        {
            Console.Write($"  seed {a.Seeds[i],4}:");
            for (int c = 0; c < k; c++) Console.Write($"  {res[i, c].DeerRatio,5:F2} [{res[i, c].Wolves}]");
            Console.WriteLine();
        }
    }
}

/// <summary>Shared by animals-dev and animals-check: the conditions and one run.</summary>
internal static class AnimalRuns
{
    internal static void Off(TownConfig c) { c.Breeding = c.WarnOnly = c.PreyBreeding = c.WolvesShy = false; }
    internal static void Old(TownConfig c) { Off(c); c.Breeding = c.WarnOnly = true; }
    /// The animal town: defaults plus Breeding WarnOnly PreyBreeding WolvesShy.
    internal static void Town(TownConfig c) { Old(c); c.PreyBreeding = c.WolvesShy = true; }

    internal sealed class RunOut
    {
        public double Hungry, InjuriesPerDay, HuntsPerDay, DeerRatio;
        public int Wolves;
    }

    internal static RunOut Simulate(int seed, int days, Action<TownConfig> apply)
    {
        var r = new RunOut();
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
        });
        var per = alive.Values.Where(v => v.Alive > 0).ToList();
        r.Hungry = per.Count == 0 ? 0 : 100 * per.Average(v => (double)v.Hungry / v.Alive);
        r.InjuriesPerDay = sim.Injuries / (double)days;
        r.HuntsPerDay = sim.People.Sum(p => (double)p.Stats.HuntsJoined) / days;
        int startDeer = sim.Cfg.DeerHerds * sim.Cfg.DeerPerHerd;
        r.DeerRatio = startDeer == 0 ? 0 : (double)sim.Animals.Count(x => !x.Dead && x.Species == Species.Deer) / startDeer;
        r.Wolves = sim.Animals.Count(x => !x.Dead && x.Species == Species.Wolf);
        return r;
    }
}
