namespace Town.Sim.Experiments;

/// <summary>
/// Stage 8b, O.3: the organic town grows (Cfg.Growth). Usage: exp growth-dev [--seeds 1-10] [--days 24].
/// Three switch sets, each run per seed: lots placed by kind, houses at the end, mean living residents per house, town
/// hungry %, jobless adults at the end, and the mean distance from the centre of the new buildings against the old houses.
/// </summary>
public sealed class GrowthDev : IExperiment
{
    public string Name => "growth-dev";
    public string Description => "Stage 8b O.3: the organic town grows (lots placed as plots, houses and workshops).";
    public int[] DefaultSeeds => [1, 2, 3, 4, 5, 6, 7, 8, 9, 10];
    public int DefaultDays => 24;

    static readonly (string Label, Action<TownConfig> Set)[] Conditions =
    [
        ("Organic Growth Construction", c => { c.Organic = true; c.Growth = true; c.Construction = true; }),
        ("Organic Growth Families Births PeopleCap=200 LifeYearDays=2", c =>
        {
            c.Organic = true; c.Growth = true; c.Families = true; c.Births = true; c.PeopleCap = 200; c.LifeYearDays = 2;
        }),
        ("Organic Growth NewJobs", c => { c.Organic = true; c.Growth = true; c.NewJobs = true; }),
    ];

    /// One row: the numbers of one seed under one switch set.
    readonly record struct Row(int Plots, int Houses, int Workshops, int HousesEnd, double ResPerHouse, double Hungry,
                               int Jobless, double DistNew, double DistOld);

    static Row Measure(TownSim sim, int days)
    {
        var map = sim.Map;
        var isNew = new bool[map.Buildings.Count];
        foreach (int id in sim.PlacedLots) isNew[id] = true;

        int housesEnd = 0;
        double sumNew = 0, sumOld = 0;
        int nNew = 0, nOld = 0;
        foreach (var b in map.Buildings)
        {
            double d = Math.Sqrt((b.DoorX - map.CentreX) * (b.DoorX - map.CentreX) + (b.DoorY - map.CentreY) * (b.DoorY - map.CentreY));
            if (isNew[b.Id]) { sumNew += d; nNew++; }
            else if (b.Kind == BuildingKind.House) { sumOld += d; nOld++; }
            if (b.Kind == BuildingKind.House) housesEnd++;
        }

        int housed = sim.People.Count(p => p.Alive && p.Home >= 0 && map.Buildings[p.Home].Kind == BuildingKind.House);
        double ticks = (double)days * TownClock.TicksPerDay;
        var alive = sim.People.Where(p => p.Alive).ToList();
        double hungry = alive.Count == 0 ? 0 : 100 * alive.Average(p => p.Stats.HungryTicks / ticks);
        int jobless = alive.Count(p => p.Job == Job.None && (p.Age < 0 || p.Age >= 16));

        return new Row(sim.LotPlots, sim.LotHouses, sim.LotWorkshops, housesEnd,
                       housesEnd == 0 ? 0 : (double)housed / housesEnd, hungry, jobless,
                       nNew == 0 ? double.NaN : sumNew / nNew, nOld == 0 ? double.NaN : sumOld / nOld);
    }

    public void Run(ExpArgs a)
    {
        int n = Math.Max(1, a.Seeds.Length);
        foreach (var (label, set) in Conditions)
        {
            Console.WriteLine();
            Console.WriteLine($"  Condition: {label}  ({a.Days} days)");
            Console.WriteLine($"  {"seed",-5} {"plots",6} {"houses",7} {"worksh",7} {"houses end",11} {"res/house",10} {"hungry%",8} {"jobless",8} {"dist new",9} {"dist old",9}");
            var sum = new double[7];
            int nNew = 0, nOld = 0;
            double sumNew = 0, sumOld = 0;
            foreach (int seed in a.Seeds)
            {
                var r = Measure(Experiments.RunTown(seed, a.Days, set), a.Days);
                Console.WriteLine($"  {seed,-5} {r.Plots,6} {r.Houses,7} {r.Workshops,7} {r.HousesEnd,11} {r.ResPerHouse,10:F2} {r.Hungry,8:F2} {r.Jobless,8} {r.DistNew,9:F1} {r.DistOld,9:F1}");
                sum[0] += r.Plots; sum[1] += r.Houses; sum[2] += r.Workshops; sum[3] += r.HousesEnd; sum[4] += r.ResPerHouse;
                sum[5] += r.Hungry; sum[6] += r.Jobless;
                if (!double.IsNaN(r.DistNew)) { sumNew += r.DistNew; nNew++; }
                if (!double.IsNaN(r.DistOld)) { sumOld += r.DistOld; nOld++; }
            }
            Console.WriteLine($"  {"mean",-5} {sum[0] / n,6:F1} {sum[1] / n,7:F1} {sum[2] / n,7:F1} {sum[3] / n,11:F1} {sum[4] / n,10:F2} {sum[5] / n,8:F2} {sum[6] / n,8:F1} {(nNew == 0 ? double.NaN : sumNew / nNew),9:F1} {(nOld == 0 ? double.NaN : sumOld / nOld),9:F1}");
        }
    }
}
