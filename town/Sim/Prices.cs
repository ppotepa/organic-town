namespace Town.Sim;

/// <summary>A change of a shop's base price over 10%, for the window.</summary>
public readonly record struct PriceEvent(int Tick, int Building, double Old, double New);

/// <summary>
/// Stage 16.2: prices from supply and demand (Cfg.MarketPrices). Every food shop has a base price that moves once a day
/// with yesterday's demand against sales plus stock left; wholesale follows the shops' prices; a workplace's wage rises
/// while a vacancy stays open and falls when it has none and its till is thin. Prices only change how much money moves.
/// </summary>
public sealed partial class TownSim
{
    double[] _basePrice = [];       // per building (food shops)
    double[] _wage = [];            // per building: wage per working tick
    int[] _wantedDay = [];          // units wanted today
    int[] _soldDay = [];            // units sold today
    int[] _soldYesterday = [];
    int[] _vacancyDays = [];        // days a workplace has had an open vacancy
    readonly List<PriceEvent> _priceEvents = new();

    public IReadOnlyList<PriceEvent> PriceEvents => _priceEvents;

    void EnsurePrices()
    {
        int n = Map.Buildings.Count;
        if (_basePrice.Length >= n) return;
        int old = _basePrice.Length;
        Array.Resize(ref _basePrice, n); Array.Resize(ref _wage, n);
        Array.Resize(ref _wantedDay, n); Array.Resize(ref _soldDay, n);
        Array.Resize(ref _soldYesterday, n); Array.Resize(ref _vacancyDays, n);
        for (int i = old; i < n; i++) { _basePrice[i] = Cfg.Price; _wage[i] = Cfg.WagePerTick; }
    }

    /// A shop's base price (Cfg.Price without MarketPrices).
    public double BasePrice(int b)
    {
        if (!Cfg.MarketPrices || b < 0) return Cfg.Price;
        EnsurePrices();
        return b < _basePrice.Length ? _basePrice[b] : Cfg.Price;
    }

    /// A workplace's wage per working tick (Cfg.WagePerTick without MarketPrices).
    public double Wage(int b)
    {
        if (!Cfg.MarketPrices || b < 0) return Cfg.WagePerTick;
        EnsurePrices();
        return b < _wage.Length ? _wage[b] : Cfg.WagePerTick;
    }

    /// Town price level: mean base price of the food shops weighted by units sold yesterday (plain mean when nothing sold).
    public double PriceLevel
    {
        get
        {
            if (!Cfg.MarketPrices) return Cfg.Price;
            EnsurePrices();
            double sw = 0, w = 0, sp = 0; int k = 0;
            foreach (int b in FoodShops) { sw += _basePrice[b] * _soldYesterday[b]; w += _soldYesterday[b]; sp += _basePrice[b]; k++; }
            return w > 0 ? sw / w : k > 0 ? sp / k : Cfg.Price;
        }
    }

    partial void ShopPrice(Npc n, int b, ref double price)
    {
        EnsurePrices();
        price *= _basePrice[b] / Cfg.Price;
    }

    partial void ShopDemand(int b, int wanted, int sold)
    {
        EnsurePrices();
        _wantedDay[b] += wanted; _soldDay[b] += sold;
    }

    /// Wholesale price of g at a supplier: 0.6 x the mean base price of the shops that sell it (grain: bakeries' mean per loaf).
    double MarketWholesale(Good g)
    {
        EnsurePrices();
        double sum = 0; int k = 0;
        if (Edible(g))
            foreach (int b in FoodShops) { sum += _basePrice[b]; k++; }
        else if (g == Good.Grain)
        {
            foreach (int b in FoodShops) if (Map.Buildings[b].Kind == BuildingKind.Bakery) { sum += _basePrice[b]; k++; }
            return k > 0 ? 0.6 * sum / k / Math.Max(Cfg.GrainPerBread, 1e-9) * 0.7 : 0.6 * Cfg.Price;
        }
        return k > 0 ? 0.6 * sum / k : 0.6 * Cfg.Price;
    }

    partial void PriceDay()
    {
        EnsurePrices();
        foreach (int b in FoodShops)
        {
            double d = _wantedDay[b], s = _soldDay[b] + Math.Max(Stock[b], 0);
            double old = _basePrice[b];
            double p = old * (1 + 0.15 * Math.Clamp((d - s) / Math.Max(s, 1), -1, 1));
            p = Math.Clamp(p, 0.5 * Cfg.Price, 4 * Cfg.Price);
            _basePrice[b] = p;
            if (Math.Abs(p - old) > 0.1 * old) _priceEvents.Add(new PriceEvent(Tick, b, old, p));
        }
        for (int b = 0; b < _soldDay.Length; b++) { _soldYesterday[b] = _soldDay[b]; _soldDay[b] = 0; _wantedDay[b] = 0; }

        // Wages: the price of work.
        var open = new bool[_wage.Length];
        foreach (var (_, work) in _vacancies) if (work >= 0 && work < open.Length) open[work] = true;
        for (int b = 0; b < _wage.Length; b++)
        {
            _vacancyDays[b] = open[b] ? _vacancyDays[b] + 1 : 0;
            double start = Cfg.WagePerTick;
            if (_vacancyDays[b] > 1) _wage[b] = Math.Min(_wage[b] * 1.05, 3 * start);
            else if (!open[b])
            {
                int workers = 0; Job job = Job.None;
                foreach (var n in People) if (n.Alive && PayerOf(n) == b) { workers++; job = n.Job; }
                if (workers == 0) continue;
                var (s0, e0) = Shift(job);
                double dayWages = workers * _wage[b] * Math.Max(e0 - s0, 1) * 60;
                if (b < Till.Length && Till[b] < dayWages) _wage[b] = Math.Max(_wage[b] * 0.98, 0.5 * start);
            }
        }
    }
}
