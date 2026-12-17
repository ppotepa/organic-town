namespace Town.Sim;

/// <summary>What a workshop makes (stage 18). Appended at the end only.</summary>
public enum Craft : byte { None, Smithy, Weaver, Tailor, Tannery, Shoemaker, Potter }

/// <summary>One recipe: the job that works it, inputs per unit of output, output per working tick (times the work factor).</summary>
public sealed record CraftRecipe(Job Job, Good[] In, double[] InPerUnit, Good Out, double PerTick);

/// <summary>
/// Stage 18.0 (lead): the craft engine (Cfg.Crafts). Each workshop has a craft (CraftOf, set by packet 18.7); each craft
/// job has a recipe (added by packets 18.3-18.6). A working tick makes PerTick x wf of the output from the inputs held in
/// the workplace, as far as they last; a worker fetches an input that runs below a sack (Transport.StartFetch); outputs
/// that others use are carried in the last hour of the shift (Transport.DestinationFor), wares are sold where they are
/// made (packet 18.2). With Crafts off nothing here runs.
/// </summary>
public sealed partial class TownSim
{
    /// The craft of each building (Craft.None for anything but a workshop with a craft).
    public Craft[] CraftOf = [];
    readonly List<CraftRecipe> _craftRecipes = new();
    public IReadOnlyList<CraftRecipe> CraftRecipes => _craftRecipes;
    double[] _craftBacklog = [];   // fractional output not yet made, per NPC (an input short of a whole unit)

    public Craft CraftAt(int b) => (uint)b < (uint)CraftOf.Length ? CraftOf[b] : Craft.None;

    /// The nearest workshop with craft c from building `from`; -1 if none.
    public int NearestCraft(int from, Craft c)
    {
        if (CraftOf.Length == 0) return -1;
        var f = Map.Buildings[from];
        int best = -1, bd = int.MaxValue;
        foreach (var b in Map.Buildings)
        {
            if (!b.Placed || CraftAt(b.Id) != c) continue;
            int d = Math.Abs(b.DoorX - f.DoorX) + Math.Abs(b.DoorY - f.DoorY);
            if (d < bd) { bd = d; best = b.Id; }
        }
        return best;
    }

    internal void HashCrafts(Action<double> d, Action<long> i)
    {
        foreach (var c in CraftOf) i((long)c);
        d(WeaponOrders); d(SilverMined); d(SilverMinted); d(CraftSalesValue);
        i(ClothesBought); i(ShoesBought); i(ToolsBought); i(WeaponsBought); i(PotsBought); i(GoodsTripsWasted);
        foreach (int p in _housePots) i(p);
    }

    public CraftRecipe? RecipeFor(Job j)
    {
        foreach (var r in _craftRecipes) if (r.Job == j) return r;
        return null;
    }

    void CraftsInit()
    {
        CraftOf = new Craft[Map.Buildings.Count];
        AssignCrafts();
        TextileRecipes(_craftRecipes);
        MetalRecipes(_craftRecipes);
        BrewPotRecipes(_craftRecipes);
    }

    void CraftsDay() => MetalDay();

    /// One working tick of a craft job at its workplace.
    void CraftWork(Npc n, double wf)
    {
        if (n.Work < 0 || Inv is null) return;
        DigClay(n, wf);
        foreach (var r in _craftRecipes)
        {
            if (r.Job != n.Job || !RecipeOn(n, r)) continue;   // 18.5: a job may have several recipes (miner: ore and silver; smith: weapons or tools)
            MakeOne(n, r, wf);
        }
    }

    void MakeOne(Npc n, CraftRecipe r, double wf)
    {
        double want = r.PerTick * wf;
        // As much as the inputs allow.
        for (int i = 0; i < r.In.Length; i++)
            if (r.InPerUnit[i] > 0) want = Math.Min(want, InvAt(n.Work, r.In[i]) / r.InPerUnit[i]);
        want = Math.Min(want, Math.Max(0, InvCap(n.Work, r.Out) - InvAt(n.Work, r.Out)));
        want = SmithWood(n, want);   // 18.5
        if (want <= 0) return;
        for (int i = 0; i < r.In.Length; i++) TakeInv(n.Work, r.In[i], want * r.InPerUnit[i]);
        AddInv(n.Work, r.Out, want, made: true);
        SmithWoodUse(n, want);
    }

    /// A craft worker fetches the first input of its recipe that runs short (called from Transport.GoodsCues).
    void CraftFetch(Npc n, ref bool handled)
    {
        var r = RecipeFor(n.Job);
        if (r is null) return;
        foreach (var g in r.In)
        {
            StartFetch(n, g, ref handled);
            if (handled) return;
        }
    }
}
