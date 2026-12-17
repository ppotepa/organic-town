namespace Town.Sim;

/// <summary>Stage 8.3: new jobs (woodcutters, quarriers, a banker) and the town's materials, wood and stone, kept at the
/// Yard. Behind Cfg.NewJobs: with the switch off none of this runs, and the town is the one of stage 8.2.</summary>
public sealed partial class TownSim
{
    /// Wood and stone kept at the Yard (town-wide stock).
    public double Wood, Stone;
    /// Wood and stone added to the stock so far (after the cap of 500, so a full stock stops the counter).
    public double WoodCut, StoneCut;
    /// People without a job before InitJobs gave out the new ones (set when NewJobs is on).
    public int JoblessBeforeJobs;

    const double WoodPerTick = 0.02, StonePerTick = 0.015, MaterialCap = 500;
    const int NewWoodcutters = 6, NewQuarriers = 4;

    static bool IsAdult(Npc n) => n.Age < 0 || n.Age >= 18;   // Age is set by the life cycle from its first day; before that all are adults

    /// Hands out the new jobs at the end of the constructor: the jobless adults first (id order), then random Farmers and
    /// Vendors. Woodcutters and quarriers work at the Yard; a banker works at the Bank, if the town has one.
    partial void InitJobs()
    {
        var rng = new Random(Cfg.Seed * 179424673 + 11);   // own stream: does not move the town's draws
        int yard = Map.OfKind(BuildingKind.Yard).First().Id;
        int bank = Map.OfKind(BuildingKind.Bank).Select(b => b.Id).DefaultIfEmpty(-1).First();

        JoblessBeforeJobs = People.Count(n => n.Alive && n.Job == Job.None);
        var jobless = new Queue<Npc>(People.Where(n => n.Alive && n.Job == Job.None && IsAdult(n)));

        // The seats still to fill, in order: woodcutters, quarriers, then the banker.
        var seats = new List<(Job Job, int Work)>();
        for (int k = 0; k < NewWoodcutters; k++) seats.Add((Job.Woodcutter, yard));
        for (int k = 0; k < NewQuarriers; k++) seats.Add((Job.Quarrier, yard));
        if (bank >= 0) seats.Add((Job.Banker, bank));
        if (Cfg.Construction) for (int k = 0; k < 3; k++) seats.Add((Job.Builder, yard));   // 8.2: builders wait at the Yard

        // The Farmers and Vendors who may be drawn for a seat. Bakers are never drawn, so the last Baker stays.
        var drawable = People.Where(n => n.Alive && IsAdult(n) && (n.Job == Job.Farmer || n.Job == Job.Vendor)).ToList();
        int farmers = People.Count(n => n.Alive && n.Job == Job.Farmer);

        foreach (var (job, work) in seats)
        {
            if (jobless.Count > 0) { SetJob(jobless.Dequeue(), job, work); continue; }

            // Random draw among the Farmers and Vendors who may still be taken: never the last Farmer.
            var eligible = drawable.Where(n => n.Job == Job.Vendor || (n.Job == Job.Farmer && farmers > 1)).ToList();
            if (eligible.Count == 0) break;   // nobody left to take: the seat stays empty
            var pick = eligible[rng.Next(eligible.Count)];
            drawable.Remove(pick);
            if (pick.Job == Job.Farmer) farmers--;
            SetJob(pick, job, work);
        }
    }

    /// One tick of work for an NPC at its workplace (called from Inside when the NPC is working, with Cfg.NewJobs).
    partial void MaterialsWork(Npc n, double workFactor)
    {
        if (n.Job == Job.Woodcutter && Cfg.LivingForest) FellWork(n);   // stage 17.1: wood only by felling trees
        else if (n.Job == Job.Woodcutter)
        {
            double before = Wood;
            Wood = Math.Min(MaterialCap, Wood + WoodPerTick * workFactor);
            WoodCut += Wood - before;
        }
        else if (n.Job == Job.Quarrier)
        {
            double before = Stone;
            Stone = Math.Min(MaterialCap, Stone + StonePerTick * workFactor);
            StoneCut += Stone - before;
        }
    }
}
