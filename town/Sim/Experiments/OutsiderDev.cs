namespace Town.Sim.Experiments;

/// <summary>Stage 11.4 dev check on seeds 1-10 (never the registered seeds), 24 days, PeopleCap 110: off / Strangers /
/// Bandits / both. Visits; mean trust in strangers at visits 1, 2, 3 and 4+ (pooled, prediction Z5); strangers with 3 or more
/// visits; raids, repelled, losses, injuries, most defenders; town % hungry (townsfolk only).</summary>
public sealed class OutsiderDev : IExperiment
{
    public string Name => "outsider-dev";
    public string Description => "Stage 11.4 dev check (off, Strangers, Bandits, both): visits, trust in strangers by visit number, raids, repelled, losses, injuries, max defenders, town % hungry; seeds 1-10.";
    public int[] DefaultSeeds => [1, 2, 3, 4, 5, 6, 7, 8, 9, 10];
    public int DefaultDays => 24;

    public void Run(ExpArgs a)
    {
        int k = a.Seeds.Length;
        double ticks = (double)a.Days * TownClock.TicksPerDay;
        Console.WriteLine("  condition   visits  trust@1  @2  @3  @4+   strangers>=3 visits   raids  repelled  food lost  money lost  injuries  max defenders  % hungry");
        foreach (var (label, st, bd) in new[] { ("off", false, false), ("Strangers", true, false), ("Bandits", false, true), ("both", true, true) })
        {
            double visits = 0, raids = 0, rep = 0, food = 0, money = 0, inj = 0, maxDef = 0, hungry = 0, three = 0;
            var trust = new List<double>[4]; for (int i = 0; i < 4; i++) trust[i] = new();
            foreach (int seed in a.Seeds)
            {
                var sim = Experiments.RunTown(seed, a.Days, c => { c.PeopleCap = 110; c.Strangers = st; c.Bandits = bd; });
                visits += sim.StrangerVisits.Count;
                foreach (var (_, visit, t) in sim.StrangerVisits) trust[Math.Min(visit, 4) - 1].Add(t);
                three += sim.StrangerVisits.Where(v => v.Visit >= 3).Select(v => v.Stranger).Distinct().Count();
                raids += sim.Raids; rep += sim.RaidsRepelled; food += sim.RaidFoodLost; money += sim.RaidMoneyLost; inj += sim.RaidInjuries;
                maxDef += sim.MaxDefenders;
                var folk = sim.People.Where(p => p.Alive && !p.IsStranger).ToList();
                hungry += 100 * folk.Average(p => p.Stats.HungryTicks / ticks);
            }
            string T(int i) => trust[i].Count == 0 ? "  -  " : $"{trust[i].Average():F3}";
            Console.WriteLine($"  {label,-10} {visits / k,7:F1}  {T(0)} {T(1)} {T(2)} {T(3)}  {three / k,17:F1}   {raids / k,6:F2}  {rep / k,8:F2}  {food / k,9:F1}  {money / k,10:F1}  {inj / k,8:F1}  {maxDef / k,13:F1}  {hungry / k,8:F2}");
            if (st) Console.WriteLine($"             (visits pooled per number: {trust[0].Count}, {trust[1].Count}, {trust[2].Count}, {trust[3].Count})");
        }
    }
}
