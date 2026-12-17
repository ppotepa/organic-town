namespace Town.Sim;

/// Stage 16.1: per-person money fields.
public sealed partial class Npc
{
    /// Wages the workplace could not pay yet (Cfg.ClosedMoney); paid first when money comes in. Not hashed (the lead may add it).
    public double WageOwed;
}
