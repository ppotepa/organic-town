namespace Town.Sim;

/// <summary>Stage 17.3: the herds' state for StateHash (Cfg.Livestock).</summary>
public sealed partial class TownSim
{
    internal void HashLivestock(Action<double> d, Action<long> i)
    {
        foreach (var h in _herds)
        {
            i(h.Building);
            foreach (int v in h.N) i(v);
            foreach (double v in h.Birth) d(v);
            d(h.Grass); d(h.GrassPrev);
        }
        for (int k = 0; k < 4; k++) { i(LivestockLost[k]); i(LivestockSlaughtered[k]); i(LivestockBorn[k]); }
        d(MilkMade); d(EggsMade); d(WoolMade);
    }
}
