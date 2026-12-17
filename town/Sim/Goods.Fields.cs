namespace Town.Sim;

/// <summary>Stage 15: a load being carried (Cfg.Goods). Hashed only with Goods on.</summary>
public sealed partial class Npc
{
    /// The good carried, how much, where it goes (building id, or -1) and where it was taken from (-1 if made there).
    public Good CarryGood;
    public double CarryAmount;
    public int CarryTo = -1, CarryFrom = -1;
    /// 15.2: when the load was picked up or the fetch began (-1: none), the day of the last delivery trip from the
    /// workplace (one a day for producers), and how much a fetch wants.
    internal int CarrySince = -1, CarryDay = -1;
    internal double FetchWant;
}
