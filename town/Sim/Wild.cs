namespace Town.Sim;

public enum Species : byte { Deer, Boar, Wolf }
public enum AnimalState : byte { Resting, Wandering, Grazing, Fleeing, Chasing, Attacking, Dead }
public enum CallKind : byte { Alarm, Hunt, Position, Help }

/// Animal personality on the axes used in behavioural ecology (Réale et al. 2007), each in [0, 1].
public readonly record struct Temperament(float Boldness, float Exploration, float Activity, float Sociability, float Aggressiveness)
{
    public static readonly string[] Names = ["Boldness", "Exploration", "Activity", "Sociability", "Aggressiveness"];
    public float this[int i] => i switch { 0 => Boldness, 1 => Exploration, 2 => Activity, 3 => Sociability, _ => Aggressiveness };

    public static Temperament Draw(Random r, Species s)
    {
        // Species set the mean, individuals vary around it.
        var (b, e, a, so, ag) = s switch
        {
            Species.Deer => (0.3, 0.4, 0.5, 0.8, 0.05),
            Species.Boar => (0.6, 0.4, 0.4, 0.3, 0.55),
            _ => (0.55, 0.6, 0.6, 0.75, 0.55),
        };
        float T(double m) => (float)Math.Clamp(m + 0.18 * Gauss(r), 0, 1);
        return new Temperament(T(b), T(e), T(a), T(so), T(ag));
    }

    static double Gauss(Random r) => Math.Sqrt(-2 * Math.Log(1 - r.NextDouble())) * Math.Cos(2 * Math.PI * r.NextDouble());

    public string Describe()
    {
        var parts = new List<string>();
        void Add(float v, string hi, string lo) { if (v > 0.68) parts.Add(hi); else if (v < 0.32) parts.Add(lo); }
        Add(Boldness, "bold", "shy");
        Add(Exploration, "roaming", "homebound");
        Add(Activity, "restless", "lazy");
        Add(Sociability, "gregarious", "loner");
        Add(Aggressiveness, "aggressive", "gentle");
        return parts.Count == 0 ? "ordinary" : string.Join(", ", parts);
    }
}

/// <summary>
/// An animal brain, built differently from the people's: no episodes and no attention. It has drives
/// (hunger, fear, fatigue) and a coarse map of the land: for every 8×8 cell, a running average of how much
/// food and how much danger the animal met there. Decisions compare drives, weighted by temperament.
/// </summary>
public sealed class AnimalBrain
{
    public const int Cell = 8;
    public readonly int CW, CH;
    public readonly float[] Food, Danger;
    public double Hunger, Fear, Fatigue;

    public AnimalBrain(int mapW, int mapH)
    {
        CW = (mapW + Cell - 1) / Cell; CH = (mapH + Cell - 1) / Cell;
        Food = new float[CW * CH]; Danger = new float[CW * CH];
    }

    public int CellOf(int x, int y) => Math.Clamp(y / Cell, 0, CH - 1) * CW + Math.Clamp(x / Cell, 0, CW - 1);
    public float FoodAt(int x, int y) => Food[CellOf(x, y)];
    public float DangerAt(int x, int y) => Danger[CellOf(x, y)];

    /// Learning: food is a slow running average; danger rises fast and fades slowly (one bad night is remembered).
    public void Learn(int x, int y, float food, float danger)
    {
        int i = CellOf(x, y);
        if (food >= 0) Food[i] += 0.05f * (food - Food[i]);
        if (danger > Danger[i]) Danger[i] += 0.5f * (danger - Danger[i]);
    }

    public void Fade()
    {
        for (int i = 0; i < Danger.Length; i++) Danger[i] *= 0.9993f; // half-life about 16 hours
    }
}

public sealed class Animal
{
    public readonly int Id;
    public Species Species;
    public string Name = "";
    public Temperament T;
    public AnimalBrain Brain = null!;
    public Random Rng = null!;
    public int X, Y, PrevX, PrevY;
    public double Health, MaxHealth, Stamina = 1, MoveAcc;
    public AnimalState State;
    public int Target = -1;                 // NPC id (Attacking) or animal id (Chasing)
    public int Pack = -1;                   // wolves: pack id; deer: herd id
    public int BornTick, DiedTick = -1, Generation;
    public int Kills, Bites, HitsTaken;
    public string Cause = "";               // last thing that moved it, for the viewer
    public bool Dead => State == AnimalState.Dead;
    public int ThreatX, ThreatY;            // where the danger it flees from is
    public readonly List<int> Path = new(); // tiles of a breadth-first path being followed (AnimalPathfinding)
    public int LastBfs = -100, GiveUpUntil, GaveUpOn = -1;
    public int LastBred = -100000;
    public bool Female;                     // stage 17.2: for breeding only
    public int LastFed;                     // stage 12.3: tick of a wolf's last kill (or its birth)
    readonly NpcEvent[] _log = new NpcEvent[40];
    int _logNext, _logCount;

    public Animal(int id) { Id = id; }
    public void AddEvent(in NpcEvent e) { _log[_logNext] = e; _logNext = (_logNext + 1) % _log.Length; _logCount = Math.Min(_logCount + 1, _log.Length); }
    public int LogCount => _logCount;
    public NpcEvent RecentEvent(int k) => _log[((_logNext - 1 - k) % _log.Length + _log.Length) % _log.Length];
}

/// A shout heard by everyone outdoors within range of the caller (for the viewer: expanding rings).
public readonly record struct Call(int Tick, int From, CallKind Kind, int Animal, int X, int Y, int Range, int Heard);

/// One group effort against one animal.
public sealed class HuntParty
{
    public int Id, Target, Leader, StartTick, EndTick = -1;
    public Species Species;
    public readonly HashSet<int> Members = new();
    public int MaxSize;
    public string Outcome = "";             // killed, escaped, gave up
    public bool Active => EndTick < 0;
}

/// Death record for the analysis of temperament and survival.
public readonly record struct AnimalDeath(Species Species, Temperament T, int Born, int Died, string Cause);

public sealed partial class TownSim
{
    public readonly List<Animal> Animals = new();
    public readonly List<HuntParty> Hunts = new();
    public readonly List<AnimalDeath> AnimalDeaths = new();
    public readonly List<(int X, int Y)> Woods = new();
    readonly List<Call> _calls = new();
    public IReadOnlyList<Call> Calls => _calls;
    public long CallsMade, Injuries, InjuriesHunting, WolfDamage;
    readonly List<int> _outdoor = new();
    readonly Random _wildRng;

    static readonly (int Dx, int Dy)[] Dir4 = [(1, 0), (-1, 0), (0, 1), (0, -1)];

    // ---------------------------------------------------------------- setup

    void SpawnWildlife()
    {
        int herd = 0, pack = 0;
        void Group(Species s, int size, int group)
        {
            var (x, y) = SpawnPoint(s);
            for (int k = 0; k < size; k++) Spawn(s, x, y, group);
        }
        for (int h = 0; h < Cfg.DeerHerds; h++) Group(Species.Deer, Cfg.DeerPerHerd, herd++);
        for (int b = 0; b < Cfg.Boars; b++) Group(Species.Boar, 1, -1);
        for (int p = 0; p < Cfg.WolfPacks; p++) Group(Species.Wolf, Cfg.WolvesPerPack, pack++);
        if (Cfg.LivingAnimals) GrazeInit();
    }

    Animal Spawn(Species s, int x, int y, int group, Animal? reuse = null)
    {
        var a = reuse ?? new Animal(Animals.Count);
        a.Species = s; a.Pack = group;
        a.Rng = new Random(Cfg.Seed * 6007 + a.Id * 131 + a.Generation * 7);
        a.T = Temperament.Draw(a.Rng, s);
        a.Brain = new AnimalBrain(Map.Width, Map.Height);
        a.MaxHealth = a.Health = s switch { Species.Deer => 30, Species.Boar => 70, _ => 60 };
        a.Brain.Hunger = a.Rng.NextDouble() * 0.4;
        a.Stamina = 1; a.State = AnimalState.Wandering; a.Target = -1; a.DiedTick = -1;
        a.Kills = a.Bites = a.HitsTaken = 0;
        a.BornTick = Tick; a.LastFed = Tick;
        a.Path.Clear(); a.LastBfs = -100; a.GiveUpUntil = 0; a.GaveUpOn = -1;
        a.Female = ((a.Id ^ a.Generation) & 1) == 0;
        a.Name = $"{s} {a.Id}";
        // scatter around the group spot on a walkable tile
        for (int t = 0; t < 40; t++)
        {
            int px = x + a.Rng.Next(-3, 4), py = y + a.Rng.Next(-3, 4);
            if (Map.AnimalWalkable(px, py, s == Species.Deer)) { x = px; y = py; break; }
        }
        a.X = a.PrevX = x; a.Y = a.PrevY = y;
        if (reuse is null) Animals.Add(a);
        a.AddEvent(new NpcEvent(Tick, EventKind.Spotted, $"born: {a.T.Describe()}"));
        return a;
    }

    /// Wolves and boars start in the woods, deer at the edge of the woods.
    (int X, int Y) SpawnPoint(Species s)
    {
        for (int t = 0; t < 400; t++)
        {
            int x, y;
            if (Woods.Count > 0 && _wildRng.NextDouble() < 0.85)
            {
                var w = Woods[_wildRng.Next(Woods.Count)];
                int r = s == Species.Deer ? 10 : 5;
                x = w.X + _wildRng.Next(-r, r + 1); y = w.Y + _wildRng.Next(-r, r + 1);
            }
            else { x = _wildRng.Next(Map.Width); y = _wildRng.NextDouble() < 0.5 ? 1 : Map.Height - 2; }
            if (Map.AnimalWalkable(x, y, s == Species.Deer) && FarFromHouses(x, y, 6)) return (x, y);
        }
        return (1, 1);
    }

    bool FarFromHouses(int x, int y, int d)
    {
        foreach (var b in Map.Buildings)
            if (b.Placed && b.Kind != BuildingKind.Farm && x >= b.X - d && x < b.X + b.W + d && y >= b.Y - d && y < b.Y + b.H + d) return false;
        return true;
    }

    // ---------------------------------------------------------------- per tick

    void StepWildlife()
    {
        _outdoor.Clear();
        foreach (var n in People)
        {
            if (!n.Alive) continue;
            if (n.Inside < 0) _outdoor.Add(n.Id);
        }
        foreach (var a in Animals) StepAnimal(a);
        if (Cfg.Breeding && !Cfg.LivingAnimals && Tick % 60 == 0) BreedAnimals();
        if (_calls.Count > 0 && Tick - _calls[0].Tick > 60) _calls.RemoveAll(c => Tick - c.Tick > 60);
    }

    /// Hourly: a species below its starting count may get young from two living animals close together.
    void BreedAnimals()
    {
        foreach (var sp in new[] { Species.Deer, Species.Boar, Species.Wolf })
        {
            int start = sp switch { Species.Deer => Cfg.DeerHerds * Cfg.DeerPerHerd, Species.Boar => Cfg.Boars, _ => Cfg.WolfPacks * Cfg.WolvesPerPack };
            double chance = sp switch { Species.Deer => 0.03, Species.Boar => 0.015, _ => 0.01 };
            int alive = 0;
            foreach (var a in Animals) if (a.Species == sp && !a.Dead) alive++;
            if (alive >= start) continue;
            int deerAlive = 0;
            if (Cfg.PreyBreeding)
            {
                if (sp == Species.Deer) chance *= 1 + DeerBoost * (1 - (double)alive / start);
                foreach (var a in Animals) if (a.Species == Species.Deer && !a.Dead) deerAlive++;
            }
            int count = Animals.Count;
            for (int i = 0; i < count && alive < start; i++)
            {
                var p = Animals[i];
                if (p.Species != sp || p.Dead || Tick - p.LastBred < 1440) continue;
                bool mate = false;
                foreach (var o in Animals) if (o != p && o.Species == sp && !o.Dead && Dist(o.X, o.Y, p.X, p.Y) <= 4) { mate = true; break; }
                if (!mate || p.Rng.NextDouble() >= chance) continue;
                if (Cfg.PreyBreeding && sp == Species.Wolf && !WolfMayBreed(deerAlive, alive)) continue;
                Animal? slot = null;
                foreach (var o in Animals) if (o.Species == sp && o.Dead) { slot = o; break; }
                if (slot is null) break;
                slot.Generation++;
                Spawn(sp, p.X, p.Y, p.Pack, slot);
                p.LastBred = slot.LastBred = Tick;
                alive++;
            }
        }
    }

    static int Dist(int x0, int y0, int x1, int y1) => Math.Abs(x0 - x1) + Math.Abs(y0 - y1);

    /// People outdoors within r of (x, y): how many, and the nearest.
    (int Count, int Nearest, int NearestDist) HumansNear(int x, int y, int r)
    {
        int count = 0, nearest = -1, best = int.MaxValue;
        foreach (int id in _outdoor)
        {
            var n = People[id];
            int d = Dist(n.X, n.Y, x, y);
            if (d > r) continue;
            count++;
            if (d < best) { best = d; nearest = id; }
        }
        return (count, nearest, best);
    }

    Animal? NearestAnimal(int x, int y, int r, Species s, int exclude = -1)
    {
        Animal? best = null; int bd = int.MaxValue;
        foreach (var o in Animals)
        {
            if (o.Dead || o.Species != s || o.Id == exclude) continue;
            int d = Dist(o.X, o.Y, x, y);
            if (d <= r && d < bd) { bd = d; best = o; }
        }
        return best;
    }

    void StepAnimal(Animal a)
    {
        if (a.Dead)
        {
            if (!Cfg.Breeding && !Cfg.LivingAnimals && Tick - a.DiedTick >= (a.Species == Species.Deer ? Cfg.RespawnTicks / 2 : Cfg.RespawnTicks)) { a.Generation++; var (sx, sy) = SpawnPoint(a.Species); Spawn(a.Species, sx, sy, a.Pack, a); }
            return;
        }
        if (Cfg.LivingAnimals && Tick - a.LastFed > (a.Species == Species.Wolf ? WolfStarveTicks : StarveTicks)) { Die(a, "starved"); return; }
        if (Cfg.PreyBreeding && a.Species == Species.Wolf && Tick - a.LastFed >= WolfStarveTicks) { Die(a, "starved"); return; }
        a.PrevX = a.X; a.PrevY = a.Y;
        var br = a.Brain;
        if (Tick % 10 == 0) br.Fade();
        int h = TownClock.Hour(Tick);
        bool night = h >= 21 || h < 5, dusk = h is >= 18 and < 21 || h is >= 5 and < 7;
        br.Hunger = Math.Min(1, br.Hunger + a.Species switch { Species.Deer => 0.0012, Species.Boar => 0.0008, _ => 0.0006 });

        // Perceive. Shy animals see people as more of a threat, and from further away.
        int sight = 5 + (int)(4 * (1 - a.T.Boldness));
        var (people, nearest, nd) = HumansNear(a.X, a.Y, sight);
        double fear = people * (1.25 - a.T.Boldness) * (a.Species == Species.Deer ? 1.0 : 0.45);
        if (a.Health < 0.45 * a.MaxHealth) fear += 1.5;
        fear += 0.6 * br.DangerAt(a.X, a.Y);
        int tx = a.X, ty = a.Y;
        if (nearest >= 0) { tx = People[nearest].X; ty = People[nearest].Y; }
        if (a.Species == Species.Deer)
        {
            var wolf = NearestAnimal(a.X, a.Y, 7, Species.Wolf);
            if (wolf is not null) { fear += 2; tx = wolf.X; ty = wolf.Y; }
        }
        if (people > 0) br.Learn(a.X, a.Y, -1, (float)Math.Min(1, 0.25 * people));
        br.Fear += (fear - br.Fear) * 0.3;
        a.ThreatX = tx; a.ThreatY = ty;

        // Decide: the strongest drive wins, weighted by temperament.
        var prev = a.State; int prevTarget = a.Target;
        switch (a.Species)
        {
            case Species.Deer:
                if (br.Fear > 0.7) a.State = AnimalState.Fleeing;
                else if (br.Hunger > 0.35 && !night) a.State = AnimalState.Grazing;
                else if (night || a.Stamina < 0.3) a.State = AnimalState.Resting;
                else a.State = AnimalState.Wandering;
                break;
            case Species.Boar:
                // Cornered or provoked: an aggressive boar charges the nearest person.
                if (nearest >= 0 && (!Cfg.AnimalPathfinding || Tick >= a.GiveUpUntil) && (nd <= 1 && a.T.Aggressiveness > 0.55 || nd <= 2 && br.Fear > 1.2 && a.Health < a.MaxHealth)) { a.State = AnimalState.Attacking; a.Target = nearest; }
                else if (br.Fear > 1.0) a.State = AnimalState.Fleeing;
                else if (br.Hunger > 0.4) a.State = AnimalState.Grazing;
                else a.State = night ? AnimalState.Resting : AnimalState.Wandering;
                break;
            default:
                DecideWolf(a, br, people, nearest, nd, night, dusk);
                break;
        }
        if (Cfg.AnimalPathfinding && (a.State != prev || a.Target != prevTarget)) a.Path.Clear(); // a path is for one goal only
        if (a.State != prev)
        {
            a.Cause = a.State switch
            {
                AnimalState.Fleeing => people > 0 ? $"{people} people near" : "danger",
                AnimalState.Attacking => $"attacks {People[a.Target].Name}",
                AnimalState.Chasing => $"hunts {Animals[a.Target].Name}",
                _ => a.State.ToString().ToLowerInvariant(),
            };
            if (a.State is AnimalState.Fleeing or AnimalState.Attacking or AnimalState.Chasing)
                a.AddEvent(new NpcEvent(Tick, EventKind.Felt, a.Cause, a.State == AnimalState.Attacking ? a.Target : -1));
        }

        // Move: speed by state, limited by stamina.
        double speed = a.State switch
        {
            AnimalState.Fleeing => a.Species == Species.Deer ? 1.35 : 1.1,
            AnimalState.Chasing => 1.3,
            AnimalState.Attacking => 1.1,
            AnimalState.Grazing => Cfg.LivingAnimals && a.Species == Species.Boar && !(_forestCell?[GrazeCell(a.X, a.Y)] ?? true) ? 0.5 : 0.15,
            AnimalState.Wandering => 0.25 + 0.3 * a.T.Activity,
            _ => 0.03,
        };
        bool running = speed > 1;
        if (running) { a.Stamina = Math.Max(0, a.Stamina - (a.Species == Species.Deer ? 0.006 : 0.01)); if (a.Stamina < 0.2) speed = 0.6; }
        else a.Stamina = Math.Min(1, a.Stamina + 0.004);
        a.MoveAcc += speed;
        while (a.MoveAcc >= 1) { a.MoveAcc -= 1; StepTowards(a); }

        Act(a, br, night);
    }

    void DecideWolf(Animal a, AnimalBrain br, int people, int nearest, int nd, bool night, bool dusk)
    {
        // Flee from groups: how many people a wolf will face grows with boldness.
        if (Cfg.WolvesShy && !WolfStarving(a) && ShyWolfFlees(a)) return;
        double courage = 1.5 + 2.5 * a.T.Boldness;
        if (people >= courage || a.Health < 0.4 * a.MaxHealth) { a.State = AnimalState.Fleeing; return; }
        if (a.State == AnimalState.Attacking && a.Target >= 0)
        {
            var t = People[a.Target];
            if (t.Alive && t.Inside < 0 && Dist(t.X, t.Y, a.X, a.Y) <= 12 && a.Stamina > 0.15)
            {
                if (!(Cfg.Dogs && NearDogHouse(t.X, t.Y))) return;
                DogTurnsAway(a); // a dog house near the target: dropped and turned away, as one that went inside (9.5)
            }
            if (Cfg.AnimalPathfinding) { GiveUp(a, a.Stamina <= 0.15 ? "tired" : "lost it"); return; }
            a.Target = -1;
        }
        if (a.State == AnimalState.Chasing && a.Target >= 0)
        {
            var d = Animals[a.Target];
            if (!d.Dead && Dist(d.X, d.Y, a.X, a.Y) <= 16 && a.Stamina > 0.15) return;
            if (Cfg.AnimalPathfinding) { GiveUp(a, a.Stamina <= 0.15 ? "tired" : "lost it"); return; }
            a.Target = -1;
        }
        bool active = night || dusk || a.T.Activity > 0.8 || Cfg.LivingAnimals && Tick - a.LastFed > TownClock.TicksPerDay; // hungry wolves hunt by day too
        bool gaveUp = Cfg.AnimalPathfinding && Tick < a.GiveUpUntil;
        if (Cfg.PreyBreeding && PreyTooFew()) gaveUp = true; // stage 12.3: wolves ease off when the deer are few
        if (active && br.Hunger > 0.45 && !gaveUp)
        {
            // Pack hunting: join a packmate's chase, or start one on the nearest deer.
            foreach (var m in Animals)
                if (m != a && !m.Dead && m.Species == Species.Wolf && m.Pack == a.Pack && m.State == AnimalState.Chasing && Dist(m.X, m.Y, a.X, a.Y) < 14)
                { a.State = AnimalState.Chasing; a.Target = m.Target; return; }
            var deer = NearestAnimal(a.X, a.Y, 14 + (int)(8 * a.T.Exploration), Species.Deer);
            if (deer is not null) { a.State = AnimalState.Chasing; a.Target = deer.Id; return; }
            // A hungry, aggressive wolf takes a lone person at night.
            if (night && br.Hunger > 0.6 && a.T.Aggressiveness > 0.45 && nearest >= 0 && nd <= 9)
            {
                var p = People[nearest];
                if (HumansNear(p.X, p.Y, 5).Count == 1)
                {
                    if (!(Cfg.Dogs && NearDogHouse(p.X, p.Y))) { a.State = AnimalState.Attacking; a.Target = nearest; a.Bites++; return; }
                    DogTurnsAway(a); // a dog house near the lone person: the wolf does not take it (9.5)
                }
            }
            a.State = AnimalState.Wandering;
            return;
        }
        a.State = active ? AnimalState.Wandering : AnimalState.Resting;
        if (gaveUp && a.Stamina < 0.5) a.State = AnimalState.Resting;
    }

    /// Abandon a chase or an attack: no new one for a while, rest if tired.
    void GiveUp(Animal a, string why)
    {
        string who = a.Target < 0 ? "its target" : a.State == AnimalState.Attacking ? People[a.Target].Name : Animals[a.Target].Name;
        a.GaveUpOn = a.Target;
        a.GiveUpUntil = Tick + 60 + a.Rng.Next(61);
        a.AddEvent(new NpcEvent(Tick, EventKind.Felt, $"gave up on {who}: {why}", -1));
        a.Target = -1; a.Path.Clear();
        a.State = a.Stamina < 0.3 ? AnimalState.Resting : AnimalState.Wandering;
    }

    /// One step: score the four neighbours (and staying) by what the animal wants, plus noise (organic movement).
    void StepTowards(Animal a)
    {
        bool deer = a.Species == Species.Deer;
        int bx = a.X, by = a.Y; double best = double.MaxValue;
        int gx = a.X, gy = a.Y; // goal point
        switch (a.State)
        {
            case AnimalState.Chasing when a.Target >= 0: gx = Animals[a.Target].X; gy = Animals[a.Target].Y; break;
            case AnimalState.Attacking when a.Target >= 0: gx = People[a.Target].X; gy = People[a.Target].Y; break;
        }
        bool pf = Cfg.AnimalPathfinding;
        bool pursuing = a.State is AnimalState.Chasing or AnimalState.Attacking && a.Target >= 0;
        bool pathing = pf && (pursuing || a.State == AnimalState.Fleeing);
        int d0 = pursuing ? Dist(a.X, a.Y, gx, gy) : Dist(a.X, a.Y, a.ThreatX, a.ThreatY);
        if (pathing)
        {
            if (pursuing && d0 <= 1) { a.Path.Clear(); return; } // next to it: strike, do not shuffle
            if (a.Path.Count > 0)
            {
                int t = a.Path[0]; a.Path.RemoveAt(0);
                int px = t % Map.Width, py = t / Map.Width;
                if (Map.AnimalWalkable(px, py, deer) && Dist(px, py, a.X, a.Y) == 1) { a.X = px; a.Y = py; return; }
                a.Path.Clear();
            }
        }
        (int X, int Y)? herd = null;
        if (a.State is AnimalState.Wandering or AnimalState.Grazing && a.Pack >= 0 && a.T.Sociability > 0.3)
        {
            int sx = 0, sy = 0, k = 0;
            foreach (var o in Animals)
                if (o != a && !o.Dead && o.Species == a.Species && o.Pack == a.Pack) { sx += o.X; sy += o.Y; k++; }
            if (k > 0) herd = (sx / k, sy / k);
        }
        bool shy = Cfg.WolvesShy && a.Species == Species.Wolf && !WolfStarving(a);
        foreach (var (dx, dy) in Dir4)
        {
            int x = a.X + dx, y = a.Y + dy;
            if (!Map.AnimalWalkable(x, y, deer)) continue;
            double s = a.State switch
            {
                AnimalState.Fleeing => -Dist(x, y, a.ThreatX, a.ThreatY) * 2 + (Map[x, y] == Tile.Tree ? -1.5 : 0),
                AnimalState.Chasing or AnimalState.Attacking => Dist(x, y, gx, gy),
                AnimalState.Grazing => -2 * a.Brain.FoodAt(x, y) - (Cfg.LivingAnimals && a.Species == Species.Boar && Map[x, y] == Tile.Tree ? 1.5 : 0) - (Map[x, y] is Tile.Field ? 1.2 : Map[x, y] == Tile.Grass ? 0.5 : 0) + 1.5 * a.Brain.DangerAt(x, y),
                AnimalState.Resting => Map[x, y] == Tile.Tree ? -1 : 0,
                _ => 1.5 * a.Brain.DangerAt(x, y) - 0.4 * a.T.Exploration * (dx * Math.Sign(a.X - a.PrevX + 0.1) + dy * Math.Sign(a.Y - a.PrevY + 0.1)),
            };
            if (herd is { } hc) s += 0.25 * a.T.Sociability * Dist(x, y, hc.X, hc.Y);
            if (a.Species != Species.Deer && Map[x, y] == Tile.Road) s += 0.6; // wild animals avoid roads
            if (shy) s += BuiltPenalty(x, y);
            s += Gumbel(a.Rng) * (a.State is AnimalState.Fleeing or AnimalState.Chasing or AnimalState.Attacking ? 0.4 : 1.0);
            if (s < best) { best = s; bx = x; by = y; }
        }
        if (pathing && (bx == a.X && by == a.Y || (pursuing ? Dist(bx, by, gx, gy) >= d0 : Dist(bx, by, a.ThreatX, a.ThreatY) <= d0)))
        {
            // The greedy step does not help (a fence, a pond): search a way round, at most every 8 ticks.
            if (Tick - a.LastBfs < 8) { if (pursuing) return; }
            else
            {
                a.LastBfs = Tick;
                int tx = gx, ty = gy;
                if (!pursuing)
                {
                    int sx = Math.Sign(a.X - a.ThreatX), sy = Math.Sign(a.Y - a.ThreatY);
                    if (sx == 0 && sy == 0) sx = 1;
                    tx = Math.Clamp(a.X + 12 * sx, 0, Map.Width - 1); ty = Math.Clamp(a.Y + 12 * sy, 0, Map.Height - 1);
                }
                var path = Bfs(a.X, a.Y, tx, ty, 2000, (x, y) => Map.AnimalWalkable(x, y, deer));
                if (path.Count > 0)
                {
                    a.Path.Clear(); a.Path.AddRange(path.Skip(1).Take(12));
                    int f = path[0];
                    a.X = f % Map.Width; a.Y = f / Map.Width;
                    return;
                }
                if (pursuing) { GiveUp(a, "out of reach"); return; }
            }
        }
        a.X = bx; a.Y = by;
    }

    static double Gumbel(Random r) => -Math.Log(-Math.Log(1 - r.NextDouble() * 0.999999 + 1e-12));

    void Act(Animal a, AnimalBrain br, bool night)
    {
        switch (a.State)
        {
            case AnimalState.Grazing when Cfg.LivingAnimals:
                LiveGraze(a, br);
                break;
            case AnimalState.Grazing:
                var t = Map[a.X, a.Y];
                if (t is Tile.Grass or Tile.Field)
                {
                    br.Hunger = Math.Max(0, br.Hunger - (t == Tile.Field ? 0.02 : 0.008));
                    br.Learn(a.X, a.Y, t == Tile.Field ? 1 : 0.5f, -1);
                    if (t == Tile.Field) { int mk = Cfg.BigTown ? MarketNearTile(a.X, a.Y) : Market; Stock[mk] = Math.Max(0, Stock[mk] - Cfg.CropsEatenPerTick); } // deer in the fields
                }
                break;
            case AnimalState.Chasing when a.Target >= 0:
                var prey = Animals[a.Target];
                if (Dist(prey.X, prey.Y, a.X, a.Y) <= 1 && a.Rng.NextDouble() < 0.5)
                {
                    prey.Health -= 8 + 6 * a.T.Aggressiveness;
                    prey.HitsTaken++;
                    prey.Brain.Learn(prey.X, prey.Y, -1, 1);
                    if (prey.Health <= 0)
                    {
                        Die(prey, $"killed by {a.Name}");
                        a.Kills++;
                        foreach (var m in Animals)
                            if (!m.Dead && m.Species == Species.Wolf && m.Pack == a.Pack && Dist(m.X, m.Y, a.X, a.Y) <= 8) { m.Brain.Hunger = 0; m.LastFed = Tick; m.State = AnimalState.Resting; m.Target = -1; }
                        a.AddEvent(new NpcEvent(Tick, EventKind.Killed, $"killed {prey.Name}"));
                    }
                }
                break;
            case AnimalState.Attacking when a.Target >= 0:
                var p = People[a.Target];
                if (p.Alive && p.Inside < 0 && Dist(p.X, p.Y, a.X, a.Y) <= 1 && a.Rng.NextDouble() < 0.6)
                {
                    double dmg = (a.Species == Species.Boar ? 9 : 7) * (0.5 + a.T.Aggressiveness);
                    Hurt(p, dmg, a);
                }
                break;
        }
    }

    void Die(Animal a, string cause)
    {
        a.State = AnimalState.Dead; a.DiedTick = Tick; a.Target = -1;
        a.AddEvent(new NpcEvent(Tick, EventKind.Killed, $"died: {cause}"));
        AnimalDeaths.Add(new AnimalDeath(a.Species, a.T, a.BornTick, Tick, cause));
        if (Cfg.LivingAnimals) CountWildDeath(a, cause);
        foreach (var w in Animals) if (w.Target == a.Id && w.State == AnimalState.Chasing) { w.Target = -1; w.State = AnimalState.Wandering; }
    }

    // ---------------------------------------------------------------- people and animals

    static bool Dangerous(Animal a) => a.Species != Species.Deer;

    /// How readily this person faces danger: steady, outgoing, caring and healthy people are braver.
    static double Courage(Npc n) =>
        0.45 * (1 - n.P.N) + 0.25 * n.P.E + 0.15 * n.P.A + 0.15 * n.Health / 100 + (n.Mood == Mood.Frustrated ? 0.08 : 0);

    /// Outdoors: look around for animals. A first sight is remembered, and may start a call or a hunt.
    void Watch(Npc n)
    {
        foreach (var a in Animals)
        {
            if (a.Dead || Dist(a.X, a.Y, n.X, n.Y) > Cfg.Vision + 2) continue;
            if (n.Goal == Goal.Hunt && n.HuntTarget == a.Id) continue;
            int slot = n.Mem.AnimalSlot(a.Id);
            bool fresh = slot < 0 || Tick - n.Mem.Items[slot].ObservedAt > 45;
            n.Mem.Store(new Memo { Kind = MemoKind.Animal, Subject = a.Id, From = a.Y * Map.Width + a.X, Value = Dangerous(a) ? 1 : 0, ObservedAt = Tick, Source = -1 }, Tick);
            if (!fresh) continue;
            string where = Where(a.X, a.Y);
            n.AddEvent(new NpcEvent(Tick, EventKind.Spotted, $"saw {a.Name} ({a.T.Describe()}) {where}", -1, -1));
            if (Dangerous(a)) { n.Emo.Feel(-0.2, 0.5, $"saw {a.Name}", Tick); if (Cfg.UseDrives) Scare(n, 10, a); } else n.Emo.Feel(0.04 * n.P.O, 0.1, $"saw {a.Name}", Tick);
            if (n.Goal == Goal.Hunt || n.Health < 40) continue;
            double courage = Courage(n);
            int allies = HumansNear(n.X, n.Y, Cfg.ShoutRange).Count - 1;
            if (Dangerous(a))
            {
                if (!Cfg.WarnOnly && courage > 0.5 && allies >= 2 && !(Cfg.UseDrives && n.D.Safety >= 50)) { Shout(n, CallKind.Hunt, a); JoinHunt(n, a, n.Id); }
                else { Shout(n, CallKind.Alarm, a); Flee(n, a); }
            }
            else if (Cfg.Hunting && !(Cfg.UseDrives && n.D.Safety >= 50) && TownClock.Hour(Tick) is >= 7 and < 19 && courage > 0.5 &&
                     (n.Pantry == 0 && n.Hunger > 40 || n.Job == Job.None && n.Rng.NextDouble() < 0.12))
            {
                Shout(n, CallKind.Hunt, a); JoinHunt(n, a, n.Id);
            }
        }
    }

    string Where(int x, int y)
    {
        Building? best = null; int bd = int.MaxValue;
        foreach (var b in Map.Buildings)
        {
            if (b.Kind == BuildingKind.House || !b.Placed) continue;
            int d = Dist(b.DoorX, b.DoorY, x, y);
            if (d < bd) { bd = d; best = b; }
        }
        return best is null ? "" : bd <= 4 ? $"at {best.Name}" : $"near {best.Name}";
    }

    /// A shout: everyone outdoors within range hears it, and so does anyone inside the caller's building.
    void Shout(Npc from, CallKind kind, Animal a)
    {
        from.LastCall = Tick;
        if (!Cfg.Calls) return;
        CallsMade++;
        int range = kind == CallKind.Help ? Cfg.ShoutRange + 3 : Cfg.ShoutRange;
        string what = kind switch
        {
            CallKind.Alarm => $"{a.Species.ToString().ToLowerInvariant()}! {Where(a.X, a.Y)}",
            CallKind.Hunt => $"hunt the {a.Species.ToString().ToLowerInvariant()} {Where(a.X, a.Y)}, come!",
            CallKind.Position => $"it's here, {Where(a.X, a.Y)}",
            _ => $"help! a {a.Species.ToString().ToLowerInvariant()} is on me",
        };
        if (kind != CallKind.Position) from.AddEvent(new NpcEvent(Tick, EventKind.Called, $"shouted: {what}", -1, -1));
        int heard = 0;
        foreach (int id in _outdoor)
        {
            if (id == from.Id) continue;
            var l = People[id];
            if (Dist(l.X, l.Y, from.X, from.Y) > range) continue;
            heard++;
            Hear(l, from, kind, a, what);
        }
        _calls.Add(new Call(Tick, from.Id, kind, a.Id, from.X, from.Y, range, heard));
    }

    void Hear(Npc l, Npc from, CallKind kind, Animal a, string what)
    {
        if (Cfg.WorkingMemory) Interrupted(l);
        l.Mem.Store(new Memo { Kind = MemoKind.Animal, Subject = a.Id, From = a.Y * Map.Width + a.X, Value = Dangerous(a) ? 1 : 0, ObservedAt = Tick, Source = from.Id }, Tick, TrustGain(l, from, Topic.Animal));
        if (l.Goal == Goal.Hunt && l.HuntTarget == a.Id) { l.HuntX = a.X; l.HuntY = a.Y; l.HuntSeen = Tick; return; }
        if (l.HeardAnimal == a.Id && Tick - l.HeardTick < 40 && kind != CallKind.Help) return;
        l.HeardAnimal = a.Id; l.HeardTick = Tick;
        if (kind == CallKind.Position) return;
        l.AddEvent(new NpcEvent(Tick, EventKind.Heard, $"heard {from.Name}: {what}", from.Id, -1));
        if (Cfg.UseDrives && kind is CallKind.Alarm or CallKind.Help) Scare(l, 15, a);
        if (l.Goal == Goal.Hunt || l.Health < 45 || l.Hunger >= Cfg.StarvingAt) return;
        if (Dangerous(a)) l.Emo.Feel(-0.1, 0.35, $"{from.Name} shouted {a.Species}", Tick);

        // Join or not: courage, how much I like the caller, and how many of us are around.
        double aff = l.Mem.PersonSlot(from.Id) is int s and >= 0 ? l.Mem.Items[s].Value : 0;
        int allies = HumansNear(l.X, l.Y, Cfg.ShoutRange).Count;
        double p = Math.Clamp(Courage(l) - 0.32 + 0.5 * aff + 0.04 * allies + (kind == CallKind.Help ? 0.25 * l.P.A : 0), 0, 1);
        if (kind == CallKind.Alarm && Dangerous(a)) p *= allies >= 3 ? 0.8 : 0.3;
        if (!Cfg.Hunting && !Dangerous(a)) p = 0;
        if (Cfg.UseDrives && l.D.Safety >= 50) p = 0;
        if (Cfg.WarnOnly && Dangerous(a)) p = 0;
        if (l.Rng.NextDouble() < p) { JoinHunt(l, a, from.Id); return; }
        if (Dangerous(a) && Dist(l.X, l.Y, a.X, a.Y) < Cfg.ShoutRange + 4) Flee(l, a);
        // Pass it on: talkative people relay the news once.
        if (kind != CallKind.Hunt && l.P.E > 0.62 && l.Rng.NextDouble() < 0.5) Shout(l, CallKind.Alarm, a);
    }

    void Flee(Npc n, Animal a)
    {
        if (n.Goal == Goal.Home && n.Activity == Activity.Fleeing) return;
        if (Cfg.WorkingMemory) Interrupted(n);
        n.AddEvent(new NpcEvent(Tick, EventKind.Fled, $"ran home from {a.Name}", -1, n.Home));
        Set(n, Goal.Home, n.Home);
        n.Fleeing = true;
        n.NextPlan = Tick + 40;
    }

    void JoinHunt(Npc n, Animal a, int caller)
    {
        var party = Hunts.FindLast(h => h.Active && h.Target == a.Id);
        if (party is null)
        {
            party = new HuntParty { Id = Hunts.Count, Target = a.Id, Species = a.Species, Leader = caller, StartTick = Tick };
            Hunts.Add(party);
        }
        party.Members.Add(n.Id);
        party.MaxSize = Math.Max(party.MaxSize, party.Members.Count);
        n.Goal = Goal.Hunt; n.GoalBuilding = -1;
        n.HuntTarget = a.Id; n.HuntParty = party.Id; n.HuntX = a.X; n.HuntY = a.Y; n.HuntSeen = Tick; n.HuntUntil = Tick + 150;
        n.HuntPath.Clear();
        n.TripFrom = -1; n.TripTo = -1; n.TripTiles.Clear(); n.RouteSlot = -1;
        n.AddEvent(new NpcEvent(Tick, EventKind.Hunt, caller == n.Id ? $"started a hunt on {a.Name}" : $"joined {People[caller].Name}'s hunt on {a.Name} ({party.Members.Count} hunting)", caller == n.Id ? -1 : caller, -1));
        n.Stats.HuntsJoined++;
    }

    void EndHunt(Npc n, string why)
    {
        var party = n.HuntParty >= 0 ? Hunts[n.HuntParty] : null;
        if (party is not null)
        {
            party.Members.Remove(n.Id);
            if (party.Members.Count == 0 && party.Active) { party.EndTick = Tick; if (party.Outcome == "") party.Outcome = why; }
        }
        n.AddEvent(new NpcEvent(Tick, EventKind.Hunt, $"stopped hunting: {why}", -1, -1));
        n.HuntTarget = -1; n.HuntParty = -1; n.HuntPath.Clear();
        n.Goal = Goal.None; n.GoalBuilding = -1; n.NextPlan = Tick;
    }

    /// Hunting: go to where the animal is (seen, or last called out), strike when next to it.
    void Hunt(Npc n)
    {
        var a = Animals[n.HuntTarget];
        n.Activity = Activity.Hunting;
        if (a.Dead) { EndHunt(n, "it is dead"); return; }
        if (n.Health < 35) { EndHunt(n, "hurt"); Flee(n, a); return; }
        if (Tick > n.HuntUntil) { EndHunt(n, "took too long"); return; }
        int d = Dist(a.X, a.Y, n.X, n.Y);
        if (d <= Cfg.Vision + 3)
        {
            n.HuntX = a.X; n.HuntY = a.Y; n.HuntSeen = Tick;
            // Keep the others informed where it is.
            if (Tick - n.LastCall >= 12 && n.P.E > 0.35 && Hunts[n.HuntParty].Members.Count > 1) Shout(n, CallKind.Position, a);
        }
        else if (Tick - n.HuntSeen > 40) { EndHunt(n, "lost it"); return; }

        if (d <= 1) { Strike(n, a); return; }
        if (SlowStall(n)) return;   // stage 8b: hunters are slowed by grass too (review of 8b)
        var (nx, ny) = StepToward(n, n.HuntX, n.HuntY);
        if (nx != n.X || ny != n.Y) { n.Stats.Steps++; Map.Trample(nx, ny); }
        n.X = nx; n.Y = ny;
    }

    void Strike(Npc n, Animal a)
    {
        // A running deer is hard to hit; everything else is hit about two times in three.
        double hit = a.Species == Species.Deer && a.State == AnimalState.Fleeing && a.Stamina > 0.3 ? 0.3 : 0.65;
        if (Cfg.Wear && n.Armed) hit = Math.Min(0.95, hit * 1.3);   // 18.1: a weapon hits more often
        if (n.Rng.NextDouble() > hit) return;
        double dmg = 3 * (n.Job == Job.Smith ? 1.5 : n.Job == Job.Farmer ? 1.2 : 1) * (0.7 + 0.6 * n.Health / 100);
        a.Health -= dmg; a.HitsTaken++;
        a.Brain.Learn(a.X, a.Y, -1, 1);
        a.Brain.Fear += 0.4;
        // A dangerous animal hits back at someone next to it.
        double worn = WornShoesOf(n) ? 1.3 : 1;   // 18.1: worn shoes, a worse footing
        if (Dangerous(a) && a.Rng.NextDouble() < 0.5 * worn) Hurt(n, (a.Species == Species.Boar ? 8 : 6) * (0.5 + a.T.Aggressiveness), a);
        if (a.Species == Species.Deer && a.Rng.NextDouble() < 0.15 * worn) Hurt(n, 3, a);
        if (a.Health > 0 || n.HuntParty < 0) return; // alive, or the blow back made me give up

        var party = Hunts[n.HuntParty];
        var near = party.Members.Where(id => Dist(People[id].X, People[id].Y, a.X, a.Y) <= 6).ToList();
        Die(a, $"hunted by {near.Count} ({string.Join(", ", near.Select(id => People[id].Name))})");
        if (Cfg.Crafts && Inv is not null && a.Species is Species.Deer or Species.Boar)   // 18.4: the hide goes to the tannery (carried, abstracted)
        {
            int t = NearestCraftTo(a.X, a.Y, Craft.Tannery);
            if (t < 0) t = NearestOfKindTo(a.X, a.Y, BuildingKind.Exchange);
            if (t >= 0) AddInv(t, Good.Hide, 1, made: true);
        }
        party.Outcome = "killed"; party.EndTick = Tick;
        foreach (int id in near)
        {
            var h = People[id];
            h.Stats.HuntsWon++;
            if (a.Species == Species.Deer) h.Pantry = Math.Min(Cfg.Crafts ? PantryCap(h) : Cfg.PantryMax, h.Pantry + Cfg.MeatPerHunter);
            h.Emo.Feel(0.35, 0.3, $"we got {a.Name}", Tick);
            h.AddEvent(new NpcEvent(Tick, EventKind.Killed, $"{a.Name} killed with {near.Count - 1} others{(a.Species == Species.Deer ? $", +{Cfg.MeatPerHunter} meat" : "")}", -1, -1));
            // Hunting together binds people.
            foreach (int o in near)
                if (o != id)
                {
                    float aff = h.Mem.PersonSlot(o) is int s and >= 0 ? h.Mem.Items[s].Value : 0;
                    h.Mem.Store(new Memo { Kind = MemoKind.Person, Subject = o, Value = Math.Min(1, aff + 0.15f), ObservedAt = Tick, Source = -1 }, Tick);
                }
        }
        foreach (int id in party.Members.ToList()) { var h = People[id]; h.HuntTarget = -1; h.HuntParty = -1; h.Goal = Goal.None; h.GoalBuilding = -1; h.NextPlan = Tick; }
        party.Members.Clear();
    }

    void Hurt(Npc n, double dmg, Animal a)
    {
        bool first = n.Health >= 70;
        n.Health = Math.Max(1, n.Health - dmg);
        n.Stats.Injuries++; Injuries++;
        if (Cfg.WorkingMemory) Interrupted(n);
        if (n.Goal == Goal.Hunt) InjuriesHunting++; else n.Stats.InjuriesOutsideHunt++;
        if (Cfg.UseDrives) Scare(n, 40, a);
        if (a.Species == Species.Wolf) WolfDamage += (long)Math.Round(dmg);
        a.Bites++;
        n.Emo.Feel(-0.3, 0.6, $"hurt by {a.Name}", Tick);
        n.AddEvent(new NpcEvent(Tick, EventKind.Injured, $"hurt by {a.Name} (health {n.Health:F0})", -1, -1));
        if (first || Tick - n.LastCall > 20) Shout(n, CallKind.Help, a);
        if (n.Health < 35 && n.Goal == Goal.Hunt) { EndHunt(n, "hurt"); Flee(n, a); }
        else if (n.Goal != Goal.Hunt && n.Health < 60) Flee(n, a);
    }

    /// Walk towards a free point (not a door): greedy with a little noise, and a short breadth-first search when stuck.
    (int X, int Y) StepToward(Npc n, int tx, int ty)
    {
        if (n.HuntPath.Count > 0)
        {
            int t = n.HuntPath[0]; n.HuntPath.RemoveAt(0);
            int px = t % Map.Width, py = t / Map.Width;
            if (Map.Walkable(px, py) && Dist(px, py, n.X, n.Y) == 1) return (px, py);
            n.HuntPath.Clear();
        }
        int d0 = Dist(n.X, n.Y, tx, ty);
        int bx = n.X, by = n.Y; double best = d0;
        foreach (var (dx, dy) in Dir4)
        {
            int x = n.X + dx, y = n.Y + dy;
            if (!Map.Walkable(x, y)) continue;
            double s = Dist(x, y, tx, ty) + 0.3 * n.Rng.NextDouble();
            if (s < best) { best = s; bx = x; by = y; }
        }
        if (bx != n.X || by != n.Y) return (bx, by);
        // Stuck behind something: search a path (limited, at most every 8 minutes) and follow it.
        if (Tick - n.LastBfs < 8) return (n.X, n.Y);
        n.LastBfs = Tick;
        var path = Bfs(n.X, n.Y, tx, ty, 3000, Map.Walkable);
        if (path.Count == 0) { n.HuntSeen -= 8; return (n.X, n.Y); } // cannot get closer (it hides in the trees)
        n.HuntPath.AddRange(path.Skip(1).Take(12));
        int f = path[0];
        return (f % Map.Width, f / Map.Width);
    }

    // Reused by Bfs: the parent of each tile and the search that last visited it (no allocation per search).
    int[] _bfsPrev = [], _bfsSeen = [], _bfsQueue = [];
    int _bfsStamp;

    List<int> Bfs(int sx, int sy, int tx, int ty, int limit, Func<int, int, bool> walkable)
    {
        int w = Map.Width, cells = w * Map.Height;
        if (_bfsPrev.Length != cells) { _bfsPrev = new int[cells]; _bfsSeen = new int[cells]; _bfsQueue = new int[cells]; _bfsStamp = 0; }
        int stamp = ++_bfsStamp;
        var prev = _bfsPrev; var seen = _bfsSeen; var q = _bfsQueue;
        int head = 0, tail = 0, visited = 0;
        int s = sy * w + sx, goal = -1, bestNode = s, bestD = Dist(sx, sy, tx, ty);
        prev[s] = -1; seen[s] = stamp; visited++; q[tail++] = s;
        while (head < tail && visited < limit)
        {
            int u = q[head++], ux = u % w, uy = u / w;
            int du = Dist(ux, uy, tx, ty);
            if (du < bestD) { bestD = du; bestNode = u; }
            if (du <= 1) { goal = u; break; }
            foreach (var (dx, dy) in Dir4)
            {
                int vx = ux + dx, vy = uy + dy, v = vy * w + vx;
                if (!walkable(vx, vy) || seen[v] == stamp) continue;
                prev[v] = u; seen[v] = stamp; visited++; q[tail++] = v;
            }
        }
        int end = goal >= 0 ? goal : bestNode;
        var path = new List<int>();
        for (int c = end; c != s && c >= 0; c = prev[c]) path.Add(c);
        path.Reverse();
        return path;
    }
}
