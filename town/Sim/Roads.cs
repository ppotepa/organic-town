namespace Town.Sim;

/// <summary>
/// Stage 8b, O.2: roads that build themselves from use and fade when nobody walks on them. Once a night, at 4:00 after
/// the trails update (RoadsNight in Hooks.cs): a trail worn hard for 3 nights in a row is paved (RoadBuilding), and a road
/// with little use for 6 nights in a row turns back into grass (RoadDecay; not the plaza, not next to a door). Both are
/// off by default; with the switches off nothing here runs. Everything is in index order, so no randomness is needed.
/// </summary>
public sealed partial class TownSim
{
    /// Trail tiles paved into roads, and road tiles faded back to grass, over the whole run.
    public int RoadsPaved, RoadsFaded;
    /// Road tiles outside the plaza when the first RoadsNight ran (recorded before any change).
    public int StartRoadsOutsidePlaza;

    const int PaveWear = 80, PaveNights = 3, PaveBase = 8, PavePerBuilder = 4;   // paving: wear, busy nights, tiles a night
    const double PaveStone = 0.25, PaveCoins = 0.5;                              // cost of one paved tile
    const float RoadKeep = 0.8f, RoadQuiet = 1.0f;                               // nightly keep of road use; use below this = quiet
    const int FadeNights = 6;                                                    // quiet nights before a road fades

    int[]? _busyNights, _quietNights;    // consecutive busy / quiet nights per tile (allocated once, on the first night)
    bool[]? _startRoad;                  // the road tiles outside the plaza at the first night (for StartRoadsGone)
    bool[]? _paved;                      // the tiles paved from a trail during the run (for WasPaved; allocated on the first paving)
    readonly List<(int Dist, int Index)> _wanted = new();   // trail tiles due for paving tonight (reused each night)

    /// True if this tile was paved from a trail during the run. Read only: the view uses it, the simulation does not.
    public bool WasPaved(int x, int y) =>
        _paved is not null && (uint)x < (uint)Map.Width && (uint)y < (uint)Map.Height && _paved[y * Map.Width + x];

    /// Nights in a row this tile has had little use (RoadDecay; 0 when it is not a road that can fade). Read only.
    public int QuietNights(int x, int y) =>
        _quietNights is not null && (uint)x < (uint)Map.Width && (uint)y < (uint)Map.Height ? _quietNights[y * Map.Width + x] : 0;

    /// The number of Road tiles now.
    public int RoadTiles()
    {
        int count = 0;
        for (int y = 0; y < Map.Height; y++)
            for (int x = 0; x < Map.Width; x++)
                if (Map[x, y] == Tile.Road) count++;
        return count;
    }

    /// Of the road tiles outside the plaza at the first night, how many are no longer road.
    public int StartRoadsGone()
    {
        if (_startRoad is null) return 0;
        int gone = 0;
        for (int i = 0; i < _startRoad.Length; i++)
            if (_startRoad[i] && Map[i % Map.Width, i / Map.Width] != Tile.Road) gone++;
        return gone;
    }

    partial void RoadsNight(ref bool changed)
    {
        int w = Map.Width, n = Map.Width * Map.Height;
        bool build = Cfg.RoadBuilding, decay = Cfg.RoadDecay;
        bool first = _startRoad is null;
        bool[] startRoad = _startRoad ??= new bool[n];   // the per-tile arrays are allocated once, on the first night
        int[] busy = _busyNights ??= new int[n];
        int[] quiet = _quietNights ??= new int[n];
        if (decay) Map.FadeRoadUse(RoadKeep);
        _wanted.Clear();
        int cx = Map.CentreX, cy = Map.CentreY;
        bool any = false;

        // One pass in index order. Decay changes only the tile it visits; paving is applied after the pass.
        for (int i = 0; i < n; i++)
        {
            int x = i % w, y = i / w;
            if (build)
            {
                if (Map.IsTrail(x, y) && Map.Wear(x, y) >= PaveWear) busy[i]++;
                else busy[i] = 0;
                if (busy[i] >= PaveNights)
                {
                    int dx = x - cx, dy = y - cy;
                    _wanted.Add((dx * dx + dy * dy, i));
                }
            }

            if (Map[x, y] != Tile.Road) { quiet[i] = 0; continue; }
            bool inPlaza = Map.InPlaza(x, y);
            if (first && !inPlaza) { startRoad[i] = true; StartRoadsOutsidePlaza++; }
            if (!decay || inPlaza || HasDoorNeighbour(x, y)) { quiet[i] = 0; continue; }

            if (Map.RoadUse(x, y) < RoadQuiet)
            {
                if (++quiet[i] >= FadeNights)
                {
                    Map.SetTile(x, y, Tile.Grass);
                    quiet[i] = 0;
                    RoadsFaded++;
                    any = true;
                }
            }
            else quiet[i] = 0;
        }

        if (build && _wanted.Count > 0 && Pave()) any = true;
        if (any) changed = true;
    }

    /// Pave the wanted trail tiles, nearest the centre first (ties by index), up to 8 + 4 per living builder a night.
    /// The materials: stone from the Yard with Construction, else coins from the treasury with Rent or Taxes, else free.
    bool Pave()
    {
        _wanted.Sort();
        int builders = Cfg.NewJobs ? People.Count(p => p.Alive && p.Job == Job.Builder) : 0;
        int cap = PaveBase + PavePerBuilder * builders;
        int yard = Map.OfKind(BuildingKind.Yard).Select(b => b.Id).DefaultIfEmpty(-1).First();
        bool stone = Cfg.Construction && yard >= 0;
        bool coins = !stone && (Cfg.Rent || Cfg.Taxes);

        int paved = 0, w = Map.Width;
        _paved ??= new bool[Map.Width * Map.Height];
        foreach (var (_, index) in _wanted)
        {
            if (paved >= cap) break;
            if (stone)
            {
                if (Stone < PaveStone) break;   // out of stone: stop for the night
                Stone -= PaveStone;
            }
            else if (coins)
            {
                if (Treasury < PaveCoins) break; // treasury empty: stop for the night
                Treasury -= PaveCoins;
                if (Cfg.ClosedMoney) ToYard(PaveCoins);   // stage 16.1: the Yard's till
            }
            Map.SetTile(index % w, index / w, Tile.Road);
            _paved[index] = true;
            RoadsPaved++; paved++;
        }
        return paved > 0;
    }

    /// True if one of the four neighbours of (x, y) is a door.
    bool HasDoorNeighbour(int x, int y)
    {
        foreach (var (dx, dy) in Dirs)
            if (Map[x + dx, y + dy] == Tile.Door) return true;
        return false;
    }
}
