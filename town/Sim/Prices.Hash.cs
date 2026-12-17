namespace Town.Sim;

/// <summary>Stage 16.2: the price state for StateHash (Cfg.MarketPrices).</summary>
public sealed partial class TownSim
{
    internal void HashPrices(Action<double> d, Action<long> i)
    {
        foreach (double v in _basePrice) d(v);
        foreach (double v in _wage) d(v);
        foreach (int v in _wantedDay) i(v);
        foreach (int v in _soldDay) i(v);
        foreach (int v in _soldYesterday) i(v);
        foreach (int v in _vacancyDays) i(v);
    }
}
