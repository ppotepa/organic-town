namespace Town.Sim;

/// <summary>Stage 16.5: the exchange's and merchants' state for StateHash (Cfg.Exchange).</summary>
public sealed partial class TownSim
{
    internal void HashExchange(Action<double> d, Action<long> i)
    {
        i(ExchangeId); i(_exDay); d(_exCashLocal); d(Cpi); d(Inflation);
        foreach (double v in OutsidePrice) d(v);
        foreach (double v in _outsideBase) d(v);
        foreach (double v in _cpiHistory) d(v);
        foreach (int v in MerchantIds) i(v);
        foreach (double v in MerchantProfit) d(v);
        foreach (double v in _merGrain) d(v);
        foreach (var a in _merLevels) foreach (double v in a) d(v);
        foreach (int v in _merLevelN) i(v);
        d(ArbitrageUnits); d(ArbitrageProfit); d(GrainSpecBought); d(GrainSpecSold); d(GrainSpecProfit);
        foreach (double v in ImportUnits) d(v);
        foreach (double v in ExportUnits) d(v);
        d(ImportValue); d(ExportValue); i(OutsideTrades);
    }
}
