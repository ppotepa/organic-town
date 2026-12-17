namespace Town.Sim;

/// <summary>
/// Stage 16.0 (lead): where the money is (Cfg.ClosedMoney or Cfg.Barter). Every building has a till; the town has its
/// treasury (Sim/Treasury.cs). With ClosedMoney, money only moves: the total changes only by coins minted (silver,
/// stage 18) and money brought in or taken out by people from outside (Imported, Exported). MoneyCheck says by how much
/// the total differs from what it should be; packet 16.1 makes every flow go through people, tills and the treasury.
/// </summary>
public sealed partial class TownSim
{
    /// Money in each building's till (empty with ClosedMoney and Barter off).
    public double[] Till = [];
    /// Money made (minted), brought into town and taken out of town since the start; the total at the start.
    public double Minted, Imported, Exported, MoneyAtStart;

    /// All the money in town: people (alive or not: the dead's money stays until inherited), tills, the treasury, and
    /// whatever packet 16.1 adds (the bank's vault, strangers' purses) through MoneyElsewhere.
    public double TotalMoney()
    {
        double s = Treasury;
        foreach (var n in People) s += n.Money;
        foreach (double t in Till) s += t;
        double other = 0; MoneyElsewhere(ref other);
        return s + other;
    }

    partial void MoneyElsewhere(ref double sum);

    /// How far the total is from the start plus minted plus imported minus exported (0 when money is conserved).
    public double MoneyCheck() => TotalMoney() - (MoneyAtStart + Minted + Imported - Exported);
}
