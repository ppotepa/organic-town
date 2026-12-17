namespace Town.Sim;

/// <summary>Kinds of livestock kept on a pasture (index into Herd.N).</summary>
public enum Stock4 : byte { Sheep, Cow, Pig, Hen }

/// <summary>One pasture's herd: animals as numbers, not Animal objects (lead's decision for 17.3).</summary>
public sealed class Herd
{
    public int Building;
    public readonly int[] N = new int[4];          // by Stock4
    public readonly double[] Birth = new double[4]; // fractional births carried over, by Stock4
    public double Grass, GrassPrev;                 // 0-1 now and at the day before
    public int Butcher = -1;                        // nearest butcher (building id), -1 = none
    public bool Dog;                                // a herder's home has a dog (Cfg.Dogs)
    public int Total => N[0] + N[1] + N[2] + N[3];
}

/// <summary>
/// Stage 17.3 (Cfg.Livestock): a herd per pasture (sheep 8, cows 3, pigs 4, hens 10 at the start, half female). Grass 0-1 per pasture
/// regrows 0.15 a day (x0.3 in winter); each animal-day eats cow 0.02, sheep 0.008, pig 0.006, hen 0.001. Daily: milk 2 per cow, eggs
/// 0.7 per hen, wool 4 per sheep on the first day of summer, births in spring when the grass is above 0.4, slaughter (one animal per
/// pasture per day) when the grass mean of the last two days is below 0.2, and in autumn down to the winter herd. The slaughtered
/// animal goes to the nearest butcher: meat into its stock, 1 hide into its inventory. At night wolves near a pasture with no herder
/// inside and no dog kill sheep. Own random streams.
/// </summary>
public sealed partial class TownSim
{
    static readonly int[] StartHerd = [8, 3, 4, 10], WinterHerd = [8, 3, 3, 10];
    static readonly double[] GrassEat = [0.008, 0.02, 0.006, 0.001], BirthPerFemale = [1, 0.5, 4, 3], MeatOf = [20, 60, 40, 0];

    readonly List<Herd> _herds = new();
    Random? _livestockRng, _wolfPastureRng;
    /// Losses to wolves, animals slaughtered, per Stock4.
    public readonly int[] LivestockLost = new int[4], LivestockSlaughtered = new int[4], LivestockBorn = new int[4];
    /// Milk, eggs, wool made on pastures so far (by Good via GoodsMade too), for the viewer.
    public double MilkMade, EggsMade, WoolMade;

    /// The herds, one per pasture, in building id order (read-only use).
    public IReadOnlyList<Herd> Herds => _herds;
    /// Animals of a kind over all pastures.
    public int LivestockCount(Stock4 k) { int c = 0; foreach (var h in _herds) c += h.N[(int)k]; return c; }

    partial void LivestockInit()
    {
        _livestockRng = new Random(unchecked(Cfg.Seed * 553105253 + 3));
        _wolfPastureRng = new Random(unchecked(Cfg.Seed * 553105253 + 5));
        var butchers = Map.OfKind(BuildingKind.Butcher).ToArray();
        foreach (var p in Map.OfKind(BuildingKind.Pasture))
        {
            var h = new Herd { Building = p.Id, Grass = _livestockRng.NextDouble() };
            h.GrassPrev = h.Grass;
            for (int k = 0; k < 4; k++) h.N[k] = StartHerd[k];
            int bs = int.MaxValue;
            foreach (var b in butchers)
            {
                int d = Math.Abs(b.DoorX - p.DoorX) + Math.Abs(b.DoorY - p.DoorY);
                if (d < bs) { bs = d; h.Butcher = b.Id; }
            }
            if (Cfg.Dogs)
                foreach (var n in People)
                {
                    if (n.Job != Job.Herder || n.Work != p.Id) continue;
                    bool dog = false; DogAt(n.Home, ref dog);
                    if (dog) h.Dog = true;
                }
            _herds.Add(h);
        }
    }

    partial void LivestockDay()
    {
        int d = Tick / TownClock.TicksPerDay, dps = Math.Max(1, Cfg.DaysPerSeason);
        var season = Season;
        bool firstSummerDay = season == Season.Summer && d % dps == 0;
        double regrow = season == Season.Winter ? 0.15 * 0.3 : 0.15;
        foreach (var h in _herds)
        {
            // grazing and regrowth
            double eat = 0;
            for (int k = 0; k < 4; k++) eat += h.N[k] * GrassEat[k];
            h.GrassPrev = h.Grass;
            h.Grass = Math.Clamp(h.Grass - eat + regrow, 0, 1);

            // yields
            double milk = h.N[(int)Stock4.Cow] * 2.0, eggs = h.N[(int)Stock4.Hen] * 0.7;
            MilkMade += AddInv(h.Building, Good.Milk, milk, made: true);
            EggsMade += AddInv(h.Building, Good.Eggs, eggs, made: true);
            if (firstSummerDay) WoolMade += AddInv(h.Building, Good.Wool, 4.0 * h.N[(int)Stock4.Sheep], made: true);

            // births in spring, spread over the season's days
            if (season == Season.Spring && h.Grass > 0.4)
                for (int k = 0; k < 4; k++)
                {
                    h.Birth[k] += h.N[k] / 2 * BirthPerFemale[k] / dps;
                    int born = (int)h.Birth[k];
                    if (born > 0) { h.Birth[k] -= born; h.N[k] += born; LivestockBorn[k] += born; }
                }

            // slaughter: one animal a day, the oldest of the species that eats most
            int pick = -1;
            if ((h.Grass + h.GrassPrev) / 2 < 0.2)
            {
                double best = 0;
                for (int k = 0; k < 4; k++) { double e = h.N[k] * GrassEat[k]; if (h.N[k] > 0 && e > best) { best = e; pick = k; } }
            }
            else if (season == Season.Autumn)
                for (int k = 0; k < 4 && pick < 0; k++) if (h.N[k] > WinterHerd[k]) pick = k;
            if (pick >= 0 && h.Butcher >= 0) Slaughter(h, pick);
        }
    }

    void Slaughter(Herd h, int k)
    {
        h.N[k]--;
        LivestockSlaughtered[k]++;
        if (MeatOf[k] > 0) AddInv(h.Butcher, Good.Meat, MeatOf[k], made: true);
        if (k != (int)Stock4.Hen) AddInv(h.Butcher, Good.Hide, 1, made: true);
    }

    partial void LivestockStep()
    {
        int hour = Tick % TownClock.TicksPerDay / 60;
        if (hour >= 5 && hour < 21) return;   // wolves come to the pastures at night
        foreach (var h in _herds)
        {
            if (h.N[(int)Stock4.Sheep] <= 0 || h.Dog) continue;
            var p = Map.Buildings[h.Building];
            bool herder = false;
            foreach (int id in _inside[h.Building]) if (People[id].Job == Job.Herder) { herder = true; break; }
            if (herder) continue;
            foreach (var a in Animals)
            {
                if (a.Species != Species.Wolf || a.Dead) continue;
                int dx = a.X < p.X ? p.X - a.X : a.X > p.X + p.W - 1 ? a.X - (p.X + p.W - 1) : 0;
                int dy = a.Y < p.Y ? p.Y - a.Y : a.Y > p.Y + p.H - 1 ? a.Y - (p.Y + p.H - 1) : 0;
                if (dx > 8 || dy > 8) continue;
                if (_wolfPastureRng!.NextDouble() < 0.002)
                {
                    h.N[(int)Stock4.Sheep]--; LivestockLost[(int)Stock4.Sheep]++; a.LastFed = Tick;
                    if (h.N[(int)Stock4.Sheep] <= 0) break;
                }
            }
        }
    }
}
