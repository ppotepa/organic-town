namespace Town.Sim.Experiments;

/// <summary>Development check of legends on seeds 1-10 (never the registered seeds): stories made and told, stories that
/// outlive their witnesses, drift of the believed day, and how many stories the smallest and largest memories hold.</summary>
public sealed class LegendDev : IExperiment
{
    public string Name => "legend-dev";
    public string Description => "Dev check of legends on seeds 1-10: stories made and told, stories outliving witnesses, mean drift, stories known by the 20 smallest vs 20 largest memories.";
    public int[] DefaultSeeds => [1, 2, 3, 4, 5, 6, 7, 8, 9, 10];
    public int DefaultDays => 24;

    public void Run(ExpArgs a)
    {
        Console.WriteLine("  seed  made  told  outlive  drift(d)  known20-small  known20-large");
        double made = 0, told = 0, outlive = 0, drift = 0, small = 0, large = 0;
        foreach (int seed in a.Seeds)
        {
            var sim = Experiments.RunTown(seed, a.Days, c => { c.Legends = true; c.LifeYearDays = 2; });
            double known20Small = sim.People.Take(20).Average(p => (double)StoriesKnown(p));
            double known20Large = sim.People.TakeLast(20).Average(p => (double)StoriesKnown(p));
            int outliving = sim.StoriesOutlivingWitnesses();
            double meanDrift = sim.MeanDriftDays();
            Console.WriteLine($"  {seed,4}  {sim.StoriesMade,4}  {sim.StoriesTold,4}  {outliving,7}  {meanDrift,8:0.00}  {known20Small,14:0.00}  {known20Large,13:0.00}");
            made += sim.StoriesMade; told += sim.StoriesTold; outlive += outliving;
            drift += meanDrift; small += known20Small; large += known20Large;
        }
        int k = a.Seeds.Length;
        Console.WriteLine($"  mean {made / k,4:0.0}  {told / k,4:0.0}  {outlive / k,7:0.0}  {drift / k,8:0.00}  {small / k,14:0.00}  {large / k,13:0.00}");
    }

    /// Story memories held by one NPC.
    static int StoriesKnown(Npc p)
    {
        int n = 0;
        for (int i = 0; i < p.Mem.Count; i++)
            if (p.Mem.Items[i].Kind == MemoKind.Story) n++;
        return n;
    }
}
