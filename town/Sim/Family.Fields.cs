namespace Town.Sim;

/// <summary>Stage 7: sex is used only for couples and births; no difference in behaviour or jobs is written in.</summary>
public enum Sex : byte { F, M }

/// <summary>Stage 7 fields shared by several packets (lead). −1 = none.</summary>
public sealed partial class Npc
{
    public Sex Sex;
    public int Partner = -1, Mother = -1, Father = -1;
    /// Tick of birth in the town, or −1 for the town's first people and newcomers from outside.
    public int BornTick = -1;
}
