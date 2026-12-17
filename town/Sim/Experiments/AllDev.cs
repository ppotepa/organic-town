namespace Town.Sim.Experiments;

/// <summary>
/// Stages 14-19 dev check for the final test phase (seeds 1-10, never the registered ones): the full town of stage 14
/// (Preset=Full) against the full town with every mechanism of stages 15-19 (goods, money, prices, labour, nature,
/// livestock, horses, crafts, wear, mining, festivals, rest days). Per day, mean over seeds: share of residents hungry and
/// starving (per tick), deaths, people; and for the full-economy town: unemployment, price level, money error, the cold,
/// festival attendance, craft sales, herds and the forest. Extra Name=value settings apply to both towns (after the
/// preset), so a switch can be turned off in the second town to find what causes a collapse.
/// </summary>
public sealed class AllDev : IExperiment
{
    public string Name => "all-dev";
    public string Description => "stages 14-19: full town vs full town with every new mechanism, day by day (dev seeds)";
    public int[] DefaultSeeds => [1, 2, 3, 4, 5, 6, 7, 8, 9, 10];
    public int DefaultDays => 24;

    sealed class Day
    {
        public double Hungry, Starving, Ticks, Deaths, People;
        public double Unemployed, PriceLevel, MoneyError, Cold, Festival, CraftSales, Herd, Forest, Wild;
    }

    static void Base(TownConfig c) => Presets.ApplyFull(c);

    /// Every switch of stages 15-19 on top of Full (the barter world is a separate world: off).
    public static void Everything(TownConfig c)
    {
        Presets.ApplyFull(c);
        c.Goods = true; c.Gatherers = true; c.Spoilage = true;
        c.ClosedMoney = true; c.MarketPrices = true; c.PriceMemory = true; c.LabourMarket = true; c.Exchange = true;
        c.LivingForest = true; c.LivingAnimals = true; c.Livestock = true; c.Horses = true;
        c.Crafts = true; c.Wear = true; c.Mining = true;
        c.Festivals = true; c.RestDays = true;
    }

    public void Run(ExpArgs a)
    {
        var baseDays = new Day[a.Days]; var allDays = new Day[a.Days];
        for (int d = 0; d < a.Days; d++) { baseDays[d] = new Day(); allDays[d] = new Day(); }
        foreach (int seed in a.Seeds)
        {
            Collect(seed, a.Days, Base, baseDays, all: false);
            Collect(seed, a.Days, Everything, allDays, all: true);
            Console.Write($" {seed}");
        }
        Console.WriteLine();
        int k = a.Seeds.Length;
        Console.WriteLine("day | hungry% base   all | starving% base   all | deaths base all | people base all | unempl% | price | money-err | cold | festival | craft-sales | herd | forest | wild");
        double hb = 0, hg = 0, sb = 0, sg = 0;
        for (int d = 0; d < a.Days; d++)
        {
            var b = baseDays[d]; var g = allDays[d];
            double pb = 100 * b.Hungry / Math.Max(1, b.Ticks), pg = 100 * g.Hungry / Math.Max(1, g.Ticks);
            double qb = 100 * b.Starving / Math.Max(1, b.Ticks), qg = 100 * g.Starving / Math.Max(1, g.Ticks);
            hb += pb; hg += pg; sb += qb; sg += qg;
            Console.WriteLine($"{d + 1,3} | {pb,6:F2} {pg,6:F2} | {qb,6:F2} {qg,6:F2} | {b.Deaths / k,4:F1} {g.Deaths / k,4:F1} | {b.People / k,4:F0} {g.People / k,4:F0} | {100 * g.Unemployed / k,5:F1} | {g.PriceLevel / k,5:F2} | {g.MoneyError / k,9:E1} | {g.Cold / k,4:F0} | {g.Festival / k,8:F0} | {g.CraftSales / k,11:F0} | {g.Herd / k,4:F0} | {g.Forest / k,6:F0} | {g.Wild / k,4:F0}");
        }
        Console.WriteLine($"mean hungry%: base {hb / a.Days:F2}, all {hg / a.Days:F2} (difference {(hg - hb) / a.Days:+0.00;-0.00} pp); starving%: base {sb / a.Days:F2}, all {sg / a.Days:F2}");
    }

    static void Collect(int seed, int days, Action<TownConfig> tweak, Day[] acc, bool all)
    {
        int lastDeaths = 0; long lastSales = 0;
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
            if (t % TownClock.TicksPerDay != TownClock.TicksPerDay - 1) return;   // the last minute of the day
            D.People += s.People.Count(n => n.Alive && !n.IsStranger);
            D.Deaths += s.Deaths.Count - lastDeaths; lastDeaths = s.Deaths.Count;
            if (!all) return;
            D.Unemployed += s.UnemploymentRate();
            D.PriceLevel += s.PriceLevel;
            D.MoneyError += Math.Abs(s.MoneyError);
            D.Cold += s.ColdToday;
            D.Festival += s.FestivalAttendance;
            D.CraftSales += s.CraftSales - lastSales; lastSales = s.CraftSales;
            foreach (var h in s.Herds) D.Herd += h.Total;
            D.Forest += s.ForestTiles;
            D.Wild += s.Animals.Count(x => !x.Dead);
        });
    }
}
