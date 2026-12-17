namespace Town.Sim;

/// <summary>
/// Stage 7.5 (lead, after the dev run of evo-dev): with Inheritance a dead worker who leaves an heir is not replaced by
/// a newcomer in the same slot, so the job stayed empty for good: bakers and farmers died out and the town starved
/// (37-87% hungry by day 120 in a hard world). The job is now a vacancy, filled the same day by the first jobless adult
/// (id order) or, when there is none, by a newcomer from outside (if there is room), housed where the fewest live.
/// </summary>
public sealed partial class TownSim
{
    readonly List<(Job Job, int Work)> _vacancies = new();
    Random? _vacancyRng;
    public int VacanciesFilledLocal, VacanciesFilledNewcomer, VacanciesOpen;

    void Vacate(Npc n)
    {
        if (n.Job != Job.None && n.Work >= 0) _vacancies.Add((n.Job, n.Work));
    }

    void FillVacancies()
    {
        if (_vacancies.Count == 0) return;
        _vacancyRng ??= new Random(Cfg.Seed * 15485863 + 47);
        var left = new List<(Job, int)>();
        foreach (var (job, work) in _vacancies)
        {
            Npc? pick = null; int pickSteps = int.MaxValue;
            foreach (var p in People)
                if (p.Alive && p.Job == Job.None && p.Age >= 16)
                {
                    if (!Cfg.BigTown) { pick = p; break; }
                    // Big town (14.1): the jobless adult nearest the workplace (steps from its home door; ties to the lowest id).
                    int st = p.Home >= 0 && work >= 0 ? Paths.Steps(work, Map.Buildings[p.Home].DoorX, Map.Buildings[p.Home].DoorY) : int.MaxValue - 1;
                    if (pick is null || st < pickSteps) { pick = p; pickSteps = st; }
                }
            if (pick is null && Cfg.Gatherers)   // 15.4: the nearest gatherer moves up to a real job
            {
                foreach (var p in People)
                    if (p.Alive && !p.IsStranger && p.Job == Job.Gatherer && p.Age >= 16 && job != Job.Gatherer)
                    {
                        int st = p.Home >= 0 && work >= 0 ? Paths.Steps(work, Map.Buildings[p.Home].DoorX, Map.Buildings[p.Home].DoorY) : int.MaxValue - 1;
                        if (pick is null || st < pickSteps) { pick = p; pickSteps = st; }
                    }
            }
            if (pick is not null)
            {
                SetJob(pick, job, work);
                if (Cfg.LabourMarket) { pick.HiredTick = Tick; pick.UnhappyDays = 0; }
                pick.AddEvent(new NpcEvent(Tick, EventKind.Felt, $"took a job as {job.ToString().ToLowerInvariant()}", -1, work));
                VacanciesFilledLocal++;
            }
            else if (People.Count < Cap && NewcomerFor(job, work)) VacanciesFilledNewcomer++;
            else left.Add((job, work));
        }
        _vacancies.Clear();
        _vacancies.AddRange(left);
        VacanciesOpen = left.Count;
    }

    /// A newcomer from outside: memory size log-uniform over the town's range (the world outside does not evolve).
    bool NewcomerFor(Job job, int work)
    {
        if (!Map.Buildings.Any(b => b.Kind == BuildingKind.House)) return false;
        var rng = _vacancyRng!;
        int home = -1, fewest = int.MaxValue;
        foreach (var b in Map.Buildings)
        {
            if (b.Kind != BuildingKind.House) continue;
            int living = 0;
            foreach (var p in People) if (p.Alive && p.Home == b.Id) living++;
            if (living < fewest) { fewest = living; home = b.Id; }
        }
        int slots = (int)Math.Round(Cfg.MinSlots * Math.Pow((double)Cfg.MaxSlots / Cfg.MinSlots, rng.NextDouble()));
        var traits = Cfg.Personalities ? Personality.Draw(rng) : new Personality(0.5f, 0.5f, 0.5f, 0.5f, 0.5f);
        var sex = DrawSex();
        int id = People.Count;
        string first = Cfg.Sexes ? NameFor(sex, id) : LifeNames[rng.Next(LifeNames.Length)];
        var n = AddPerson(home, work, job, slots, traits, $"{first} {id}");
        n.Sex = sex;
        if (Cfg.LabourMarket) n.HiredTick = Tick;
        n.Age = 18 + rng.NextDouble() * 12;
        n.AddEvent(new NpcEvent(Tick, EventKind.Felt, $"came to town to work as {job.ToString().ToLowerInvariant()}", -1, work));
        return true;
    }
}
