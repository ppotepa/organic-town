namespace Town.Sim;

/// <summary>
/// Stage 18.1 (lead): wear and its effects (Cfg.Wear).
/// Clothes lose 3 a day (6 in winter) and 2 more on a day with rain; shoes 0.02 a step. Below 30 in winter a person is
/// cold: hunger x1.15 (ColdFactor, in TownSim.Update) and infection x1.5 (Contagion.Contact). Worn shoes (below 20)
/// raise the chance of being hurt by a hunted animal x1.3 (Wild.Strike). A worker with a tool (Tool > 0) makes x1.3
/// (ToolWork, in Inside after the wage: wages do not change), and the tool loses 1 an hour of work. A weapon: a guard's
/// arrest radius x1.5 (Justice), a hunter's hit chance x1.3 (Wild.Strike), a defender counts x1.3 against bandits
/// (Outsiders.Defend). Buying them anew: Sim/Retail.cs. Deviation from the plan: worn shoes do not raise the cost of a
/// step on grass (paths are shared by everyone, not per person).
/// </summary>
public sealed partial class TownSim
{
    public const double ClothesBuyAt = 40, ShoesBuyAt = 30, ToolBuyAt = 20, ColdBelow = 30, WornShoes = 20;
    public int ColdToday { get; private set; }
    int _rainMark;

    bool Cold(Npc n) => Cfg.Wear && n.Clothes < ColdBelow && Cfg.Seasons && Season == Season.Winter;
    /// Hunger multiplier for the cold (1 without Wear).
    double ColdFactor(Npc n) => Cold(n) ? 1.15 : 1;
    bool WornShoesOf(Npc n) => Cfg.Wear && n.Shoes < WornShoes;

    static bool UsesTools(Job j) => j is Job.Farmer or Job.Baker or Job.Woodcutter or Job.Quarrier or Job.Builder or Job.Smith
        or Job.Weaver or Job.Tailor or Job.Tanner or Job.Shoemaker or Job.Potter or Job.Brewer or Job.Miner or Job.Orchardist
        or Job.Gatherer or Job.Herder or Job.Butcher;

    partial void WearDay()
    {
        bool winter = Cfg.Seasons && Season == Season.Winter;
        bool rained = RainHours > _rainMark; _rainMark = RainHours;
        int cold = 0;
        foreach (var n in People)
        {
            if (!n.Alive || n.IsStranger) continue;
            n.Clothes = Math.Max(0, n.Clothes - (winter ? 6 : 3) - (rained ? 2 : 0));
            long steps = n.Stats.Steps - n.WearStepsMark; n.WearStepsMark = n.Stats.Steps;
            n.Shoes = Math.Max(0, n.Shoes - 0.02 * steps);
            if (Cold(n)) cold++;
        }
        ColdToday = cold;
    }

    /// A working tick with a tool: output x1.3, the tool wears 1 an hour.
    void ToolWork(Npc n, ref double wf)
    {
        if (n.Tool <= 0 || !UsesTools(n.Job)) return;
        wf *= 1.3;
        n.Tool = Math.Max(0, n.Tool - 1.0 / 60);
    }

    internal void HashWear(Action<double> d, Action<long> i)
    {
        foreach (var n in People)
        {
            d(n.Clothes); d(n.Shoes); d(n.Tool); i(n.Armed ? 1 : 0); i((long)n.BuyGood); i(n.WearStepsMark); i(n.BuyGoodsAfter);
        }
        i(_rainMark); i(CraftSales);
    }
}
