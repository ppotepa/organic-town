using System;
using System.Collections.Generic;

namespace Town.Sim;

/// <summary>
/// Stage 13.7: the big town (Cfg.BigTown) on a 256 x 160 map. Three districts: the Old Town (middle-left, the main plaza,
/// the lowest building ids), Riverside (across a north-south river, joined by at least three bridges) and Fieldside (a
/// village in the south, among the farms). Each has a plaza, a bakery, a market and a tavern; lanes grow by least-cost
/// search as in the organic town (Map.Organic.cs, whose helpers are reused) and the houses stand along them, denser near
/// the centres. Only rng is used. Nothing here uses InTown: the whole map is the town.
/// </summary>
public sealed partial class Map
{
    // the district centres (Old Town, Riverside, Fieldside), filled by BuildBigTown
    readonly (int X, int Y)[] _district = new (int, int)[3];

    partial void BuildBig(Random rng, IReadOnlyList<ExtraBuilding>? extras, ref int result)
    {
        result = BuildBigTown(rng, extras) ? 1 : -1;
    }

    bool BuildBigTown(Random rng, IReadOnlyList<ExtraBuilding>? extras)
    {
        MakeRiver(rng);

        // district centres; the Old Town is the main one (_cx, _cy)
        int oldX = (int)(Width * 0.30) + rng.Next(-4, 5), oldY = Height / 2 + rng.Next(-6, 7);
        int rivX = (int)(Width * 0.84) + rng.Next(-3, 4), rivY = (int)(Height * 0.52) + rng.Next(-8, 9);
        int fldX = (int)(Width * 0.52) + rng.Next(-5, 6), fldY = (int)(Height * 0.78) + rng.Next(-3, 4);
        _district[0] = (oldX, oldY); _district[1] = (rivX, rivY); _district[2] = (fldX, fldY);
        for (int d = 1; d < 3; d++) { _cx = _district[d].X; _cy = _district[d].Y; MakePlaza(rng); }
        _cx = oldX; _cy = oldY;
        MakePlaza(rng);
        MakeLaneCosts(rng);

        // farm tracks: straight roads with a farm on the side away from the district, laid and farmed first so that nothing
        // else takes the room. Three at Fieldside (one north, two south) and one on each of three edges.
        int fnY = fldY - 13, fsY = fldY + 13;
        var tracks = new (int Y, int X0, int X1, bool Above, int Farms)[]
        {
            (fnY, fldX - 30, fldX + 20, false, 1),   // farm above it
            (fsY, fldX - 45, fldX + 14, true, 2),    // two farms below it
            (14, 14, 62, false, 1),                  // north-west edge
            (14, Width - 54, Width - 14, false, 1),  // north-east edge
            (Height - 14, 14, 62, true, 1),          // south-west edge
        };
        foreach (var t in tracks)
            for (int x = t.X0; x <= t.X1 + 14; x++) Road(x, t.Y);
        foreach (var t in tracks)
            if (t.Farms == 1)
            {
                if (!TryFarm(t.Above, t.Y, t.X0, t.X1, rng)) return false;
            }
            else   // two farms: one in each end of the track
            {
                if (!TryFarm(t.Above, t.Y, t.X0, t.X0 + 16, rng)) return false;
                if (!TryFarm(t.Above, t.Y, t.X1 - 14, t.X1, rng)) return false;
            }
        int farmCount = _buildings.Count;

        // three bridges, at the rows of the north road, of Riverside and of Fieldside; the lanes between the districts run
        // through them (a bridge is a road, so the lanes find it cheap and do not cross the water anywhere else)
        int y1 = Height * 20 / 100, y2 = rivY, y3 = fldY;
        var (w1, e1) = BridgeAt(y1);
        var (w2, e2) = BridgeAt(y2);
        var (w3, e3) = BridgeAt(y3);
        if (w1 < 0 || w2 < 0 || w3 < 0) return false;
        if (!OrganicLane(oldX, oldY, fldX, fldY, true)) return false;                         // Old Town - Fieldside
        if (!OrganicLane(oldX, oldY, w2, y2, true)) return false;                             // Old Town - bridge 2 - Riverside
        if (!OrganicLane(e2, y2, rivX, rivY, true)) return false;
        if (!OrganicLane(fldX, fldY, w3, y3, true)) return false;                             // Fieldside - bridge 3 - Riverside
        if (!OrganicLane(e3, y3, rivX, rivY, true)) return false;
        if (!OrganicLane(oldX, oldY, w1, y1, true)) return false;                             // the north road over bridge 1
        if (!OrganicLane(e1, y1, rivX, rivY, true)) return false;
        if (!OrganicLane(fldX, fldY, fldX - 8, fnY, true)) return false;
        if (!OrganicLane(fldX, fldY, fldX - 10, fsY, true)) return false;
        if (!OrganicLane(oldX, oldY, (tracks[2].X0 + tracks[2].X1) / 2, 14, true)) return false;
        if (!OrganicLane(e1, y1, (tracks[3].X0 + tracks[3].X1) / 2, 14, true)) return false;
        if (!OrganicLane(oldX, oldY, 8, oldY, true)) return false;                            // west edge
        if (!OrganicLane(oldX, oldY, 38, Height - 14, true)) return false;                    // south-west
        if (!OrganicLane(rivX, rivY, Width - 8, rivY, true)) return false;                    // east edge
        if (!OrganicLane(rivX, rivY, Width - 24, Height - 12, true)) return false;            // south-east
        BigBranches(rng, 0, 22);
        BigBranches(rng, 1, 17);
        BigBranches(rng, 2, 12);
        RefreshRoadTiles();

        // the three shops of each district, next to its centre (the Old Town first: the lowest ids, the First() of each kind)
        for (int d = 0; d < 3; d++)
        {
            var (dx, dy) = _district[d];
            string sfx = d == 0 ? "" : " " + (d + 1);
            bool Near(int x, int y) => Math.Abs(x - dx) <= 12 && Math.Abs(y - dy) <= 11;
            if (TryPlace(BuildingKind.Market, 9, 6, Near, rng, "Market" + sfx) == null) return false;
            if (TryPlace(BuildingKind.Tavern, 8, 6, Near, rng, "Tavern" + sfx) == null) return false;
            if (TryPlace(BuildingKind.Bakery, 6, 5, Near, rng, "Bakery" + sfx) == null) return false;
        }

        // extras (church first, the cemetery behind it), before the houses take the frontage
        if (extras is { Count: > 0 } && !BigExtras(extras, rng)) return false;

        // the farms were placed first; give them the ids after the shops and extras (ids are not used before this point)
        var farms = _buildings.GetRange(0, farmCount);
        _buildings.RemoveRange(0, farmCount);
        _buildings.AddRange(farms);
        for (int i = 0; i < _buildings.Count; i++) _buildings[i].Id = i;

        // workshops: two per district, 14 to 38 tiles from its centre
        int w = 0;
        for (int d = 0; d < 3; d++)
            for (int k = 0; k < 2; k++)
            {
                int dd = d;
                bool Mid(int x, int y) { double r = DistTo(dd, x, y); return r >= 14 && r <= 38; }
                if (TryPlace(BuildingKind.Workshop, 8, 6, Mid, rng, "Workshop " + (++w)) == null) return false;
            }

        // houses: house i of a district may stand up to base + step i tiles from its centre (densest at the centre)
        var plan = new (int Count, double Base, double Step)[] { (70, 8, 0.3), (55, 8, 0.3), (35, 8, 0.35) };
        int n = 0;
        for (int d = 0; d < 3; d++)
            for (int i = 1; i <= plan[d].Count; i++)
            {
                int hw = 4 + rng.Next(3), hh = 4 + rng.Next(2), dd = d;
                double reach = plan[d].Base + plan[d].Step * i;
                string name = "House " + (++n);
                bool done = false;
                for (int round = 0; round < 8 && !done; round++)
                {
                    if (round > 0) { BigBranches(rng, d, 3, 22 + 6 * round); RefreshRoadTiles(); }   // no frontage left: more lanes
                    double far = 50 + 8 * round;
                    done = TryPlace(BuildingKind.House, hw, hh, (x, y) => !InAnyPlaza(x, y) && DistTo(dd, x, y) <= reach, rng, name) != null
                           || TryPlace(BuildingKind.House, hw, hh, (x, y) => !InAnyPlaza(x, y) && DistTo(dd, x, y) <= far, rng, name) != null;
                }
                if (!done) return false;
            }

        Gardens(rng, 2);
        Obstacles(rng, 2);
        if (!DoorsConnected())   // carve: remove all obstacles, as Build does
            for (int i = 0; i < _t.Length; i++)
                if (_t[i] is Tile.Tree or Tile.Rock or Tile.Fence && !IsFarmFence(i % Width, i / Width))
                    _t[i] = Tile.Grass;

        return DoorsConnected() && BridgeCount() >= 3;
    }

    /// Lays a straight bridge across the river on row y and returns the road tiles on its west and east banks (x = -1 when
    /// the row has no water). The lanes between the districts start and end there.
    (int West, int East) BridgeAt(int y)
    {
        int x0 = -1, x1 = -1;
        for (int x = 0; x < Width; x++)
            if (_t[y * Width + x] == Tile.Water) { if (x0 < 0) x0 = x; x1 = x; }
        if (x0 < 0) return (-1, -1);
        for (int x = x0 - 2; x <= x1 + 2; x++) Road(x, y);
        return (x0 - 2, x1 + 2);
    }

    double DistTo(int d, int x, int y) => Math.Sqrt((x - _district[d].X) * (x - _district[d].X) + (y - _district[d].Y) * (y - _district[d].Y));

    bool InAnyPlaza(int x, int y)
    {
        foreach (var (cx, cy) in _district)
            if (Math.Abs(x - cx) <= 8 && Math.Abs(y - cy) <= 7) return true;
        return false;
    }

    /// The number of separate bridges: connected groups of bridge tiles.
    int BridgeCount()
    {
        var seen = new bool[_t.Length];
        int count = 0;
        var stack = new Stack<int>();
        for (int i = 0; i < _t.Length; i++)
        {
            if (_t[i] != Tile.Bridge || seen[i]) continue;
            count++;
            seen[i] = true; stack.Push(i);
            while (stack.Count > 0)
            {
                int u = stack.Pop(), ux = u % Width, uy = u / Width;
                for (int k = 0; k < 4; k++)
                {
                    int vx = ux + Dx[k], vy = uy + Dy[k];
                    if ((uint)vx >= (uint)Width || (uint)vy >= (uint)Height) continue;
                    int v = vy * Width + vx;
                    if (_t[v] == Tile.Bridge && !seen[v]) { seen[v] = true; stack.Push(v); }
                }
            }
        }
        return count;
    }

    /// Branch lanes around district d: as OrganicBranches, but measured from the district centre, over the whole map, and
    /// never across the river (a lane that would cross water is skipped, so bridges stay few).
    void BigBranches(Random rng, int d, int count, int startRadius = 22)
    {
        var (cx, cy) = _district[d];
        double Dc(int x, int y) => Math.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
        var starts = new List<(int X, int Y)>();
        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
                if (_t[y * Width + x] == Tile.Road && !(Math.Abs(x - cx) <= 7 && Math.Abs(y - cy) <= 6) && Dc(x, y) <= startRadius) starts.Add((x, y));
        if (starts.Count == 0) return;
        int made = 0;
        for (int attempt = 0; attempt < 300 && made < count; attempt++)
        {
            var (sx, sy) = starts[rng.Next(starts.Count)];
            double ds = Dc(sx, sy);
            int tx = -1, ty = -1;
            for (int k = 0; k < 60; k++)
            {
                int ex = rng.Next(-22, 23), ey = rng.Next(-22, 23);
                double r = Math.Sqrt(ex * ex + ey * ey);
                if (r < 10 || r > 22) continue;
                int x = sx + ex, y = sy + ey;
                if (x < 3 || y < 3 || x > Width - 4 || y > Height - 4) continue;
                if (_t[y * Width + x] != Tile.Grass || Dc(x, y) <= ds || Dc(x, y) > startRadius + 12) continue;
                if (CrossesWater(sx, sy, x, y)) continue;
                tx = x; ty = y;
                break;
            }
            if (tx < 0) continue;
            if (OrganicLane(sx, sy, tx, ty, true)) made++;
        }
    }

    /// True when water lies on the row of either end between the two x values (a rough test, no search).
    bool CrossesWater(int x0, int y0, int x1, int y1)
    {
        int a = Math.Min(x0, x1), b = Math.Max(x0, x1);
        for (int x = a; x <= b; x++)
            if (_t[y0 * Width + x] == Tile.Water || _t[y1 * Width + x] == Tile.Water) return true;
        return false;
    }

    /// Extras around the Old Town plaza: the church next to it, the cemetery behind the church (or on the Old Town's edge),
    /// the rest by their zone. When one finds no room along the roads, three more Old Town lanes grow and it tries again.
    bool BigExtras(IReadOnlyList<ExtraBuilding> extras, Random rng)
    {
        var order = new List<ExtraBuilding>();
        foreach (var e in extras) if (e.Kind == BuildingKind.Church) order.Add(e);
        foreach (var e in extras) if (e.Kind == BuildingKind.Cemetery) order.Add(e);
        foreach (var e in extras) if (e.Kind != BuildingKind.Church && e.Kind != BuildingKind.Cemetery) order.Add(e);
        Building? church = null;
        int granaries = 0, butchers = 0, stables = 0;
        foreach (var e in order)
        {
            bool placed = false;
            for (int round = 0; round < 7 && !placed; round++)
            {
                if (round > 0) { BigBranches(rng, 0, 3); RefreshRoadTiles(); }
                Building? b = null;
                if (e.Kind == BuildingKind.Cemetery && church != null)
                {
                    var c = church;
                    double dc = DistFromCentre(c.DoorX, c.DoorY);
                    b = TryPlace(e.Kind, e.W, e.H, (x, y) => Math.Abs(x - c.DoorX) <= 18 && Math.Abs(y - c.DoorY) <= 14
                        && DistFromCentre(x, y) > dc + 2 && !InAnyPlaza(x, y), rng, e.Name);
                }
                if (e.Kind == BuildingKind.Granary)   // 15.3: the first by the Old Town plaza, the second by the Fieldside centre
                {
                    var (gx, gy) = _district[granaries % 2 == 0 ? 0 : 2];
                    b = TryPlace(e.Kind, e.W, e.H, (x, y) => Math.Abs(x - gx) <= 14 && Math.Abs(y - gy) <= 12, rng, e.Name);
                }
                else if (e.Kind == BuildingKind.Butcher)   // 17.5: one by each district's centre
                {
                    var (bx, by) = _district[butchers % 3];
                    b = TryPlace(e.Kind, e.W, e.H, (x, y) => Math.Abs(x - bx) <= 14 && Math.Abs(y - by) <= 12, rng, e.Name);
                }
                else if (e.Kind == BuildingKind.Stable)   // 17.5: Old Town, then Fieldside, by a road
                {
                    var (sx, sy) = _district[stables % 2 == 0 ? 0 : 2];
                    b = TryPlace(e.Kind, e.W, e.H, (x, y) => Math.Abs(x - sx) <= 28 && Math.Abs(y - sy) <= 22 && DistTo(stables % 2 == 0 ? 0 : 2, x, y) >= 12, rng, e.Name);
                }
                else if (e.Kind == BuildingKind.Orchard || e.Kind == BuildingKind.Pasture || e.Kind == BuildingKind.Brewery)   // next to the fields (the brewery: 18.7)
                {
                    var farms = new List<Building>();
                    foreach (var f in _buildings) if (f.Kind == BuildingKind.Farm) farms.Add(f);
                    b = TryPlace(e.Kind, e.W, e.H, (x, y) => { foreach (var f in farms) if (Math.Abs(x - (f.X + f.W / 2)) <= f.W / 2 + 14 && Math.Abs(y - (f.Y + f.H / 2)) <= f.H / 2 + 12) return true; return false; }, rng, e.Name);
                }
                b ??= TryPlace(e.Kind, e.W, e.H, BigZone(e.Zone), rng, e.Name) ?? TryPlace(e.Kind, e.W, e.H, (_, _) => true, rng, e.Name);
                if (b != null) { placed = true; if (e.Kind == BuildingKind.Church) church = b; if (e.Kind == BuildingKind.Granary) granaries++; if (e.Kind == BuildingKind.Butcher) butchers++; if (e.Kind == BuildingKind.Stable) stables++; }
            }
            if (!placed) return false;
        }
        return true;
    }

    /// Where an extra stands, relative to the Old Town plaza: next to it, 16 to 38 tiles out, or beyond 38 (within 80).
    Func<int, int, bool> BigZone(ExtraZone z) => z switch
    {
        ExtraZone.NearPlaza => ZoneFilter(ExtraZone.NearPlaza),
        ExtraZone.Mid => (x, y) => DistFromCentre(x, y) is var d && d >= 16 && d <= 38,
        ExtraZone.Edge => (x, y) => DistFromCentre(x, y) is var d && d > 30 && d <= 80,
        ExtraZone.NearWoods => WoodsFilter(BigZone(ExtraZone.Edge)),
        ExtraZone.NearRock => RockFilter(WoodsFilter(BigZone(ExtraZone.Edge))),   // 18.7
        _ => (_, _) => true,
    };
}
