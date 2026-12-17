namespace Town.Sim;

/// Stage 16.4: per-person labour-market fields (Cfg.LabourMarket). Not hashed yet (the lead adds them to StateHash).
public sealed partial class Npc
{
    /// Days in a row ending with Emo.V below -0.3.
    public int UnhappyDays;
    /// Tick when the person took its present job through the labour market (far in the past for the town's first workers).
    public int HiredTick = -1_000_000;
}
