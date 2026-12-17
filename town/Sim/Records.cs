namespace Town.Sim;

/// <summary>One entry of the parish book (stage 10.3). Day = 1-based, as the viewer shows days. Kind is "Death", "Birth" or
/// "Marriage". Person: Death = the dead, Birth = the child, Marriage = the lower id of the pair. Other: Death = the story
/// made of the death (an index into Stories, −1 if none was made), Birth = the mother (−1 if none), Marriage = the other partner.</summary>
public sealed record ParishRecord(int Day, string Kind, int Person, int Other, string Text);

/// <summary>
/// Stage 10.3: signposts and the parish book. Signposts stand at road crossings and point to the food shops and the Tavern
/// within 45 tiles; a passer-by standing next to one learns those places ("a sign", Source −2). The parish book writes down
/// deaths, births and marriages once a day; a churchgoer who reads it sets the believed day of a story back to the true day.
/// Only with Cfg.Signposts (signposts) and Cfg.ParishBook (the book).
/// </summary>
public sealed partial class TownSim
{
    // ---------------------------------------------------------------- signposts

    const int SignRange = 45, SignSpacing = 10;   // tiles: targets within 45 (Euclidean, door to post); posts at least 10 apart (Chebyshev)

    /// A signpost: its post tile, and the buildings it points to (food shops first, then the Tavern).
    sealed record Signpost(int X, int Y, int[] Targets);
    readonly List<Signpost> _signs = new();
    /// Per tile: the index of the signpost whose post is this tile or one of its 8 neighbours, or −1.
    int[]? _signAt;
    bool _signsPlaced;

    /// Signposts placed (0 until the first walking step with Cfg.Signposts).
    public int SignpostsCount => _signs.Count;
    /// The post tiles of the signposts, in placement order (for the viewer; empty until the first walking step).
    public IReadOnlyList<(int X, int Y)> SignpostPosts => _signs.ConvertAll(s => (X: s.X, Y: s.Y));
    /// Memos stored by signposts: places a passer-by did not know yet.
    public long SignpostReads;

    /// First call: place the signposts at road crossings (a Road tile with at least 3 Road or Bridge neighbours, not in the
    /// plaza, at least 10 tiles from any other signpost), in tile-index order. Roads can change later (stage 8b); the placement
    /// is kept from this first call, so a sign may stand by a road that has since faded, and a new crossing gets none.
    void PlaceSignposts()
    {
        _signsPlaced = true;
        int w = Map.Width, h = Map.Height;
        _signAt = new int[w * h];
        Array.Fill(_signAt, -1);
        var posts = new List<(int X, int Y)>();
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                if (Map[x, y] != Tile.Road || Map.InPlaza(x, y)) continue;
                int links = 0;
                foreach (var (dx, dy) in Dirs) if (Map[x + dx, y + dy] is Tile.Road or Tile.Bridge) links++;
                if (links < 3) continue;
                if (posts.Any(p => Math.Max(Math.Abs(p.X - x), Math.Abs(p.Y - y)) < SignSpacing)) continue;
                posts.Add((x, y));
            }

        foreach (var (x, y) in posts)
        {
            var targets = new List<int>();
            foreach (int b in FoodShops) if (WithinSign(b, x, y)) targets.Add(b);
            foreach (int t in Taverns) if (WithinSign(t, x, y)) targets.Add(t);
            int idx = _signs.Count;
            _signs.Add(new Signpost(x, y, targets.ToArray()));
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int tx = x + dx, ty = y + dy;
                    if ((uint)tx < (uint)w && (uint)ty < (uint)h) _signAt[ty * w + tx] = idx;
                }
        }
    }

    /// Is the door of this building within SignRange of the post (Euclidean)?
    bool WithinSign(int building, int x, int y)
    {
        var b = Map.Buildings[building];
        int dx = b.DoorX - x, dy = b.DoorY - y;
        return b.Placed && dx * dx + dy * dy <= SignRange * SignRange;
    }

    /// Called after every walking step when Cfg.Signposts is on (Walk, after Notice). A passer-by on a sign's tile or next to
    /// it stores a Place memo, with Source −2 ("a sign"), for each target it does not know yet.
    partial void SignpostSee(Npc n)
    {
        if (!_signsPlaced) PlaceSignposts();
        int i = _signAt![n.Y * Map.Width + n.X];
        if (i < 0) return;
        foreach (int b in _signs[i].Targets)
        {
            if (n.Mem.KnowsPlace(b)) continue;
            n.Mem.Store(new Memo { Kind = MemoKind.Place, Subject = b, Value = 1, ObservedAt = Tick, Source = -2 }, Tick);
            SignpostReads++;
        }
    }

    // ---------------------------------------------------------------- the parish book

    /// Every entry, in the order written.
    public readonly List<ParishRecord> Book = new();
    /// Entries written, and story dates corrected by readers (ReadParishBook).
    public long BookEntries, BookCorrections;

    // The state at the last RecordsDay, per NPC id: alive, generation and partner (−1 = none).
    bool[] _aliveAt = Array.Empty<bool>();
    int[] _genAt = Array.Empty<int>(), _partnerAt = Array.Empty<int>();
    bool _bookStarted;

    /// Once a day when Cfg.ParishBook is on (Step, after LifeDay, FamilyDay and BirthsDay). Compares with the snapshot of the
    /// previous day and writes deaths, births and new partnerships. A death is a slot whose occupant was alive yesterday
    /// and is dead now, or whose Generation changed (a newcomer moved into the place): a reused slot is not the same person.
    partial void RecordsDay()
    {
        bool first = !_bookStarted;
        _bookStarted = true;
        GrowSnapshot(first);
        int day = Tick / TownClock.TicksPerDay + 1;
        int dayStart = Tick - TownClock.TicksPerDay;

        // Deaths: alive yesterday, and this slot's occupant is dead now or is a newcomer.
        for (int i = 0; i < People.Count; i++)
        {
            var n = People[i];
            if (_aliveAt[i] && (!n.Alive || n.Generation != _genAt[i]) && !n.IsStranger) WriteDeath(i);   // a stranger leaving is not a death
        }

        // Births: a child born within the last day.
        for (int i = 0; i < People.Count; i++)
        {
            var c = People[i];
            if (!c.Alive || c.BornTick < 0 || c.BornTick <= dayStart) continue;
            WriteEntry(new ParishRecord(c.BornTick / TownClock.TicksPerDay + 1, "Birth", c.Id, c.Mother, $"{c.Name} was born"));
        }

        // Marriages: a couple that were not partners yesterday; written once, by the lower id.
        for (int i = 0; i < People.Count; i++)
        {
            var a = People[i];
            int p = a.Partner;
            if (!a.Alive || p <= i || p >= People.Count) continue;
            var b = People[p];
            if (!b.Alive || b.Partner != i) continue;
            if (_partnerAt[i] == p && _partnerAt[p] == i) continue;
            WriteEntry(new ParishRecord(day, "Marriage", i, p, $"{a.Name} and {b.Name} became partners"));
        }

        for (int i = 0; i < People.Count; i++)
        {
            var n = People[i];
            _aliveAt[i] = n.Alive; _genAt[i] = n.Generation; _partnerAt[i] = n.Partner;
        }
    }

    /// Makes the snapshot arrays cover everyone. At the first call every NPC is alive, in generation 0, with no partner (the
    /// state at tick 0); people added later start as not alive yesterday, so they are never written as deaths.
    void GrowSnapshot(bool first)
    {
        int old = _aliveAt.Length, count = People.Count;
        if (old >= count) return;
        Array.Resize(ref _aliveAt, count);
        Array.Resize(ref _genAt, count);
        Array.Resize(ref _partnerAt, count);
        for (int i = old; i < count; i++)
        {
            _aliveAt[i] = first;
            _genAt[i] = first ? 0 : -1;
            _partnerAt[i] = -1;
        }
    }

    /// The death of the occupant of slot `id` as it was yesterday. Name, age and cause come from the Deaths list (the slot
    /// may already hold the newcomer). Other = the story made of this death on this day, if Legends made one.
    void WriteDeath(int id)
    {
        string name = $"NPC {id}", cause = "unknown";
        double age = 0;
        for (int k = Deaths.Count - 1; k >= 0 && Deaths[k].Tick == Tick; k--)
            if (Deaths[k].Id == id) { name = Deaths[k].Name; age = Deaths[k].Age; cause = Deaths[k].Cause; break; }
        int day = Tick / TownClock.TicksPerDay + 1;
        int story = -1;
        for (int k = Stories.Count - 1; k >= 0; k--)
            if (Stories[k].DeadId == id && Stories[k].Day == day) { story = k; break; }
        WriteEntry(new ParishRecord(day, "Death", id, story, $"{name} died, aged {age:F0}, of {cause}"));
    }

    void WriteEntry(ParishRecord r)
    {
        Book.Add(r);
        BookEntries++;
    }

    /// For packet 10.2 (church): an NPC reads the parish book. Among the last `maxEntries` death records, each one the reader
    /// holds a Story memo about (the story's id is the record's Other, and the Story memo's Subject) gets its believed day set
    /// back to the true day (the record's Day). Returns how many believed days were corrected.
    public int ReadParishBook(Npc reader, int maxEntries)
    {
        int corrected = 0, seen = 0;
        for (int k = Book.Count - 1; k >= 0 && seen < maxEntries; k--)
        {
            var r = Book[k];
            if (r.Kind != "Death") continue;
            seen++;
            if (r.Other < 0) continue;
            int slot = StorySlot(reader.Mem, r.Other);
            if (slot < 0) continue;
            ref var m = ref reader.Mem.Items[slot];
            if (m.Value == r.Day) continue;
            m.Value = r.Day;
            corrected++;
            BookCorrections++;
        }
        return corrected;
    }
}
