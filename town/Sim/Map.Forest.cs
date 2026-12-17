namespace Town.Sim;

/// <summary>Stage 17.1: the door-connection check, for the nightly forest pass (Sim/Forest.cs).</summary>
public sealed partial class Map
{
    /// True if every placed building's door can be reached from the first building's door over walkable tiles.
    public bool AllDoorsConnected() => DoorsConnected();
}
