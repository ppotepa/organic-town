namespace Town.Sim;

/// <summary>
/// Stage 14.0: named sets of switches. "Full" turns on every mechanism of stages 0-13 that adds something to the town;
/// the variants that replace one behaviour by another (WarnOnly, SleepReplayByGain) stay off, and the policy stays
/// Rules (the brain extras are on, so that Policy=Brain works in full). The TownConfig defaults do not change, so the
/// registered hashes and experiments stay as they were. On the command line: Preset=Full, before any other Name=value,
/// which then override it.
/// </summary>
public static class Presets
{
    /// Applies a preset by name; false if there is none of that name.
    public static bool Apply(TownConfig c, string name)
    {
        switch (name.Trim().ToLowerInvariant())
        {
            case "full": ApplyFull(c); return true;
            case "none": case "default": return true;
            default: return false;
        }
    }

    /// Room for people in the full town: births over a few years of game time and the strangers' pool (11.4).
    public static int CapFor(int people) => people + people / 2 + TownSim.StrangerPool + 40;

    public static void ApplyFull(TownConfig c)
    {
        // The world: the big town of stage 13 (three districts, 400 people); the organic town when BigTown=false.
        c.BigTown = true; c.People = 400; c.Organic = true;
        c.PeopleCap = CapFor(c.People);
        c.Districts = true;                       // 14.1: every mechanism works district by district

        // Memory (stage 1): replay at night, pruning and rules.
        c.SleepConsolidation = true;

        // Stage 3 and 6: the brain's extras (used only under Policy=Brain).
        c.BrainShaping = true; c.BrainTraces = true; c.BrainImagine = true;

        // Stage 5 and 12.3: animals breed, wolves follow the deer and keep out of the town.
        c.Breeding = true; c.PreyBreeding = true; c.WolvesShy = true;

        // Stage 7: family and generations.
        c.Sexes = true; c.Families = true; c.Births = true; c.Graves = true; c.Mourning = true;
        c.Inheritance = true; c.Evolution = true; c.BrainCost = true; c.Legends = true;

        // Stage 8: property and economy.
        c.Bank = true; c.Loans = true; c.Plots = true; c.Construction = true; c.NewJobs = true;
        c.Skills = true; c.Rent = true; c.Taxes = true; c.Projects = true;

        // Stage 9: crime and justice.
        c.Theft = true; c.Fights = true; c.Witnesses = true; c.Police = true; c.Court = true;
        c.Bribes = true; c.Vigilantes = true; c.Dogs = true; c.Conscience = true; c.TheoryOfMind = true;

        // Stage 8b: roads from use, the town grows.
        c.SlowGrass = true; c.RoadBuilding = true; c.RoadDecay = true; c.Growth = true;

        // Stage 10: faith, rituals and institutions.
        c.Calendar = true; c.MarketDay = true; c.Church = true; c.ParishBook = true; c.Signposts = true; c.Generalise = true;

        // Stage 11: health and the outside world.
        c.Contagion = true; c.Doctor = true; c.Remedies = true; c.Alcohol = true; c.Nightmares = true;
        c.Strangers = true; c.Bandits = true; c.Fires = true; c.Floods = true;
    }
}
