namespace Town.Sim;

/// <summary>Stage 1.1, attention at encoding: how much of the NPC's attention is free for what it lays down.</summary>
public sealed partial class TownSim
{
    /// Which building can be mistaken for which when poorly attended (the two food shops for each other).
    void InitAttention()
    {
        var similar = SimilarBuildings();
        foreach (var n in People)
        {
            if (!n.Alive) continue;
            n.Mem.Similar = similar;
        }
    }

    /// The same list for every NPC (stage 6.2: also used when a person is added).
    int[] SimilarBuildings()
    {
        var similar = Enumerable.Repeat(-1, Map.Buildings.Count).ToArray();
        if (FoodShops.Length >= 2)
            for (int i = 0; i < FoodShops.Length; i++) similar[FoodShops[i]] = FoodShops[(i + 1) % FoodShops.Length];
        return similar;
    }

    /// Attention free this minute, 0-1: fleeing, hunting, talking, hunger and agitation take it away.
    double AttentionOf(Npc n)
    {
        bool flee = n.Fleeing || n.Activity == Activity.Fleeing;
        bool hunt = n.Goal == Goal.Hunt;
        bool talk = n.TalkTick >= Tick - 1;
        n.Mem.Busy = flee || hunt || talk;
        double b = 1;
        if (flee) b *= 0.25;
        if (hunt) b *= 0.35;
        if (talk) b *= 0.55;
        if (n.Hunger >= Cfg.StarvingAt) b *= 0.6;
        else if (n.Hunger >= Cfg.HungryAt) b *= 0.8;
        double a = n.Emo.Arousal;
        if (a > 0.6) b *= 1 - 0.5 * (a - 0.6) / 0.4;
        return Math.Clamp(b, 0.05, 1);
    }
}
