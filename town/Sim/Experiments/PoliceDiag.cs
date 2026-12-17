namespace Town.Sim.Experiments;

/// <summary>Stage 9 diagnostic (not preregistered): why do thefts rise with police? Thefts by the culprit's job (guard or
/// not) and by whether the culprit had been in jail before, crime town vs the same without police; jail days.</summary>
public sealed class PoliceDiag : IExperiment
{
    public string Name => "police-diag";
    public string Description => "Stage 9 diagnostic: thefts by guards, by former prisoners, and by others, with and without police.";
    public int[] DefaultSeeds => [1, 2, 3, 4, 5, 6, 7, 8, 9, 10];
    public int DefaultDays => 24;

    public void Run(ExpArgs a)
    {
        Console.WriteLine("condition     thefts/run  by guards  by ex-prisoners  others  thieves  jail days/run  guards' hunger %  town hungry %");
        foreach (var (name, police) in new[] { ("crime", true), ("no police", false) })
        {
            double th = 0, byG = 0, byEx = 0, oth = 0, thieves = 0, jail = 0, gh = 0, gt = 0, town = 0;
            foreach (int seed in a.Seeds)
            {
                var released = new Dictionary<int, int>();   // id -> first tick out of jail (read only by id lookups)
                var sim = Experiments.RunTown(seed, a.Days, cfg => { CrimeRuns.Crime(cfg); cfg.Police = police; }, (s, t) =>
                {
                    if (t % 10 != 0) return;
                    foreach (var p in s.People)
                    {
                        if (!p.Alive) continue;
                        if (p.JailUntil > t && !released.ContainsKey(p.Id)) released[p.Id] = p.JailUntil;
                        if (p.Job == Job.Guard) { gt++; if (p.Hunger >= s.Cfg.HungryAt) gh++; }
                    }
                });
                var who = new SortedSet<int>();
                foreach (var inc in sim.Incidents)
                {
                    if (inc.Kind == IncidentKind.Fight) continue;
                    th++; who.Add(inc.Culprit);
                    var c = sim.People[inc.Culprit];
                    if (c.Job == Job.Guard) byG++;
                    else if (released.TryGetValue(inc.Culprit, out int outAt) && inc.Tick >= outAt) byEx++;
                    else oth++;
                }
                thieves += who.Count; jail += sim.JailDays;
                town += 100 * sim.People.Where(p => p.Alive).Average(p => p.Stats.HungryTicks / (a.Days * (double)TownClock.TicksPerDay));
            }
            int k = a.Seeds.Length;
            Console.WriteLine($"{name,-12}  {th / k,10:F1}  {byG / k,9:F1}  {byEx / k,15:F1}  {oth / k,6:F1}  {thieves / k,7:F1}  {jail / k,13:F1}  {100 * gh / Math.Max(1, gt),16:F1}  {town / k,13:F2}");
        }
    }
}
