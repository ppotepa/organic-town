namespace Town.Sim;

/// <summary>Stage 16.4: the labour market's state for StateHash (Cfg.LabourMarket).</summary>
public sealed partial class TownSim
{
    internal void HashLabour(Action<double> d, Action<long> i)
    {
        foreach (int v in _labUnpaid) i(v);
        foreach (double v in _labStock) d(v);
        foreach (int v in _labOpen) i(v);
        i(HiresToday); i(FiresToday); i(HiresTotal); i(FiresTotal);
        foreach (var n in People) { i(n.UnhappyDays); i(n.HiredTick); }
    }
}
