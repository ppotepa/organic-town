namespace Town.Sim;

/// <summary>Stage 7.5: inheritance (Cfg.Inheritance) and evolution of memory size (Cfg.Evolution). BrainCost lives in
/// Hooks.cs (BrainCostFactor) and TownSim.Update. Own random stream for the evolution noise.</summary>
public sealed partial class TownSim
{
    public int Inheritances, EstatesSplit, NewcomersSkipped;
    Random? _evoRng;

    /// A child's memory slots: the geometric mean of the parents' sizes; with Cfg.Evolution times e^N(0, 0.15), clamped 8..2048.
    int ChildSlots(Npc mother, Npc father)
    {
        double mean = (Math.Log2(mother.Mem.Capacity) + Math.Log2(father.Mem.Capacity)) / 2;
        if (!Cfg.Evolution) return (int)Math.Round(Math.Pow(2, mean));
        _evoRng ??= new Random(Cfg.Seed * 49979687 + 23);
        double log2 = mean + 0.15 * GaussOf(_evoRng) / Math.Log(2);
        return Math.Clamp((int)Math.Round(Math.Pow(2, log2)), 8, 2048);
    }

    /// Called on a death before kin links are cut. Splits the estate among the living partner, else the living children.
    /// Returns true when there is at least one heir (the slot is then not taken by a newcomer).
    bool InheritOnDeath(Npc n)
    {
        var heirs = new List<Npc>();
        if (n.Partner >= 0 && People[n.Partner].Alive) heirs.Add(People[n.Partner]);
        else foreach (var c in People) if (c.Alive && c.Id != n.Id && (c.Mother == n.Id || c.Father == n.Id)) heirs.Add(c);
        if (heirs.Count == 0) return false;

        double estate = Math.Max(0, n.Money + n.Savings - n.Debt);   // debt is paid first; a negative estate is written off
        int pantry = n.Pantry;
        double each = estate / heirs.Count;
        int pEach = pantry / heirs.Count, rest = pantry % heirs.Count;
        for (int i = 0; i < heirs.Count; i++)
        {
            var h = heirs[i];
            int p = pEach + (i < rest ? 1 : 0);
            h.Money += each; h.Pantry += p;
            Inheritances++;
            h.AddEvent(new NpcEvent(Tick, EventKind.Felt, $"inherited {each:F1} from {n.Name}", n.Id, h.Home));
        }
        for (int b = 0; b < Owner.Length; b++) if (Owner[b] == n.Id) Owner[b] = heirs[0].Id;
        if (Cfg.ClosedMoney) Vault += n.Money - estate;   // stage 16.1: savings are paid from the vault, the debt is settled with the bank
        n.Money = 0; n.Savings = 0; n.Debt = 0; n.Pantry = 0;
        EstatesSplit++; NewcomersSkipped++;
        return true;
    }
}
