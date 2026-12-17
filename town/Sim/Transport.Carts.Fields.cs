namespace Town.Sim;

/// <summary>Stage 17.4: a person's own horse (Cfg.Horses with ClosedMoney). Hashed only with Horses on.</summary>
public sealed partial class Npc
{
    /// Bought a horse at a stable (once); rides trips longer than 30 tiles at speed 2 on roads.
    public bool OwnsHorse;
}
