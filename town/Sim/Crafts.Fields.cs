namespace Town.Sim;

/// <summary>Stage 18.1: what a person wears and uses (Cfg.Wear). Hashed only with Wear on.</summary>
public sealed partial class Npc
{
    /// Condition of clothes and shoes, 0-100 (new = 100); of the work tool, 0-100 (0 = none); a weapon (never wears).
    public double Clothes = 100, Shoes = 100, Tool;
    public bool Armed;
    /// The good this person is on the way to buy (Goal.BuyGoods).
    public Good BuyGood;
    /// Steps walked up to the last wear day (shoes wear by steps); no shopping for goods before this tick (after a wasted trip).
    internal long WearStepsMark;
    internal int BuyGoodsAfter = -1;
}
