namespace Town.Sim;

/// <summary>
/// Stage 15.5: goods spoil day by day, and a granary keeps a reserve of grain for the winter (Cfg.Goods and Cfg.Spoilage).
/// At midnight each good in each building loses a fixed share (bread a third, grain almost nothing). In autumn and winter
/// a baker may take from a granary only what lies above the reserve: half a loaf a day for each resident the granary
/// serves (those whose home has it as the nearest granary) until the end of winter. In spring and summer there is no
/// reserve. Pantries at home do not spoil (pots and salt are for later stages).
/// </summary>
public sealed partial class TownSim
{
    /// Share of a good lost per day.
    public static double SpoilRate(Good g) => g switch
    {
        Good.Bread => 0.35, Good.Berries => 0.25, Good.Meat => 0.20, Good.Fruit => 0.15, Good.Mushrooms => 0.15,
        Good.Vegetables => 0.10, Good.Herbs => 0.05, Good.Grain => 0.002, Good.Milk => 0.5, Good.Eggs => 0.1, Good.Hay => 0.005, Good.Hide => 0.02, _ => 0,
    };

    const double ReserveLoavesPerResidentDay = 0.5;

    /// Residents served by each granary (by building id), counted at midnight.
    int[] _servedBy = [];

    partial void SpoilageDay()
    {
        ClearSpoiledToday();
        for (int b = 0; b < Map.Buildings.Count; b++)
        {
            if (!Map.Buildings[b].Placed) continue;
            for (int gi = 0; gi < GoodCount; gi++)
            {
                var g = (Good)gi;
                double r = SpoilRate(g);
                if (r <= 0 || InvAt(b, g) <= 0) continue;
                ScaleInv(b, g, 1 - r, out double lost);
                GoodsSpoiled[gi] += lost; SpoiledToday[gi] += lost;
            }
        }
        CountServed();
    }

    void CountServed()
    {
        if (_servedBy.Length != Map.Buildings.Count) _servedBy = new int[Map.Buildings.Count];
        Array.Clear(_servedBy);
        foreach (var n in People)
        {
            if (!n.Alive || n.IsStranger || n.Home < 0) continue;
            int g = NearestOfKind(n.Home, BuildingKind.Granary);
            if (g >= 0) _servedBy[g]++;
        }
    }

    partial void ReserveOf(int granary, ref double reserve)
    {
        if (!Cfg.Seasons) return;
        var s = Season;
        if (s != Season.Autumn && s != Season.Winter) return;
        if (_servedBy.Length != Map.Buildings.Count) CountServed();
        int dps = Math.Max(1, Cfg.DaysPerSeason);
        int dayInYear = Tick / TownClock.TicksPerDay % (4 * dps);
        double daysLeft = 4 * dps - dayInYear - (double)(Tick % TownClock.TicksPerDay) / TownClock.TicksPerDay;
        reserve = _servedBy[granary] * ReserveLoavesPerResidentDay * Cfg.GrainPerBread * daysLeft;
    }
}
