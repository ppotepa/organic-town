namespace Town.Sim;

/// <summary>Stage 7.4: one death that was mourned. Closeness per mourner: 3 = partner, child or parent, 2 = housemate,
/// 1 = friend (mutual). Mourners are the living at the time of death, in index order.</summary>
public sealed record GraveRecord(int Id, string Name, int DiedTick, string Cause, int[] Mourners, int[] Closeness);

/// <summary>
/// Stage 7.4: graves, funerals and grief. With Mourning, the living close to a dead person grieve (Drives.Grief, which
/// fades with a half-life of 2 days and pulls the valence down); with Graves, a funeral the next day at 14:00-15:00 at
/// the cemetery, and grieving NPCs visit the grave for about an hour now and then (at most every 2 days).
/// </summary>
public sealed partial class TownSim
{
    /// Every death that was mourned, in order (kept with Mourning or Graves on).
    public readonly List<GraveRecord> GraveList = new();
    /// Mourner arrivals at a funeral (first time in the cemetery during it), and grave visits (arrivals at the cemetery).
    public long FuneralAttendance, GraveVisits;

    const int FuneralStartMinute = 14 * 60, FuneralMinutes = 60, FuneralSetOut = 90;   // mourners set out 1.5 h before (lead: the cemetery is ~80 steps away)
    const int VisitMinutes = 60, VisitCooldown = 2 * TownClock.TicksPerDay, VisitMaxTicks = 240;
    static readonly double GriefDecay = Math.Pow(0.5, 1.0 / (2 * TownClock.TicksPerDay));   // half-life 2 days

    /// A funeral: its record, the first tick of its hour, each mourner's generation at the death (a newcomer who takes
    /// a mourner's place is not a mourner), and who has attended it.
    sealed class Funeral(GraveRecord rec, int start, int[] gen)
    {
        public readonly GraveRecord Rec = rec;
        public readonly int Start = start;
        public readonly int[] Gen = gen;
        public readonly HashSet<int> Attended = new();
    }
    readonly List<Funeral> _funerals = new();

    /// One NPC's visits to the cemetery: since when it has been inside (−1 = not), and the current visit.
    sealed class GraveVisit { public int Since = -1, Start, Last = -1000000; public bool Going; }
    GraveVisit[]? _visits;
    int _cemetery = -2;                  // -2 = not looked up yet, -1 = none

    int CemeteryId()
    {
        if (_cemetery == -2) _cemetery = Map.OfKind(BuildingKind.Cemetery).Select(b => b.Id).DefaultIfEmpty(-1).First();
        return _cemetery;
    }

    GraveVisit VisitOf(Npc n)
    {
        if (_visits is null)
        {
            _visits = new GraveVisit[Cap];
            for (int i = 0; i < _visits.Length; i++) _visits[i] = new GraveVisit();
        }
        return _visits[n.Id];
    }

    /// How close the living o is to the dead n: 3 partner, child or parent; 2 housemate; 1 mutual friend; 0 none.
    int Closeness(Npc dead, Npc o)
    {
        if (o.Id == dead.Partner || o.Mother == dead.Id || o.Father == dead.Id || o.Id == dead.Mother || o.Id == dead.Father) return 3;
        if (o.Home == dead.Home) return 2;
        if (IsFriend(dead, o.Id) && IsFriend(o, dead.Id)) return 1;
        return 0;
    }

    /// Called in LifeDay before the place is taken over and the kin links are cut, so the dead one's ties are still there.
    partial void FuneralOnDeath(Npc n, string cause)
    {
        var who = new List<(Npc M, int C)>();
        foreach (var o in People)
        {
            if (o == n || !o.Alive) continue;
            int c = Closeness(n, o);
            if (c > 0) who.Add((o, c));
        }
        var rec = new GraveRecord(n.Id, n.Name, Tick, cause, who.Select(w => w.M.Id).ToArray(), who.Select(w => w.C).ToArray());
        GraveList.Add(rec);
        n.D.Grief = 0;   // the newcomer who takes this place starts without grief

        int funeral = Tick + TownClock.TicksPerDay + FuneralStartMinute;
        foreach (var (m, c) in who)
        {
            if (Cfg.Mourning)
            {
                m.D.Grief = Math.Max(m.D.Grief, c == 3 ? 80 : c == 2 ? 60 : 40);
                m.Emo.Feel(c == 3 ? -0.3 : c == 2 ? -0.2 : -0.1, 0.2, $"{n.Name} died", Tick);
            }
            if (Cfg.Graves) m.AddEvent(new NpcEvent(Tick, EventKind.Felt, $"{n.Name} died; funeral tomorrow at 14:00", n.Id, CemeteryId()));
        }
        if (Cfg.Graves)
        {
            _funerals.RemoveAll(f => f.Start + FuneralMinutes < Tick);   // past funerals
            _funerals.Add(new Funeral(rec, funeral, who.Select(w => w.M.Generation).ToArray()));
        }
    }

    /// The funeral this NPC is a mourner at right now, or null.
    Funeral? FuneralFor(Npc n)
    {
        foreach (var f in _funerals)
        {
            if (Tick < f.Start - FuneralSetOut || Tick >= f.Start + FuneralMinutes) continue;
            var mourners = f.Rec.Mourners;
            for (int k = 0; k < mourners.Length; k++)
                if (mourners[k] == n.Id && f.Gen[k] == n.Generation) return f;
        }
        return null;
    }

    /// Every tick per living NPC (when Mourning is on): grief fades; grief pulls the valence down.
    partial void MourningStep(Npc n)
    {
        var d = n.D;
        d.Grief *= GriefDecay;
        if (d.Grief > 10) n.Emo.V = Math.Clamp(n.Emo.V - 0.00002 * d.Grief, -1, 1);
    }

    /// In Plan (when Graves or Mourning is on): funerals, and the visit to the grave of a grieving NPC.
    partial void FuneralCues(Npc n, int hour, bool night, ref bool handled)
    {
        int cem = CemeteryId();
        if (cem < 0) return;   // no cemetery on the map: no funerals and no visits
        var v = VisitOf(n);
        bool inside = n.Inside == cem;
        if (inside) { if (v.Since < 0) { v.Since = Tick; GraveVisits++; } }
        else v.Since = -1;

        if (Cfg.Graves && n.Activity != Activity.Sleeping && FuneralFor(n) is Funeral f)
        {
            if (inside && Tick >= f.Start && f.Attended.Add(n.Id)) FuneralAttendance++;
            Set(n, Goal.Home, cem);   // Home to the cemetery: walk there and stay inside
            handled = true;
            return;
        }
        if (!Cfg.Mourning) return;

        if (v.Going)
        {
            // About an hour inside; the visit also ends after VisitMaxTicks, should the way there be blocked.
            if (Tick - v.Start <= VisitMaxTicks && !(inside && Tick - v.Since >= VisitMinutes))
            {
                Set(n, Goal.Home, cem);
                handled = true;
            }
            else v.Going = false;   // normal choices resume
            return;
        }
        if (n.D.Grief <= 30 || night || hour < 9 || hour >= 18 || AtWorkHours(n) || Tick - v.Last < VisitCooldown) return;
        v.Going = true; v.Start = Tick; v.Last = Tick;
        Set(n, Goal.Home, cem);
        handled = true;
        n.AddEvent(new NpcEvent(Tick, EventKind.Decided, "going to the cemetery to visit the grave", -1, cem));
    }
}
