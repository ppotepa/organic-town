namespace Town.Sim;

public sealed partial class Npc
{
    /// Stage 11.4: one of the pool of strangers who visit the town (Cfg.Strangers). Away, a stranger is not Alive.
    public bool IsStranger;
}

/// <summary>
/// Stage 11.4: strangers who visit again and again (Cfg.Strangers) and bandit raids fought off together (Cfg.Bandits).
/// Both are off by default. Own random stream: new Random(Cfg.Seed * 334214459 + 109), drawn only with a switch on.
/// Numbers only: no harm to anyone beyond a few Health points.
/// Strangers: a pool of 6 is created on day 2 start (the first daily call) with AddPerson, lodging in the Tavern. Away, a
/// stranger is Alive = false and out of every loop (Depart mirrors Die, but is not a death). Every 3-5 days one comes
/// from the edge road tile, stays 1-2 days, and walks back to the edge. Aged 15, so no job, guard, tax or courtship code
/// counts it as an adult. News from outside: in a chat it may tell a stock memo (Source = the stranger, so Verify learns
/// trust in it). Z5 is measured at the start of each visit: mean trust of the townsfolk in the stranger on Topic.Stock.
/// Bandits: a band of 3 (a record with a position, not NPCs) walks from the edge to the house farthest from the centre,
/// steals the residents' pantry and half their money over 30 ticks, and flees when 4 or more defenders stand within 2 tiles.
/// </summary>
public sealed partial class TownSim
{
    public const int StrangerPool = 6, BandSize = 3, BandStealTicks = 30, BandAlarmRange = 12, BandCallRange = 25, BandNeedDefenders = 4;
    const double RaidChance = 0.1, StrangerNewsChance = 0.3, RaidInjury = 10;

    /// Counters (measures only): raids started and driven off; food units and money stolen; injuries; most defenders within 2 tiles.
    public long Raids, RaidsRepelled, RaidFoodLost, RaidInjuries, MaxDefenders;
    public double RaidMoneyLost;
    /// Prediction Z5: at the start of each visit, the mean trust (Topic.Stock) of the living townsfolk in the stranger.
    public readonly List<(int Stranger, int Visit, double Trust)> StrangerVisits = new();

    /// Read-only view of the bandit band while it is out (for the viewer): its tile, the house it is after, and its phase
    /// (0 approaching, 1 at the door, 2 leaving). Null when no band is out.
    public readonly record struct BandView(int X, int Y, int House, int Phase);
    public BandView? ActiveBand => _raid is null ? null : new BandView(_raid.X, _raid.Y, _raid.House, _raid.Phase);

    sealed class Visitor(Npc npc)
    {
        public readonly Npc N = npc;
        public int NextArrive, LeaveAt, Visits;
        public bool Present, Leaving, Reached;
    }

    sealed class Raid(int house, int x, int y)
    {
        public readonly int House = house;
        public int X = x, Y = y, Phase, DoorTicks, Stolen;       // Phase 0 approach, 1 at the door, 2 leaving
        public int Started = -1;                                 // the tick the raid began (a raid gives up after 10 hours)
        public bool Alarm;
        public readonly List<(int X, int Y)> Path = new();
        public readonly List<int> Injured = new();
    }

    Random? _outRng;
    Random OutRng => _outRng ??= new Random(Cfg.Seed * 334214459 + 109);
    /// Raids and strangers' news have their own streams, so one switch does not shift the other's draws.
    Random? _banditRng, _newsRng;
    Random BanditRng => _banditRng ??= new Random(Cfg.Seed * 334214459 + 113);
    Random NewsRng => _newsRng ??= new Random(Cfg.Seed * 334214459 + 127);
    readonly List<Visitor> _visitors = new();
    Raid? _raid;
    int _raidAt = -1, _outTick = -1, _edgeX = -1, _edgeY = -1, _edgeDay = -1;
    bool _poolMade, _edgeSearched;
    int[]? _edgeDist;
    bool[]? _defender;

    // ---------------------------------------------------------------- once a day

    partial void OutsidersDay()
    {
        int dayStart = Tick;
        if (Cfg.Strangers && !_poolMade) MakePool(dayStart);
        if (Cfg.Bandits)
        {
            // Both numbers are always drawn, so the stream does not depend on whether a raid is running.
            double roll = BanditRng.NextDouble(); int minute = BanditRng.Next(0, 241);
            if (roll < RaidChance && _raid is null && _raidAt < 0) _raidAt = dayStart + minute;
        }
        if (Cfg.Strangers)
            foreach (var v in _visitors)
                if (v.Present) v.N.Pantry = Math.Max(v.N.Pantry, 3);   // the Tavern restocks a lodger's pantry each day
    }

    void MakePool(int dayStart)
    {
        if (People.Count + StrangerPool > Cap)
            throw new InvalidOperationException($"Strangers need room for {StrangerPool} more people: PeopleCap must be at least People + {StrangerPool} (now {People.Count} people, capacity {Cap}).");
        _poolMade = true;
        var rng = OutRng;
        for (int k = 0; k < StrangerPool; k++)
        {
            var n = AddPerson(Lodge /* strangers lodge at the first tavern (big town: the one nearest the entrance) */, -1, Job.None, 64, Personality.Draw(rng), $"Stranger {k + 1}");
            n.IsStranger = true;
            n.Age = 15;                       // not an adult for jobs, guards, taxes or couples; old enough to fight (14)
            var v = new Visitor(n) { NextArrive = dayStart + TownClock.TicksPerDay * rng.Next(0, 3) + 480 + rng.Next(0, 600) };
            _visitors.Add(v);
            Depart(n);
        }
    }

    // ---------------------------------------------------------------- every tick

    partial void OutsiderStep(Npc n)
    {
        if (_outTick != Tick) { _outTick = Tick; if (Cfg.Strangers) VisitorsTick(); if (Cfg.Bandits) RaidTick(); }
        if (n.IsStranger && n.Alive) WalkOut(n);
    }

    /// Departure: like Die, the NPC stays in the list but is skipped from now on. Not a death: no cause, no grave.
    void Depart(Npc n)
    {
        n.Alive = false;
        if (n.Inside >= 0) _inside[n.Inside].Remove(n.Id);
        n.Inside = -1;
        if (n.HuntParty >= 0) EndHunt(n, "left town");
        n.Goal = Goal.Stroll; n.GoalBuilding = -1; n.NextPlan = int.MaxValue;   // nothing plans or walks it while away
        n.Activity = Activity.Resting;
        n.TalkingWith = -1; n.TalkTick = -1;
        foreach (var o in People)
            if (o.TalkingWith == n.Id) { o.TalkingWith = -1; o.TalkTick = -1; }
        _housemates = null;
    }

    // ---------------------------------------------------------------- strangers

    int _lodge = -1;
    /// The tavern strangers lodge at. Big town (14.1): the one nearest the edge tile they enter at (by door distance, ties
    /// to the lowest id); else the first tavern.
    int Lodge
    {
        get
        {
            if (!Cfg.BigTown || Taverns.Length <= 1) return Tavern;
            if (_lodge >= 0) return _lodge;
            if (!_edgeSearched) FindEdge();
            if (_edgeX < 0) return Tavern;
            int best = Tavern, bd = int.MaxValue;
            foreach (int t in Taverns.OrderBy(t => t))
            {
                var b = Map.Buildings[t];
                int d = Math.Abs(b.DoorX - _edgeX) + Math.Abs(b.DoorY - _edgeY);
                if (d < bd) { bd = d; best = t; }
            }
            return _lodge = best;
        }
    }

    void FindEdge()
    {
        _edgeSearched = true;
        int best = int.MaxValue;
        for (int y = 0; y < Map.Height; y++)
            for (int x = 0; x < Map.Width; x++)
            {
                if (Map[x, y] != Tile.Road) continue;
                int d = Math.Min(Math.Min(x, Map.Width - 1 - x), Math.Min(y, Map.Height - 1 - y));
                if (d >= best || Paths.Cost(Tavern, x, y) == int.MaxValue) continue;
                best = d; _edgeX = x; _edgeY = y;
            }
    }

    void VisitorsTick()
    {
        if (!_edgeSearched) FindEdge();
        if (_edgeX < 0) return;
        foreach (var v in _visitors)
        {
            if (!v.Present && Tick >= v.NextArrive) Arrive(v);
            else if (v.Present && !v.Leaving && Tick >= v.LeaveAt) StartLeaving(v);
        }
    }

    void Arrive(Visitor v)
    {
        var n = v.N; var rng = OutRng;
        v.Present = true; v.Leaving = false; v.Reached = false; v.Visits++;
        if (Cfg.Exchange) ExchangeOutsideTrade(2);   // 16.5 (Sim/Exchange.cs)
        int stay = (int)(TownClock.TicksPerDay * (1 + rng.NextDouble()));
        v.LeaveAt = Tick + stay;
        v.NextArrive = Tick + TownClock.TicksPerDay * (3 + rng.Next(3));
        n.Alive = true; n.Inside = -1;
        n.X = n.PrevX = _edgeX; n.Y = n.PrevY = _edgeY;
        n.Goal = Goal.Home; n.GoalBuilding = Lodge; n.NextPlan = Tick;
        n.TripTo = -1; n.TripFrom = -1; n.TripTiles.Clear(); n.RouteSlot = -1; n.Fleeing = false;
        n.Activity = Activity.Walking; n.TalkTick = -1;
        n.Hunger = 20; n.Health = 100; n.Pantry = 3;
        if (Cfg.ClosedMoney) { if (n.Money < 30) Imported += 30 - n.Money; else Exported += n.Money - 30; }   // stage 16.1: the purse it brings
        n.Money = 30;
        n.Mem.Store(new Memo { Kind = MemoKind.Place, Subject = Lodge, Value = 1, ObservedAt = Tick, Source = -1 }, Tick);
        foreach (int b in FoodShops)
            if (!n.Mem.KnowsPlace(b)) n.Mem.Store(new Memo { Kind = MemoKind.Place, Subject = b, Value = 1, ObservedAt = Tick, Source = -1 }, Tick);
        _housemates = null;
        // Z5: the townsfolk's mean trust in this stranger, before it has said or sold anything on this visit.
        double sum = 0; int cnt = 0;
        foreach (var o in People)
        {
            if (!o.Alive || o.IsStranger) continue;
            sum += o.TrustIn == null ? TrustStart : o.TrustIn[n.Id * 2 + (int)Topic.Stock]; cnt++;
        }
        StrangerVisits.Add((n.Id, v.Visits, cnt == 0 ? TrustStart : sum / cnt));
        n.AddEvent(new NpcEvent(Tick, EventKind.Felt, $"arrived in town (visit {v.Visits})", -1, Lodge));
        foreach (int id in _inside[Lodge])
            if (id != n.Id) People[id].AddEvent(new NpcEvent(Tick, EventKind.Felt, $"a stranger arrived: {n.Name}", n.Id, Lodge));
    }

    void StartLeaving(Visitor v)
    {
        v.Leaving = true;
        var n = v.N;
        n.AddEvent(new NpcEvent(Tick, EventKind.Felt, "leaving town", -1, -1));
        int day = Tick / TownClock.TicksPerDay;
        if (_edgeDist is null || _edgeDay != day) { _edgeDist = EdgeField(); _edgeDay = day; }
    }

    /// Steps to the edge tile over every walkable tile (4 directions): the way back for strangers.
    int[] EdgeField()
    {
        int w = Map.Width, h = Map.Height;
        var dist = new int[w * h];
        Array.Fill(dist, int.MaxValue);
        var queue = new Queue<int>();
        dist[_edgeY * w + _edgeX] = 0; queue.Enqueue(_edgeY * w + _edgeX);
        while (queue.Count > 0)
        {
            int u = queue.Dequeue();
            foreach (var (dx, dy) in Dirs)
            {
                int x = u % w + dx, y = u / w + dy;
                if (!Map.Walkable(x, y) || dist[y * w + x] != int.MaxValue) continue;
                dist[y * w + x] = dist[u] + 1; queue.Enqueue(y * w + x);
            }
        }
        return dist;
    }

    Visitor VisitorOf(Npc n) { foreach (var v in _visitors) if (v.N == n) return v; throw new InvalidOperationException("not a stranger"); }

    /// A leaving stranger walks to the edge tile, one tile a tick, and departs there.
    void WalkOut(Npc n)
    {
        var v = VisitorOf(n);
        if (!v.Leaving) return;
        if (n.Inside >= 0) Leave(n);
        n.Goal = Goal.Stroll; n.GoalBuilding = -1; n.NextPlan = Tick + Cfg.ReplanTicks;
        int w = Map.Width, here = _edgeDist![n.Y * w + n.X];
        if (here == 0 || here == int.MaxValue || Tick > v.LeaveAt + TownClock.TicksPerDay) { FinishVisit(v); return; }
        foreach (var (dx, dy) in Dirs)
        {
            int x = n.X + dx, y = n.Y + dy;
            if ((uint)x >= (uint)w || (uint)y >= (uint)Map.Height || _edgeDist[y * w + x] >= here) continue;
            n.X = x; n.Y = y; n.Activity = Activity.Walking; break;
        }
        if (n.X == _edgeX && n.Y == _edgeY) FinishVisit(v);
    }

    void FinishVisit(Visitor v)
    {
        v.N.AddEvent(new NpcEvent(Tick, EventKind.Felt, "left town", -1, -1));
        v.Present = false; v.Leaving = false;
        Depart(v.N);
    }

    /// News from outside: a visiting stranger tells the other a stock memo about a food shop, what it saw there today (a
    /// liar says the opposite). Same layout and gain as ordinary stock gossip, Source = the stranger, so Verify learns trust.
    partial void OutsiderTalk(Npc a, Npc b)
    {
        if (a.IsStranger == b.IsStranger) return;
        var s = a.IsStranger ? a : b; var o = a.IsStranger ? b : a;
        if (NewsRng.NextDouble() >= StrangerNewsChance) return;
        int shop = FoodShops[NewsRng.Next(FoodShops.Length)];
        bool had = Stock[shop] >= 1;
        if (IsLiar(s)) had = !had;
        var m = new Memo { Kind = MemoKind.Stock, Subject = shop, Value = had ? 1 : 0, ObservedAt = Math.Max(0, Tick - NewsRng.Next(1, 180)), Source = s.Id, Hops = 1 };
        o.Mem.Store(m, Tick, TrustGain(o, s, Topic.Stock));
        if (!o.Mem.KnowsPlace(shop))
            o.Mem.Store(new Memo { Kind = MemoKind.Place, Subject = shop, Value = 1, ObservedAt = Tick, Source = s.Id }, Tick);
        s.Stats.GossipTold++; o.Stats.GossipHeard++;
        o.AddEvent(new NpcEvent(Tick, EventKind.Heard, $"heard from {s.Name}, a stranger, that {BName(shop)} {(had ? "had goods" : "was sold out")}", s.Id, shop));
    }

    // ---------------------------------------------------------------- bandits

    /// Where an NPC stands: its tile, or the door of the building it is in.
    (int X, int Y) Where2(Npc p) => p.Inside >= 0 ? (Map.Buildings[p.Inside].DoorX, Map.Buildings[p.Inside].DoorY) : (p.X, p.Y);

    static int Cheb(int x0, int y0, int x1, int y1) => Math.Max(Math.Abs(x0 - x1), Math.Abs(y0 - y1));

    void RaidTick()
    {
        if (_raid is null)
        {
            if (_raidAt >= 0 && Tick >= _raidAt) { _raidAt = -1; StartRaid(); }
            return;
        }
        var r = _raid;
        var door = Map.Buildings[r.House];
        if (r.Started < 0) r.Started = Tick;
        if (r.Phase < 2 && Tick - r.Started > 600) r.Phase = 2;   // blocked (a flooded bridge) or stuck: give up and leave
        if (r.Phase == 2)
        {
            if (r.Path.Count > 0) { var p = r.Path[^1]; r.Path.RemoveAt(r.Path.Count - 1); r.X = p.X; r.Y = p.Y; }
            else { _raid = null; Array.Clear(_defender!); }
            return;
        }
        if (r.Phase == 0)
        {
            var (nx, ny) = Paths.NextStep(r.House, r.X, r.Y);
            if (nx != r.X || ny != r.Y) { r.Path.Add((r.X, r.Y)); r.X = nx; r.Y = ny; }
            if (r.X == door.DoorX && r.Y == door.DoorY) r.Phase = 1;
            else if (nx == r.X && ny == r.Y && r.Path.Count == 0) { _raid = null; return; }
        }
        if (r.Phase == 1) Steal(r);
        if (!r.Alarm && Cheb(r.X, r.Y, door.DoorX, door.DoorY) <= BandAlarmRange) RaiseAlarm(r);
        if (r.Alarm) Defend(r);
        if (r.Phase == 1 && r.DoorTicks >= BandStealTicks && r.Phase != 2) r.Phase = 2;
    }

    void StartRaid()
    {
        if (!_edgeSearched) FindEdge();
        if (_edgeX < 0) return;
        int best = -1, bestD = -1;
        foreach (var b in Map.Buildings)
        {
            if (b.Kind != BuildingKind.House || !b.Placed || Paths.Cost(b.Id, _edgeX, _edgeY) == int.MaxValue) continue;
            int d = Math.Abs(b.DoorX - Map.CentreX) + Math.Abs(b.DoorY - Map.CentreY);
            if (d > bestD) { bestD = d; best = b.Id; }
        }
        if (best < 0) return;
        _defender ??= new bool[Math.Max(Cap, People.Count)];
        Array.Clear(_defender);
        _raid = new Raid(best, _edgeX, _edgeY);
        Raids++;
        foreach (var p in ResidentsOfHouse(best))
            p.AddEvent(new NpcEvent(Tick, EventKind.Felt, $"bandits are coming to {BName(best)}", -1, best));
    }

    List<Npc> ResidentsOfHouse(int house)
    {
        var list = new List<Npc>();
        foreach (var p in People) if (p.Alive && !p.IsStranger && p.Home == house) list.Add(p);
        return list;
    }

    /// The band at the door takes each resident's pantry and half their money, one resident after another over 30 ticks.
    void Steal(Raid r)
    {
        var res = ResidentsOfHouse(r.House);
        if (r.DoorTicks == 0)
            foreach (var p in res) p.AddEvent(new NpcEvent(Tick, EventKind.Felt, $"bandits raided {BName(r.House)}", -1, r.House));
        r.DoorTicks++;
        int upTo = Math.Min(res.Count, (int)((long)r.DoorTicks * res.Count / BandStealTicks));
        for (; r.Stolen < upTo; r.Stolen++)
        {
            var p = res[r.Stolen];
            RaidFoodLost += p.Pantry; p.Pantry = 0;
            double half = p.Money / 2; RaidMoneyLost += half; p.Money -= half; if (Cfg.ClosedMoney) Exported += half;
            p.Emo.Feel(-0.4, 0.5, "robbed by bandits", Tick);
        }
    }

    /// The residents who are home shout (waking them); every awake adult within range comes to the band.
    void RaiseAlarm(Raid r)
    {
        r.Alarm = true;
        var door = Map.Buildings[r.House];
        bool shouted = false;
        foreach (var p in ResidentsOfHouse(r.House))
        {
            if (p.Inside != r.House) continue;
            if (p.Activity == Activity.Sleeping) p.Activity = Activity.Resting;
            if (!shouted) { p.AddEvent(new NpcEvent(Tick, EventKind.Called, $"shouted: bandits at {BName(r.House)}!", -1, r.House)); shouted = true; }
            Leave(p); p.Fleeing = false; ToBand(p, r);
        }
        Defend(r);
    }

    static bool CanDefend(Npc p, int tick) => p.Alive && !p.IsStranger && (p.Age < 0 || p.Age >= 14) && p.JailUntil <= tick;

    void ToBand(Npc p, Raid r)
    {
        if (!_defender![p.Id]) p.AddEvent(new NpcEvent(Tick, EventKind.Heard, $"heard the alarm: bandits at {BName(r.House)}, going to fight them", -1, r.House));
        _defender[p.Id] = true;
        if (Cfg.WorkingMemory) Interrupted(p);
        Set(p, Goal.Stroll, r.House);
        p.NextPlan = Tick + Cfg.ReplanTicks;
    }

    /// Every tick while the band is at large: newcomers within range join, then the fight (injuries, driving it off).
    void Defend(Raid r)
    {
        foreach (var p in People)
        {
            if (!CanDefend(p, Tick) || _defender![p.Id] || p.Activity == Activity.Sleeping || p.Goal == Goal.Hunt) continue;
            var (px, py) = Where2(p);
            if (Cheb(px, py, r.X, r.Y) <= BandCallRange) { if (p.Inside == r.House) Leave(p); ToBand(p, r); }
        }
        int near = 0; double force = 0;
        foreach (var p in People)
        {
            if (!CanDefend(p, Tick) || p.Inside >= 0 || !_defender![p.Id] || Cheb(p.X, p.Y, r.X, r.Y) > 2) continue;
            near++; force += Cfg.Wear && p.Armed ? 1.3 : 1;   // 18.1: an armed defender counts for more
            if (!r.Injured.Contains(p.Id))
            {
                r.Injured.Add(p.Id); RaidInjuries++;
                p.Health = Math.Max(1, p.Health - RaidInjury); p.Stats.Injuries++;
                p.AddEvent(new NpcEvent(Tick, EventKind.Injured, "hurt fighting the bandits", -1, r.House));
            }
        }
        if (near > MaxDefenders) MaxDefenders = near;
        if (force >= BandNeedDefenders && r.Phase < 2)
        {
            r.Phase = 2; RaidsRepelled++;
            foreach (var p in People)
                if (CanDefend(p, Tick) && _defender![p.Id])
                    p.AddEvent(new NpcEvent(Tick, EventKind.Felt, $"drove the bandits off from {BName(r.House)}", -1, r.House));
        }
    }

    // ---------------------------------------------------------------- the cues (Plan)

    partial void OutsiderCues(Npc n, int hour, bool night, ref bool handled)
    {
        if (n.IsStranger)
        {
            if (!n.Alive) return;
            var v = VisitorOf(n);
            if (v.Leaving) { Set(n, Goal.Stroll, -1); handled = true; }
            else if (!v.Reached)
            {
                if (n.Inside == Lodge) v.Reached = true;
                else { Set(n, Goal.Home, Lodge); handled = true; }   // first, to the lodging Tavern
            }
            return;
        }
        if (_raid is { Phase: < 2 } r && _defender is not null && _defender[n.Id] && CanDefend(n, Tick) && n.Hunger < Cfg.HungryAt)
        {
            Set(n, Goal.Stroll, r.House);
            handled = true;
        }
    }
}
