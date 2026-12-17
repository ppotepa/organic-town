namespace Town.Sim;

/// <summary>Stage 17.2: the living wild populations' state for StateHash (Cfg.LivingAnimals).</summary>
public sealed partial class TownSim
{
    internal void HashWild(Action<double> d, Action<long> i)
    {
        if (_grass is not null) foreach (float g in _grass) d(g);
        foreach (var a in Animals) { i(a.LastFed); i(a.Female ? 1 : 0); }
    }
}
