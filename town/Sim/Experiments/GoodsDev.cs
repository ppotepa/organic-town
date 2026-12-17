namespace Town.Sim.Experiments;

/// <summary>
/// Stage 15.7 dev check (seeds 1-10, never the registered ones): the full town (Preset=Full) against the full town with
/// goods from work (Goods, Gatherers, Spoilage). Per day, mean over seeds: share of residents hungry and starving (per
/// tick), for both; and for the goods town: made, sold, spoiled and carried per good, grain in granaries and barns, food
/// in shops, days of food, unemployment, deliveries and failed fetches. Extra Name=value settings apply to both towns.
/// </summary>
public sealed class GoodsDev : IExperiment
{
    public string Name => "goods-dev";
    public string Description => "stage 15: full town vs full town with goods from work, day by day (dev seeds)";
    public int[] DefaultSeeds => [1, 2, 3, 4, 5, 6, 7, 8, 9, 10];
    public int DefaultDays => 24;

    sealed class Day
    {
        public double Hungry, Starving, Ticks;                   // resident-ticks
        public double[] Made = new double[TownSim.GoodCount], Sold = new double[TownSim.GoodCount], Spoiled = new double[TownSim.GoodCount];
        public double GranaryGrain, BarnGrain, ShopFood, Transit, Unemployed, Deliveries, FetchFail, People;
    }

    static void Base(TownConfig c) => Presets.ApplyFull(c);
    static void WithGoods(TownConfig c) { Presets.ApplyFull(c); c.Goods = true; c.Gatherers = true; c.Spoilage = true; }

    public void Run(ExpArgs a)
    {
        var baseDays = new Day[a.Days]; var goodsDays = new Day[a.Days];
        for (int d = 0; d < a.Days; d++) { baseDays[d] = new Day(); goodsDays[d] = new Day(); }
        foreach (int seed in a.Seeds)
        {
            Collect(seed, a.Days, Base, baseDays, goods: false);
            Collect(seed, a.Days, WithGoods, goodsDays, goods: true);
            Console.Write($" {seed}");
        }
        Console.WriteLine();
        int k = a.Seeds.Length;
        Console.WriteLine("day | hungry% base  goods | starving% base goods | people | made grain veg fruit forage bread | sold food | spoiled | granary barns shops transit | days-food | unempl% | deliv fetch-fail");
        double hb = 0, hg = 0;
        for (int d = 0; d < a.Days; d++)
        {
            var b = baseDays[d]; var g = goodsDays[d];
            double pb = 100 * b.Hungry / Math.Max(1, b.Ticks), pg = 100 * g.Hungry / Math.Max(1, g.Ticks);
            hb += pb; hg += pg;
            double M(Good x) => g.Made[(int)x] / k;
            double forage = M(Good.Berries) + M(Good.Mushrooms) + M(Good.Herbs);
            double sold = g.Sold.Sum() / k, spoiled = g.Spoiled.Sum() / k;
            double food = (g.ShopFood + g.GranaryGrain) / k;
            double daysFood = sold > 0 ? food / sold : 0;
            Console.WriteLine($"{d + 1,3} | {pb,6:F2} {pg,6:F2} | {100 * b.Starving / Math.Max(1, b.Ticks),5:F2} {100 * g.Starving / Math.Max(1, g.Ticks),5:F2} | {g.People / k,5:F0} | {M(Good.Grain),5:F0} {M(Good.Vegetables),4:F0} {M(Good.Fruit),4:F0} {forage,4:F0} {M(Good.Bread),5:F0} | {sold,5:F0} | {spoiled,5:F0} | {g.GranaryGrain / k,6:F0} {g.BarnGrain / k,5:F0} {g.ShopFood / k,5:F0} {g.Transit / k,4:F0} | {daysFood,5:F1} | {100 * g.Unemployed / k,5:F1} | {g.Deliveries / k,5:F0} {g.FetchFail / k,4:F0}");
        }
        Console.WriteLine($"mean hungry%: base {hb / a.Days:F2}, goods {hg / a.Days:F2} (difference {(hg - hb) / a.Days:+0.00;-0.00} pp)");
    }

    static void Collect(int seed, int days, Action<TownConfig> tweak, Day[] acc, bool goods)
    {
        long lastDeliv = 0, lastFail = 0;
        Experiments.RunTown(seed, days, tweak, (s, t) =>
        {
            int day = (t - 1) / TownClock.TicksPerDay;
            if (day >= days) return;
            var D = acc[day];
            foreach (var n in s.People)
            {
                if (!n.Alive || n.IsStranger) continue;
                D.Ticks++;
                if (n.Hunger >= s.Cfg.HungryAt) D.Hungry++;
                if (n.Hunger >= s.Cfg.StarvingAt) D.Starving++;
            }
            if (t % TownClock.TicksPerDay != TownClock.TicksPerDay - 1) return;   // the last minute of the day, before midnight clears the counters
            D.People += s.People.Count(n => n.Alive && !n.IsStranger);
            if (!goods) return;
            for (int g = 0; g < TownSim.GoodCount; g++) { D.Made[g] += s.MadeToday[g]; D.Sold[g] += s.SoldToday[g]; D.Spoiled[g] += s.SpoiledToday[g]; }
            foreach (var b in s.Map.Buildings)
            {
                if (!b.Placed) continue;
                if (b.Kind == BuildingKind.Granary) D.GranaryGrain += s.InvAt(b.Id, Good.Grain);
                else if (b.Kind == BuildingKind.Farm) D.BarnGrain += s.InvAt(b.Id, Good.Grain);
            }
            foreach (int b in s.FoodShops) D.ShopFood += s.Stock[b];
            for (int g = 0; g < TownSim.GoodCount; g++) D.Transit += s.InTransit((Good)g);
            D.Unemployed += s.UnemploymentRate();
            D.Deliveries += s.Deliveries - lastDeliv; D.FetchFail += s.FetchesFailed - lastFail;
            lastDeliv = s.Deliveries; lastFail = s.FetchesFailed;
        });
    }
}
