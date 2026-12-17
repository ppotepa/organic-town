namespace Town.Sim.Experiments;

/// <summary>Living animals per species at the end of each day (checks breeding).</summary>
public sealed class WildPop : IExperiment
{
    public string Name => "wild-pop";
    public string Description => "Living deer/boar/wolves at the end of each day.";
    public int[] DefaultSeeds => [1];
    public int DefaultDays => 12;
    public void Run(ExpArgs a)
    {
        foreach (int seed in a.Seeds)
        {
            var line = new System.Text.StringBuilder($"  seed {seed}: ");
            Experiments.RunTown(seed, a.Days, null, (s, t) =>
            {
                if (t % TownClock.TicksPerDay != 0) return;
                int c(Species sp) => s.Animals.Count(x => !x.Dead && x.Species == sp);
                line.Append($"d{t / TownClock.TicksPerDay}:{c(Species.Deer)}/{c(Species.Boar)}/{c(Species.Wolf)} ");
            });
            Console.WriteLine(line);
        }
    }
}
