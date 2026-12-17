namespace Town.Sim;

public sealed partial class Npc
{
    /// Stage 10.2: how strongly this person belongs to the parish, 0-1; -1 = not drawn yet (drawn lazily, in id order).
    internal double Belonging = -1;
}

/// <summary>
/// Stage 10.2 (Cfg.Church): a church, a priest, and Sunday mass (10:00-11:00; day 1 is a Monday, so Sundays are days 7, 14, 21).
/// People decide once each Sunday whether to go (0.3 + 0.6 x belonging); attendees set out at 8:30 and stay until 11:00.
/// At 10:45 the priest announces the news to everyone inside. Nothing here needs a per-tick hook: everything runs in
/// ChurchCues (every Plan call of an NPC, about every 15 minutes) or ChurchDay (midnight).
/// </summary>
public sealed partial class TownSim
{
    /// People inside the church at the announcement of each Sunday's mass (index 0 = the first Sunday), and who they were.
    public readonly List<int> MassAttendance = new();
    public readonly List<int[]> MassPeople = new();
    /// The day (0-based) of each mass in MassAttendance / MassPeople.
    public readonly List<int> MassDays = new();
    /// Masses where the priest spoke; items announced (deaths, convictions) and wolf warnings; talks held at mass.
    public long Announcements, DeathsAnnounced, ConvictionsAnnounced, WolfWarnings, MassTalks;
    /// The priest's NPC id, or -1.
    public int Priest => _priest;

    const int MassStart = 10 * 60, MassEnd = 11 * 60, MassSetOut = 8 * 60 + 30, MassAnnounce = 10 * 60 + 45, MassDecide = 8 * 60;
    const double AnnounceGain = 0.9;

    int _priest = -1, _church = -2, _belongNext;
    int _announcedDay = -1, _lastMassTick = 0, _lastConvScan;
    long _wolfSeen;
    int[]? _massDay;
    bool[]? _massGo;
    Random? _belongRng, _decideRng, _chatRng;
    readonly List<(int Id, int Gen, int Tick)> _convicts = new();

    int ChurchId()
    {
        if (_church == -2) _church = Map.OfKind(BuildingKind.Church).Select(b => b.Id).DefaultIfEmpty(-1).First();
        return _church;
    }

    /// Belonging of n: all trait values up to its id are drawn first, so the draw order is always id order.
    double BelongingOf(Npc n)
    {
        _belongRng ??= new Random(Cfg.Seed * 256203221 + 97);
        while (_belongNext <= n.Id)
        {
            if (_belongNext < People.Count) People[_belongNext].Belonging = _belongRng.NextDouble();
            _belongNext++;
        }
        return n.Belonging;
    }

    // ---------------------------------------------------------------- once a day

    partial void ChurchDay()
    {
        if (ChurchId() < 0) return;
        if (Cfg.Court) ScanConvictions();
        if (_priest >= 0 && People[_priest].Alive && People[_priest].Job == Job.Priest) return;
        // Appoint: the jobless adult with the highest agreeableness (ties: the oldest, then the lowest id).
        // If every adult has a job there is no priest (nobody is taken away from a job).
        Npc? best = null;
        foreach (var n in People)
        {
            if (!n.Alive || n.Job != Job.None || !IsAdult(n) || n.JailUntil > Tick) continue;
            if (best == null || n.P.A > best.P.A || n.P.A == best.P.A && n.Age > best.Age) best = n;
        }
        if (best == null) { _priest = -1; return; }
        SetJob(best, Job.Priest, ChurchId());
        _priest = best.Id;
        best.AddEvent(new NpcEvent(Tick, EventKind.Felt, "became the priest", -1, ChurchId()));
    }

    /// Daily: note the sentences handed down (the court logs "was sentenced by ..." in the convicted's own log).
    void ScanConvictions()
    {
        foreach (var p in People)
        {
            if (!p.Alive) continue;
            for (int k = 0; k < p.LogCount; k++)
            {
                var e = p.RecentEvent(k);
                if (e.Tick < _lastConvScan) break;
                if (e.Kind != EventKind.Felt || !e.Text.StartsWith("was sentenced by", StringComparison.Ordinal)) continue;
                if (_convicts.Exists(c => c.Id == p.Id && c.Tick == e.Tick)) continue;
                _convicts.Add((p.Id, p.Generation, e.Tick));
            }
        }
        _lastConvScan = Tick;
    }

    // ---------------------------------------------------------------- Sunday

    partial void ChurchCues(Npc n, int hour, bool night, ref bool handled)
    {
        if (TownClock.Weekday(Tick) != 6) return;
        int church = ChurchId();
        if (church < 0) return;
        int tod = Tick % TownClock.TicksPerDay, day = Tick / TownClock.TicksPerDay;
        _massDay ??= Enumerable.Repeat(-1, Cap).ToArray();
        _massGo ??= new bool[Cap];

        // Each person decides once, on its first call of the Sunday after 8:00.
        if (tod >= MassDecide && _massDay[n.Id] != day)
        {
            _decideRng ??= new Random(Cfg.Seed * 256203221 + 101);
            _massDay[n.Id] = day;
            _massGo[n.Id] = _decideRng.NextDouble() < 0.3 + 0.6 * BelongingOf(n);
        }
        bool priest = n.Id == _priest;
        bool havePriest = _priest >= 0 && People[_priest].Alive;
        bool attends = priest || havePriest && !n.IsStranger && _massDay[n.Id] == day && _massGo[n.Id];   // no priest, no mass; strangers do not attend
        bool inside = n.Inside == church;

        // The first Plan call of anyone at or after 10:45 holds the announcements (and records the mass).
        if (tod >= MassAnnounce && tod < MassEnd && _announcedDay != day && havePriest) HoldAnnouncements(church, day);
        if (inside && tod >= MassStart && tod < MassEnd) ChatAtMass(n, church);

        if (!attends || tod < MassSetOut || tod >= MassEnd) return;
        if (n.Activity == Activity.Sleeping || n.Fleeing || n.Hunger >= Cfg.HungryAt) return;   // the hungry eat first
        // Sunday mass comes before work: workers who attend leave their shift for the morning and go back after 11:00.
        Set(n, Goal.Home, church);      // Home to the church: walk there and stay inside
        if (inside && n.Activity != Activity.Socialising) n.Activity = Activity.Resting;
        handled = true;
    }

    /// Talk at mass, as in the tavern (Socialise): the same chance formula, Tell both ways, moods move together. The tavern
    /// rolls every tick; here an NPC is only visited by ChurchCues once per Plan call (every ReplanTicks), so the chance is
    /// scaled by ReplanTicks (capped at 1): about the same number of talks per hour. At most one talk per NPC per call.
    void ChatAtMass(Npc n, int church)
    {
        var here = _inside[church];
        if (here.Count < 2) return;
        _chatRng ??= new Random(Cfg.Seed * 256203221 + 103);
        double p = Math.Min(1, Cfg.GossipChance * Cfg.ReplanTicks * (0.5 + n.P.E) * (1 + 0.5 * n.Emo.V));
        if (_chatRng.NextDouble() >= p) return;
        var other = People[here[_chatRng.Next(here.Count)]];
        if (other.Id == n.Id || !other.Alive || other.Activity == Activity.Sleeping) return;
        string heardByN = Tell(other, n), heardByOther = Tell(n, other);
        if (Cfg.Legends) StoryTalk(n, other);
        n.TalkingWith = other.Id; n.TalkTick = Tick; other.TalkingWith = n.Id; other.TalkTick = Tick;
        double vn = n.Emo.V, vo = other.Emo.V;
        n.Emo.V += 0.2 * (vo - vn); other.Emo.V += 0.2 * (vn - vo);
        n.Emo.Feel(0.12 * (0.5 + n.P.E), 0.05, $"talked with {other.Name}", Tick);
        other.Emo.Feel(0.12 * (0.5 + other.P.E), 0.05, $"talked with {n.Name}", Tick);
        n.Activity = Activity.Socialising;
        n.AddEvent(new NpcEvent(Tick, EventKind.Talked, $"talked with {other.Name} at mass{heardByN}", other.Id, church));
        other.AddEvent(new NpcEvent(Tick, EventKind.Talked, $"talked with {n.Name} at mass{heardByOther}", n.Id, church));
        if (Cfg.Relations) AfterTalk(n, other);
        MassTalks++;
    }

    /// 10:45: the priest speaks to everyone inside the church. Called by the first ChurchCues of the Sunday at or after 10:45
    /// from someone inside.
    void HoldAnnouncements(int church, int day)
    {
        _announcedDay = day;
        var here = _inside[church].ToArray();
        MassAttendance.Add(here.Length);
        MassPeople.Add(here);
        MassDays.Add(day);
        if (_priest < 0 || !People[_priest].Alive || People[_priest].Inside != church) return;   // no priest in the church: no announcements
        var priest = People[_priest];
        int since = Math.Max(_lastMassTick, Tick - 7 * TownClock.TicksPerDay);
        var listeners = new List<Npc>();
        foreach (int id in here) if (id != priest.Id) listeners.Add(People[id]);
        Announcements++;

        // (a) the food shops: whoever does not know a shop learns where it is; the priest's own latest stock episode
        // goes on as hearsay (Source = the priest) laid down with gain 0.9.
        foreach (int shop in FoodShops)
        {
            int slot = -1;
            var pm = priest.Mem;
            for (int i = 0; i < pm.Count; i++)
                if (pm.Items[i].Kind == MemoKind.Stock && pm.Items[i].Subject == shop && (slot < 0 || pm.Items[i].ObservedAt > pm.Items[slot].ObservedAt)) slot = i;
            bool fresh = slot >= 0 && Tick - pm.Items[slot].ObservedAt < 3 * 60;   // news, not yesterday's
            foreach (var l in listeners)
            {
                if (!l.Mem.KnowsPlace(shop))
                    l.Mem.Store(new Memo { Kind = MemoKind.Place, Subject = shop, Value = 1, ObservedAt = Tick, Source = priest.Id }, Tick);
                if (!fresh) continue;
                var m = pm.Items[slot];
                m.Source = priest.Id; m.Hops = (byte)Math.Min(255, m.Hops + 1);
                l.Mem.Store(m, Tick, (float)AnnounceGain);
            }
        }

        // (b) deaths since the last mass (at most 7 days): a Story memory when the death became a story, else only counted.
        foreach (var d in Deaths)
        {
            if (d.Tick <= since) continue;
            DeathsAnnounced++;
            if (!Cfg.Legends) continue;
            var story = Stories.Find(s => s.DeadId == d.Id && s.Day == d.Tick / TownClock.TicksPerDay + 1);
            if (story == null) continue;
            foreach (var l in listeners)
                if (StorySlot(l.Mem, story.Id) < 0)
                    l.Mem.Store(new Memo { Kind = MemoKind.Story, Subject = story.Id, Value = story.Day, ObservedAt = Tick, Source = priest.Id }, Tick);
        }

        // (c) convictions since the last mass: less trust in the convicted; a convicted listener feels shame.
        if (Cfg.Court)
        {
            ScanConvictions();
            foreach (var c in _convicts)
            {
                if (c.Tick <= since) continue;
                ConvictionsAnnounced++;
                foreach (var l in here.Select(id => People[id]))
                {
                    if (l.Id == c.Id) { if (l.Generation == c.Gen) l.Emo.Feel(-0.2, 0.2, "shamed at mass", Tick); continue; }
                    if (!Cfg.Trust || c.Id >= People.Count || People[c.Id].Generation != c.Gen) continue;
                    var ti = TrustOf(l);
                    ti[c.Id * 2] *= 0.9f; ti[c.Id * 2 + 1] *= 0.9f;
                }
            }
        }

        // (d) a wolf hurt someone since the last mass: a warning.
        if (WolfDamage > _wolfSeen)
        {
            WolfWarnings++;
            foreach (var l in listeners) l.D.Safety = Math.Min(100, l.D.Safety + 5);
        }
        _wolfSeen = WolfDamage;
        _lastMassTick = Tick;

        foreach (var l in listeners)
        {
            l.AddEvent(new NpcEvent(Tick, EventKind.Heard, "heard the priest's announcements at mass", priest.Id, church));
            if (Cfg.ParishBook) ReadParishBook(l, 3);   // the priest reads the latest deaths from the parish book (10.3)
        }
    }
}
