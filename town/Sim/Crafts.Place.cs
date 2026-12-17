namespace Town.Sim;

/// <summary>
/// Stage 18.7 (Cfg.Crafts, Cfg.Mining): which craft each workshop has and who works where. Workshops get their craft in Id
/// order: the big town Smithy, Weaver, Tailor, Tannery, Shoemaker, Potter (more workshops repeat the cycle); the small town
/// Smithy, Tailor and, from ExtrasFor, Weaver, Tannery, Shoemaker, Potter. The Brewery and the Mine are buildings of their
/// own (Sim/Extras.cs). Craft jobs are taken from the Smith share (the list keeps People entries); Smiths work at Smithies.
/// </summary>
public sealed partial class TownSim
{
    static readonly Craft[] BigCycle = [Craft.Smithy, Craft.Weaver, Craft.Tailor, Craft.Tannery, Craft.Shoemaker, Craft.Potter];
    static readonly Craft[] SmallCycle = [Craft.Smithy, Craft.Tailor, Craft.Weaver, Craft.Tannery, Craft.Shoemaker, Craft.Potter];

    /// The craft of each building from the map alone (usable before CraftsInit, when the job list is made).
    Craft[] ComputeCraftOf()
    {
        var r = new Craft[Map.Buildings.Count];
        var cycle = Cfg.BigTown ? BigCycle : SmallCycle;
        int i = 0;
        foreach (var b in Map.Buildings)
            if (b.Kind == BuildingKind.Workshop && b.Placed) r[b.Id] = cycle[i++ % cycle.Length];
        return r;
    }

    partial void AssignCrafts()
    {
        var plan = ComputeCraftOf();
        for (int i = 0; i < plan.Length && i < CraftOf.Length; i++) CraftOf[i] = plan[i];
    }

    int[] WorkshopsOf(Craft c, Craft[] plan)
    {
        var l = new List<int>();
        for (int i = 0; i < plan.Length; i++) if (plan[i] == c) l.Add(i);
        return l.ToArray();
    }

    /// Small and big town: add the craft jobs to the job list (before it is padded with jobless entries). `explicitPlaces`:
    /// the small town names each job's workplace here; the big town leaves -1 and AssignBigWorkplaces places them.
    void CraftJobs(List<(Job, int)> jobs, bool explicitPlaces)
    {
        if (!Cfg.Crafts) return;
        var plan = ComputeCraftOf();
        void Take(Job j, int place)
        {
            var entry = (j, explicitPlaces ? place : -1);
            int smiths = 0; foreach (var x in jobs) if (x.Item1 == Job.Smith) smiths++;
            int i = smiths > 3 ? jobs.FindLastIndex(x => x.Item1 == Job.Smith) : -1;
            if (i >= 0) jobs[i] = entry; else if (jobs.Count < Cfg.People) jobs.Add(entry);
        }
        foreach (var b in Map.OfKind(BuildingKind.Brewery)) { Take(Job.Brewer, b.Id); Take(Job.Brewer, b.Id); }
        foreach (var (job, craft) in CraftJobOf)
            foreach (int w in WorkshopsOf(craft, plan)) { Take(job, w); Take(job, w); }
        if (Cfg.Mining)
            foreach (var b in Map.OfKind(BuildingKind.Mine)) { Take(Job.Miner, b.Id); Take(Job.Miner, b.Id); Take(Job.Miner, b.Id); }
        if (explicitPlaces)
        {
            var smithies = WorkshopsOf(Craft.Smithy, plan);
            if (smithies.Length > 0)
            {
                int k = 0;
                for (int i = 0; i < jobs.Count; i++) if (jobs[i].Item1 == Job.Smith) jobs[i] = (Job.Smith, smithies[k++ % smithies.Length]);
            }
        }
    }

    static readonly (Job, Craft)[] CraftJobOf =
    [
        (Job.Weaver, Craft.Weaver), (Job.Tailor, Craft.Tailor), (Job.Tanner, Craft.Tannery), (Job.Shoemaker, Craft.Shoemaker), (Job.Potter, Craft.Potter),
    ];

    /// Big town: the workplaces of the craft jobs (AssignBigWorkplaces); Smiths only at Smithies.
    void CraftPlaces(Dictionary<Job, int[]> places)
    {
        if (!Cfg.Crafts) return;
        var plan = ComputeCraftOf();
        foreach (var (job, craft) in CraftJobOf) places[job] = WorkshopsOf(craft, plan);
        var smithies = WorkshopsOf(Craft.Smithy, plan);
        if (smithies.Length > 0) places[Job.Smith] = smithies;
        places[Job.Brewer] = Map.OfKind(BuildingKind.Brewery).Select(b => b.Id).ToArray();
        places[Job.Miner] = Map.OfKind(BuildingKind.Mine).Select(b => b.Id).ToArray();
    }
}
