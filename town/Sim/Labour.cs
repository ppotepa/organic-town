namespace Town.Sim;

/// <summary>
/// Stage 16.4: the labour market (Cfg.LabourMarket), once a day at midnight after the prices. Workplaces with a recipe
/// (bakery, farm, orchard) want as many workers as cover yesterday's sales or deliveries out x 1.1, between 1 and
/// max(2, 1.5 x today's workers); the difference is posted as vacancies at the workplace's wage. Job seekers (jobless,
/// gatherers, workers owed 2+ days of wages, workers unhappy 3 days) take the opening with the best daily wage minus
/// 0.05 per step from home. A till that could not pay for 3 days lets its newest worker go. Other workplaces keep theirs.
/// </summary>
public sealed partial class TownSim
{
    int[] _labUnpaid = [];          // per building: days in a row when every worker was owed wages
    double[] _labStock = [];        // per building: output stock at the last LabourDay (for deliveries out)
    int[] _labOpen = [];            // per building: openings after the last LabourDay
    public int HiresToday, FiresToday, HiresTotal, FiresTotal;

    /// Openings posted at building b after the last labour day (0 without LabourMarket).
    public int OpeningsAt(int b) => (uint)b < (uint)_labOpen.Length ? _labOpen[b] : 0;

    /// Mean wage per working day (coins) of the workers in each job, by Job; 0 where nobody works.
    public double[] MeanWageByJob()
    {
        int jobs = Enum.GetValues<Job>().Length;
        var sum = new double[jobs]; var cnt = new int[jobs];
        foreach (var n in People)
            if (n.Alive && n.Job != Job.None && n.Work >= 0) { sum[(int)n.Job] += DayWage(n.Job, n.Work); cnt[(int)n.Job]++; }
        for (int i = 0; i < jobs; i++) sum[i] = cnt[i] > 0 ? sum[i] / cnt[i] : 0;
        return sum;
    }

    /// Work factor of a newcomer to a job: 0.5 for 2 days after being hired, unless Skills already gives a beginner's output.
    /// The lead must multiply it into the work factor in Inside (next to SkillWork): wf *= WorkStartFactor(n).
    public double WorkStartFactor(Npc n) => Cfg.LabourMarket && !Cfg.Skills && Tick - n.HiredTick < 2 * TownClock.TicksPerDay ? 0.5 : 1;

    double DayWage(Job job, int work)
    {
        var (s, e) = Shift(job);
        return (Cfg.MarketPrices ? Wage(work) : Cfg.WagePerTick) * Math.Max(e - s, 1) * 60;
    }

    /// Output of one worker in a day and the good it is measured in, for jobs with a recipe.
    bool OutputPerDay(Job job, out double perDay, out Good g)
    {
        var (s, e) = Shift(job);
        double ticks = Math.Max(e - s, 1) * 60;
        g = Good.Bread; perDay = 0;
        switch (job)
        {
            case Job.Baker: perDay = Cfg.BreadPerBakerTick * ticks; g = Good.Bread; return perDay > 0;
            case Job.Farmer: perDay = (Cfg.GrainPerFarmerTick + Cfg.VegPerFarmerTick) / 2 * ticks; g = Good.Grain; return perDay > 0;
            case Job.Orchardist: perDay = Cfg.FruitPerTick * ticks; g = Good.Fruit; return perDay > 0;
        }
        return false;
    }

    static Job RecipeJobOf(BuildingKind k) => k switch { BuildingKind.Bakery => Job.Baker, BuildingKind.Farm => Job.Farmer, BuildingKind.Orchard => Job.Orchardist, _ => Job.None };

    partial void LabourDay()
    {
        int nb = Map.Buildings.Count;
        if (_labUnpaid.Length < nb) { Array.Resize(ref _labUnpaid, nb); Array.Resize(ref _labStock, nb); Array.Resize(ref _labOpen, nb); }
        HiresToday = 0; FiresToday = 0;
        Array.Clear(_labOpen);

        // Unhappiness counters and workers per building.
        var workers = new List<Npc>[nb];
        foreach (var n in People)
        {
            if (!n.Alive) continue;
            n.UnhappyDays = n.Emo.V < -0.3 ? n.UnhappyDays + 1 : 0;
            if (n.Job != Job.None && n.Work >= 0 && n.Work < nb && !IsGuardLike(n)) (workers[n.Work] ??= new()).Add(n);
        }

        // Firing: a till that could not pay anyone for 3 days lets its newest worker go (the job is gone, no vacancy).
        var firedAt = new bool[nb];
        if (Cfg.ClosedMoney)
            for (int b = 0; b < nb; b++)
            {
                var w = workers[b];
                if (w == null || w.Count == 0) { _labUnpaid[b] = 0; continue; }
                bool all = true;
                foreach (var n in w) if (n.WageOwed <= 1e-9) { all = false; break; }
                _labUnpaid[b] = all ? _labUnpaid[b] + 1 : 0;
                if (_labUnpaid[b] < 3) continue;
                _labUnpaid[b] = 0;
                Npc newest = w[0];
                foreach (var n in w) if (n.HiredTick > newest.HiredTick || n.HiredTick == newest.HiredTick && n.Id > newest.Id) newest = n;
                var job = newest.Job;
                newest.AddEvent(new NpcEvent(Tick, EventKind.Felt, $"lost the job as {job.ToString().ToLowerInvariant()} at {BName(b)}", -1, b));
                SetJob(newest, Job.None, -1);
                newest.UnhappyDays = 0;
                newest.WageOwed = 0;   // review: the claim on a till that cannot pay lapses (it would fall on the next employer)
                firedAt[b] = true;
                w.Remove(newest);
                FiresToday++; FiresTotal++;
            }

        // Openings: (job, work, count). Recipe workplaces recompute theirs; others keep the vacancies they have.
        var open = new List<(Job Job, int Work, int Count)>();
        var keep = new List<(Job Job, int Work)>();
        var recipeB = new bool[nb];
        for (int b = 0; b < nb; b++)
        {
            var job = RecipeJobOf(Map.Buildings[b].Kind);
            if (job == Job.None || !OutputPerDay(job, out double perDay, out Good g)) continue;
            if (!Cfg.Goods && !(job == Job.Baker && Cfg.MarketPrices)) continue;
            recipeB[b] = true;
            if (firedAt[b] || _labUnpaid[b] > 0) continue;   // review: a workplace that cannot pay does not hire
            int cur = 0;
            if (workers[b] != null) foreach (var n in workers[b]) if (n.Job == job) cur++;
            double stock = Cfg.Goods ? InvAt(b, g) + (job == Job.Farmer ? InvAt(b, Good.Vegetables) : 0) : 0;
            double outflow = Cfg.MarketPrices && job == Job.Baker
                ? _soldYesterday.Length > b ? _soldYesterday[b] : 0
                : Math.Max(0, cur * perDay - (stock - _labStock[b]));
            _labStock[b] = stock;
            int limit = Math.Max(2, (int)Math.Ceiling(cur * 1.5));
            int wanted = Math.Clamp((int)Math.Ceiling(outflow * 1.1 / perDay), 1, limit);
            if (wanted > cur) open.Add((job, b, wanted - cur));
        }
        foreach (var (job, work) in _vacancies)
        {
            if ((uint)work < (uint)nb && recipeB[work]) continue;   // recomputed above
            int i = open.FindIndex(o => o.Job == job && o.Work == work);
            if (i >= 0) open[i] = (job, work, open[i].Count + 1); else open.Add((job, work, 1));
        }
        _vacancies.Clear();

        // Seekers, in id order.
        foreach (var n in People)
        {
            if (!n.Alive || n.IsStranger || n.Age < 16 || open.Count == 0) continue;
            bool seeker = n.Job == Job.None || n.Job == Job.Gatherer && Cfg.Gatherers || n.UnhappyDays >= 3;
            double cur = n.Job == Job.None || n.Work < 0 ? 0 : DayWage(n.Job, n.Work);
            if (!seeker && n.Job != Job.None && n.Work >= 0 && n.WageOwed > 2 * cur) seeker = true;
            if (!seeker) continue;
            int best = -1; double bestScore = double.MinValue;
            for (int i = 0; i < open.Count; i++)
            {
                var (job, work, _) = open[i];
                if (job == n.Job && work == n.Work) continue;
                double wage = DayWage(job, work);
                if (n.Job != Job.None && wage <= cur) continue;
                int steps = n.Home >= 0 ? Paths.Steps(work, Map.Buildings[n.Home].DoorX, Map.Buildings[n.Home].DoorY) : 0;
                if (steps >= int.MaxValue / 2) steps = 1000;
                double score = wage - 0.05 * steps;
                if (score > bestScore) { bestScore = score; best = i; }
            }
            if (best < 0) continue;
            var (bj, bw, bc) = open[best];
            n.AddEvent(new NpcEvent(Tick, EventKind.Felt, $"took a job as {bj.ToString().ToLowerInvariant()} at {BName(bw)} for {DayWage(bj, bw):0.0} a day", -1, bw));
            if (n.Job != Job.None && n.Job != Job.Gatherer && n.Work >= 0 && !(n.Work < nb && recipeB[n.Work])) Vacate(n);
            SetJob(n, bj, bw);
            n.HiredTick = Tick; n.UnhappyDays = 0;
            n.WageOwed = 0;   // review: an old employer's debt does not pass to the new one
            HiresToday++; HiresTotal++;
            if (bc <= 1) open.RemoveAt(best); else open[best] = (bj, bw, bc - 1);
        }

        // What stays open goes back to the vacancy list (filled by FillVacancies, which also raises the wage).
        foreach (var (job, work, count) in open)
        {
            for (int i = 0; i < count; i++) _vacancies.Add((job, work));
            if ((uint)work < (uint)nb) _labOpen[work] = count;
        }
        VacanciesOpen = _vacancies.Count;
    }

    static bool IsGuardLike(Npc n) => n.Job == Job.Guard;
}
