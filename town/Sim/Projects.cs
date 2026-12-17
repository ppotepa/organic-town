namespace Town.Sim;

/// <summary>
/// Stage 8.6: multi-day projects (Cfg.Projects). A living adult who owns nothing and shares a home adopts "save for a
/// plot"; when money + savings reach the target it buys the plot and takes up "build my house" until the house is done.
/// A project is an agenda item (cue Project, kept until done). Project state lives in per-NPC arrays here.
/// </summary>
public sealed partial class TownSim
{
    public int ProjectsStarted, ProjectsDone;
    /// Ticks of building work done by owners themselves (at half a builder's rate).
    public long OwnerHelpTicks;

    const byte PkNone = 0, PkSave = 1, PkBuild = 2;
    byte[]? _pk;                     // project kind per NPC id
    int[]? _pDay, _pVisit, _pStay, _pLast;   // last daily check, last site visit day, tick the stay ends (0 = not arrived), last credit tick

    void EnsureProj()
    {
        if (_pk != null) return;
        _pk = new byte[Cap]; _pDay = new int[Cap]; _pVisit = new int[Cap]; _pStay = new int[Cap]; _pLast = new int[Cap];
        Array.Fill(_pDay, -1); Array.Fill(_pVisit, -1);
    }

    bool HasProject(Npc n, byte kind) => Cfg.Projects && _pk != null && n.Id < _pk.Length && _pk[n.Id] == kind;
    bool Saving(Npc n) => HasProject(n, PkSave);

    /// Saving NPCs skip the tavern unless lonely (Social >= 80).
    bool SkipsTavern(Npc n) => Cfg.Projects && Saving(n) && n.Social < 80;

    /// The NPC's own open building site, or null.
    BuildingSite? OwnOpenSite(Npc n)
    {
        if (!Cfg.Projects || !Cfg.Construction) return null;
        foreach (var s in Sites) if (s.Open && !s.Done && s.Owner == n.Id) return s;
        return null;
    }

    double? CheapestPlotPrice()
    {
        double? best = null;
        foreach (var p in Map.OfKind(BuildingKind.Plot))
            if (Owner[p.Id] < 0) { double pr = PlotPrice(p); if (best == null || pr < best) best = pr; }
        return best;
    }

    /// What a save project aims for: cheapest free plot + site coins + reserve; 0 when no plot is free.
    public double ProjectTarget(Npc n) => CheapestPlotPrice() is double p ? p + SiteCoins + Reserve : 0;
    /// Progress of a save project, 0-1+ ((money + savings) / target).
    public double ProjectProgress(Npc n) { double t = ProjectTarget(n); return t > 0 ? (n.Money + n.Savings) / t : 0; }

    /// Mean number of agenda items per living NPC now (for the E1 check).
    public double MeanAgendaLength()
    {
        int c = 0, sum = 0;
        foreach (var n in People) if (n.Alive) { c++; sum += n.Agenda.Count; }
        return c == 0 ? 0 : (double)sum / c;
    }

    /// The option a brain NPC is carrying out when the goal is part of a project (else null).
    Option? ProjectOption(Npc n)
    {
        if (n.Goal != Goal.Home) return null;
        if (OwnOpenSite(n) is { } s && n.GoalBuilding == s.Plot) return Option.Build;
        if (Saving(n) && BankId() >= 0 && n.GoalBuilding == BankId()) return Option.Save;
        return null;
    }

    /// Carry out Option.Save (to the bank, else home) or Option.Build (to the site).
    void DoProject(Npc n, Option o)
    {
        if (o == Option.Build && OwnOpenSite(n) is { } s) Set(n, Goal.Home, s.Plot);
        else if (o == Option.Save && BankId() >= 0) Set(n, Goal.Home, BankId());
        else Set(n, Goal.Home, n.Home);
    }

    void SyncProjectItem(Npc n)
    {
        n.Agenda.RemoveWhere(o => o.Cue == IntentCue.Project);
        if (_pk![n.Id] == PkNone) return;
        int b; string why;
        if (_pk[n.Id] == PkSave)
        {
            var best = Map.OfKind(BuildingKind.Plot).Where(p => Owner[p.Id] < 0).OrderBy(p => PlotPrice(p)).FirstOrDefault();
            b = best?.Id ?? n.Home;
            why = $"save for a plot ({Math.Min(999, ProjectProgress(n) * 100):F0}%)";
        }
        else
        {
            var s = Sites.FirstOrDefault(x => x.Owner == n.Id && !x.Done);
            b = s?.Plot ?? n.Home; why = "build my house";
        }
        n.Agenda.Add(new Intent(Goal.Home, b, why, IntentCue.Project, Tick), out _);
    }

    void EndProject(Npc n, bool done)
    {
        if (done) ProjectsDone++;
        _pk![n.Id] = PkNone; _pStay![n.Id] = 0;
    }

    void StartProject(Npc n, byte kind) { _pk![n.Id] = kind; ProjectsStarted++; }

    /// Once a day: adopt, retarget, move from saving to building, finish.
    void ProjectDaily(Npc n)
    {
        int id = n.Id;
        if (_pk![id] == PkNone && n.Alive && (n.Age < 0 || n.Age >= 20) && n.Patience > 0.4 && !OwnsSomething(id)
            && LivingResidents(n.Home) >= 2 && CheapestPlotPrice() != null)
            StartProject(n, PkSave);
        if (_pk[id] == PkSave)
        {
            if (CheapestPlotPrice() == null || OwnsSomething(id)) EndProject(n, OwnsSomething(id));   // no plot left, or got one otherwise
        }
        if (_pk[id] == PkBuild)
        {
            var site = Sites.FirstOrDefault(x => x.Owner == id);
            if (site == null) EndProject(n, false);                  // the site was dropped
            else if (site.Done) EndProject(n, true);
        }
        SyncProjectItem(n);
    }

    partial void ProjectCues(Npc n, int hour, bool night, ref bool handled)
    {
        if (!Cfg.Projects || !n.Alive) return;
        EnsureProj();
        int id = n.Id, day = Tick / TownClock.TicksPerDay;
        if (_pDay![id] != day) { _pDay[id] = day; ProjectDaily(n); }

        // Saving: buy the plot as soon as the money is there.
        if (_pk![id] == PkSave && Cfg.Construction && ProjectProgress(n) >= 1 && TryBuyPlot(n, true))
        {
            EndProject(n, true);
            StartProject(n, PkBuild);
            SyncProjectItem(n);
        }

        // Building: the owner visits an open site once a day after work, not at night, and helps at half a builder's rate.
        if (_pk[id] != PkBuild) { _pLast![id] = 0; return; }
        var site = OwnOpenSite(n);
        if (site == null) { _pLast![id] = 0; return; }
        bool rules = Cfg.Policy != PolicyKind.Brain;
        if (n.Inside == site.Plot)
        {
            int dt = _pLast![id] > 0 ? Math.Min(Tick - _pLast[id], Cfg.ReplanTicks) : 0;
            _pLast[id] = Tick;
            site.Progress += 0.5 * dt; OwnerHelpTicks += dt;
            if (!rules) return;
            if (_pStay![id] == 0) _pStay[id] = Tick + 60;
            if (Tick < _pStay[id] && !night) { handled = true; return; }
            _pStay[id] = 0; Set(n, Goal.Home, n.Home); handled = true;   // done for today
            return;
        }
        _pLast![id] = 0;
        if (!rules) return;
        if (n.Goal == Goal.Home && n.GoalBuilding == site.Plot && _pVisit![id] == day && !night) { handled = true; return; }   // keep walking there
        if (!night && !AtWorkHours(n) && _pVisit![id] != day && n.Hunger < Cfg.HungryAt)
        {
            _pVisit[id] = day; _pStay![id] = 0;
            Set(n, Goal.Home, site.Plot);
            n.AddEvent(new NpcEvent(Tick, EventKind.Decided, "going to my building site", -1, site.Plot));
            handled = true;
        }
    }
}
