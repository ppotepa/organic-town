namespace Town.Sim;

/// <summary>
/// Stage 16.6: state of the barter world (Cfg.Barter, needs Cfg.Goods). Goods a household holds (HouseInv), goods the
/// vendors of a market hold for trade (MarketHeld), the counters of trades and the trade pacing of each person.
/// </summary>
public sealed partial class TownSim
{
    /// Goods per house: _houseInv[home * GoodCount + good] (grown with the buildings).
    double[] _houseInv = [];
    /// Non-food goods the vendors of a market took in trade: _marketHeld[market * GoodCount + good].
    double[] _marketHeld = [];
    Random? _barterRng;
    int[] _tradeNext = [], _tradeTries = [], _tradeCool = [];   // per person: next attempt, failed attempts, no new trip before

    /// Memo subject of "was good g accepted" (Outcome memos; offset so they never meet a policy option's subject).
    const int OutcomeBase = 100000;

    /// Trades since the start: all, goods for goods wanted for use, goods taken only to be traded on (indirect).
    public long BarterTrades, BarterDirect, BarterIndirect;
    /// Indirect trades per good given (the medium of exchange candidates).
    public long[] BarterIndirectBy = new long[GoodCount];
    /// Trades per good given.
    public long[] BarterGivenBy = new long[GoodCount];

    /// What a household holds of g (0 without Barter).
    public double HouseInvAt(int home, Good g)
    {
        int i = home * GoodCount + (int)g;
        return (uint)i < (uint)_houseInv.Length ? _houseInv[i] : 0;
    }

    /// Total of g in all houses.
    public double HouseTotal(Good g) { double s = 0; for (int i = (int)g; i < _houseInv.Length; i += GoodCount) s += _houseInv[i]; return s; }

    /// The good most often used as a medium (given though not wanted by the taker), and its share of all trades; (null, 0) with no trade.
    public (Good? Good, double Share) BarterMedium()
    {
        int best = -1;
        for (int g = 0; g < GoodCount; g++) if (BarterIndirectBy[g] > 0 && (best < 0 || BarterIndirectBy[g] > BarterIndirectBy[best])) best = g;
        return best < 0 ? (null, 0) : ((Good)best, (double)BarterIndirectBy[best] / Math.Max(1, BarterTrades));
    }

    /// Share of trades that were indirect.
    public double BarterIndirectShare => BarterTrades == 0 ? 0 : (double)BarterIndirect / BarterTrades;

    /// Barter state for StateHash (to be called there when Cfg.Barter; memos are hashed with the memory).
    internal void HashBarter(Action<double> d, Action<long> i)
    {
        foreach (double v in _houseInv) d(v);
        foreach (double v in _marketHeld) d(v);
        i(BarterTrades); i(BarterDirect); i(BarterIndirect);
        foreach (long v in BarterIndirectBy) i(v);
        foreach (long v in BarterGivenBy) i(v);
        foreach (int v in _tradeNext) i(v);
        foreach (int v in _tradeTries) i(v);
        foreach (int v in _tradeCool) i(v);
    }
}
