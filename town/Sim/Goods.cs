namespace Town.Sim;

/// <summary>Stage 15: the goods of the town. New goods of later stages are appended at the end (the order is in the hash).</summary>
public enum Good : byte { Grain, Vegetables, Fruit, Berries, Mushrooms, Herbs, Meat, Bread, Wood, Stone, Hay, Milk, Eggs, Wool, Hide, Cloth, Clothes, Leather, Shoes, Ore, Tools, Weapons, Barley, Beer, Clay, Pots, Silver }

/// <summary>
/// Stage 15.0 (lead): goods held in buildings (Cfg.Goods). Every building has an inventory of every good, Inv[b * GoodCount + g],
/// capped by InvCap. A food shop's Stock (what the shop memory, beliefs, prices and Shop() use) is kept equal to the sum of its
/// edible goods: whoever changes Stock directly (a purchase, the travelling merchant, a thief, deer in the fields) is
/// reconciled before the next change of the inventory and at the end of every tick (GoodsStep): a drop takes goods that
/// spoil fastest first, a rise adds the shop's own good (bread at a bakery, vegetables at a market). So the code of stages
/// 0-14 keeps working unchanged on Stock, and only the source of the food changes. With Goods off nothing here runs.
/// </summary>
public sealed partial class TownSim
{
    public static readonly int GoodCount = Enum.GetValues<Good>().Length;

    /// Food a person can buy and eat (a pantry portion each).
    public static bool Edible(Good g) => g is Good.Vegetables or Good.Fruit or Good.Berries or Good.Mushrooms or Good.Meat or Good.Bread or Good.Milk or Good.Eggs;

    /// Edible goods, fastest spoiling first: the order in which a shop's stock is taken when Stock drops.
    static readonly Good[] TakeOrder = [Good.Milk, Good.Berries, Good.Bread, Good.Meat, Good.Fruit, Good.Mushrooms, Good.Eggs, Good.Vegetables];

    /// Goods per building (null with Goods off).
    public double[]? Inv;
    /// What each farm grows (Grain or Vegetables; set by RecipesInit); Grain for buildings that are not farms.
    public Good[] CropOf = [];
    /// Totals since the start, per good: made by work, spoiled, lost (a carrier died with the load).
    public double[] GoodsMade = new double[GoodCount], GoodsSpoiled = new double[GoodCount], GoodsLost = new double[GoodCount];
    /// The same for the current day (cleared at midnight by GoodsDay, after the day's spoilage).
    public double[] MadeToday = new double[GoodCount], SpoiledToday = new double[GoodCount], SoldToday = new double[GoodCount];
    double[] _stockSynced = [];

    public double InvAt(int b, Good g) => Inv is null ? 0 : Inv[b * GoodCount + (int)g];

    /// Room for good g in building b. A food shop's edible goods share its ShopMax.
    public double InvCap(int b, Good g)
    {
        var k = Map.Buildings[b].Kind;
        if (IsFoodShop(b) && Edible(g)) return ShopMax(b);
        return k switch
        {
            BuildingKind.Bakery => g == Good.Grain ? 4 * Cfg.CarryMax : 0,
            BuildingKind.Market => g == Good.Herbs ? 40 : 0,
            BuildingKind.Farm => g is Good.Grain or Good.Vegetables or Good.Barley || g == Good.Hay && Cfg.Horses ? 200 : 0,   // the barn (barley: 18.6)
            BuildingKind.Granary => g == Good.Grain ? 3000 : 0,
            BuildingKind.Orchard => g == Good.Fruit ? 100 : 0,
            BuildingKind.ForagerHut => g is Good.Berries or Good.Mushrooms or Good.Herbs ? 60 : 0,
            BuildingKind.Yard => g is Good.Wood or Good.Stone ? 500 : 0,
            BuildingKind.Exchange => 1000,                                              // 16.5: a warehouse for anything
            BuildingKind.Pasture => g is Good.Wool or Good.Milk or Good.Eggs or Good.Hide or Good.Hay ? 200 : 0,   // 17.3
            BuildingKind.Stable => g == Good.Hay ? 300 : 0,                             // 17.4
            BuildingKind.Butcher => g == Good.Hide ? 60 : 0,                            // 17.3 (meat: the shop's stock)
            BuildingKind.Workshop => Edible(g) ? 0 : 120,                               // 18: inputs and wares of its craft
            BuildingKind.Mine => g is Good.Ore ? 500 : g == Good.Silver ? 50 : 0,       // 18.5
            BuildingKind.Brewery => g is Good.Barley or Good.Beer ? 200 : 0,            // 18.6
            BuildingKind.Tavern => g == Good.Beer ? 100 : 0,                            // 18.6
            _ => 0,
        };
    }

    /// The sum of a building's edible goods.
    public double EdibleAt(int b)
    {
        if (Inv is null) return 0;
        double s = 0;
        foreach (var g in TakeOrder) s += Inv[b * GoodCount + (int)g];
        return s;
    }

    /// Adds up to x of g to building b (within InvCap); returns what was added. Counts as made when `made`.
    public double AddInv(int b, Good g, double x, bool made = false)
    {
        if (Inv is null || x <= 0) return 0;
        bool shop = IsFoodShop(b) && Edible(g);
        if (shop) ReconcileShop(b);
        int i = b * GoodCount + (int)g;
        double room = shop ? ShopMax(b) - EdibleAt(b) : InvCap(b, g) - Inv[i];
        double add = Math.Clamp(x, 0, Math.Max(0, room));
        Inv[i] += add;
        if (made) { GoodsMade[(int)g] += add; MadeToday[(int)g] += add; }
        if (shop) SyncStock(b);
        return add;
    }

    /// Takes up to x of g from building b; returns what was taken.
    public double TakeInv(int b, Good g, double x)
    {
        if (Inv is null || x <= 0) return 0;
        bool shop = IsFoodShop(b) && Edible(g);
        if (shop) ReconcileShop(b);
        int i = b * GoodCount + (int)g;
        double take = Math.Min(x, Inv[i]);
        Inv[i] -= take;
        if (Inv[i] < 1e-9) Inv[i] = 0;
        if (shop) SyncStock(b);
        return take;
    }

    /// Lets a later stage remove goods outside a shop's Stock (spoilage): no reconciling, no counters.
    internal void ScaleInv(int b, Good g, double factor, out double removed)
    {
        removed = 0;
        if (Inv is null) return;
        if (IsFoodShop(b) && Edible(g)) ReconcileShop(b);
        int i = b * GoodCount + (int)g;
        double before = Inv[i];
        Inv[i] = before * factor;
        if (Inv[i] < 1e-6) Inv[i] = 0;
        removed = before - Inv[i];
        if (IsFoodShop(b) && Edible(g)) SyncStock(b);
    }

    /// The good a food shop sells by default: what an outside writer of Stock is taken to have added.
    Good DefaultGood(int b) => Map.Buildings[b].Kind switch { BuildingKind.Bakery => Good.Bread, BuildingKind.Butcher => Good.Meat, _ => Good.Vegetables };

    /// Brings the inventory of food shop b in line with a change someone made to Stock[b] directly.
    void ReconcileShop(int b)
    {
        if (Inv is null) return;
        double delta = Stock[b] - _stockSynced[b];
        if (delta < -1e-12)
        {
            double left = -delta;
            SoldTodayTake(b, left);
            foreach (var g in TakeOrder)
            {
                int i = b * GoodCount + (int)g;
                double t = Math.Min(left, Inv[i]);
                Inv[i] -= t; left -= t;
                if (Inv[i] < 1e-9) Inv[i] = 0;
                if (left <= 1e-12) break;
            }
        }
        else if (delta > 1e-12) Inv[b * GoodCount + (int)DefaultGood(b)] += delta;
        SyncStock(b);
    }

    void SoldTodayTake(int b, double units)
    {
        // Spread over the goods in take order, for the day's counter only.
        double left = units;
        foreach (var g in TakeOrder)
        {
            double t = Math.Min(left, Inv![b * GoodCount + (int)g]);
            SoldToday[(int)g] += t; left -= t;
            if (left <= 1e-12) break;
        }
    }

    void SyncStock(int b)
    {
        double s = EdibleAt(b);
        Stock[b] = s; _stockSynced[b] = s;
    }

    /// At the end of the constructor (Cfg.Goods): inventories, the shops' first stock as their own good, then RecipesInit.
    void GoodsInit()
    {
        Inv = new double[Map.Buildings.Count * GoodCount];
        _stockSynced = new double[Map.Buildings.Count];
        CropOf = new Good[Map.Buildings.Count];
        foreach (int b in FoodShops)
        {
            Inv[b * GoodCount + (int)DefaultGood(b)] = Stock[b];
            SyncStock(b);
        }
        RecipesInit();
    }

    /// Every tick after everyone has moved (Cfg.Goods): shop stock and goods agree.
    void GoodsStep()
    {
        foreach (int b in FoodShops) if (Stock[b] != _stockSynced[b]) ReconcileShop(b);
    }

    /// Once a day at midnight (Cfg.Goods), before SpoilageDay and GatherersDay.
    void GoodsDay()
    {
        TransportDay();
        Array.Clear(MadeToday); Array.Clear(SoldToday);
    }

    /// Clears the day's spoilage counter; called by SpoilageDay before it counts the night's losses.
    internal void ClearSpoiledToday() => Array.Clear(SpoiledToday);

    /// Grain in granary b that a baker may take now (above the winter reserve with Spoilage; all of it otherwise).
    public double GranaryAvailable(int b)
    {
        double reserve = 0;
        if (Cfg.Spoilage) ReserveOf(b, ref reserve);
        return Math.Max(0, InvAt(b, Good.Grain) - reserve);
    }

    /// Adults 18-60 who live in town (not strangers) and are alive, and how many of them have no job.
    public (int adults, int jobless) Unemployment()
    {
        int a = 0, j = 0;
        foreach (var n in People)
        {
            if (!n.Alive || n.IsStranger) continue;
            if (n.Age >= 0 && (n.Age < 18 || n.Age > 60)) continue;
            a++;
            if (n.Job == Job.None) j++;
        }
        return (a, j);
    }
    public double UnemploymentRate() { var (a, j) = Unemployment(); return a == 0 ? 0 : (double)j / a; }

    /// A good carried by someone right now, in total.
    public double InTransit(Good g)
    {
        double s = 0;
        foreach (var n in People) if (n.Alive && n.CarryAmount > 0 && n.CarryGood == g) s += n.CarryAmount;
        return s;
    }

    /// The nearest building of a kind from building `from`, by door distance (Manhattan); -1 if none. Ties: lowest id.
    public int NearestOfKind(int from, BuildingKind kind)
    {
        var f = Map.Buildings[from];
        int best = -1, bd = int.MaxValue;
        foreach (var bb in Map.Buildings)
        {
            if (bb.Kind != kind || !bb.Placed) continue;
            int d = Math.Abs(bb.DoorX - f.DoorX) + Math.Abs(bb.DoorY - f.DoorY);
            if (d < bd) { bd = d; best = bb.Id; }
        }
        return best;
    }
}
