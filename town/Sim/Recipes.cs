namespace Town.Sim;

/// <summary>
/// Stage 15.1: recipes and production (Cfg.Goods). One tick of work adds goods to the inventory of the worker's own
/// workplace; nothing here moves goods between buildings (carrying is 15.2). Season tables are static functions.
/// </summary>
public sealed partial class TownSim
{
    /// Last tick a baker without grain wrote "no grain" (per NPC id), to log at most once an hour. Not in the hash.
    readonly Dictionary<int, int> _noGrainLogged = new();

    public static double GrainSeasonFactor(Season s) => s switch { Season.Winter => 0.3, Season.Spring => 1.0, Season.Summer => 1.6, _ => 1.3 };
    public static double FruitSeasonFactor(Season s) => s switch { Season.Summer => 1.2, Season.Autumn => 1.5, _ => 0 };
    public static double MushroomSeasonFactor(Season s) => s switch { Season.Spring => 0.5, Season.Summer => 0, Season.Autumn => 1.0, _ => 0.2 };
    public static double BerrySeasonFactor(Season s) => s switch { Season.Summer => 1.0, Season.Autumn => 0.5, _ => 0 };
    public static double HerbSeasonFactor(Season s) => s switch { Season.Spring or Season.Summer => 1.0, _ => 0 };

    /// What a farmer grows: by the farmer, not the farm (lead, after the first goods-dev run: farms by id gave a third of the
    /// farmers to vegetables in the big town, 126 a day for 400 people). Farms are mixed; CropOf is only the farm's first crop.
    public Good CropFor(Npc n) => Cfg.Horses && n.Id % 4 == 2 && !(Cfg.Crafts && n.Id % 5 == 4) ? Good.Hay : Cfg.Crafts && n.Id % 5 == 4 ? Good.Barley : (n.Id & 1) == 0 ? Good.Grain : Good.Vegetables;   // 18.6: with Crafts every fifth farmer grows barley

    partial void RecipesInit()
    {
        int f = 0;
        CropOf = new Good[Map.Buildings.Count];
        var granaries = new List<int>();
        for (int b = 0; b < Map.Buildings.Count; b++)
        {
            var k = Map.Buildings[b].Kind;
            if (k == BuildingKind.Farm) CropOf[b] = (f++ % 2 == 0) ? Good.Grain : Good.Vegetables;
            else if (k == BuildingKind.Bakery) AddInv(b, Good.Grain, 20);
            else if (k == BuildingKind.Granary) granaries.Add(b);
        }
        foreach (int b in granaries) AddInv(b, Good.Grain, 3.0 * Cfg.People / granaries.Count);
    }

    partial void GoodsWork(Npc n, double workFactor)
    {
        double wf = workFactor;
        int b = n.Work;
        if (b < 0 || b >= Map.Buildings.Count) return;
        var kind = Map.Buildings[b].Kind;
        bool seasons = Cfg.Seasons;
        var s = seasons ? Season : Season.Spring;
        switch (n.Job)
        {
            case Job.Farmer when kind == BuildingKind.Farm:
                if (CropFor(n) == Good.Hay)
                    AddInv(b, Good.Hay, Cfg.GrainPerFarmerTick * wf * (seasons ? GrainSeasonFactor(s) : 1), made: true);   // 17.4
                else if (CropFor(n) == Good.Barley)
                    AddInv(b, Good.Barley, Cfg.GrainPerFarmerTick * wf * (seasons ? GrainSeasonFactor(s) : 1), made: true);   // 18.6
                else if (CropFor(n) == Good.Grain)
                    AddInv(b, Good.Grain, Cfg.GrainPerFarmerTick * wf * (seasons ? GrainSeasonFactor(s) : 1), made: true);
                else
                    AddInv(b, Good.Vegetables, Cfg.VegPerFarmerTick * wf * (seasons ? ProduceFactor() : 1), made: true);
                break;
            case Job.Orchardist when kind == BuildingKind.Orchard:
                AddInv(b, Good.Fruit, Cfg.FruitPerTick * wf * (seasons ? FruitSeasonFactor(s) : 1), made: true);
                break;
            case Job.Gatherer when kind == BuildingKind.ForagerHut:
                {
                    double r = Cfg.ForagePerTick * wf;
                    if (!seasons)
                    {
                        AddInv(b, Good.Mushrooms, r, made: true);
                        AddInv(b, Good.Berries, r, made: true);
                        AddInv(b, Good.Herbs, Cfg.HerbsPerTick * wf, made: true);
                        break;
                    }
                    AddInv(b, Good.Mushrooms, r * MushroomSeasonFactor(s), made: true);
                    AddInv(b, Good.Berries, r * BerrySeasonFactor(s), made: true);
                    AddInv(b, Good.Herbs, Cfg.HerbsPerTick * wf * HerbSeasonFactor(s), made: true);
                    break;
                }
            case Job.Baker when kind == BuildingKind.Bakery:
                {
                    double want = Cfg.BreadPerBakerTick * wf;
                    double per = Math.Max(1e-9, Cfg.GrainPerBread);
                    double grain = TakeInv(b, Good.Grain, want * per);
                    double loaves = grain / per;
                    double added = AddInv(b, Good.Bread, loaves, made: true);
                    if (added < loaves) AddInv(b, Good.Grain, (loaves - added) * per);   // shop full: give back the grain
                    if (grain < 1e-9)
                    {
                        if (!_noGrainLogged.TryGetValue(n.Id, out int last) || Tick - last >= 60)
                        {
                            _noGrainLogged[n.Id] = Tick;
                            n.AddEvent(new NpcEvent(Tick, EventKind.Worked, "no grain", -1, b));
                        }
                    }
                    break;
                }
        }
    }
}
