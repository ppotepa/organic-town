namespace Town.Sim.Experiments;

/// <summary>Development check of plots and construction (stage 8.2) on seeds 1-10 (never the registered seeds).</summary>
public sealed class ConstructionDev : IExperiment
{
    public string Name => "construction-dev";
    public string Description => "Dev check of plots and house building on seeds 1-10: counters, materials, first house, hunger, residents.";
    public int[] DefaultSeeds => [1, 2, 3, 4, 5, 6, 7, 8, 9, 10];
    public int DefaultDays => 24;

    static double HungryPct(TownSim s, int ticks) => s.People.Average(n => (double)n.Stats.HungryTicks) / ticks * 100;

    static void Row(ExpArgs a, string label, bool bank)
    {
        int ticks = a.Days * TownClock.TicksPerDay;
        double bought = 0, opened = 0, built = 0, wood = 0, stone = 0, hungry = 0, hungryOff = 0, resAll = 0, resBuilt = 0;
        int firstSum = 0, firstRuns = 0, builtRuns = 0;
        foreach (int seed in a.Seeds)
        {
            var off = Experiments.RunTown(seed, a.Days, c => c.Bank = bank);
            hungryOff += HungryPct(off, ticks);
            var sim = Experiments.RunTown(seed, a.Days, c => { c.NewJobs = true; c.Plots = true; c.Construction = true; c.Bank = bank; });
            bought += sim.PlotsBought; opened += sim.SitesOpened; built += sim.HousesBuilt;
            wood += sim.Wood; stone += sim.Stone; hungry += HungryPct(sim, ticks);
            if (sim.FirstHouseDay > 0) { firstSum += sim.FirstHouseDay; firstRuns++; }
            var houses = sim.Map.OfKind(BuildingKind.House).ToList();
            resAll += houses.Average(h => (double)sim.People.Count(n => n.Alive && n.Home == h.Id));
            var done = sim.Sites.Where(s => s.Done).Select(s => s.Plot).ToList();
            if (done.Count > 0) { builtRuns++; resBuilt += done.Average(p => (double)sim.People.Count(n => n.Alive && n.Home == p)); }
        }
        int k = a.Seeds.Length;
        Console.WriteLine($"  {label,-10} plots bought {bought / k:F1}  sites opened {opened / k:F1}  houses built {built / k:F1}  " +
                          $"wood {wood / k:F1} stone {stone / k:F1}  first house day {(firstRuns > 0 ? (double)firstSum / firstRuns : 0):F1} ({firstRuns}/{k} runs)");
        Console.WriteLine($"  {"",-10} hungry {hungry / k:F2}% vs off {hungryOff / k:F2}%  residents/house {resAll / k:F2}  per built house {(builtRuns > 0 ? resBuilt / builtRuns : 0):F2}");
    }

    public void Run(ExpArgs a)
    {
        Row(a, "no bank", false);
        Row(a, "with bank", true);
    }
}
