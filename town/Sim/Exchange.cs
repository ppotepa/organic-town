namespace Town.Sim;

/// <summary>
/// Stage 16.5 (Cfg.Exchange): the exchange, its merchants, speculation and the price index.
/// A building (BuildingKind.Exchange) with a warehouse (InvCap 1000 of any good) and a till. Merchants (Job.Merchant, 4 per
/// 100 people, first the jobless adults, then smiths beyond the first 3) trade once a day at midnight, abstractly (no walking):
/// (a) arbitrage: buy a food at the shop that is cheapest by the merchant's own price memory, sell at the dearest, if the
/// difference is over 15% plus 0.01 per tile of distance per unit (at most 40 units a day each); (b) speculation in time:
/// grain bought from granaries when the price level is under 0.85 x the mean the merchant remembers, sold back over 1.15 x.
/// Outside: OutsidePrice[g] drifts +-2% a day (own stream); the market-day merchant and visiting strangers trade at the
/// exchange at that price (money from outside is Imported, money going out Exported). CPI: a weekly basket priced daily.
/// Own random stream: Seed * 982451653 + 13.
/// </summary>
public sealed partial class TownSim
{
    public const int MerchantMaxUnits = 40, CpiDays = 24, PriceRecordDays = 365;
    const double ArbitrageMargin = 0.15, ArbitrageTile = 0.01, SpecLow = 0.85, SpecHigh = 1.15, ExchangeStartCash = 300, ExchangeTradeCash = 40;

    /// The exchange building (-1 when there is none).
    public int ExchangeId { get; private set; } = -1;
    /// Merchants' ids (in order), their profits (sales minus purchases, arbitrage and speculation), grain they hold.
    public readonly List<int> MerchantIds = new();
    public readonly List<double> MerchantProfit = new();
    readonly List<double> _merGrain = new();
    readonly List<double[]> _merLevels = new();
    readonly List<int> _merLevelN = new();
    /// Units moved between districts by arbitrage; grain bought and sold by speculation (units) and the money in each.
    public double ArbitrageUnits, ArbitrageProfit, GrainSpecBought, GrainSpecSold, GrainSpecProfit;
    /// Trade with the outside, in goods and in coins (units and money per good).
    public double[] ImportUnits = new double[GoodCount], ExportUnits = new double[GoodCount];
    public double ImportValue, ExportValue;
    public int OutsideTrades;
    /// The price outside the town per good (drifts by up to 2% a day).
    public double[] OutsidePrice = new double[GoodCount];
    double[] _outsideBase = new double[GoodCount];
    Random? _exRng;
    Random ExRng => _exRng ??= new Random(unchecked(Cfg.Seed * 982451653 + 13));
    double _exCashLocal;                 // the merchants' money when ClosedMoney is off
    int _exDay;
    /// The price index: the basket's price today, the last 24 days, the weekly change in percent.
    public double Cpi { get; private set; }
    readonly List<double> _cpiHistory = new();
    public IReadOnlyList<double> CpiHistory => _cpiHistory;
    public double Inflation { get; private set; }

    static readonly Good[] ExchangeGoods = [Good.Grain, Good.Wood, Good.Stone, Good.Wool, Good.Hide, Good.Ore, Good.Cloth, Good.Leather,
        Good.Clothes, Good.Shoes, Good.Tools, Good.Pots, Good.Beer, Good.Barley];

    /// The merchants' money: the exchange's till (ClosedMoney) or a local purse.
    double ExCash => Cfg.ClosedMoney ? TillOf(ExchangeId) : _exCashLocal;
    void ExCashAdd(double x) { if (Cfg.ClosedMoney) TillOf(ExchangeId) += x; else _exCashLocal += x; }

    /// What the town's price of g is (a basis of the exchange's bid and ask).
    public double ExchangePrice(Good g) => g == Good.Grain ? WholesalePrice(Math.Max(ExchangeId, 0), Good.Grain) : PriceOf(g);
    /// The price the exchange pays for g and the price it asks (the window shows them).
    public double ExchangeBid(Good g) => 0.95 * ExchangePrice(g);
    public double ExchangeAsk(Good g) => 1.05 * ExchangePrice(g);

    partial void ExchangeInit()
    {
        foreach (var b in Map.OfKind(BuildingKind.Exchange)) if (b.Placed) { ExchangeId = b.Id; break; }
        if (ExchangeId < 0) return;
        for (int g = 0; g < GoodCount; g++) { _outsideBase[g] = ExchangePrice((Good)g); OutsidePrice[g] = _outsideBase[g]; }
        int live = 0; foreach (var n in People) if (!n.IsStranger) live++;
        int want = Math.Max(1, live * 4 / 100);
        var picks = new List<Npc>();
        foreach (var n in People)
        {
            if (picks.Count >= want) break;
            if (n.IsStranger || !n.Alive || n.Job != Job.None || n.Age >= 0 && (n.Age < 18 || n.Age > 60)) continue;
            picks.Add(n);
        }
        int smiths = 0;
        foreach (var n in People)
        {
            if (picks.Count >= want) break;
            if (n.IsStranger || !n.Alive || n.Job != Job.Smith) continue;
            if (++smiths > 3) picks.Add(n);
        }
        foreach (var n in picks)
        {
            SetJob(n, Job.Merchant, ExchangeId);
            MerchantIds.Add(n.Id); MerchantProfit.Add(0); _merGrain.Add(0);
            _merLevels.Add(new double[PriceRecordDays]); _merLevelN.Add(0);
        }
        double cash = ExchangeStartCash * Math.Max(1, picks.Count);
        if (Cfg.ClosedMoney) { double c = Math.Min(cash, Math.Max(Treasury, 0)); Treasury -= c; TillOf(ExchangeId) += c; }
        else _exCashLocal = cash;
    }

    partial void ExchangeDay()
    {
        if (ExchangeId < 0) return;
        _exDay++;
        // the outside price drifts: one draw per good every day, so the stream does not depend on trade
        for (int g = 0; g < GoodCount; g++)
        {
            double f = 1 + (ExRng.NextDouble() * 2 - 1) * 0.02;
            OutsidePrice[g] = Math.Clamp(OutsidePrice[g] * f, 0.5 * _outsideBase[g], 2 * _outsideBase[g]);
        }
        double level = PriceLevel;
        for (int m = 0; m < MerchantIds.Count; m++)
        {
            var n = People[MerchantIds[m]];
            if (!n.Alive || n.Job != Job.Merchant) continue;
            Arbitrage(m, n);
            Speculate(m, level);
        }
        ComputeCpi();
    }

    // ---------------------------------------------------------------- arbitrage between districts

    double MerchantPrice(Npc n, int shop) =>
        Cfg.PriceMemory ? n.Mem.ExpectedPrice(shop, Tick, BasePrice(shop)) : BasePrice(shop);

    void Arbitrage(int m, Npc n)
    {
        var shops = FoodShops;
        if (shops.Length < 2) return;
        // the merchant makes the rounds of one shop a day (rotating), and sees the price at the shops it trades at
        if (Cfg.PriceMemory) { int s = shops[(_exDay + m) % shops.Length]; SeePrice(n, s, BasePrice(s)); }
        int bc = -1, bd = -1; double best = 0;
        for (int i = 0; i < shops.Length; i++)
            for (int j = 0; j < shops.Length; j++)
            {
                if (i == j) continue;
                int c = shops[i], d = shops[j];
                double pc = MerchantPrice(n, c), pd = MerchantPrice(n, d);
                var bc0 = Map.Buildings[c]; var bd0 = Map.Buildings[d];
                int dist = Math.Abs(bc0.DoorX - bd0.DoorX) + Math.Abs(bc0.DoorY - bd0.DoorY);
                double cost = ArbitrageTile * dist;
                if (pd - pc <= ArbitrageMargin * pc + cost) continue;
                double net = pd - pc - cost;
                if (net > best) { best = net; bc = c; bd = d; }
            }
        if (bc < 0) return;
        double rc = BasePrice(bc), rd = BasePrice(bd);
        if (rd <= rc) return;            // seen on arrival: no longer worth it
        if (Cfg.PriceMemory) { SeePrice(n, bc, rc); SeePrice(n, bd, rd); }
        // which good: with goods, the one the cheap shop holds most of; else the shops' stock
        Good g = Good.Bread; double avail;
        if (Inv != null)
        {
            avail = 0;
            foreach (var x in TakeOrder) { double a = InvAt(bc, x); if (a > avail) { avail = a; g = x; } }
        }
        else avail = Stock[bc];
        double units = Math.Min(MerchantMaxUnits, avail - 8);
        units = Math.Min(units, ShopMax(bd) - (Inv != null ? EdibleAt(bd) : Stock[bd]));
        units = Math.Min(units, ExCash / rc);
        if (Cfg.ClosedMoney) units = Math.Min(units, Math.Max(TillOf(bd), 0) / rd);
        units = Math.Floor(units);
        if (units < 1) return;
        double moved;
        if (Inv != null)
        {
            double took = TakeInv(bc, g, units);
            moved = AddInv(bd, g, took);
            if (took > moved) AddInv(bc, g, took - moved);
        }
        else
        {
            moved = units;
            Stock[bc] -= moved; Stock[bd] += moved;
        }
        if (moved <= 0) return;
        double pay = moved * rc, get = moved * rd;
        ExCashAdd(get - pay);
        if (Cfg.ClosedMoney) { TillOf(bc) += pay; TillOf(bd) -= get; }
        MerchantProfit[m] += get - pay; ArbitrageProfit += get - pay; ArbitrageUnits += moved;
    }

    // ---------------------------------------------------------------- speculation in time (grain)

    void Speculate(int m, double level)
    {
        var rec = _merLevels[m]; int cnt = _merLevelN[m];
        int have = Math.Min(cnt, PriceRecordDays);
        double mean = 0;
        for (int i = 0; i < have; i++) mean += rec[i];
        if (have > 0) mean /= have;
        rec[cnt % PriceRecordDays] = level; _merLevelN[m] = cnt + 1;
        if (have < 5 || Inv is null || !Cfg.MarketPrices) return;
        if (level < SpecLow * mean)
        {
            int gr = -1; double most = 0;
            foreach (var b in Map.OfKind(BuildingKind.Granary)) { double a = GranaryAvailable(b.Id); if (b.Placed && a > most) { most = a; gr = b.Id; } }
            if (gr < 0) return;
            double p = WholesalePrice(gr, Good.Grain);
            double units = Math.Floor(Math.Min(MerchantMaxUnits, Math.Min(most, ExCash / Math.Max(p, 1e-9))));
            if (units < 1) return;
            double took = TakeInv(gr, Good.Grain, units);
            double got = AddInv(ExchangeId, Good.Grain, took);
            if (took > got) AddInv(gr, Good.Grain, took - got);
            if (got <= 0) return;
            double pay = got * p;
            ExCashAdd(-pay); if (Cfg.ClosedMoney) TillOf(gr) += pay;
            _merGrain[m] += got; GrainSpecBought += got; MerchantProfit[m] -= pay; GrainSpecProfit -= pay;
        }
        else if (level > SpecHigh * mean && _merGrain[m] > 0)
        {
            int gr = -1; double room = 0;
            foreach (var b in Map.OfKind(BuildingKind.Granary)) { double r = InvCap(b.Id, Good.Grain) - InvAt(b.Id, Good.Grain); if (b.Placed && r > room) { room = r; gr = b.Id; } }
            if (gr < 0) return;
            double p = WholesalePrice(gr, Good.Grain);
            double units = Math.Min(MerchantMaxUnits, Math.Min(_merGrain[m], InvAt(ExchangeId, Good.Grain)));
            if (Cfg.ClosedMoney) units = Math.Min(units, Math.Max(TillOf(gr) + Math.Max(Treasury, 0), 0) / Math.Max(p, 1e-9));
            units = Math.Floor(units);
            if (units < 1) return;
            double took = TakeInv(ExchangeId, Good.Grain, units);
            double got = AddInv(gr, Good.Grain, took);
            if (took > got) AddInv(ExchangeId, Good.Grain, took - got);
            if (got <= 0) return;
            double get = got * p;
            if (Cfg.ClosedMoney)
            {
                if (TillOf(gr) < get) { double top = Math.Min(Math.Max(Treasury, 0), get - Math.Max(TillOf(gr), 0)); Treasury -= top; TillOf(gr) += top; }
                get = Math.Min(get, Math.Max(TillOf(gr), 0));
                TillOf(gr) -= get;
            }
            ExCashAdd(get);
            _merGrain[m] -= got; GrainSpecSold += got; MerchantProfit[m] += get; GrainSpecProfit += get;
        }
    }

    // ---------------------------------------------------------------- trade with the outside

    /// Outside traders at the exchange: kind 1 the market-day merchant (Calendar), kind 2 a stranger who arrived (Outsiders).
    /// They sell to the exchange what it pays more for than they ask outside, and buy what the exchange asks more for than
    /// the outside price. Money from outside is Imported, money going out Exported.
    void ExchangeOutsideTrade(int kind)
    {
        if (ExchangeId < 0 || Inv is null) return;
        double cap = kind == 1 ? 30 : 12;
        foreach (var g in ExchangeGoods)
        {
            double op = OutsidePrice[(int)g];
            if (op > ExchangeAsk(g))
            {
                // the outsider buys from the exchange at the outside price: goods leave, money comes in
                double units = Math.Floor(Math.Min(cap, InvAt(ExchangeId, g) - 10));
                if (units < 1) continue;
                double took = TakeInv(ExchangeId, g, units);
                double m = took * op;
                ExCashAdd(m);
                if (Cfg.ClosedMoney) Imported += m;
                ExportUnits[(int)g] += took; ExportValue += m; OutsideTrades++;
            }
            else if (op < ExchangeBid(g))
            {
                // the outsider sells to the exchange at the outside price: goods come in, money goes out
                double units = Math.Floor(Math.Min(cap, Math.Min(InvCap(ExchangeId, g) - InvAt(ExchangeId, g), (ExCash - ExchangeTradeCash) / Math.Max(op, 1e-9))));
                if (units < 1) continue;
                double got = AddInv(ExchangeId, g, units);
                double m = got * op;
                ExCashAdd(-m);
                if (Cfg.ClosedMoney) Exported += m;
                ImportUnits[(int)g] += got; ImportValue += m; OutsideTrades++;
            }
        }
    }

    // ---------------------------------------------------------------- the price index

    /// The basket per person per week: 7 Bread, 7 Vegetables, 2 Fruit, 1 Wood (and 0.1 Clothes, 0.1 Shoes with Crafts).
    void ComputeCpi()
    {
        double shop = 0; int k = 0;
        foreach (int b in FoodShops) { shop += BasePrice(b); k++; }
        double food = k > 0 ? shop / k : Cfg.Price;
        double cpi = (7 + 7 + 2) * food + 1 * PriceOf(Good.Wood);
        if (Cfg.Crafts) cpi += 0.1 * PriceOf(Good.Clothes) + 0.1 * PriceOf(Good.Shoes);
        Cpi = cpi;
        _cpiHistory.Add(cpi);
        if (_cpiHistory.Count > CpiDays) _cpiHistory.RemoveAt(0);
        int n = _cpiHistory.Count;
        Inflation = n > 7 && _cpiHistory[n - 8] > 0 ? (cpi / _cpiHistory[n - 8] - 1) * 100 : 0;
    }
}
