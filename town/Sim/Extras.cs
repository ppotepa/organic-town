namespace Town.Sim;

/// <summary>Stage 6+: the optional buildings a configuration asks for (cemetery, church, bank, guardhouse ...). Each stage's
/// lead hook adds its buildings here behind their switches; with none, the map is the one of before.</summary>
public sealed partial class TownSim
{
    static List<ExtraBuilding> ExtrasFor(TownConfig c)
    {
        var list = new List<ExtraBuilding>();
        if (c.Graves) list.Add(new ExtraBuilding(BuildingKind.Cemetery, 12, 9, "Cemetery", ExtraZone.Edge));   // 7.4
        if (c.Bank || c.Loans) list.Add(new ExtraBuilding(BuildingKind.Bank, 7, 6, "Bank", ExtraZone.NearPlaza));   // 8.1
        if (c.NewJobs || c.Construction) list.Add(new ExtraBuilding(BuildingKind.Yard, 9, 6, "Yard", ExtraZone.Mid));   // 8.3: wood and stone
        if (c.Plots || c.Construction)   // 8.2: plots to build on; a finished house turns its plot into a House
            for (int k = 1; k <= 6; k++) list.Add(new ExtraBuilding(BuildingKind.Plot, 6, 5, "Plot " + k, ExtraZone.Mid));
        if (c.Police || c.Court) list.Add(new ExtraBuilding(BuildingKind.Guardhouse, 8, 6, "Guardhouse", ExtraZone.NearPlaza));   // 9.4
        if (c.Church) list.Add(new ExtraBuilding(BuildingKind.Church, 9, 7, "Church", ExtraZone.NearPlaza));   // 10.2
        return list;
    }
}
