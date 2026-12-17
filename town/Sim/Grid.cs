namespace Town.Sim;

/// <summary>
/// Stage 6.3: a spatial grid of NPCs in buckets of 8 x 8 tiles, for "who is near (x, y)" (theft, witnesses,
/// police, contagion). The buckets are rebuilt lazily: the first query in a tick refills them from every NPC's
/// position, later queries in the same tick reuse them. Nothing in the simulation calls it yet, so it changes no state.
/// </summary>
public sealed partial class TownSim
{
    public const int GridCell = 8;
    List<int>[]? _cells;                 // reused between rebuilds (cleared, never reallocated)
    int _cellsW, _cellsH;
    int _gridTick = -1;
    int _gridPeople;                     // People.Count when the grid was last filled (a person added later is not in it)

    // Door grid: the placed buildings' doors in 8 x 8 buckets (ids ascending), rebuilt once per tick. Doors only move at
    // the start of a day (a reserved lot takes its place), never in the middle of the NPC loop.
    List<int>[]? _doorCells;
    int _doorW, _doorH, _doorTick = -1, _doorBuildings = -1;
    readonly List<int> _noticeIds = new();

    void RefreshDoors()
    {
        if (_doorTick == Tick && _doorBuildings == Map.Buildings.Count) return;
        if (_doorCells is null)
        {
            _doorW = (Map.Width + GridCell - 1) / GridCell;
            _doorH = (Map.Height + GridCell - 1) / GridCell;
            _doorCells = new List<int>[_doorW * _doorH];
            for (int i = 0; i < _doorCells.Length; i++) _doorCells[i] = new List<int>();
        }
        foreach (var c in _doorCells) c.Clear();
        foreach (var b in Map.Buildings)
        {
            if (!b.Placed) continue;
            int cx = Math.Clamp(b.DoorX / GridCell, 0, _doorW - 1), cy = Math.Clamp(b.DoorY / GridCell, 0, _doorH - 1);
            _doorCells[cy * _doorW + cx].Add(b.Id);
        }
        _doorTick = Tick; _doorBuildings = Map.Buildings.Count;
    }

    void RefreshGrid()
    {
        if (_gridTick == Tick) return;
        FillPeopleCells(ref _cells);
        _gridTick = Tick; _gridPeople = People.Count;
    }

    // StreetTalk's own copy of the people grid (review of 13.10): sharing the grid above made StreetTalk fill it at the
    // start of the tick, so PeopleNear (contagion, theft, witnesses, police) saw positions from earlier in the tick than
    // before, and results changed. Each grid is filled at its own first use in a tick.
    List<int>[]? _talkCells;
    int _talkTick = -1, _talkPeople;

    void FillPeopleCells(ref List<int>[]? cells)
    {
        _cellsW = (Map.Width + GridCell - 1) / GridCell;
        _cellsH = (Map.Height + GridCell - 1) / GridCell;
        if (cells is null)
        {
            cells = new List<int>[_cellsW * _cellsH];
            for (int i = 0; i < cells.Length; i++) cells[i] = new List<int>();
        }
        foreach (var c in cells) c.Clear();
        foreach (var n in People)
        {
            if (!n.Alive) continue;
            int cx = Math.Clamp(n.X / GridCell, 0, _cellsW - 1), cy = Math.Clamp(n.Y / GridCell, 0, _cellsH - 1);
            cells[cy * _cellsW + cx].Add(n.Id);
        }
    }

    /// <summary>NPC ids whose Chebyshev distance from (x, y) is at most radius, in ascending id order.
    /// outdoorsOnly: only NPCs with Inside &lt; 0. Clears result; the only allocation is the caller's list.</summary>
    public void PeopleNear(int x, int y, int radius, List<int> result, bool outdoorsOnly = true)
    {
        result.Clear();
        ScanNear(x, y, radius, outdoorsOnly, result);
    }

    /// <summary>How many NPCs PeopleNear would return.</summary>
    public int CountNear(int x, int y, int radius, bool outdoorsOnly = true) => ScanNear(x, y, radius, outdoorsOnly, null);

    int ScanNear(int x, int y, int radius, bool outdoorsOnly, List<int>? result)
    {
        if (radius < 0) return 0;
        RefreshGrid();
        int bx0 = Math.Clamp((x - radius) / GridCell, 0, _cellsW - 1), bx1 = Math.Clamp((x + radius) / GridCell, 0, _cellsW - 1);
        int by0 = Math.Clamp((y - radius) / GridCell, 0, _cellsH - 1), by1 = Math.Clamp((y + radius) / GridCell, 0, _cellsH - 1);
        int count = 0;
        for (int by = by0; by <= by1; by++)
            for (int bx = bx0; bx <= bx1; bx++)
                foreach (int id in _cells![by * _cellsW + bx])
                {
                    var n = People[id];
                    if (outdoorsOnly && n.Inside >= 0) continue;
                    if (Math.Max(Math.Abs(n.X - x), Math.Abs(n.Y - y)) > radius) continue;
                    count++;
                    result?.Add(id);
                }
        result?.Sort();
        return count;
    }

    /// StreetTalk's partner search through the grid: the lowest id above n of an NPC within one tile who is free to talk.
    /// Valid only while nobody can be moved by someone else's turn (no bandits, nobody added since the grid was filled):
    /// then everyone above the NPC being updated still stands where the grid saw them. Otherwise ok = false.
    Npc? StreetPartner(Npc n, out bool ok)
    {
        ok = false;
        if (Cfg.Bandits) return null;
        if (_talkTick != Tick) { FillPeopleCells(ref _talkCells); _talkTick = Tick; _talkPeople = People.Count; }
        if (_talkPeople != People.Count) return null;
        ok = true;
        int x = n.X, y = n.Y;
        int bx0 = Math.Clamp((x - 1) / GridCell, 0, _cellsW - 1), bx1 = Math.Clamp((x + 1) / GridCell, 0, _cellsW - 1);
        int by0 = Math.Clamp((y - 1) / GridCell, 0, _cellsH - 1), by1 = Math.Clamp((y + 1) / GridCell, 0, _cellsH - 1);
        Npc? best = null;
        for (int by = by0; by <= by1; by++)
            for (int bx = bx0; bx <= bx1; bx++)
                foreach (int id in _talkCells![by * _cellsW + bx])
                {
                    if (id <= n.Id || (best != null && id >= best.Id)) continue;
                    var o = People[id];
                    if (!o.Alive) continue;
                    if (o.Inside >= 0 || o.Fleeing || o.Goal == Goal.Hunt || o.Activity == Activity.Hunting || o.Activity == Activity.Fleeing || o.Activity == Activity.Sleeping) continue;
                    if (Math.Abs(o.X - x) > 1 || Math.Abs(o.Y - y) > 1) continue;
                    if (o.TalkTick >= 0 && Tick - o.TalkTick < 30) continue;
                    best = o;
                }
        return best;
    }
}
