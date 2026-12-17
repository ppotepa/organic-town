namespace Town.Sim;

public enum HealthState : byte { Susceptible, Exposed, Sick, Recovered }

/// <summary>Stage 11.1 fields of the NPC: where it is in the illness (separate from the older Sick of Cfg.Illness).</summary>
public sealed partial class Npc
{
    public HealthState HState;
    /// Tick the current state started, and the tick it ends (Exposed, Sick).
    public int HSince = -1, HEnd = -1;
    public bool EverInfected;
    /// This sickness: the doctor was visited; a remedy was tried (which, when), and its verdict is still open.
    internal bool DocVisited, RemedyTried, RemedyPending;
    internal int TriedRemedy = -1, TriedAt;
}

/// <summary>
/// Stage 11.1: an illness spreads by contact (Cfg.Contagion), a doctor treats the sick (Cfg.Doctor), and beliefs about
/// remedies, true (0, 1) and false (2, 3), travel in talk (Cfg.Remedies). Its own stream; separate from Cfg.Illness.
/// The surgery is the House the doctor lives in. Beta (per tick, per infectious-susceptible pair in contact) was tuned on dev seeds.
/// </summary>
public sealed partial class TownSim
{
    public const double Beta = 0.00021;
    const int Day = TownClock.TicksPerDay;
    const double SickHungerFactor = 1.2, DoctorCut = 0.4, RemedyCut = 0.3;
    public const int RemedyKinds = 4;
    static bool RemedyWorks(int id) => id <= 1;

    Random? _healthRng;
    Random HealthRng => _healthRng ??= new Random(Cfg.Seed * 295075147 + 103);
    /// Remedy beliefs (the first holders, retelling) draw from their own stream, so Remedies does not shift the infections.
    Random? _remedyRng;
    Random RemedyRng => _remedyRng ??= new Random(Cfg.Seed * 295075147 + 137);
    bool _seeded, _healthInit;
    int _doctor = -1;
    readonly List<int> _near = new();

    /// Counters: infections, the peak number sick at once and its day (1-based), the first day with no Exposed or Sick after
    /// the seeding (0 = not yet), remedy tries, doctor visits.
    public long Infections, RemedyTries, DoctorVisits;
    public int PeakSick, PeakSickDay, WaveEndDay;
    int _exposedNow, _sickNow;

    public int DoctorId => _doctor;

    static bool IsAdultH(Npc n) => n.Age < 0 || n.Age >= 18;

    void Infect(Npc n)
    {
        n.HState = HealthState.Exposed; n.HSince = Tick; n.EverInfected = true;
        n.HEnd = Tick + (int)(Day * (1 + HealthRng.NextDouble()));
        _exposedNow++; Infections++;
    }

    void FallSick(Npc n)
    {
        n.HState = HealthState.Sick; n.HSince = Tick;
        n.HEnd = Tick + (int)(Day * (3 + 2 * HealthRng.NextDouble()));
        n.DocVisited = n.RemedyTried = n.RemedyPending = false; n.TriedRemedy = -1;
        _exposedNow = Math.Max(0, _exposedNow - 1); _sickNow++;
        if (_sickNow > PeakSick) { PeakSick = _sickNow; PeakSickDay = Tick / Day + 1; }
    }

    void Recover(Npc n)
    {
        if (n.RemedyPending) { Believe(n, n.TriedRemedy, +0.1f); n.RemedyPending = false; }   // "it worked": the illusion of a cure
        n.HState = HealthState.Recovered; n.HSince = Tick; n.HEnd = -1;
        _sickNow = Math.Max(0, _sickNow - 1);
    }

    partial void ContagionStep(Npc n)
    {
        if (Cfg.Doctor && n.Id == _doctor && n.Inside == n.Home && AtWorkHours(n)) { PayWageHour(n, Cfg.WagePerTick); n.Stats.WorkTicks++; }
        if (!_seeded && Tick >= Day + 8 * 60)
        {
            _seeded = true;
            var adults = People.Where(p => p.Alive && IsAdultH(p)).ToList();
            if (adults.Count > 0) Infect(adults[HealthRng.Next(adults.Count)]);
        }
        switch (n.HState)
        {
            case HealthState.Susceptible: case HealthState.Recovered: return;
            case HealthState.Exposed:
                if (Tick >= n.HEnd) { FallSick(n); }
                break;
            case HealthState.Sick:
                if (Tick >= n.HEnd) { Recover(n); return; }
                SickStep(n);
                break;
        }
        Spread(n);
    }

    void Spread(Npc n)
    {
        if (n.Inside >= 0)
        {
            var here = _inside[n.Inside];
            for (int i = 0; i < here.Count; i++) Contact(People[here[i]]);
        }
        else
        {
            PeopleNear(n.X, n.Y, 1, _near);
            for (int i = 0; i < _near.Count; i++) Contact(People[_near[i]]);
        }
    }

    void Contact(Npc o)
    {
        if (o.HState != HealthState.Susceptible || !o.Alive) return;
        if (HealthRng.NextDouble() < Beta * (Cold(o) ? 1.5 : 1)) Infect(o);   // 18.1: the cold catch it more easily
    }

    /// One tick of being Sick: hunger rises faster, the doctor is visited, a remedy tried.
    void SickStep(Npc n)
    {
        n.Hunger = Math.Min(100, n.Hunger + Cfg.HungerPerTick * (SickHungerFactor - 1) * (n.Activity == Activity.Sleeping ? 0.5 : 1));
        if (Cfg.Doctor && !n.DocVisited && _doctor >= 0 && n.Id != _doctor && n.Inside == People[_doctor].Home && People[_doctor].Alive
            && People[_doctor].Inside == People[_doctor].Home && People[_doctor].HState != HealthState.Sick)
        {
            int h = TownClock.Hour(Tick);
            if (h >= 8 && h < 18)
            {
                n.DocVisited = true; DoctorVisits++;
                n.HEnd = Tick + (int)((n.HEnd - Tick) * (1 - DoctorCut));
            }
        }
        if (Cfg.Remedies)
        {
            if (!n.RemedyTried && (Tick + n.Id) % 30 == 0) TryRemedy(n);
            else if (n.RemedyPending && Tick - n.TriedAt >= 2 * Day) { Believe(n, n.TriedRemedy, -0.3f); n.RemedyPending = false; }
        }
    }

    static int RemedySlot(Npc n, int id)
    {
        var mem = n.Mem;
        for (int i = 0; i < mem.Count; i++) if (mem.Items[i].Kind == MemoKind.Remedy && mem.Items[i].Subject == id) return i;
        return -1;
    }

    /// The most believed remedy (ties: lowest id), or −1.
    static int StrongestRemedy(Npc n, Npc? lacking = null, float min = 0)
    {
        int best = -1; float bv = min;
        var mem = n.Mem;
        for (int i = 0; i < mem.Count; i++)
        {
            ref var m = ref mem.Items[i];
            if (m.Kind != MemoKind.Remedy || m.Value <= 0 || lacking != null && RemedySlot(lacking, m.Subject) >= 0) continue;
            if (best < 0 && m.Value >= min || best >= 0 && (m.Value > bv || m.Value == bv && m.Subject < mem.Items[best].Subject)) { best = i; bv = m.Value; }
        }
        return best < 0 ? -1 : mem.Items[best].Subject;
    }

    static void Believe(Npc n, int id, float delta)
    {
        int s = RemedySlot(n, id);
        if (s >= 0) n.Mem.Items[s].Value = Math.Clamp(n.Mem.Items[s].Value + delta, 0f, 1f);
    }

    void TryRemedy(Npc n)
    {
        int id = StrongestRemedy(n, null, 0.3f);
        if (id < 0) return;
        n.RemedyTried = true; n.TriedRemedy = id; n.TriedAt = Tick; RemedyTries++;
        if (RemedyWorks(id))
        {
            n.HEnd = Tick + (int)((n.HEnd - Tick) * (1 - RemedyCut));
            int s = RemedySlot(n, id);
            if (s >= 0) n.Mem.Items[s].Value = 0.9f;
        }
        else n.RemedyPending = true;   // judged at recovery (+0.1 within 2 days) or after 2 days (−0.3)
    }

    partial void HealthDay()
    {
        int day = Tick / Day + 1;
        if (!_healthInit)
        {
            _healthInit = true;
            if (Cfg.Remedies)
                foreach (var p in People)
                {
                    if (!p.Alive) continue;
                    if (RemedyRng.NextDouble() < 0.15)
                        p.Mem.Store(new Memo { Kind = MemoKind.Remedy, Subject = RemedyRng.Next(RemedyKinds), Value = 0.7f, ObservedAt = Tick, Source = -1 }, Tick);
                }
        }
        if (Cfg.Doctor && (_doctor < 0 || !People[_doctor].Alive))
        {
            Npc? best = null;
            foreach (var p in People)
                if (p.Alive && p.Job == Job.None && IsAdultH(p) && (best == null || p.P.C > best.P.C)) best = p;
            if (best != null) { _doctor = best.Id; SetJob(best, Job.Doctor, best.Home); }
        }
        if (Cfg.Contagion)
        {
            _exposedNow = _sickNow = 0;
            foreach (var p in People)
            {
                if (!p.Alive) continue;
                if (p.HState == HealthState.Exposed) _exposedNow++; else if (p.HState == HealthState.Sick) _sickNow++;
            }
            if (_seeded && WaveEndDay == 0 && day > 2 && _exposedNow + _sickNow == 0) WaveEndDay = day;
        }
    }

    /// A sick NPC stays home, except for the doctor (8:00-18:00, once) or food when the pantry is empty.
    partial void HealthCues(Npc n, int hour, bool night, ref bool handled)
    {
        if (n.HState != HealthState.Sick || n.Fleeing) return;
        if (n.Activity == Activity.Sleeping) { Set(n, Goal.Home, n.Home); handled = true; return; }   // stays in bed, not off to work
        // Keep walking to the shop already chosen (as Plan does), instead of re-choosing a shop every replan.
        if (n.Goal == Goal.Buy && n.Inside != n.GoalBuilding && n.Pantry == 0) { handled = true; return; }
        // Food first: with an empty pantry, restock before getting hungry (in the day), or at once when hungry.
        if (n.Pantry == 0 && n.Money >= Cfg.Price && (n.Hunger >= Cfg.HungryAt || n.Hunger >= 0.6 * Cfg.HungryAt && !night))
        { ChooseShop(n); handled = true; return; }
        if (Cfg.Doctor && !n.DocVisited && _doctor >= 0 && n.Id != _doctor && People[_doctor].Alive && hour >= 8 && hour < 18)
        { Set(n, Goal.Home, People[_doctor].Home); handled = true; return; }
        Set(n, Goal.Home, n.Home);
        handled = true;
    }

    partial void RemedyTalk(Npc a, Npc b)
    {
        TellRemedy(a, b);
        TellRemedy(b, a);
    }

    void TellRemedy(Npc teller, Npc listener)
    {
        var rng = RemedyRng;
        if (rng.NextDouble() >= 0.3) return;
        int id = StrongestRemedy(teller, listener);
        if (id < 0) return;
        var told = teller.Mem.Items[RemedySlot(teller, id)];
        double gain = TrustGain(listener, teller, Topic.Stock);
        double drift = Gaussian(rng) * 0.08;
        double v = Math.Clamp(told.Value * gain + drift, 0, 1);
        listener.Mem.Store(new Memo { Kind = MemoKind.Remedy, Subject = id, Value = (float)v, ObservedAt = Tick, Source = teller.Id, Count = told.Count + 1 }, Tick, (float)gain);
    }

    static double Gaussian(Random r)
    {
        double u = 1 - r.NextDouble(), v = r.NextDouble();
        return Math.Sqrt(-2 * Math.Log(u)) * Math.Cos(2 * Math.PI * v);
    }

    /// Share of the living NPCs in the set holding a false remedy belief (id 2 or 3, Value at least 0.5).
    public static double FalseRemedyShare(IEnumerable<Npc> set)
    {
        int total = 0, holding = 0;
        foreach (var n in set)
        {
            if (!n.Alive) continue;
            total++;
            for (int i = 0; i < n.Mem.Count; i++)
            {
                ref var m = ref n.Mem.Items[i];
                if (m.Kind == MemoKind.Remedy && !RemedyWorks(m.Subject) && m.Value >= 0.5f) { holding++; break; }
            }
        }
        return total == 0 ? 0 : (double)holding / total;
    }
}

public sealed partial class TownSim
{
    /// A newcomer who takes a dead NPC's place (LifeDay) starts healthy, sober, calm and with a clean record: nothing of
    /// stages 9-11 carries over from the slot's previous occupant. All of these hold their defaults when those stages are off.
    void ResetNewcomer(Npc n)
    {
        n.HState = HealthState.Susceptible; n.HSince = -1; n.HEnd = -1; n.EverInfected = false;
        n.DocVisited = n.RemedyTried = n.RemedyPending = false; n.TriedRemedy = -1;
        n.Intox = 0; n.Anger = 0; n.Guilt = 0; n.JailUntil = -1; n.ArrestsSeen = 0;
        n.KnownWitnesses = null; n.PrejudiceCut = null;
    }
}
