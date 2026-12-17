namespace Town.Sim.Experiments;

/// <summary>Diagnostics after the stage 5 test (not preregistered): each world switch alone against all off.</summary>
public sealed class WorldDiag : IExperiment
{
    public string Name => "world-diag";
    public string Description => "After T1-T6: each stage 5 switch alone vs all off: hunger, injuries, deer, hunts.";
    public int[] DefaultSeeds => [71, 72, 73, 74, 75];
    public int DefaultDays => 12;

    public void Run(ExpArgs a)
    {
        var rows = new (string, Action<TownConfig>)[]
        {
            ("all off", c => { }),
            ("prices", c => c.DynamicPrices = true),
            ("seasons", c => c.Seasons = true),
            ("board", c => c.Board = true),
            ("breeding", c => c.Breeding = true),
            ("warn-only", c => c.WarnOnly = true),
            ("breeding + warn-only", c => { c.Breeding = true; c.WarnOnly = true; }),
            ("life cycle", c => c.LifeCycle = true),
            ("prices+seasons+board+life", c => { c.DynamicPrices = c.Seasons = c.Board = c.LifeCycle = true; }),
        };
        double ticks = (double)a.Days * TownClock.TicksPerDay;
        foreach (var (label, tw) in rows)
        {
            double hungry = 0, inj = 0, deer = 0, wolves = 0, hunts = 0;
            foreach (int seed in a.Seeds)
            {
                var sim = Experiments.RunTown(seed, a.Days, c =>
                {
                    c.DynamicPrices = c.Seasons = c.Board = c.Breeding = c.WarnOnly = c.LifeCycle = false;
                    tw(c);
                });
                hungry += sim.People.Average(n => n.Stats.HungryTicks / ticks);
                inj += sim.Injuries / (double)a.Days;
                deer += sim.Animals.Count(x => !x.Dead && x.Species == Species.Deer);
                wolves += sim.Animals.Count(x => !x.Dead && x.Species == Species.Wolf);
                hunts += sim.People.Sum(n => n.Stats.HuntsJoined) / (double)a.Days;
            }
            int k = a.Seeds.Length;
            Console.WriteLine($"  {label,-22} hungry {100 * hungry / k,5:F2}%  injuries/day {inj / k,5:F2}  hunts joined/day {hunts / k,5:F1}  at the end: deer {deer / k,4:F1} wolves {wolves / k,4:F1}");
        }
    }
}
