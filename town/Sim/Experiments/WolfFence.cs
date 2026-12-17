namespace Town.Sim.Experiments;

/// <summary>Do predators still get stuck behind fences and chase forever? Compares AnimalPathfinding on and off.</summary>
public sealed class WolfFence : IExperiment
{
    public string Name => "wolf-fence";
    public string Description => "Stuck and endless chases of wolves and boars, with and without animal pathfinding.";
    public int[] DefaultSeeds => [11, 12, 13, 14, 15];
    public int DefaultDays => 10;

    public void Run(ExpArgs a)
    {
        Console.WriteLine("switch  stuck min/predator/day  longest chase (min)  chases/day  deer killed by wolves/day  injuries/day  wolf hunger");
        foreach (bool on in new[] { false, true })
        {
            double stuck = 0, longest = 0, chases = 0, kills = 0, inj = 0, hunger = 0;
            foreach (int seed in a.Seeds)
            {
                int n = 0;
                int[,] hist = null!; int[] len = null!, histN = null!; bool[] chasing = null!;
                long stuckTicks = 0, chaseCount = 0, longestRun = 0, hungSamples = 0; double hungSum = 0; int preds = 0;
                var sim = Experiments.RunTown(seed, a.Days, c => c.AnimalPathfinding = on, (s, t) =>
                {
                    if (hist == null)
                    {
                        n = s.Animals.Count; hist = new int[n, 6]; len = new int[n]; histN = new int[n]; chasing = new bool[n];
                        preds = s.Animals.Count(x => x.Species != Species.Deer);
                    }
                    foreach (var an in s.Animals)
                    {
                        int i = an.Id;
                        bool ch = !an.Dead && an.State is AnimalState.Chasing or AnimalState.Attacking && an.Target >= 0;
                        if (!ch) { chasing[i] = false; len[i] = 0; histN[i] = 0; }
                        else
                        {
                            int d = an.State == AnimalState.Chasing ? Math.Abs(s.Animals[an.Target].X - an.X) + Math.Abs(s.Animals[an.Target].Y - an.Y)
                                                                    : Math.Abs(s.People[an.Target].X - an.X) + Math.Abs(s.People[an.Target].Y - an.Y);
                            if (!chasing[i]) { chasing[i] = true; chaseCount++; }
                            len[i]++;
                            if (len[i] > longestRun) longestRun = len[i];
                            int k = histN[i];
                            if (k >= 5 && d > 1 && d >= hist[i, (k - 5) % 6]) stuckTicks++;
                            hist[i, k % 6] = d; histN[i] = k + 1;
                        }
                        if (an.Species == Species.Wolf && t % 10 == 0) { hungSum += an.Brain.Hunger; hungSamples++; }
                    }
                });
                double days = a.Days;
                stuck += stuckTicks / (double)Math.Max(1, preds) / days;
                longest += longestRun; chases += chaseCount / days;
                kills += sim.AnimalDeaths.Count(d => d.Species == Species.Deer && d.Cause.StartsWith("killed by Wolf")) / days;
                inj += sim.Injuries / days;
                hunger += hungSum / Math.Max(1, hungSamples);
            }
            int ks = a.Seeds.Length;
            Console.WriteLine($"{(on ? "on" : "off"),-6}  {stuck / ks,8:F1}  {longest / ks,18:F0}  {chases / ks,16:F1}  {kills / ks,14:F2}  {inj / ks,16:F1}  {hunger / ks,10:F3}");
        }
    }
}

/// <summary>Behaviour-preserving check: with the switch off the state hash must equal the one before the change.</summary>
