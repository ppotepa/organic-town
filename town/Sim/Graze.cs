namespace Town.Sim;

/// <summary>
/// Stage 17.2 (Cfg.LivingAnimals): wild populations that live on their food. Grass per 8x8 cell (0-1, regrows 0.2 a day, x0.3 in
/// winter) is what deer graze (0.05 of the cell per deer-hour); boars feed in forest cells (mean biomass >= 0.6, or Tree tiles when
/// there is no Biomass; twice as much in autumn); wolves feed on deer. Young come in season (deer spring, boars autumn, wolves spring
/// under the PreyBreeding rule), every species starves after 3 days without food, nothing respawns; an extinct species returns
/// from the map edge once a year (2 animals) if the forest is at least 30% of the start. Own random stream; with the switch off
/// nothing here runs.
/// </summary>
public sealed partial class TownSim
{
    /// Why a wild animal died (index into WildDied[species]).
    public enum WildCause : byte { Hunger, Hunted, Wolves, Age }

    /// Per species (index = (int)Species): born so far, came back from the edge, deaths by WildCause.
    public readonly int[] WildBorn = new int[3], WildReturned = new int[3];
    public readonly int[][] WildDied = [new int[4], new int[4], new int[4]];
    /// Living animals per species at each midnight, the last 24 days (oldest first).
    public readonly List<int[]> WildHistory = new();
    /// Living animals of a species now.
    public int WildAlive(Species s) { int c = 0; foreach (var a in Animals) if (a.Species == s && !a.Dead) c++; return c; }
    /// Mean grass of the map's cells (0-1), for the viewer; 0 when the switch is off.
    public double GrassMean { get { if (_grass is null) return 0; double s = 0; foreach (var g in _grass) s += g; return s / _grass.Length; } }

    const int WildHistoryDays = 24, StarveTicks = 3 * TownClock.TicksPerDay;
    /// Spec says 0.6, but forests here are scattered (1 cell of 640 reaches it); 0.15 gives about 50 cells.
    const float ForestCellMean = 0.15f;
    const float GrassEdible = 0.1f;
    const double GrazePerTick = 0.05 / 60;
    float[]? _grass;
    bool[]? _forestCell;
    int _forestStartTiles = -1, _forestNowTiles;
    Random? _wildLifeRng;
    readonly int[] _returnedAt = [int.MinValue / 2, int.MinValue / 2, int.MinValue / 2];

    void GrazeInit()
    {
        var b = new AnimalBrain(Map.Width, Map.Height);
        _grass = new float[b.CW * b.CH];
        Array.Fill(_grass, 1f);
        _forestCell = new bool[_grass.Length];
        _wildLifeRng = new Random(unchecked(Cfg.Seed * 486187739 + 17));
        RefreshForestCells();
        _forestStartTiles = _forestNowTiles;
    }

    /// Forest cells: mean biomass of the cell's tiles >= ForestCellMean (Tree tiles count 1 when there is no Biomass).
    void RefreshForestCells()
    {
        int cw = (Map.Width + AnimalBrain.Cell - 1) / AnimalBrain.Cell, c = AnimalBrain.Cell;
        var sum = new float[_forestCell!.Length]; var cnt = new int[sum.Length];
        int trees = 0;
        for (int y = 0; y < Map.Height; y++)
            for (int x = 0; x < Map.Width; x++)
            {
                int i = y / c * cw + x / c;
                bool tree = Map[x, y] == Tile.Tree;
                if (tree) trees++;
                sum[i] += Biomass is { } bm ? bm[y * Map.Width + x] : tree ? 1 : 0;
                cnt[i]++;
            }
        for (int i = 0; i < sum.Length; i++) _forestCell[i] = cnt[i] > 0 && sum[i] / cnt[i] >= ForestCellMean;
        _forestNowTiles = trees;
    }

    int GrazeCell(int x, int y) => Math.Clamp(y / AnimalBrain.Cell, 0, (Map.Height + 7) / 8 - 1) * ((Map.Width + 7) / 8) + Math.Clamp(x / AnimalBrain.Cell, 0, (Map.Width + 7) / 8 - 1);

    /// One grazing tick of a living wild animal (called from Act instead of the old rule). Sets LastFed when it eats.
    void LiveGraze(Animal a, AnimalBrain br)
    {
        var t = Map[a.X, a.Y];
        if (a.Species == Species.Deer)
        {
            if (t == Tile.Field)
            {
                br.Hunger = Math.Max(0, br.Hunger - 0.02); a.LastFed = Tick; br.Learn(a.X, a.Y, 1, -1);
                int mk = Cfg.BigTown ? MarketNearTile(a.X, a.Y) : Market; Stock[mk] = Math.Max(0, Stock[mk] - Cfg.CropsEatenPerTick);
            }
            else if (t == Tile.Grass && _grass is not null)
            {
                int ci = GrazeCell(a.X, a.Y); float g = _grass[ci];
                if (g >= GrassEdible)
                {
                    _grass[ci] = Math.Max(0f, g - (float)GrazePerTick);
                    br.Hunger = Math.Max(0, br.Hunger - 0.008); a.LastFed = Tick;
                }
                br.Learn(a.X, a.Y, g, -1);
            }
        }
        else if (a.Species == Species.Boar && _forestCell is not null)
        {
            bool forest = _forestCell[GrazeCell(a.X, a.Y)];
            if (forest)
            {
                br.Hunger = Math.Max(0, br.Hunger - 0.008 * (Season == Season.Autumn ? 2 : 1)); a.LastFed = Tick;
            }
            br.Learn(a.X, a.Y, forest ? 1 : 0, -1);
        }
    }

    /// Count a death by cause (called from Die).
    void CountWildDeath(Animal a, string cause)
    {
        var c = cause.StartsWith("hunted") ? WildCause.Hunted : cause.StartsWith("killed by") ? WildCause.Wolves : cause == "starved" ? WildCause.Hunger : WildCause.Age;
        WildDied[(int)a.Species][(int)c]++;
    }

    partial void WildDay()
    {
        if (_grass is null) GrazeInit();
        var rng = _wildLifeRng!;
        var season = Season;
        int days = Math.Max(1, Cfg.DaysPerSeason);

        // Grass regrows.
        float regrow = season == Season.Winter ? 0.06f : 0.2f;
        for (int i = 0; i < _grass!.Length; i++) _grass[i] = Math.Min(1f, _grass[i] + regrow);
        RefreshForestCells();

        // Births in season.
        int day = TownClock.TicksPerDay;
        int[] alive = new int[3];
        foreach (var a in Animals) if (!a.Dead) alive[(int)a.Species]++;
        if (season == Season.Spring) SeasonBirths(Species.Deer, rng, days, 0.5, adultsOnly: true, females: false, fedWithin: day, mateRule: false);
        if (season == Season.Autumn) SeasonBirths(Species.Boar, rng, days, 3.0, adultsOnly: true, females: true, fedWithin: day, mateRule: false);
        if (season == Season.Spring) SeasonBirths(Species.Wolf, rng, days, 2.0, adultsOnly: true, females: true, fedWithin: WolfFedTicks, mateRule: true);

        // An extinct species comes back from the map edge once a year, if the forest is at least 30% of the start.
        int year = 4 * days * day;
        if (_forestStartTiles <= 0 || _forestNowTiles >= 0.3 * _forestStartTiles)
            foreach (var sp in new[] { Species.Deer, Species.Boar, Species.Wolf })
            {
                if (WildAlive(sp) > 0 || Tick - _returnedAt[(int)sp] < year) continue;
                _returnedAt[(int)sp] = Tick;
                var (ex, ey) = EdgePoint(sp, rng);
                for (int k = 0; k < 2; k++) BirthOf(sp, ex, ey, -1, returned: true);
            }

        // History.
        for (int s = 0; s < 3; s++) alive[s] = 0;
        foreach (var a in Animals) if (!a.Dead) alive[(int)a.Species]++;
        WildHistory.Add(alive);
        if (WildHistory.Count > WildHistoryDays) WildHistory.RemoveAt(0);
    }

    bool IsAdult(Animal a) => a.Generation == 0 || Tick - a.BornTick >= 2 * Cfg.DaysPerSeason * TownClock.TicksPerDay;

    /// Today's share of the season's young: perAdult young per eligible adult over the whole season.
    void SeasonBirths(Species sp, Random rng, int seasonDays, double perAdult, bool adultsOnly, bool females, int fedWithin, bool mateRule)
    {
        var parents = new List<Animal>();
        int total = 0;
        foreach (var a in Animals)
        {
            if (a.Species != sp || a.Dead) continue;
            total++;
            if (adultsOnly && !IsAdult(a)) continue;
            if (females && !a.Female) continue;
            if (Tick - a.LastFed >= fedWithin) continue;
            parents.Add(a);
        }
        if (parents.Count == 0) return;
        if (sp == Species.Wolf)
        {
            // wolves: the PreyBreeding rule (enough deer for one more wolf) and a packmate to pair with
            int deer = WildAlive(Species.Deer);
            if (!WolfMayBreed(deer, total)) return;
            parents.RemoveAll(p => !Animals.Exists(o => o != p && !o.Dead && o.Species == Species.Wolf && o.Pack == p.Pack));
            if (parents.Count == 0) return;
        }
        double expect = parents.Count * perAdult / seasonDays;
        if (sp == Species.Deer) expect *= Math.Max(0, 1 - total / (2.5 * Cfg.DeerHerds * Cfg.DeerPerHerd));   // crowding: grass alone does not bind
        int n = (int)Math.Floor(expect + rng.NextDouble());
        for (int k = 0; k < n; k++)
        {
            var p = parents[rng.Next(parents.Count)];
            BirthOf(sp, p.X, p.Y, p.Pack, returned: false);
        }
    }

    void BirthOf(Species sp, int x, int y, int group, bool returned)
    {
        Animal? slot = null;
        foreach (var o in Animals) if (o.Species == sp && o.Dead) { slot = o; break; }
        if (slot is not null) { slot.Generation++; if (group < 0) group = slot.Pack; }
        Spawn(sp, x, y, group, slot);
        if (returned) WildReturned[(int)sp]++; else WildBorn[(int)sp]++;
    }

    (int X, int Y) EdgePoint(Species sp, Random rng)
    {
        for (int t = 0; t < 300; t++)
        {
            int x, y;
            switch (rng.Next(4))
            {
                case 0: x = rng.Next(Map.Width); y = 1; break;
                case 1: x = rng.Next(Map.Width); y = Map.Height - 2; break;
                case 2: x = 1; y = rng.Next(Map.Height); break;
                default: x = Map.Width - 2; y = rng.Next(Map.Height); break;
            }
            if (Map.AnimalWalkable(x, y, sp == Species.Deer)) return (x, y);
        }
        return (1, 1);
    }
}
