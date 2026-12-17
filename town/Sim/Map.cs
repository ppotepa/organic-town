using System;
using System.Collections.Generic;

namespace Town.Sim;

public enum Tile : byte { Grass, Road, Water, Bridge, Tree, Rock, Fence, Wall, Floor, Door, Field }

/// Cemetery, Bank, Church, Guardhouse, Yard (wood and stone): stage 7+ extras, placed only when their switch is on.
/// Granary, Orchard, ForagerHut: stage 15 (Cfg.Goods, Cfg.Gatherers); Exchange: 16.5; Pasture, Stable, Butcher: 17; Mine, Brewery: 18. New kinds are appended at the end.
public enum BuildingKind : byte { House, Bakery, Market, Tavern, Farm, Workshop, Cemetery, Bank, Church, Guardhouse, Yard, Plot, Lot, Granary, Orchard, ForagerHut, Exchange, Pasture, Stable, Butcher, Mine, Brewery }   // Lot: stage 8b, a reserved slot not on the map yet

/// <summary>Where an extra building goes: next to the plaza, between centre and edge, at the edge, or anywhere.</summary>
public enum ExtraZone : byte { NearPlaza, Mid, Edge, Anywhere, NearWoods, NearRock }

/// <summary>An optional building placed after the main map build (stage 6+), only when its switch is on.</summary>
public readonly record struct ExtraBuilding(BuildingKind Kind, int W, int H, string Name, ExtraZone Zone);

public sealed class Building
{
    public int Id;                 // index in Map.Buildings
    public BuildingKind Kind;
    public int X, Y, W, H;         // footprint incl. walls (Farm: the fenced field area)
    public int DoorX, DoorY;       // the Door tile
    public string Name = "";
    /// False for a reserved lot (stage 8b) that is not on the map yet: no footprint, no door, no paths.
    public bool Placed => DoorX >= 0;
}

public sealed partial class Map
{
    public readonly int Width, Height;
    readonly Tile[] _t;
    readonly List<Building> _buildings = new();
    int _farmCount;
    int _cx, _cy;                  // plaza centre
    List<(int X, int Y)> _roadTiles = new();

    static readonly int[] Dx = { 0, 1, 0, -1 };
    static readonly int[] Dy = { -1, 0, 1, 0 };

    readonly bool[] _closed;       // tiles closed at runtime (e.g. a bridge under repair)
    readonly float[] _wear;        // footsteps on grass, fading every night
    readonly bool[] _trail;        // grass worn into a trail (walks like a road)
    float[]? _use;                 // stage 8b: footsteps on road tiles (only when tracked: RoadBuilding, RoadDecay)

    Map(int w, int h)
    {
        Width = w;
        Height = h;
        _t = new Tile[w * h];
        _closed = new bool[w * h];
        _wear = new float[w * h];
        _trail = new bool[w * h];
    }

    public Tile this[int x, int y] => (uint)x < (uint)Width && (uint)y < (uint)Height ? _t[y * Width + x] : Tile.Wall;

    public bool IsClosed(int x, int y) => (uint)x < (uint)Width && (uint)y < (uint)Height && _closed[y * Width + x];
    public void SetClosed(int x, int y, bool closed) { if ((uint)x < (uint)Width && (uint)y < (uint)Height) _closed[y * Width + x] = closed; }

    public bool Walkable(int x, int y) => !IsClosed(x, y) && this[x, y] switch
    {
        Tile.Grass or Tile.Road or Tile.Bridge or Tile.Door or Tile.Field => true,
        _ => false,
    };

    public int MoveCost(int x, int y) => IsClosed(x, y) ? int.MaxValue : IsTrail(x, y) ? 1 : this[x, y] switch
    {
        Tile.Road or Tile.Bridge or Tile.Door => 1,
        Tile.Grass => 2,
        Tile.Field => 3,
        _ => int.MaxValue,
    };

    public IReadOnlyList<Building> Buildings => _buildings;

    // ---------------------------------------------------------------- desire paths

    public const float TrailOn = 40, TrailOff = 12;   // wear to become a trail / to grow back (hysteresis)
    public bool IsTrail(int x, int y) => (uint)x < (uint)Width && (uint)y < (uint)Height && _trail[y * Width + x];
    public float Wear(int x, int y) => (uint)x < (uint)Width && (uint)y < (uint)Height ? _wear[y * Width + x] : 0;
    public int TrailCount { get; private set; }

    /// A footstep. Only grass wears; roads, fields and doors do not.
    public void Trample(int x, int y, float amount = 1)
    {
        if ((uint)x >= (uint)Width || (uint)y >= (uint)Height) return;
        int i = y * Width + x;
        if (_t[i] != Tile.Grass) { if (_use != null && _t[i] == Tile.Road) _use[i] += amount; return; }
        _wear[i] += amount;
    }

    // ---------------------------------------------------------------- stage 8b: changing roads

    /// Start counting footsteps on road tiles (RoadBuilding, RoadDecay). Off by default: no array, nothing counted.
    public void TrackRoadUse() => _use ??= new float[_t.Length];
    public float RoadUse(int x, int y) => _use is null || (uint)x >= (uint)Width || (uint)y >= (uint)Height ? 0 : _use[y * Width + x];
    /// Once a night: road footsteps fade like grass wear.
    public void FadeRoadUse(float keep) { if (_use != null) for (int i = 0; i < _use.Length; i++) _use[i] *= keep; }
    /// Change a tile at runtime (paving a trail, a road growing back to grass). Its wear, trail state and road use reset.
    /// The caller rebuilds Paths (TownSim does it after RoadsNight and GrowthDay report a change).
    public void SetTile(int x, int y, Tile t)
    {
        if ((uint)x >= (uint)Width || (uint)y >= (uint)Height) return;
        int i = y * Width + x;
        _t[i] = t; _wear[i] = 0; _trail[i] = false;
        if (_use != null) _use[i] = 0;
    }
    public int CentreX => _cx;
    public int CentreY => _cy;
    /// The plaza around the centre (both generators keep it inside this box); roads here never fade.
    public bool InPlaza(int x, int y) => Math.Abs(x - _cx) <= 7 && Math.Abs(y - _cy) <= 6;

    /// Stage 8b, O.1 (Sim/Map.Organic.cs): build an organic town (centre, lanes, houses, extras) into this empty map.
    /// result: 0 = not implemented, 1 = built, -1 = failed (try the next attempt).
    partial void BuildOrganic(Random rng, IReadOnlyList<ExtraBuilding>? extras, ref int result);

    /// Stage 13 (Sim/Map.Big.cs): build the big town (three districts, each with a bakery, a market and a tavern; the
    /// extras) into this empty 256 x 160 map. result: 0 = not implemented, 1 = built, -1 = failed (try the next attempt).
    partial void BuildBig(Random rng, IReadOnlyList<ExtraBuilding>? extras, ref int result);

    /// How many buildings are on the map, and the k-th of them in id order (reserved lots that are not placed skipped).
    public int PlacedCount { get { int c = 0; foreach (var b in _buildings) if (b.Placed) c++; return c; } }
    public int PlacedAt(int k)
    {
        foreach (var b in _buildings) if (b.Placed && k-- == 0) return b.Id;
        return -1;
    }

    /// Append reserved lots (stage 8b Growth): buildings with no footprint yet, so every array sized by the building
    /// count has room for them from the start.
    void AddLots(int count)
    {
        for (int k = 1; k <= count; k++)
            _buildings.Add(new Building { Id = _buildings.Count, Kind = BuildingKind.Lot, DoorX = -1, DoorY = -1, Name = "Lot " + k });
    }

    /// Put a reserved lot on the map as a walled building next to a road tile that passes the filter (the same placement
    /// as the generator's). Returns the building, or null if it found no room (the lot stays reserved). Paths must be
    /// rebuilt after.
    public Building? PlaceLot(int lotId, BuildingKind kind, int w, int h, Func<int, int, bool> filter, Random rng, string name)
    {
        if ((uint)lotId >= (uint)_buildings.Count || _buildings[lotId].Kind != BuildingKind.Lot) return null;
        RefreshRoadTiles();
        return TryPlace(kind, w, h, filter, rng, name, _buildings[lotId]);
    }

    /// The road tiles placement starts from; the organic generator calls it after laying its lanes.
    void RefreshRoadTiles()
    {
        _roadTiles.Clear();
        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
                if (_t[y * Width + x] == Tile.Road) _roadTiles.Add((x, y));
    }

    /// Once a night: wear fades, worn grass becomes trail and unused trail grows back. Returns true if any tile changed.
    public bool UpdateTrails(float keep = 0.8f)
    {
        bool changed = false; int count = 0;
        for (int i = 0; i < _wear.Length; i++)
        {
            if (_t[i] != Tile.Grass) continue;
            _wear[i] *= keep;
            bool on = _trail[i] ? _wear[i] > TrailOff : _wear[i] > TrailOn;
            if (on != _trail[i]) { _trail[i] = on; changed = true; }
            if (on) count++;
        }
        TrailCount = count;
        return changed;
    }

    // ---------------------------------------------------------------- wild land

    /// Where animals can go: like people, but also through trees and over fences (deer jump), never into buildings or water.
    public bool AnimalWalkable(int x, int y, bool jumpsFences) => !IsClosed(x, y) && this[x, y] switch
    {
        Tile.Grass or Tile.Road or Tile.Bridge or Tile.Field or Tile.Tree => true,
        Tile.Fence => jumpsFences,
        _ => false,
    };

    /// Grow a few woods on open grass away from buildings and roads: cover for animals.
    /// Returns the wood centres.
    public List<(int X, int Y)> GrowWoods(int count, int seed)
    {
        var rng = new Random(seed * 31 + 5);
        var centres = new List<(int, int)>();
        for (int attempt = 0; attempt < 4000 && centres.Count < count; attempt++)
        {
            int cx = rng.Next(6, Width - 6), cy = rng.Next(6, Height - 6);
            int r = rng.Next(5, 9);
            if (centres.Any(c => Math.Abs(c.Item1 - cx) + Math.Abs(c.Item2 - cy) < 24)) continue;
            int built = 0, open = 0;
            for (int y = cy - r - 2; y <= cy + r + 2; y++)
                for (int x = cx - r - 2; x <= cx + r + 2; x++)
                {
                    var t = this[x, y];
                    if (t is Tile.Grass or Tile.Tree or Tile.Rock) open++; else built++;
                }
            if (built > 0) continue;
            for (int y = cy - r; y <= cy + r; y++)
                for (int x = cx - r; x <= cx + r; x++)
                {
                    double d = Math.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) / r;
                    if (d <= 1 && _t[y * Width + x] == Tile.Grass && rng.NextDouble() < 0.75 - 0.45 * d) _t[y * Width + x] = Tile.Tree;
                }
            centres.Add((cx, cy));
        }
        return centres;
    }

    public IEnumerable<Building> OfKind(BuildingKind k)
    {
        foreach (var b in _buildings)
            if (b.Kind == k) yield return b;
    }

    /// The town map. Extra buildings (stage 6+: cemetery, church, bank ...) are placed after the main build from their
    /// own random stream, so without extras the map is the one of before, bit for bit; with extras the base map is the
    /// same and only the extras are added.
    public static Map Generate(int width = 128, int height = 80, int seed = 1, IReadOnlyList<ExtraBuilding>? extras = null,
                               bool organic = false, int lots = 0, bool big = false)
    {
        // 14.1: the organic town with many extras sometimes found no clear 12 x 9 patch of grass in any of 200 attempts. Only
        // then a second pass runs in which an extra may stand on trees and rocks (they are cleared). Maps that generated
        // in the first pass are the same as before.
        for (int pass = 0; pass < (organic ? 2 : 1); pass++)
        for (int attempt = 0; attempt < 200; attempt++)
        {
            int baseSeed = unchecked(seed * 1000003 + attempt * 7919);
            var m = new Map(width, height) { _clearTrees = pass == 1 };
            if (big)
            {
                int result = 0;
                m.BuildBig(new Random(unchecked(baseSeed * 31 + 29)), extras, ref result);
                if (result == 0) throw new NotSupportedException("The big town generator is not built yet (stage 13.7).");
                if (result < 0) continue;
                m.AddLots(lots);
                return m;
            }
            if (organic)
            {
                int result = 0;
                m.BuildOrganic(new Random(unchecked(baseSeed * 31 + 17)), extras, ref result);
                if (result == 0) throw new NotSupportedException("The organic generator is not built yet (stage 8b, O.1).");
                if (result < 0) continue;
                m.AddLots(lots);
                return m;
            }
            if (!m.Build(new Random(baseSeed))) continue;
            if (extras is null || extras.Count == 0) { m.AddLots(lots); return m; }
            for (int k = 0; k < 50; k++)
            {
                if (k > 0) { m = new Map(width, height); m.Build(new Random(baseSeed)); }   // the same base map again
                if (m.PlaceExtras(extras, new Random(unchecked(seed * 7368787 + k * 131 + 13))) && m.DoorsConnected()) { m.AddLots(lots); return m; }
            }
        }
        throw new InvalidOperationException("Map generation failed");
    }

    bool PlaceExtras(IReadOnlyList<ExtraBuilding> extras, Random rng)
    {
        foreach (var e in extras)
            if (TryPlace(e.Kind, e.W, e.H, ZoneFilter(e.Zone), rng, e.Name) == null && TryPlace(e.Kind, e.W, e.H, (_, _) => true, rng, e.Name) == null)
                return false;
        return true;
    }

    /// Where an extra building may stand, relative to the plaza centre.
    Func<int, int, bool> ZoneFilter(ExtraZone z)
    {
        double Dist(int x, int y) => Math.Sqrt((x - _cx) * (x - _cx) + (y - _cy) * (y - _cy));
        return z switch
        {
            ExtraZone.NearPlaza => (x, y) => Math.Abs(x - _cx) <= 14 && Math.Abs(y - _cy) <= 12,
            ExtraZone.Mid => (x, y) => Dist(x, y) is var d && d >= 16 && d <= 38 && InTown(x, y),
            ExtraZone.Edge => (x, y) => Dist(x, y) > 38 && InTown(x, y),
            ExtraZone.NearWoods => WoodsFilter(ZoneFilter(ExtraZone.Edge)),
            ExtraZone.NearRock => RockFilter(WoodsFilter(ZoneFilter(ExtraZone.Edge))),   // 18.7: the mine
            _ => (_, _) => true,
        };
    }

    /// 15.3: road tiles within 8 tiles of at least 30 Tree tiles (as the map stands now), also passing 'inside'. When there are
    /// none the fallback is the given filter (the Edge zone).
    Func<int, int, bool> WoodsFilter(Func<int, int, bool> fallback, Func<int, int, bool>? inside = null) => TileFilter(Tile.Tree, 30, fallback, inside);

    /// 18.7: road tiles within 8 tiles of at least 6 Rock tiles; the fallback when the map has no such place.
    Func<int, int, bool> RockFilter(Func<int, int, bool> fallback) => TileFilter(Tile.Rock, 6, fallback, null);

    Func<int, int, bool> TileFilter(Tile tile, int min, Func<int, int, bool> fallback, Func<int, int, bool>? inside)
    {
        int w = Width, h = Height;
        var sum = new int[(w + 1) * (h + 1)];
        for (int y = 0; y < h; y++)
        {
            int row = 0;
            for (int x = 0; x < w; x++)
            {
                if (_t[y * w + x] == tile) row++;
                sum[(y + 1) * (w + 1) + x + 1] = sum[y * (w + 1) + x + 1] + row;
            }
        }
        bool Near(int x, int y)
        {
            int x0 = Math.Max(0, x - 8), x1 = Math.Min(w, x + 9), y0 = Math.Max(0, y - 8), y1 = Math.Min(h, y + 9);
            int n = sum[y1 * (w + 1) + x1] - sum[y0 * (w + 1) + x1] - sum[y1 * (w + 1) + x0] + sum[y0 * (w + 1) + x0];
            return n >= min && (inside == null || inside(x, y));
        }
        foreach (var (rx, ry) in _roadTiles)
            if (Near(rx, ry)) return Near;
        return fallback;
    }

    /// 15.3: an orchard is fenced like a farm: the wall ring becomes Fence (the door tile on it stays), the inside is floor with a row of
    /// Tree tiles every second row; the door's row and column stay clear so the door is connected to the gaps.
    void MakeOrchard(Building b)
    {
        for (int yy = b.Y; yy < b.Y + b.H; yy++)
            for (int xx = b.X; xx < b.X + b.W; xx++)
                if (_t[yy * Width + xx] == Tile.Wall) Set(xx, yy, Tile.Fence);
        Set(b.DoorX, b.DoorY, Tile.Door);
        for (int yy = b.Y + 2; yy <= b.Y + b.H - 3; yy += 2)
            for (int xx = b.X + 2; xx <= b.X + b.W - 3; xx++)
                if (xx != b.DoorX && yy != b.DoorY) Set(xx, yy, Tile.Tree);
    }

    /// 17.5: a pasture is fenced like a farm: the wall ring becomes Fence, the door tile stays; the inside is open floor.
    void MakePasture(Building b)
    {
        for (int yy = b.Y; yy < b.Y + b.H; yy++)
            for (int xx = b.X; xx < b.X + b.W; xx++)
                if (_t[yy * Width + xx] == Tile.Wall) Set(xx, yy, Tile.Fence);
        Set(b.DoorX, b.DoorY, Tile.Door);
    }

    void Set(int x, int y, Tile t) => _t[y * Width + x] = t;

    // ---------------------------------------------------------------- build

    /// Size factor of the map: 1 at 128 tiles wide, 2 at 256 (MapScale 2), and so on. Only land-based numbers scale by it:
    /// the number of woods and gardens and the land outside the town box. Roads, buildings, the plaza and the river keep their tile sizes.
    /// The town box: a 128 x 80 area centred on the plaza. Buildings other than woods and gardens stay inside it, so a bigger
    /// map is the same compact town with countryside around it. At scale 1 everything is inside.
    bool InTown(int x, int y) => SizeFactor == 1 || (Math.Abs(x - _cx) < 64 && Math.Abs(y - _cy) < 40);

    int SizeFactor => Math.Max(1, Width / 128);

    bool Build(Random rng)
    {
        int s = SizeFactor;
        MakeRiver(rng);
        MakeRoads();

        // shops around the plaza
        bool NearPlaza(int x, int y) => Math.Abs(x - _cx) <= 9 && Math.Abs(y - _cy) <= 8;
        if (TryPlace(BuildingKind.Market, 9, 6, NearPlaza, rng, "Market") == null) return false;
        if (TryPlace(BuildingKind.Tavern, 8, 6, NearPlaza, rng, "Tavern") == null) return false;
        if (TryPlace(BuildingKind.Bakery, 6, 5, NearPlaza, rng, "Bakery") == null) return false;

        // farms at the edges (top and bottom roads)
        // At scale 1 these are the outer roads; on a bigger map the farms move to the two inner horizontal roads,
        // inside the town box, and the x range keeps its place relative to the plaza.
        int topY = Height / 10, botY = Height - Height / 10 - 1;
        int fx0 = Width / 10, fx1 = (int)(Width * 0.42);
        if (s > 1)
        {
            topY = (int)(Height * 0.28); botY = (int)(Height * 0.72);
            fx0 = _cx - 36; fx1 = _cx + 5;
        }
        if (!TryFarm(false, botY, fx0, fx1, rng)) return false;
        if (!TryFarm(true, topY, fx0, fx1, rng)) return false;

        // workshops in between
        bool Mid(int x, int y)
        {
            double d = Math.Sqrt((x - _cx) * (x - _cx) + (y - _cy) * (y - _cy));
            return d >= 16 && d <= 38;
        }
        for (int i = 0; i < 2; i++)
            if (TryPlace(BuildingKind.Workshop, 8, 6, Mid, rng, "Workshop " + (i + 1)) == null) return false;

        // houses
        bool NotPlaza(int x, int y) => (Math.Abs(x - _cx) > 8 || Math.Abs(y - _cy) > 8) && InTown(x, y);
        for (int i = 0; i < 40; i++)
        {
            int w = 4 + rng.Next(3), h = 4 + rng.Next(2);
            if (TryPlace(BuildingKind.House, w, h, NotPlaza, rng, "House " + (i + 1)) == null) return false;
        }

        Gardens(rng, s);
        Obstacles(rng, s);
        if (DoorsConnected()) return true;

        // carve: remove all obstacles
        for (int i = 0; i < _t.Length; i++)
            if (_t[i] is Tile.Tree or Tile.Rock or Tile.Fence && !IsFarmFence(i % Width, i / Width))
                _t[i] = Tile.Grass;
        return DoorsConnected();
    }

    bool IsFarmFence(int x, int y)
    {
        foreach (var b in _buildings)
            if (b.Kind == BuildingKind.Farm && x >= b.X && x < b.X + b.W && y >= b.Y && y < b.Y + b.H)
                return true;
        return false;
    }

    void MakeRiver(Random rng)
    {
        double phase = rng.NextDouble() * 6.28, phase2 = rng.NextDouble() * 6.28;
        double amp = 3 + rng.NextDouble() * 2, drift = 0;
        for (int y = 0; y < Height; y++)
        {
            drift += (rng.NextDouble() - 0.5) * 0.7;
            drift = Math.Clamp(drift, -2, 2);
            double c = Width * 0.70 + amp * Math.Sin(y * 0.11 + phase) + drift;
            int wd = 3 + (int)Math.Round(Math.Sin(y * 0.17 + phase2));
            int x0 = (int)Math.Round(c - wd / 2.0);
            for (int i = 0; i < wd; i++)
                if (x0 + i >= 0 && x0 + i < Width) Set(x0 + i, y, Tile.Water);
        }
    }

    void Road(int x, int y)
    {
        if ((uint)x >= (uint)Width || (uint)y >= (uint)Height) return;
        var t = _t[y * Width + x];
        if (t == Tile.Water) Set(x, y, Tile.Bridge);
        else if (t == Tile.Grass) Set(x, y, Tile.Road);
    }

    void HRoad(int y, int thick, int x0, int x1)
    {
        for (int x = x0; x <= x1; x++)
            for (int k = 0; k < thick; k++) Road(x, y + k);
    }

    void VRoad(int x, int thick, int y0, int y1)
    {
        for (int y = y0; y <= y1; y++)
            for (int k = 0; k < thick; k++) Road(x + k, y);
    }

    void MakeRoads()
    {
        int topY = Height / 10, botY = Height - Height / 10 - 1;
        int midY = Height / 2 - 1;
        int y2 = (int)(Height * 0.28), y3 = (int)(Height * 0.72);
        int vx0 = (int)(Width * 0.11), vx1 = (int)(Width * 0.375), vx2 = (int)(Width * 0.53), vx3 = (int)(Width * 0.875);
        int endWest = (int)(Width * 0.55);

        HRoad(topY, 1, 2, endWest);
        HRoad(botY, 1, 2, endWest);
        HRoad(y2, 1, 2, Width - 3);
        HRoad(y3, 1, 2, Width - 3);
        HRoad(midY, 2, 2, Width - 3);
        VRoad(vx0, 1, topY, botY);
        VRoad(vx1, 2, topY, botY);
        VRoad(vx2, 1, topY, botY);
        VRoad(vx3, 1, topY, botY);

        _cx = vx1;
        _cy = midY + 1;
        for (int y = _cy - 6; y <= _cy + 5; y++)
            for (int x = _cx - 6; x <= _cx + 7; x++)
                Road(x, y);

        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
                if (_t[y * Width + x] == Tile.Road) _roadTiles.Add((x, y));
    }

    // ------------------------------------------------------------ placement

    bool _clearTrees;   // 14.1: see Generate

    bool CanPlace(int x, int y, int w, int h)
    {
        if (x < 1 || y < 1 || x + w > Width - 1 || y + h > Height - 1) return false;
        for (int yy = y - 1; yy <= y + h; yy++)
            for (int xx = x - 1; xx <= x + w; xx++)
            {
                var t = _t[yy * Width + xx];
                bool inside = xx >= x && xx < x + w && yy >= y && yy < y + h;
                if (_clearTrees && t is Tile.Tree or Tile.Rock) continue;   // 14.1, second pass: cleared by the building / left standing
                if (inside) { if (t != Tile.Grass) return false; }
                else if (t is not (Tile.Grass or Tile.Road or Tile.Bridge or Tile.Water)) return false;
            }
        return true;
    }

    Building? TryPlace(BuildingKind kind, int w, int h, Func<int, int, bool> filter, Random rng, string name, Building? into = null)
    {
        var tiles = _roadTiles.ToArray();
        for (int i = tiles.Length - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (tiles[i], tiles[j]) = (tiles[j], tiles[i]);
        }
        var dirs = new[] { 0, 1, 2, 3 };
        foreach (var (rx, ry) in tiles)
        {
            if (!filter(rx, ry)) continue;
            for (int i = 3; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (dirs[i], dirs[j]) = (dirs[j], dirs[i]);
            }
            foreach (int d in dirs)
            {
                int bw = w, bh = h;
                if (rng.Next(2) == 0) (bw, bh) = (h, w);
                int x0, y0, dx, dy;
                switch (d)
                {
                    case 0: dx = rx; dy = ry - 1; x0 = rx - (1 + rng.Next(bw - 2)); y0 = ry - bh; break;
                    case 1: dx = rx; dy = ry + 1; x0 = rx - (1 + rng.Next(bw - 2)); y0 = ry + 1; break;
                    case 2: dx = rx - 1; dy = ry; x0 = rx - bw; y0 = ry - (1 + rng.Next(bh - 2)); break;
                    default: dx = rx + 1; dy = ry; x0 = rx + 1; y0 = ry - (1 + rng.Next(bh - 2)); break;
                }
                if (!CanPlace(x0, y0, bw, bh)) continue;
                for (int yy = y0; yy < y0 + bh; yy++)
                    for (int xx = x0; xx < x0 + bw; xx++)
                    {
                        bool edge = xx == x0 || xx == x0 + bw - 1 || yy == y0 || yy == y0 + bh - 1;
                        Set(xx, yy, edge ? Tile.Wall : Tile.Floor);
                    }
                Set(dx, dy, Tile.Door);
                if (into != null)   // a reserved lot taking its place (stage 8b)
                {
                    into.Kind = kind; into.X = x0; into.Y = y0; into.W = bw; into.H = bh; into.DoorX = dx; into.DoorY = dy; into.Name = name;
                    return into;
                }
                var b = new Building
                {
                    Id = _buildings.Count, Kind = kind, X = x0, Y = y0, W = bw, H = bh,
                    DoorX = dx, DoorY = dy, Name = name,
                };
                _buildings.Add(b);
                if (kind == BuildingKind.Orchard) MakeOrchard(b);
                else if (kind == BuildingKind.Pasture) MakePasture(b);
                return b;
            }
        }
        return null;
    }

    bool TryFarm(bool roadAbove, int roadY, int xmin, int xmax, Random rng)
    {
        const int fw = 18, fh = 11;
        var xs = new List<int>();
        for (int x = xmin; x <= xmax; x++) xs.Add(x);
        for (int i = xs.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (xs[i], xs[j]) = (xs[j], xs[i]);
        }
        foreach (int rx in xs)
        {
            if (_t[roadY * Width + rx] != Tile.Road) continue;
            int x0 = rx - 3;
            int y0 = roadAbove ? roadY + 1 : roadY - fh;
            if (!CanPlace(x0, y0, fw, fh)) continue;
            for (int ly = 0; ly < fh; ly++)
                for (int lx = 0; lx < fw; lx++)
                {
                    Tile t;
                    if (lx >= 1 && lx <= 5 && ly >= fh - 4)
                    {
                        bool edge = lx == 1 || lx == 5 || ly == fh - 4 || ly == fh - 1;
                        t = edge ? Tile.Wall : Tile.Floor;
                        if (lx == 3 && ly == fh - 1) t = Tile.Door;
                    }
                    else if (lx == 0 || lx == fw - 1 || ly == 0 || ly == fh - 1)
                        t = (ly == fh - 1 && (lx == 9 || lx == 10)) ? Tile.Field : Tile.Fence;
                    else t = Tile.Field;
                    int ay = roadAbove ? y0 + (fh - 1 - ly) : y0 + ly;
                    Set(x0 + lx, ay, t);
                }
            _farmCount++;
            _buildings.Add(new Building
            {
                Id = _buildings.Count, Kind = BuildingKind.Farm, X = x0, Y = y0, W = fw, H = fh,
                DoorX = rx, DoorY = roadAbove ? y0 : y0 + fh - 1, Name = "Farm " + _farmCount,
            });
            return true;
        }
        return false;
    }

    // ------------------------------------------------------------ obstacles

    void Gardens(Random rng, int s)
    {
        int made = 0, gardens = 6 * s * s;
        for (int tries = 0; tries < 400 * s * s && made < gardens; tries++)
        {
            int w = 5 + rng.Next(3), h = 4 + rng.Next(2);
            int x = rng.Next(1, Width - w - 1), y = rng.Next(1, Height - h - 1);
            if (!CanPlace(x, y, w, h)) continue;
            // gap side
            int gap = rng.Next(4);
            for (int yy = y; yy < y + h; yy++)
                for (int xx = x; xx < x + w; xx++)
                {
                    bool edge = xx == x || xx == x + w - 1 || yy == y || yy == y + h - 1;
                    if (!edge) continue;
                    bool isGap = gap switch
                    {
                        0 => yy == y && xx == x + w / 2,
                        1 => yy == y + h - 1 && xx == x + w / 2,
                        2 => xx == x && yy == y + h / 2,
                        _ => xx == x + w - 1 && yy == y + h / 2,
                    };
                    if (!isGap) Set(xx, yy, Tile.Fence);
                }
            made++;
        }
    }

    void Obstacles(Random rng, int s)
    {
        // woods: the count scales with the area (s squared); each wood keeps its size
        int woods = 7 * s * s;
        for (int k = 0; k < woods; k++)
        {
            int cx = rng.Next(3, Width - 3), cy = rng.Next(3, Height - 3);
            int r = 3 + rng.Next(4);
            for (int y = cy - r; y <= cy + r; y++)
                for (int x = cx - r; x <= cx + r; x++)
                {
                    if ((uint)x >= (uint)Width || (uint)y >= (uint)Height) continue;
                    if ((x - cx) * (x - cx) + (y - cy) * (y - cy) > r * r) continue;
                    if (_t[y * Width + x] == Tile.Grass && rng.NextDouble() < 0.6) Set(x, y, Tile.Tree);
                }
        }
        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
            {
                if (_t[y * Width + x] != Tile.Grass) continue;
                double p = rng.NextDouble();
                if (p < 0.025) Set(x, y, Tile.Tree);
                else if (p < 0.035) Set(x, y, Tile.Rock);
            }
    }

    bool DoorsConnected()
    {
        if (_buildings.Count == 0) return true;
        var seen = new bool[_t.Length];
        var q = new Queue<int>();
        int start = _buildings[0].DoorY * Width + _buildings[0].DoorX;
        seen[start] = true;
        q.Enqueue(start);
        while (q.Count > 0)
        {
            int c = q.Dequeue();
            int cx = c % Width, cy = c / Width;
            for (int d = 0; d < 4; d++)
            {
                int nx = cx + Dx[d], ny = cy + Dy[d];
                if (!Walkable(nx, ny)) continue;
                int n = ny * Width + nx;
                if (seen[n]) continue;
                seen[n] = true;
                q.Enqueue(n);
            }
        }
        foreach (var b in _buildings)
            if (b.Placed && !seen[b.DoorY * Width + b.DoorX]) return false;
        return true;
    }
}
