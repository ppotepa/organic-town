namespace Town.Sim;

/// <summary>Stage 17.0 (lead): state of nature shared by the packets of stage 17 (hashed under their switches).</summary>
public sealed partial class TownSim
{
    /// Forest biomass per tile, 0-1 (Cfg.LivingForest; null otherwise). A tile is a Tree tile while its biomass is 0.3 or more.
    public float[]? Biomass;
}
