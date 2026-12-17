namespace Town.Sim;

public sealed partial class Npc
{
    /// Arrests and convictions this NPC has seen or heard of, decaying with a half-life of 4 days (feeds JusticeRisk).
    public double ArrestsSeen;
    /// Guard patrol: the building it was last sent to and when. Jail: the tick it was last fed.
    internal int PatrolTarget = -1, PatrolTick = int.MinValue, JailFed = -1;
    /// The last tick a patrolling guard was paid up to (a patrol is work done outside the guardhouse).
    internal int PatrolPaid = -1;
    /// Work ticks counted when the patrol was last paid (time inside the guardhouse is paid there, not again).
    internal long PatrolWorkTicks;
}

/// <summary>
/// Stage 9.4 (Cfg.Police, Cfg.Court, Cfg.Bribes): guards, reports, patrols, arrests, bribes, trials and jail. Violence
/// is not shown; only numbers and log lines. Own random streams only; everything else is iterated in id order.
/// Arrests counts every jailing (in the act, or by a conviction); Convictions is the part of them that came from court.
/// </summary>
public sealed partial class TownSim
{
    /// A report in the guards' book: the incident, when it became known, and whether the court is done with it.
    sealed class GuardReport { public int Incident, Known; public bool Closed; }

    readonly List<GuardReport> _book = new();
    Random? _reportRng, _patrolRng;
    public long Arrests, ArrestsRight, ArrestsWrong, Convictions, ConvictionsRight, ConvictionsWrong, Bribes, JailDays, ReportsKnown, GuardPay;
    /// Ids of the people the court convicted, in order (one entry per conviction; a slot can be reused by a newcomer, so
    /// experiments that need the person track Generation at the tick of the conviction).
    public readonly List<int> ConvictedIds = new();

    const int JailTicksTheft = 2 * TownClock.TicksPerDay, JailTicksFight = 3 * TownClock.TicksPerDay;
    const int MaxGuards = 3, PatrolRetarget = 30, ArrestRadius = 4, SeenRadius = 10;
    static readonly double SeenDecay = Math.Pow(0.5, 0.25);   // half-life 4 days, applied once a day

    /// How much recent justice a person has seen, as a brake on crime (0 to 0.4). Wired to 9.1 by the lead.
    public double JusticeRisk(Npc n) => Math.Min(0.4, 0.1 * n.ArrestsSeen);

    int GuardhouseId() => Map.OfKind(BuildingKind.Guardhouse).Select(b => b.Id).DefaultIfEmpty(-1).First();

    bool OnShiftGuard(Npc g) => g.Alive && g.Job == Job.Guard && g.JailUntil <= Tick && AtWorkHours(g);

    partial void OnIncidentReport(Incident i)
    {
        _reportRng ??= new Random(Cfg.Seed * 217645177 + 73);
        int known;
        if (i.Kind == IncidentKind.Fight) known = Tick;
        else if (i.Kind == IncidentKind.Pickpocket) { if (_reportRng.NextDouble() >= 0.5) { TryArrestInAct(i); return; } known = Tick + 60; }
        else known = Tick + 60;
        _book.Add(new GuardReport { Incident = i.Id, Known = known });
        TryArrestInAct(i);
    }

    /// A guard on shift near the crime (within 4 tiles, or in the same building) takes the culprit at once.
    void TryArrestInAct(Incident i)
    {
        if (!Cfg.Police) return;
        var c = People[i.Culprit];
        if (!c.Alive || c.Generation != i.CulpritGen) return;
        foreach (var g in People)
        {
            if (g.Id == c.Id || !OnShiftGuard(g)) continue;
            bool near = i.Building >= 0 && g.Inside == i.Building
                        || g.Inside < 0 && Math.Max(Math.Abs(g.X - i.X), Math.Abs(g.Y - i.Y)) <= ArrestRadius * (Cfg.Wear && g.Armed ? 1.5 : 1)   // 18.1: an armed guard steps in from farther
                        || g.Inside >= 0 && Math.Max(Math.Abs(g.X - i.X), Math.Abs(g.Y - i.Y)) <= ArrestRadius * (Cfg.Wear && g.Armed ? 1.5 : 1);
            if (!near) continue;
            var r = _book.Count > 0 && _book[^1].Incident == i.Id ? _book[^1] : null;
            if (Cfg.Bribes && g.P.C < 0.35 && c.Money >= 5)
            {
                c.Money -= 5; g.Money += 5; Bribes++;
                if (r != null) r.Closed = true;
                g.AddEvent(new NpcEvent(Tick, EventKind.Felt, "took a bribe and looked away", c.Id, -1));
                return;
            }
            Jail(c, i, i.Kind == IncidentKind.Fight ? JailTicksFight : JailTicksTheft, false, g);
            if (r != null) r.Closed = true;
            return;
        }
    }

    /// Put c in jail for the given time; count it; people near the culprit learn of it (an arrest in the act).
    void Jail(Npc c, Incident i, int ticks, bool byCourt, Npc by)
    {
        if (!byCourt && c.JailUntil > Tick) return;   // already in jail: not arrested again
        c.JailUntil = Math.Max(c.JailUntil, Tick + ticks);
        c.NextPlan = Tick;
        c.JailFed = Tick;
        if (c.HuntParty >= 0) EndHunt(c, "arrested");
        c.Fleeing = false;
        Arrests++;
        bool right = c.Id == i.Culprit && c.Generation == i.CulpritGen;
        if (right) ArrestsRight++; else ArrestsWrong++;
        c.AddEvent(new NpcEvent(Tick, EventKind.Felt, byCourt ? $"was sentenced by {by.Name}" : $"was arrested by {by.Name}", by.Id, GuardhouseId()));
        if (byCourt) return;
        var near = new List<int>();
        PeopleNear(c.X, c.Y, SeenRadius, near, false);
        foreach (int id in near) if (People[id].Alive) People[id].ArrestsSeen += 1;
    }

    // ---------------------------------------------------------------- cues: jail and patrol

    partial void JusticeCues(Npc n, int hour, bool night, ref bool handled)
    {
        int gh = GuardhouseId();
        if (n.JailUntil > Tick)
        {
            if (gh < 0) return;
            // Rations: hunger does not grow in jail, and a hungry prisoner gets a meal.
            if (n.JailFed >= 0 && Tick > n.JailFed) n.Hunger = Math.Max(0, n.Hunger - Cfg.HungerPerTick * (Tick - n.JailFed));
            if (n.Hunger >= Cfg.HungryAt) n.Hunger = Math.Max(0, n.Hunger - Cfg.MealRelief);
            n.JailFed = Tick;
            Set(n, Goal.Home, gh);
            handled = true;
            return;
        }
        if (n.JailUntil >= 0)
        {
            n.JailUntil = -1; n.JailFed = -1;
            n.AddEvent(new NpcEvent(Tick, EventKind.Felt, "was released from the guardhouse", -1, gh));
        }
        if (!Cfg.Police || !OnShiftGuard(n) || gh < 0) { n.PatrolPaid = -1; return; }
        // Patrolling is work: paid like a shift at the workplace, for the time since the last plan (at most two replans).
        if (n.PatrolPaid >= 0)
        {
            long dt = Math.Min(Tick - n.PatrolPaid, 2 * Cfg.ReplanTicks) - (n.Stats.WorkTicks - n.PatrolWorkTicks);
            if (dt > 0) { PayWageHour(n, Cfg.WagePerTick * dt); n.Stats.WorkTicks += (int)dt; }
        }
        n.PatrolPaid = Tick; n.PatrolWorkTicks = n.Stats.WorkTicks;
        // A hungry guard first eats or buys food, as anyone else would (normal planning), then goes back on patrol.
        if (n.Hunger >= Cfg.HungryAt && (n.Pantry > 0 || n.Money >= Cfg.Price)) { n.PatrolPaid = -1; return; }
        if (n.PatrolTarget < 0 || Tick - n.PatrolTick >= PatrolRetarget)
        {
            n.PatrolTarget = PatrolTargetFor(n);
            n.PatrolTick = Tick;
        }
        Set(n, Goal.Home, n.PatrolTarget);
        handled = true;
    }

    /// The place of the most recent known report of the last 2 days; else the Market or a building on the plaza side.
    int PatrolTargetFor(Npc guard)
    {
        for (int k = _book.Count - 1; k >= 0; k--)
        {
            var r = _book[k];
            if (r.Known > Tick || Tick - Incidents[r.Incident].Tick > 2 * TownClock.TicksPerDay) continue;
            var i = Incidents[r.Incident];
            if (i.Building >= 0) return i.Building;
            int best = -1, bd = int.MaxValue;
            foreach (var b in Map.Buildings)
            {
                if (b.Kind == BuildingKind.Lot) continue;
                int d = Math.Abs(b.DoorX - i.X) + Math.Abs(b.DoorY - i.Y);
                if (d < bd) { bd = d; best = b.Id; }
            }
            if (best >= 0) return best;
        }
        _patrolRng ??= new Random(Cfg.Seed * 217645177 + 79);
        // Big town (14.1): the guard patrols around the market of its own district.
        int home = Cfg.BigTown ? MarketForFarmer(guard) : Market;
        if (_patrolRng.Next(2) == 0) return home;
        var mk = Map.Buildings[home];
        var side = Map.Buildings.Where(b => b.Kind != BuildingKind.Lot && b.Kind != BuildingKind.Plot
                                            && Math.Max(Math.Abs(b.DoorX - mk.DoorX), Math.Abs(b.DoorY - mk.DoorY)) <= 14).ToList();
        return side.Count == 0 ? home : side[_patrolRng.Next(side.Count)].Id;
    }

    // ---------------------------------------------------------------- once a day

    partial void JusticeDay()
    {
        foreach (var n in People)
        {
            if (!n.Alive) continue;
            n.ArrestsSeen *= SeenDecay;
            if (n.JailUntil > Tick) JailDays++;
        }
        if (Cfg.Police) { AppointGuards(); PayGuards(); }
        if (Cfg.Court) HoldCourt();
        foreach (var r in _book) if (r.Known <= Tick && r.Known > Tick - TownClock.TicksPerDay) ReportsKnown++;
    }

    void AppointGuards()
    {
        int gh = GuardhouseId();
        if (gh < 0) return;
        int have = People.Count(n => n.Alive && n.Job == Job.Guard);
        if (have >= MaxGuards) return;
        var cand = People.Where(n => n.Alive && n.Job == Job.None && IsAdult(n)).OrderByDescending(n => n.P.C).ThenBy(n => n.Id).Take(MaxGuards - have).ToList();
        foreach (var n in cand)
        {
            SetJob(n, Job.Guard, gh);
            n.AddEvent(new NpcEvent(Tick, EventKind.Felt, "became a guard", -1, gh));
        }
    }

    void PayGuards()
    {
        if (!(Cfg.Rent || Cfg.Taxes)) return;
        foreach (var n in People)
        {
            if (!n.Alive || n.Job != Job.Guard || Treasury < 2) continue;
            Treasury -= 2; n.Money += 2; GuardPay += 2;
        }
    }

    void HoldCourt()
    {
        int judge = Leader;
        if (judge < 0 || !People[judge].Alive)
        {
            judge = -1; double best = -1;
            foreach (var n in People)
                if (n.Alive && n.Job == Job.Guard && n.P.C > best) { best = n.P.C; judge = n.Id; }
        }
        if (judge < 0) return;
        var j = People[judge];
        float[]? trust = Cfg.Trust ? TrustOf(j) : null;

        // Testimonies by incident (in the order they were written).
        var byInc = new Dictionary<int, List<Testimony>>();   // only looked up by key, never iterated
        foreach (var t in Testimonies)
        {
            if (!byInc.TryGetValue(t.Incident, out var l)) byInc[t.Incident] = l = new List<Testimony>();
            l.Add(t);
        }
        foreach (var r in _book)
        {
            if (r.Closed || r.Known > Tick) continue;
            var inc = Incidents[r.Incident];
            if (Tick - inc.Tick < 6 * 60) continue;
            if (Tick - inc.Tick > 4 * TownClock.TicksPerDay) { r.Closed = true; continue; }
            if (!byInc.TryGetValue(r.Incident, out var ts)) continue;
            var scores = new List<(int Suspect, double Score)>();   // in first-named order
            foreach (var t in ts)
            {
                double w = t.Confidence * (trust == null ? TrustStart : trust[t.Witness * 2 + (int)Topic.Stock]);
                int k = scores.FindIndex(s => s.Suspect == t.Suspect);
                if (k < 0) scores.Add((t.Suspect, w)); else scores[k] = (t.Suspect, scores[k].Score + w);
            }
            int top = -1; double ts2 = 0;
            foreach (var (s, sc) in scores) if (sc > ts2 || sc == ts2 && top >= 0 && s < top) { ts2 = sc; top = s; }
            if (top < 0 || ts2 < 1.0 || top == judge || !People[top].Alive) continue;
            var c = People[top];
            r.Closed = true;
            Convictions++;
            ConvictedIds.Add(c.Id);
            if (c.Id == inc.Culprit && c.Generation == inc.CulpritGen) ConvictionsRight++; else ConvictionsWrong++;
            Jail(c, inc, inc.Kind == IncidentKind.Fight ? JailTicksFight : JailTicksTheft, true, j);
            LearnOfConviction(c, inc);
        }
    }

    /// The victim's housemates and everyone in the Guardhouse or the Market hear of it; the convicted is trusted less.
    void LearnOfConviction(Npc c, Incident inc)
    {
        int vh = inc.Victim >= 0 && inc.Victim < People.Count ? People[inc.Victim].Home : -1;
        int gh = GuardhouseId();
        foreach (var o in People)
        {
            if (!o.Alive) continue;
            if (o.Home == vh && vh >= 0 || gh >= 0 && o.Inside == gh || o.Inside == Market || Cfg.BigTown && o.Inside >= 0 && Map.Buildings[o.Inside].Kind == BuildingKind.Market) o.ArrestsSeen += 1;
            if (Cfg.Trust && o.Id != c.Id)
            {
                var ti = TrustOf(o);
                ti[c.Id * 2] *= 0.8f; ti[c.Id * 2 + 1] *= 0.8f;
            }
        }
    }
}
