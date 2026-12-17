namespace Town.Sim;

/// <summary>Stage 18.5 (Cfg.Crafts, Cfg.Mining): miners, the smith's orders, silver for the treasury.</summary>
public sealed partial class TownSim
{
    const double ToolStockMax = 20, CoinsPerSilver = 50;

    /// Guards still to be armed: set once a day (MetalDay) as the guards in town less the weapons in stock; the smith makes
    /// weapons while his workshop holds fewer than this, else tools up to ToolStockMax. (Hashed.)
    public double WeaponOrders;
    /// Silver taken from the mine so far, and the coins minted from it (with ClosedMoney). (Hashed.)
    public double SilverMined, SilverMinted;

    partial void MetalRecipes(List<CraftRecipe> list)
    {
        list.Add(new CraftRecipe(Job.Miner, [], [], Good.Ore, 0.03));
        list.Add(new CraftRecipe(Job.Miner, [], [], Good.Silver, 0.001));
        // the wood is the Yard's town-wide stock (Wood, Sim/Jobs.cs), not a building inventory: one wood per unit, see SmithWood
        list.Add(new CraftRecipe(Job.Smith, [Good.Ore], [2], Good.Weapons, 0.008));
        list.Add(new CraftRecipe(Job.Smith, [Good.Ore], [2], Good.Tools, 0.008));
    }

    /// Whether recipe r is worked by n now (only the smith chooses: weapons for orders, else tools for stock).
    bool RecipeOn(Npc n, CraftRecipe r)
    {
        if (n.Job != Job.Smith) return true;
        bool weapons = InvAt(n.Work, Good.Weapons) < WeaponOrders;
        if (r.Out == Good.Weapons) return weapons;
        return !weapons && InvAt(n.Work, Good.Tools) < ToolStockMax;
    }

    /// The smith burns 1 wood per unit made, from the Yard's stock (Wood); with none he makes nothing.
    double SmithWood(Npc n, double want) => n.Job == Job.Smith ? Math.Min(want, Wood) : want;
    void SmithWoodUse(Npc n, double made) { if (n.Job == Job.Smith) Wood = Math.Max(0, Wood - made); }

    partial void MetalDay()
    {
        if (!Cfg.Crafts || Inv is null) return;
        // Silver at the mine goes to the treasury; with ClosedMoney the coins are minted (Minted, so MoneyCheck holds).
        foreach (var b in Map.OfKind(BuildingKind.Mine))
        {
            double s = TakeInv(b.Id, Good.Silver, InvAt(b.Id, Good.Silver));
            if (s <= 0) continue;
            SilverMined += s;
            if (Cfg.ClosedMoney) { double c = s * CoinsPerSilver; Treasury += c; Minted += c; SilverMinted += c; }
        }
        int guards = 0; foreach (var n in People) if (n.Alive && n.Job == Job.Guard && !(Cfg.Wear && n.Armed)) guards++;   // unarmed guards (lead)
        double stock = 0;
        foreach (var b in Map.Buildings) if (b.Placed) stock += InvAt(b.Id, Good.Weapons);
        WeaponOrders = Math.Max(0, guards - stock);
    }
}
