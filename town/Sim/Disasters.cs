namespace Town.Sim;

/// <summary>
/// Stage 11.5: house fires and floods (Cfg.Fires, Cfg.Floods; both off by default). A fire is scheduled once a day in a
/// random house, grows a minute at a time, spreads to houses near it once it is strong, and is put out by the awake
/// adults who come to its door (a bucket chain). A burnt house leaves its residents without food. A flood closes a
/// bridge until the town has put 30 worker-hours into the repair between 8:00 and 16:00. Own random stream:
/// new Random(Cfg.Seed * 314606869 + 107), drawn only with a switch on. Numbers only: no harm to anyone is modelled.
/// </summary>
public sealed partial class TownSim
{
    /// Counters (measures only). MaxHelpers: most helpers at one burning door in one minute. RepairHelpers: arrivals at a
    /// flooded bridge, counted once per helper and flood. BridgeClosedMinutes: bridge-minutes closed by floods.
    public long FiresStarted, FiresOut, HousesBurnt, MaxHelpers, Floods, BridgeClosedMinutes, RepairHelpers;
    /// Every house that burnt down: the tick, the house, and its residents at that moment (read by the experiment).
    public readonly List<(int Tick, int House, int[] Residents)> BurntLog = new();

    const double FireStartChance = 0.15, FireStartLevel = 0.1, FireGrowth = 0.01, FireHelp = 0.004;
    const double FireSpreadLevel = 0.5, FireSpreadChance = 0.002, FireBurntLevel = 1;
    const int FireSpreadRange = 8, FireHelpRange = 2, FireCueRange = 30;
    const double FloodChance = 0.08, RepairWorkHours = 30, RepairPerMinute = 1.0 / 60;
    const int RepairCap = 8, RepairFrom = 8, RepairTo = 16, AdultAge = 14;

    /// A burning house: its intensity, 0 (out) to 1 (burnt).
    sealed class Fire(int house)
    {
        public readonly int House = house;
        public double Level = FireStartLevel;
    }

    /// A closed bridge under repair: the worker-hours put in so far.
    sealed class Flood(int bridge)
    {
        public readonly int Bridge = bridge;
        public double WorkHours;
    }

    readonly List<Fire> _fires = new();
    readonly List<(int Tick, int House)> _scheduled = new();   // fires due later, in the order they were drawn
    readonly List<Flood> _floods = new();                      // in the order they started
    Fire?[]? _fireAt;                                          // by building id
    Flood?[]? _floodAt;                                        // by bridge index
    int[]? _fireDuty, _repairDuty, _repairSpot;                // per NPC: house helped, bridge repaired, tile to repair from (-1 = none)
    bool[]? _repairArrived;
    Random? _disasterRng;
    Random DisasterRng => _disasterRng ??= new Random(Cfg.Seed * 314606869 + 107);
    Random? _floodRng;
    Random FloodRng => _floodRng ??= new Random(Cfg.Seed * 314606869 + 131);   // floods apart from fires

    /// Allocates the per-NPC and per-building arrays on first use (bridges and buildings are known by then).
    void EnsureDuty()
    {
        if (_fireDuty is not null) return;
        int n = Math.Max(Cap, People.Count);
        _fireDuty = new int[n]; _repairDuty = new int[n]; _repairSpot = new int[n]; _repairArrived = new bool[n];
        Array.Fill(_fireDuty, -1); Array.Fill(_repairDuty, -1); Array.Fill(_repairSpot, -1);
        _fireAt = new Fire?[Map.Buildings.Count];
        _floodAt = new Flood?[BridgeCount];
    }

    Fire? FireAt(int house) { EnsureDuty(); return _fireAt![house]; }

    // ---------------------------------------------------------------- read-only views (the viewer)

    /// The fires burning now: the house and its intensity, 0 (out) to 1 (burnt).
    public IEnumerable<(int House, double Level)> ActiveFires()
    {
        foreach (var f in _fires) yield return (f.House, f.Level);
    }

    /// The floods now: the closed bridge and the share of its repair done, 0 to 1.
    public IEnumerable<(int Bridge, double Repaired)> ActiveFloods()
    {
        foreach (var f in _floods) yield return (f.Bridge, Math.Min(1, f.WorkHours / RepairWorkHours));
    }

    /// The houses that have burnt down so far (a house can appear more than once).
    public IEnumerable<int> BurntHouses()
    {
        foreach (var b in BurntLog) yield return b.House;
    }

    // ---------------------------------------------------------------- once a day

    /// Once a day: a fire may be scheduled in a random house at a random minute; a flood may close a random open bridge.
    partial void DisasterDay()
    {
        EnsureDuty();
        var rng = DisasterRng;
        if (Cfg.Fires && rng.NextDouble() < FireStartChance)
        {
            var houses = PlacedHouses();
            if (houses.Count > 0)
            {
                int house = houses[rng.Next(houses.Count)];
                _scheduled.Add((Tick + rng.Next(TownClock.TicksPerDay), house));
            }
        }
        if (Cfg.Floods && FloodRng.NextDouble() < FloodChance)
        {
            var open = new List<int>();
            for (int i = 0; i < BridgeCount; i++) if (!IsBridgeClosed(i)) open.Add(i);
            if (open.Count > 0)
            {
                int bridge = open[FloodRng.Next(open.Count)];
                SetBridgeClosed(bridge, true);
                var f = new Flood(bridge);
                _floodAt![bridge] = f;
                _floods.Add(f);
                Floods++;
            }
        }
    }

    // ---------------------------------------------------------------- every minute, whole town

    /// Once per tick, after the NPCs have moved: fires burn, spread and go out; flood repairs progress.
    partial void DisasterStep()
    {
        EnsureDuty();
        if (Cfg.Fires) FiresMinute();
        if (Cfg.Floods) FloodsMinute();
    }

    void FiresMinute()
    {
        for (int k = 0; k < _scheduled.Count;)
        {
            if (_scheduled[k].Tick > Tick) { k++; continue; }
            int house = _scheduled[k].House;
            _scheduled.RemoveAt(k);
            Ignite(house);
        }
        CheckFireDuty();
        if (_fires.Count == 0) return;
        foreach (var f in _fires.ToArray())   // fires that start while spreading wait for the next minute
        {
            int helpers = HelpersAtDoor(f.House);
            if (helpers > MaxHelpers) MaxHelpers = helpers;
            f.Level += FireGrowth - FireHelp * helpers;
            if (f.Level <= 0) { FiresOut++; EndFire(f, "the fire was put out"); }
            else if (f.Level >= FireBurntLevel) Burn(f);
            else if (f.Level >= FireSpreadLevel) Spread(f);
        }
    }

    void Ignite(int house)
    {
        if (FireAt(house) is not null) return;
        var f = new Fire(house);
        _fireAt![house] = f;
        _fires.Add(f);
        FiresStarted++;
        foreach (var r in ResidentsOf(house)) r.AddEvent(new NpcEvent(Tick, EventKind.Felt, $"a fire broke out at {BName(house)}", -1, house));
    }

    /// Each other house whose door is within range catches fire with a small chance per minute.
    void Spread(Fire f)
    {
        var from = Map.Buildings[f.House];
        for (int i = 0; i < Map.Buildings.Count; i++)
        {
            var b = Map.Buildings[i];
            if (b.Kind != BuildingKind.House || !b.Placed || i == f.House || FireAt(i) is not null) continue;
            if (Math.Max(Math.Abs(b.DoorX - from.DoorX), Math.Abs(b.DoorY - from.DoorY)) > FireSpreadRange) continue;
            if (DisasterRng.NextDouble() < FireSpreadChance) Ignite(i);
        }
    }

    /// The house is gone to the ground: its residents' pantries are empty and they are shaken; the house stays usable.
    void Burn(Fire f)
    {
        var residents = ResidentsOf(f.House);
        var ids = new int[residents.Count];
        for (int k = 0; k < ids.Length; k++) ids[k] = residents[k].Id;
        foreach (var r in residents)
        {
            r.Pantry = 0;
            r.Emo.Feel(-0.4, 0.5, "lost everything in a fire", Tick);
            r.AddEvent(new NpcEvent(Tick, EventKind.Felt, "lost everything in a fire", -1, f.House));
            if (Cfg.UseDrives) r.D.Safety = Math.Min(100, r.D.Safety + 20);
        }
        BurntLog.Add((Tick, f.House, ids));
        HousesBurnt++;
        EndFire(f, null);
    }

    /// The fire is over (out, or burnt); those who were helping stop, and a text (if any) goes to the residents.
    void EndFire(Fire f, string? text)
    {
        _fireAt![f.House] = null;
        _fires.Remove(f);
        if (text is not null)
            foreach (var r in ResidentsOf(f.House)) r.AddEvent(new NpcEvent(Tick, EventKind.Felt, $"{text} at {BName(f.House)}", -1, f.House));
        foreach (var p in People)
        {
            if (_fireDuty![p.Id] != f.House) continue;
            _fireDuty[p.Id] = -1;
            if (p.Goal == Goal.Stroll && p.GoalBuilding == f.House) Set(p, Goal.None, -1);
        }
    }

    /// A helper keeps its duty while it still walks to the door or stands there; otherwise the duty ends.
    void CheckFireDuty()
    {
        foreach (var p in People)
        {
            int house = _fireDuty![p.Id];
            if (house < 0) continue;
            var door = Map.Buildings[house];
            bool atDoor = p.Inside < 0 && p.X == door.DoorX && p.Y == door.DoorY;
            bool valid = p.Alive && FireAt(house) is not null
                      && (p.Goal == Goal.Stroll && p.GoalBuilding == house || p.Goal == Goal.None && atDoor);
            if (valid) continue;
            _fireDuty[p.Id] = -1;
            if (p.Goal == Goal.Stroll && p.GoalBuilding == house) Set(p, Goal.None, -1);
        }
    }

    /// Helpers standing outdoors within the help range of a burning door.
    int HelpersAtDoor(int house)
    {
        var door = Map.Buildings[house];
        int count = 0;
        foreach (var p in People)
            if (p.Alive && p.Inside < 0 && _fireDuty![p.Id] == house
                && Math.Max(Math.Abs(p.X - door.DoorX), Math.Abs(p.Y - door.DoorY)) <= FireHelpRange) count++;
        return count;
    }

    void FloodsMinute()
    {
        int hour = TownClock.Hour(Tick);
        bool window = hour >= RepairFrom && hour < RepairTo;
        BridgeClosedMinutes += _floods.Count;
        foreach (var p in People)
        {
            int bridge = _repairDuty![p.Id];
            if (bridge < 0) continue;
            var flood = _floodAt![bridge];
            bool ours = p.Goal == Goal.Stroll && p.GoalBuilding == -1;   // still on the repair (nothing else has taken the goal)
            if (!p.Alive || flood is null || !window || !ours)
            {
                ReleaseRepair(p, ours && p.Alive);
                continue;
            }
            int spot = _repairSpot![p.Id];
            int tx = spot % Map.Width, ty = spot / Map.Width;
            if (p.X != tx || p.Y != ty)
            {
                var (nx, ny) = StepToward(p, tx, ty);
                if (nx != p.X || ny != p.Y) { p.X = nx; p.Y = ny; p.Stats.Steps++; }
                p.Activity = Activity.Walking;
            }
            if (p.X == tx && p.Y == ty)
            {
                if (!_repairArrived![p.Id]) { _repairArrived[p.Id] = true; RepairHelpers++; }
                p.Activity = Activity.Working;
                flood.WorkHours += RepairPerMinute;
            }
        }
        for (int k = _floods.Count - 1; k >= 0; k--)
        {
            var flood = _floods[k];
            if (flood.WorkHours < RepairWorkHours) continue;
            _floods.RemoveAt(k);
            _floodAt![flood.Bridge] = null;
            SetBridgeClosed(flood.Bridge, false);
            foreach (var p in People)
            {
                if (_repairDuty![p.Id] != flood.Bridge) continue;
                p.AddEvent(new NpcEvent(Tick, EventKind.Felt, "the flooded bridge is open again", -1, -1));
                ReleaseRepair(p, p.Alive && p.Goal == Goal.Stroll && p.GoalBuilding == -1);
            }
        }
    }

    void ReleaseRepair(Npc p, bool resetGoal)
    {
        _repairDuty![p.Id] = -1; _repairSpot![p.Id] = -1; _repairArrived![p.Id] = false;
        if (resetGoal) Set(p, Goal.None, -1);
    }

    // ---------------------------------------------------------------- the cues (Plan)

    /// Fires first (awake adults within range of a burning door go there), then repairs (8:00-16:00, awake adults who are
    /// not at work, and Smiths and Builders even in their shift).
    partial void DisasterCues(Npc n, int hour, bool night, ref bool handled)
    {
        if (!n.Alive || n.Activity == Activity.Sleeping || n.Age >= 0 && n.Age < AdultAge || n.JailUntil > Tick) return;
        if (n.Hunger >= Cfg.HungryAt) return;   // the hungry eat first
        EnsureDuty();
        if (Cfg.Fires)
        {
            int house = NearestBurning(n);
            if (house >= 0)
            {
                if (_repairDuty![n.Id] >= 0) ReleaseRepair(n, false);
                if (_fireDuty![n.Id] != house)
                {
                    _fireDuty[n.Id] = house;
                    n.AddEvent(new NpcEvent(Tick, EventKind.Decided, $"going to help with the fire at {BName(house)}", -1, house));
                }
                Set(n, Goal.Stroll, house);   // to the door: Walk stops there (Stroll ends at the door)
                handled = true;
                return;
            }
        }
        if (Cfg.Floods && hour >= RepairFrom && hour < RepairTo && (!AtWorkHours(n) || n.Job is Job.Smith or Job.Builder))
            handled = RepairCue(n);
    }

    /// The nearest burning house within range that is not the one this NPC lives in (a resident inside stays there).
    int NearestBurning(Npc n)
    {
        int best = -1, bestD = int.MaxValue;
        foreach (var f in _fires)
        {
            if (f.House == n.Inside) continue;
            var door = Map.Buildings[f.House];
            int d = Math.Max(Math.Abs(door.DoorX - n.X), Math.Abs(door.DoorY - n.Y));
            if (d <= FireCueRange && d < bestD) { bestD = d; best = f.House; }
        }
        return best;
    }

    /// Joins the nearest flood that has room for another helper (keeps its own if the flood still runs).
    bool RepairCue(Npc n)
    {
        int bridge = _repairDuty![n.Id];
        if (bridge < 0 || _floodAt![bridge] is null)
        {
            bridge = -1;
            int bestD = int.MaxValue, bestSpot = -1;
            foreach (var f in _floods)
            {
                if (RepairersOf(f.Bridge) >= RepairCap) continue;
                int spot = RepairSpot(f.Bridge, n.X, n.Y);
                if (spot < 0) continue;
                int d = Math.Abs(spot % Map.Width - n.X) + Math.Abs(spot / Map.Width - n.Y);
                if (d < bestD) { bestD = d; bridge = f.Bridge; bestSpot = spot; }
            }
            if (bridge < 0) return false;
            _repairDuty![n.Id] = bridge;
            _repairSpot![n.Id] = bestSpot;
            _repairArrived![n.Id] = false;
            n.AddEvent(new NpcEvent(Tick, EventKind.Decided, "going to help repair the flooded bridge", -1, -1));
        }
        Set(n, Goal.Stroll, -1);   // no building goal: FloodsMinute walks the helper to its spot
        return true;
    }

    int RepairersOf(int bridge)
    {
        int count = 0;
        foreach (var p in People) if (p.Alive && _repairDuty![p.Id] == bridge) count++;
        return count;
    }

    /// The open tile next to the closed bridge that is nearest to (x, y); -1 when there is none.
    int RepairSpot(int bridge, int x, int y)
    {
        int best = -1, bestD = int.MaxValue, w = Map.Width;
        foreach (int t in _bridges[bridge])
        {
            int bx = t % w, by = t / w;
            foreach (var (dx, dy) in Dirs)
            {
                int nx = bx + dx, ny = by + dy;
                if (!Map.Walkable(nx, ny) || Map[nx, ny] == Tile.Bridge) continue;
                int d = Math.Abs(nx - x) + Math.Abs(ny - y);
                if (d < bestD) { bestD = d; best = ny * w + nx; }
            }
        }
        return best;
    }

    // ---------------------------------------------------------------- helpers

    List<int> PlacedHouses()
    {
        var list = new List<int>();
        foreach (var b in Map.Buildings) if (b.Kind == BuildingKind.House && b.Placed) list.Add(b.Id);
        return list;
    }

    /// The living residents of a house, in index order.
    List<Npc> ResidentsOf(int house)
    {
        var list = new List<Npc>();
        foreach (var p in People) if (p.Alive && p.Home == house) list.Add(p);
        return list;
    }
}
