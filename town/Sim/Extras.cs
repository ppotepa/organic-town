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
        if (c.Exchange) list.Add(new ExtraBuilding(BuildingKind.Exchange, 9, 7, "Exchange", ExtraZone.NearPlaza));   // 16.5: by the plaza (big town: the Old Town plaza)
        if (c.Goods)   // 15.3: the granary (big town: one at Old Town and one at Fieldside) and two orchards
        {
            for (int k = 1; k <= (c.BigTown ? 2 : 1); k++) list.Add(new ExtraBuilding(BuildingKind.Granary, 10, 7, c.BigTown ? "Granary " + k : "Granary", ExtraZone.NearPlaza));
            for (int k = 1; k <= 2; k++) list.Add(new ExtraBuilding(BuildingKind.Orchard, 12, 9, "Orchard " + k, ExtraZone.Edge));
        }
        if (c.Gatherers)   // 15.3: three huts near the woods
            for (int k = 1; k <= 3; k++) list.Add(new ExtraBuilding(BuildingKind.ForagerHut, 5, 4, "Forager hut " + k, ExtraZone.NearWoods));
        if (c.Livestock)   // 17.5: two pastures at the edge (big town: 2 per 100 people near the fields), a butcher per district
        {
            int pastures = c.BigTown ? Math.Max(2, c.People / 100 * 2) : 2;
            for (int k = 1; k <= pastures; k++) list.Add(new ExtraBuilding(BuildingKind.Pasture, 14, 10, "Pasture " + k, ExtraZone.Edge));
            for (int k = 1; k <= (c.BigTown ? 3 : 1); k++) list.Add(new ExtraBuilding(BuildingKind.Butcher, 6, 5, c.BigTown ? "Butcher " + k : "Butcher", ExtraZone.NearPlaza));
            if (c.Horses)
                for (int k = 1; k <= (c.BigTown ? 2 : 1); k++) list.Add(new ExtraBuilding(BuildingKind.Stable, 8, 6, c.BigTown ? "Stable " + k : "Stable", ExtraZone.Mid));
        }
        if (c.Crafts)   // 18.7: workshops for the crafts (small town: Weaver, Tannery, Shoemaker, Potter after its first two), a brewery
        {
            if (!c.BigTown)
                for (int k = 3; k <= 6; k++) list.Add(new ExtraBuilding(BuildingKind.Workshop, 8, 6, "Workshop " + k, ExtraZone.Mid));
            list.Add(new ExtraBuilding(BuildingKind.Brewery, 8, 6, "Brewery", ExtraZone.Mid));
        }
        if (c.Mining) list.Add(new ExtraBuilding(BuildingKind.Mine, 6, 5, "Mine", ExtraZone.NearRock));   // 18.7
        return list;
    }
}
