namespace Town.Sim;

/// <summary>Kinds of festival (stage 19). Appended at the end only.</summary>
public enum FestivalKind : byte { None, Harvest, Fair, Patron, Wedding }

/// <summary>
/// Stage 19.1-19.2 (lead): festivals and days off (Cfg.Festivals, Cfg.RestDays).
/// The festival calendar: the harvest festival on the last day of autumn, the patron's day on the second day of spring,
/// a fair every second Thursday (the market weekday), and a wedding on a Sunday after a couple formed in the past week
/// (with Families). The town gathers from 12:00 to 22:00 at the market of each district (the user: "impreza przy
/// markecie"). Work stops at noon except for bakers, vendors and barkeeps, who keep the stalls. Who goes is decided once a
/// day per person from an own stream: 0.4 + 0.5 E + 0.3 Belonging - 0.4 if hungry - 0.5 if sick - 0.3 if living far
/// from the venue. At the venue people dance (social need falls fast), talk three times as often as in the tavern, make
/// friends; at 15:00 an archery contest gives the best shot 10 coins from the treasury. The next morning they are tired.
/// Days off (RestDays): Sunday for all but barkeepers, priests, doctors and half the guards; farmers work Sundays in autumn.
/// </summary>
public sealed partial class TownSim
{
    public FestivalKind FestivalToday { get; private set; }
    public int FestivalAttendance { get; private set; }
    public int FestivalsHeld, ContestsHeld;
    public long FestivalTalks;
    public string FestivalName => FestivalToday switch
    {
        FestivalKind.Harvest => "Harvest festival", FestivalKind.Fair => "Fair", FestivalKind.Patron => "Patron's day",
        FestivalKind.Wedding => "Wedding", _ => "",
    };
    /// Venues of today's festival: the markets (every district has its own).
    public IReadOnlyList<int> FestivalVenues => _venues;

    const int FestStart = 12, FestEnd = 22, ContestHour = 15;
    readonly List<int> _venues = new();
    sbyte[] _attend = [];   // per person today: -1 undecided, 0 no, 1 yes
    Random? _festRng;
    int _couplesLastWeek = -1, _couplesNow;
    bool _newCoupleThisWeek;

    static bool IsFestHour(int h) => h >= FestStart && h < FestEnd;

    partial void FestivalDay()
    {
        _festRng ??= new Random(unchecked(Cfg.Seed * 1299709 + 19));
        int day = Tick / TownClock.TicksPerDay, dps = Math.Max(1, Cfg.DaysPerSeason);
        int dayInYear = day % (4 * dps), weekday = TownClock.Weekday(Tick);
        // Couples formed this week (for weddings).
        if (Cfg.Families)
        {
            int c = 0;
            foreach (var n in People) if (n.Alive && n.Partner > n.Id) c++;
            if (_couplesLastWeek < 0) _couplesLastWeek = c;
            if (c > _couplesNow && _couplesNow > 0) _newCoupleThisWeek = true;
            _couplesNow = c;
        }
        var kind = FestivalKind.None;
        if (Cfg.Seasons && dayInYear == 3 * dps - 1) kind = FestivalKind.Harvest;
        else if (Cfg.Seasons && dayInYear == 1) kind = FestivalKind.Patron;
        else if (weekday == MarketWeekday && day / 7 % 2 == 1) kind = FestivalKind.Fair;
        else if (weekday == 6 && _newCoupleThisWeek) kind = FestivalKind.Wedding;
        if (weekday == 6) _newCoupleThisWeek = false;
        FestivalToday = kind;
        _venues.Clear();
        if (kind != FestivalKind.None)
        {
            foreach (var b in Map.OfKind(BuildingKind.Market)) _venues.Add(b.Id);
            FestivalsHeld++;
        }
        if (_attend.Length < People.Count) _attend = new sbyte[Math.Max(Cap, People.Count)];
        Array.Fill(_attend, (sbyte)-1);
        FestivalAttendance = 0;
    }

    int VenueFor(Npc n) => _venues.Count == 0 ? -1 : _venues.Count == 1 ? _venues[0] : MarketForFarmer(n);

    bool Attends(Npc n)
    {
        if (n.Id >= _attend.Length) return false;
        if (_attend[n.Id] >= 0) return _attend[n.Id] == 1;
        // One draw per person per festival day, in the order people first ask; the stream is the festival's own.
        double p = 0.4 + 0.5 * n.P.E + 0.3 * Math.Max(0, BelongingOf(n)) - (n.Hunger >= Cfg.HungryAt ? 0.4 : 0) - (n.Sick ? 0.5 : 0);
        int v = VenueFor(n);
        if (v >= 0 && n.Home >= 0)
        {
            var h = Map.Buildings[n.Home]; var vb = Map.Buildings[v];
            if (Math.Abs(h.DoorX - vb.DoorX) + Math.Abs(h.DoorY - vb.DoorY) > 60) p -= 0.3;
        }
        bool yes = _festRng!.NextDouble() < p;
        _attend[n.Id] = (sbyte)(yes ? 1 : 0);
        if (yes) FestivalAttendance++;
        return yes;
    }

    partial void FestivalCues(Npc n, int hour, bool night, ref bool handled)
    {
        if (FestivalToday == FestivalKind.None || !IsFestHour(hour) || n.IsStranger || n.Hunger >= Cfg.StarvingAt) return;
        if (n.JailUntil > Tick) return;
        if (n.Job is Job.Baker or Job.Vendor or Job.Barkeep && AtWorkHoursRaw(n)) return;   // the stalls
        if (!Attends(n)) return;
        int v = VenueFor(n);
        if (v < 0) return;
        if (n.Goal != Goal.Festival) n.AddEvent(new NpcEvent(Tick, EventKind.Decided, $"going to the {FestivalName.ToLowerInvariant()} at {BName(v)}", -1, v));
        Set(n, Goal.Festival, v); handled = true;
    }

    partial void FestivalInside(Npc n, int b, ref bool handled)
    {
        int h = TownClock.Hour(Tick);
        if (FestivalToday == FestivalKind.None || !IsFestHour(h))
        {
            if (h >= FestEnd && n.Goal == Goal.Festival) n.D.Fatigue = Math.Min(100, n.D.Fatigue + 20);   // a long day
            n.Goal = Goal.None; n.NextPlan = Tick; return;
        }
        if (b != n.GoalBuilding) return;
        handled = true;
        n.Activity = Activity.Socialising;
        n.Social = Math.Max(0, n.Social - 0.5);
        n.Emo.V = Math.Min(1, n.Emo.V + 0.002);
        if (Tick >= n.NextPlan) n.NextPlan = Tick + 30;
        // Talk: three times the tavern's chance, with someone else at the same venue.
        var here = _inside[b];
        if (here.Count >= 2 && _festRng!.NextDouble() < 3 * Cfg.GossipChance)
        {
            var other = People[here[_festRng.Next(here.Count)]];
            if (other.Id != n.Id && other.Goal == Goal.Festival)
            {
                Tell(other, n); Tell(n, other);
                if (Cfg.Relations) AfterTalk(n, other);
                n.TalkingWith = other.Id; n.TalkTick = Tick; other.TalkingWith = n.Id; other.TalkTick = Tick;
                FestivalTalks++;
            }
        }
        // The archery contest at 15:00, once per venue: the best shot of those present wins 10 coins from the treasury.
        if (Tick % TownClock.TicksPerDay == ContestHour * 60 && FirstFestivalGoer(here) == n.Id)   // once per venue
        {
            Npc? best = null; double bs = double.MinValue;
            foreach (int id in here)
            {
                var p = People[id];
                if (p.Goal != Goal.Festival) continue;
                double s = p.P.C + 0.5 * p.Health / 100 + _festRng!.NextDouble();
                if (s > bs) { bs = s; best = p; }
            }
            if (best is not null)
            {
                double prize = Math.Min(10, Math.Max(0, Treasury));
                Treasury -= prize; best.Money += prize;
                best.Emo.Feel(0.4, 0.3, "won the archery contest", Tick);
                // Those who watched think better of the winner (reputation is the mean affinity in others' memories).
                foreach (int id in here)
                    if (id != best.Id && People[id].Mem.PersonSlot(best.Id) is int s and >= 0)
                        People[id].Mem.Items[s].Value = Math.Min(1f, People[id].Mem.Items[s].Value + 0.05f);
                best.AddEvent(new NpcEvent(Tick, EventKind.Felt, $"won the archery contest at the {FestivalName.ToLowerInvariant()} (+{prize:F0})", -1, b));
                ContestsHeld++;
            }
        }
    }

    partial void FestivalStep() { }

    /// The first person at the venue who came for the festival (stall keepers working there do not run the contest).
    int FirstFestivalGoer(List<int> here)
    {
        foreach (int id in here) if (People[id].Goal == Goal.Festival) return id;
        return -1;
    }

    /// Is n in the festival crowd now (stage 19.1: fights flare up more easily among the drunk there)?
    bool InFestivalCrowd(Npc n) => Cfg.Festivals && FestivalToday != FestivalKind.None && n.Goal == Goal.Festival;

    /// 19.2: bakers bake x1.5 on Saturday so that there is bread on Sunday.
    static double SaturdayBake(Npc n, int tick) => n.Job == Job.Baker && TownClock.Weekday(tick) == 5 ? 1.5 : 1;

    internal void HashFestivals(Action<long> i)
    {
        i((long)FestivalToday); i(FestivalAttendance); i(FestivalsHeld); i(ContestsHeld); i(FestivalTalks);
        i(_newCoupleThisWeek ? 1 : 0); i(_couplesNow);
        foreach (sbyte a in _attend) i(a);
    }

    /// AtWorkHours without the festival and rest-day rule (for the stalls).
    bool AtWorkHoursRaw(Npc n)
    {
        var (s, e) = Shift(n.Job);
        int h = TownClock.Hour(Tick);
        return n.Job != Job.None && h >= s && h < e;
    }

    partial void OffWork(Npc n, int hour, ref bool atWork)
    {
        // A festival afternoon: work stops at noon, except at the stalls.
        if (Cfg.Festivals && FestivalToday != FestivalKind.None && hour >= FestStart && n.Job is not (Job.Baker or Job.Vendor or Job.Barkeep)) { atWork = false; return; }
        if (!Cfg.RestDays || TownClock.Weekday(Tick) != 6) return;
        // Sunday: a day off, except the tavern, the church, the doctor, half the guards and farmers at harvest.
        switch (n.Job)
        {
            case Job.Barkeep or Job.Priest or Job.Doctor: return;
            case Job.Guard when n.Id % 2 == 0: return;
            case Job.Farmer when Cfg.Seasons && Season == Season.Autumn: return;
        }
        atWork = false;
    }
}
