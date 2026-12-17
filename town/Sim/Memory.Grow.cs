namespace Town.Sim;

/// <summary>Stage 7.3: a child's memory grows with age. Only ActiveCapacity slots are used; the rest (up to Capacity)
/// open up as the child grows (set by TownSim.BirthsDay).</summary>
public sealed partial class Memory
{
    /// How many slots Allocate may fill now; equal to Capacity for everyone but a growing child.
    public int ActiveCapacity;
}
