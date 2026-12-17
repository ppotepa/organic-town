namespace Town.Sim;

/// <summary>Stage 10 switches of a memory (lead), set by TownSim when it creates the memory.</summary>
public sealed partial class Memory
{
    /// 10.1: sleep may key the rules it makes by the day of the week (Cfg.Calendar).
    public bool Weekdays { get; init; }
    /// 10.4: sleep forms categories and recall falls back to them (Cfg.Generalise).
    public bool Generalising { get; init; }
}
