namespace Town.Sim;

/// <summary>
/// Stage 17.1 (Cfg.LivingForest): the forest grows, spreads and is cut. Once a night at 4:00 (ForestNight): logistic growth
/// of the biomass, seedlings on grass far from buildings, tiles turning into Tree (B >= 0.3) or back to Grass, stumps where
/// a felled tree stood. Tiles change only at night; if the doors lose their connection, the night's new trees are undone.
/// Woodcutters fell trees (MaterialsWork in Jobs.cs calls FellWork). Own random stream; with the switch off nothing runs.
/// </summary>
public sealed partial class TownSim
{
    /// Tree tiles at the start and now; seedlings planted last night; trees felled so far (read only, for the viewer).
    public int ForestStart, SeedlingsTonight, TreesFelled;
    public int ForestTiles { get { int c = 0; if (Biomass is null) return 0; for (int i = 0; i < Biomass.Length; i++) if (Map[i % Map.Width, i / Map.Width] == Tile.Tree) c++; return c; } }
    /// Stump tiles (map indices y * Width + x), in order of felling.
    public IReadOnlyList<int> Stumps => _stumps;
    /// True if a stump stands on this tile.
    public bool IsStump(int x, int y) => _stumpAt is not null && (uint)x < (uint)Map.Width && (uint)y < (uint)Map.Height && _stumpAt[y * Map.Width + x];

    readonly List<int> _stumps = new();
    bool[]? _stumpAt;
    Random? _forestRng;
    readonly Dictionary<int, FellState> _fell = new();

    sealed class FellState { public int Tree = -1; public int Ticks; }

    const int FellTicks = 60, FellRadius = 25, WoodPerTree = 8, SeedDistance = 2;
    const float SeedlingB = 0.1f, TreeB = 0.3f, RipeB = 0.8f;
    const double SeedChance = 0.02;

    partial void ForestInit()
    {
        int n = Map.Width * Map.Height;
        Biomass = new float[n];
        _stumpAt = new bool[n];
        for (int i = 0; i < n; i++)
            if (Map[i % Map.Width, i / Map.Width] == Tile.Tree) { Biomass[i] = 1; ForestStart++; }
    }

    partial void ForestNight(ref bool changed)
    {
        var b = Biomass; if (b is null) return;
        int w = Map.Width, h = Map.Height, n = w * h;
        _forestRng ??= new Random(unchecked(Cfg.Seed * 373587883 + 5));
        double r = Math.Log(81.0) / (2.0 * Cfg.DaysPerSeason);

        // Growth.
        for (int i = 0; i < n; i++)
            if (b[i] > 0) b[i] = Math.Min(1f, b[i] + (float)(r * b[i] * (1 - b[i])));

        // Tiles near a building (footprint grown by SeedDistance), door included.
        var near = new bool[n];
        foreach (var bd in Map.Buildings)
        {
            if (!bd.Placed) continue;
            for (int y = Math.Max(0, bd.Y - SeedDistance); y <= Math.Min(h - 1, bd.Y + bd.H - 1 + SeedDistance); y++)
                for (int x = Math.Max(0, bd.X - SeedDistance); x <= Math.Min(w - 1, bd.X + bd.W - 1 + SeedDistance); x++) near[y * w + x] = true;
            for (int y = Math.Max(0, bd.DoorY - SeedDistance); y <= Math.Min(h - 1, bd.DoorY + SeedDistance); y++)
                for (int x = Math.Max(0, bd.DoorX - SeedDistance); x <= Math.Min(w - 1, bd.DoorX + SeedDistance); x++) near[y * w + x] = true;
        }

        // Spreading (decided on the grown biomass, applied after the pass).
        var seeds = new List<int>();
        for (int i = 0; i < n; i++)
        {
            int x = i % w, y = i / w;
            if (b[i] > 0 || Map[x, y] != Tile.Grass || near[i] || Map.IsTrail(x, y) || Map.Wear(x, y) >= 5 || Map.InPlaza(x, y)) continue;
            int strong = 0;
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dy == 0) continue;
                    int nx = x + dx, ny = y + dy;
                    if ((uint)nx < (uint)w && (uint)ny < (uint)h && b[ny * w + nx] >= 0.5f) strong++;
                }
            if (strong >= 3 && _forestRng.NextDouble() < SeedChance) seeds.Add(i);
        }
        foreach (int i in seeds) b[i] = SeedlingB;
        SeedlingsTonight = seeds.Count;

        // Tiles: Tree from B >= 0.3, Grass (a stump if felled) below it.
        var newTrees = new List<int>();
        bool any = false;
        for (int i = 0; i < n; i++)
        {
            int x = i % w, y = i / w;
            var t = Map[x, y];
            if (b[i] >= TreeB && t == Tile.Grass)
            {
                if (_stumpAt![i]) { _stumpAt[i] = false; _stumps.Remove(i); }
                Map.SetTile(x, y, Tile.Tree); newTrees.Add(i); any = true;
            }
            else if (b[i] < TreeB && t == Tile.Tree)
            {
                Map.SetTile(x, y, Tile.Grass); any = true;
                if (b[i] == 0 && !_stumpAt![i]) { _stumpAt[i] = true; _stumps.Add(i); }
            }
        }

        // Doors must stay connected: undo the night's new trees.
        if (newTrees.Count > 0 && !Map.AllDoorsConnected())
        {
            foreach (int i in newTrees) { Map.SetTile(i % w, i / w, Tile.Grass); b[i] = 0.29f; }
        }
        if (any) changed = true;
    }

    /// One working tick of a woodcutter at the Yard (Cfg.LivingForest): fell the nearest ripe tree (B >= 0.8, within 25 tiles
    /// of the Yard). The cutter stays at the Yard's door and the felling counts as work there (no walking to the tree).
    /// After 60 ticks the tree's biomass is 0 (the tile turns to a stump at the next night) and 8 Wood go to the Yard.
    void FellWork(Npc n)
    {
        var b = Biomass; if (b is null) return;
        if (!_fell.TryGetValue(n.Id, out var st)) _fell[n.Id] = st = new FellState();
        if (st.Tree < 0)
        {
            if (st.Ticks < 0) { st.Ticks++; return; }     // nothing was in reach: look again in a while
            st.Tree = NearestRipeTree();
            if (st.Tree < 0) { st.Ticks = -FellTicks; return; }
            st.Ticks = 0;
        }
        else if (b[st.Tree] < RipeB) { st.Tree = -1; return; }   // taken by someone else meanwhile
        if (++st.Ticks < FellTicks) return;
        b[st.Tree] = 0; st.Tree = -1; st.Ticks = 0; TreesFelled++;
        double before = Wood;
        Wood = Math.Min(MaterialCap, Wood + WoodPerTree);
        WoodCut += Wood - before;
    }

    int NearestRipeTree()
    {
        var yard = Map.OfKind(BuildingKind.Yard).FirstOrDefault(); if (yard is null) return -1;
        int w = Map.Width, best = -1, bestD = int.MaxValue;
        for (int y = Math.Max(0, yard.DoorY - FellRadius); y <= Math.Min(Map.Height - 1, yard.DoorY + FellRadius); y++)
            for (int x = Math.Max(0, yard.DoorX - FellRadius); x <= Math.Min(w - 1, yard.DoorX + FellRadius); x++)
            {
                int i = y * w + x;
                if (Biomass![i] < RipeB || Map[x, y] != Tile.Tree) continue;
                int dx = x - yard.DoorX, dy = y - yard.DoorY, d = dx * dx + dy * dy;
                if (d > FellRadius * FellRadius || d >= bestD) continue;
                bool taken = false;
                foreach (var s in _fell.Values) if (s.Tree == i) { taken = true; break; }
                if (!taken) { best = i; bestD = d; }
            }
        return best;
    }
}
