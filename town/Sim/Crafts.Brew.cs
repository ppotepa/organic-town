namespace Town.Sim;

/// <summary>Stage 18.6 (Cfg.Crafts): the brewery and the potter. Barley is a crop (every fifth farmer, see CropFor); beer goes
/// to the taverns, where a drink takes beer (Alcohol.cs). The potter digs his own clay: an abstraction, not a map feature.</summary>
public sealed partial class TownSim
{
    const double ClayDigPerTick = 0.04, BeerPerDrink = 0.05, TavernStartBeer = 20;

    partial void BrewPotRecipes(List<CraftRecipe> list)
    {
        list.Add(new CraftRecipe(Job.Brewer, [Good.Barley], [2.0 / 3.0], Good.Beer, 0.03));   // 2 barley -> 3 beer
        list.Add(new CraftRecipe(Job.Potter, [Good.Clay], [1], Good.Pots, 0.02));             // 1 clay -> 1 pot
        if (Inv is not null)
            foreach (int t in Taverns) AddInv(t, Good.Beer, TavernStartBeer);                  // the first barrels
    }

    /// The potter's clay (abstraction): with less than a pot's worth in the workshop he gains clay as if digging at the river.
    void DigClay(Npc n, double wf)
    {
        if (n.Job != Job.Potter || Inv is null) return;
        if (InvAt(n.Work, Good.Clay) < 1) AddInv(n.Work, Good.Clay, ClayDigPerTick * wf, made: true);
    }

    /// A drink at tavern b takes beer from its stock; without beer there is no intoxication (Cfg.Crafts only).
    bool BeerDrink(int b)
    {
        if (!Cfg.Crafts || Inv is null) return true;
        double got = TakeInv(b, Good.Beer, BeerPerDrink);
        if (got + 1e-12 >= BeerPerDrink) return true;
        if (got > 0) AddInv(b, Good.Beer, got);
        return false;
    }
}
