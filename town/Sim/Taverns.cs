namespace Town.Sim;

/// <summary>Stage 13.6: many taverns. In the small town there is one and everything resolves to <see cref="Tavern"/>.</summary>
public sealed partial class TownSim
{
    int[] _tavernOfHome = Array.Empty<int>();   // by home building id; -1 = not computed yet
    Paths? _tavernPaths;                        // the Paths the cache was computed for

    public bool IsTavern(int b) => b >= 0 && (Taverns.Length == 1 ? b == Tavern : Array.IndexOf(Taverns, b) >= 0);

    /// <summary>The NPC's own tavern: the one nearest its home by walking steps (ties to the lowest id).</summary>
    public int TavernOf(Npc n)
    {
        if (Taverns.Length == 1) return Tavern;
        if (!ReferenceEquals(_tavernPaths, Paths)) { _tavernPaths = Paths; _tavernOfHome = Array.Empty<int>(); }
        int home = n.Home;
        if (home < 0) return Tavern;
        if (home >= _tavernOfHome.Length)
        {
            int old = _tavernOfHome.Length;
            Array.Resize(ref _tavernOfHome, Math.Max(Map.Buildings.Count, home + 1));
            for (int i = old; i < _tavernOfHome.Length; i++) _tavernOfHome[i] = -1;
        }
        if (_tavernOfHome[home] >= 0) return _tavernOfHome[home];
        var h = Map.Buildings[home];
        int best = Taverns[0], bestCost = int.MaxValue;
        foreach (int t in Taverns.OrderBy(t => t))
        {
            int c = Paths.Steps(t, h.DoorX, h.DoorY);
            if (c < bestCost) { bestCost = c; best = t; }
        }
        return _tavernOfHome[home] = best;
    }

    /// Whether the NPC knows any tavern (in the small town: the tavern). Lead, after the review of 13.6: the own tavern
    /// alone was required, so a resident who had found another district's tavern first never went to one.
    public bool KnowsATavern(Npc n)
    {
        if (Taverns.Length == 1) return n.Mem.KnowsPlace(Tavern);
        foreach (int t in Taverns) if (n.Mem.KnowsPlace(t)) return true;
        return false;
    }

    /// The tavern the NPC goes to: its own if it knows it, else the nearest one it knows (by steps from home, ties to
    /// the lowest id), else its own.
    public int TavernFor(Npc n)
    {
        if (Taverns.Length == 1) return Tavern;
        int own = TavernOf(n);
        if (n.Mem.KnowsPlace(own) || n.Home < 0) return own;
        var h = Map.Buildings[n.Home];
        int best = own, bestCost = int.MaxValue;
        foreach (int t in Taverns)
        {
            if (!n.Mem.KnowsPlace(t)) continue;
            int c = Paths.Steps(t, h.DoorX, h.DoorY);
            if (c < bestCost) { bestCost = c; best = t; }
        }
        return best;
    }
}
