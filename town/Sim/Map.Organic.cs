using System;
using System.Collections.Generic;

namespace Town.Sim;

/// <summary>
/// Stage 8b, O.1: the organic town (Cfg.Organic). A plaza at the centre, lanes grown outward by least-cost paths over a
/// smooth cost field (so they curve), and houses along the lanes, denser near the centre. Only rng is used, so a seed
/// gives the same town every time. The grid map (Map.Build) is untouched.
/// </summary>
public sealed partial class Map
{
    const int OrganicCell = 6;          // lattice cell of the lane cost field, in tiles (O.1b: 5 fails to place extras on seed 9; 8+ look straighter)
    const int OrganicWater = 12;        // a lane step onto water: it becomes a bridge, so lanes cross rarely and together
    int[]? _laneCost;                   // per tile: the cost of stepping onto a grass tile (2..10), from the value noise

    partial void BuildOrganic(Random rng, IReadOnlyList<ExtraBuilding>? extras, ref int result)
    {
        result = BuildOrganicTown(rng, extras) ? 1 : -1;
    }

    bool BuildOrganicTown(Random rng, IReadOnlyList<ExtraBuilding>? extras)
    {
        int s = SizeFactor;
        MakeRiver(rng);

        // the centre: the same formulas on every map size (the river and the centre scale with the map)
        _cx = (int)(Width * 0.375) + rng.Next(-3, 4);
        _cy = Height / 2 + rng.Next(-3, 4);
        MakePlaza(rng);
        MakeLaneCosts(rng);

        // lanes: farm tracks, the east lane across the river, the west lanes, then ten branches
        int topY = s > 1 ? (int)(Height * 0.28) : Height / 10;
        int botY = s > 1 ? (int)(Height * 0.72) : Height - Height / 10 - 1;
        int trackX0 = Math.Clamp(_cx - 30, 1, Width - 2), trackX1 = Math.Clamp(_cx - 4, 1, Width - 2);
        for (int x = trackX0; x <= trackX1; x++) { Road(x, topY); Road(x, botY); }
        if (!OrganicLane(_cx, _cy, (trackX0 + trackX1) / 2, topY, false)) return false;
        if (!OrganicLane(_cx, _cy, (trackX0 + trackX1) / 2, botY, false)) return false;

        var box = TownBox();
        int eastX = (int)(Width * 0.875);
        int eastY = Math.Clamp(_cy + rng.Next(-12, 13), 2, Height - 3);
        if (!OrganicLane(_cx, _cy, eastX, eastY, true)) return false;                       // leaves the town box, across the river
        if (box.X1 > eastX && !OrganicLane(eastX, eastY, box.X1, eastY, false)) return false;   // on to the east edge of the box

        int westX = box.X0, nwX = box.X0 + (_cx - box.X0) / 4;
        if (!OrganicLane(_cx, _cy, westX, _cy, false)) return false;                         // west edge
        if (!OrganicLane(_cx, _cy, nwX, box.Y0, false)) return false;                        // north-west edge
        if (!OrganicLane(_cx, _cy, nwX, box.Y1, false)) return false;                        // south-west edge

        OrganicBranches(rng, 10);
        RefreshRoadTiles();

        // buildings: the same kinds, counts, sizes and names as Build
        bool Near(int x, int y) => Math.Abs(x - _cx) <= 11 && Math.Abs(y - _cy) <= 10;
        if (TryPlace(BuildingKind.Market, 9, 6, Near, rng, "Market") == null) return false;
        if (TryPlace(BuildingKind.Tavern, 8, 6, Near, rng, "Tavern") == null) return false;
        if (TryPlace(BuildingKind.Bakery, 6, 5, Near, rng, "Bakery") == null) return false;

        // farms: the south track gets its farm above it, the north track its farm below it (as Build)
        if (!TryFarm(false, botY, trackX0, trackX1, rng)) return false;
        if (!TryFarm(true, topY, trackX0, trackX1, rng)) return false;

        bool Mid(int x, int y)
        {
            double d = DistFromCentre(x, y);
            return d >= 16 && d <= 38;
        }
        for (int i = 0; i < 2; i++)
            if (TryPlace(BuildingKind.Workshop, 8, 6, Mid, rng, "Workshop " + (i + 1)) == null) return false;

        // houses: house i may stand up to 16 + 1.2 i tiles from the centre, so the town is densest at the centre
        for (int i = 1; i <= 40; i++)
        {
            int w = 4 + rng.Next(3), h = 4 + rng.Next(2);
            double reach = 16 + 1.2 * i;
            string name = "House " + i;
            if (TryPlace(BuildingKind.House, w, h, (x, y) => !InPlaza(x, y) && InTown(x, y) && DistFromCentre(x, y) <= reach, rng, name) == null
                && TryPlace(BuildingKind.House, w, h, (x, y) => !InPlaza(x, y) && InTown(x, y), rng, name) == null)
                return false;
        }

        Gardens(rng, s);
        Obstacles(rng, s);
        if (!DoorsConnected())   // carve: remove all obstacles, as Build does
            for (int i = 0; i < _t.Length; i++)
                if (_t[i] is Tile.Tree or Tile.Rock or Tile.Fence && !IsFarmFence(i % Width, i / Width))
                    _t[i] = Tile.Grass;

        if (extras is { Count: > 0 } && !OrganicExtras(extras, rng)) return false;
        return DoorsConnected();
    }

    /// Extras as PlaceExtras places them (the zone, then anywhere), but when one finds no room along the roads the town
    /// grows three more branch lanes and tries again, up to six times (lead fix: with many extras switched on, the organic
    /// town's lanes had too little frontage). The first try draws as PlaceExtras does.
    bool OrganicExtras(IReadOnlyList<ExtraBuilding> extras, Random rng)
    {
        foreach (var e in extras)
        {
            bool placed = false;
            for (int round = 0; round < 7 && !placed; round++)
            {
                if (round > 0) { OrganicBranches(rng, 3); RefreshRoadTiles(); }
                placed = TryPlace(e.Kind, e.W, e.H, ZoneFilter(e.Zone), rng, e.Name) != null
                         || TryPlace(e.Kind, e.W, e.H, (x, y) => InTown(x, y), rng, e.Name) != null;
            }
            if (!placed) return false;
        }
        return true;
    }

    /// The plaza: road tiles inside an ellipse of radii 7 x 6 around the centre, the edge ragged by one noise draw per tile.
    /// Always inside InPlaza.
    void MakePlaza(Random rng)
    {
        for (int dy = -6; dy <= 6; dy++)
            for (int dx = -7; dx <= 7; dx++)
            {
                double noise = rng.NextDouble();
                double ex = dx / 7.0, ey = dy / 6.0;
                if (ex * ex + ey * ey <= 0.75 + 0.25 * noise) Road(_cx + dx, _cy + dy);
            }
    }

    /// Value noise on an OrganicCell-tile lattice (random values 0..4, smoothly interpolated). The cost of a grass tile is 2 + 2 x the
    /// noise (2..10): a wide range, so lanes bend toward the cheap valleys and curve (a 3..7 range gave near-straight lanes).
    void MakeLaneCosts(Random rng)
    {
        int nx = Width / OrganicCell + 2, ny = Height / OrganicCell + 2;
        var lattice = new double[nx * ny];
        for (int i = 0; i < lattice.Length; i++) lattice[i] = rng.NextDouble() * 4;
        _laneCost = new int[Width * Height];
        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
            {
                double gx = x / (double)OrganicCell, gy = y / (double)OrganicCell;
                int ix = (int)gx, iy = (int)gy;
                double fx = gx - ix, fy = gy - iy;
                fx = fx * fx * (3 - 2 * fx);
                fy = fy * fy * (3 - 2 * fy);
                double a = lattice[iy * nx + ix], b = lattice[iy * nx + ix + 1];
                double c = lattice[(iy + 1) * nx + ix], d = lattice[(iy + 1) * nx + ix + 1];
                double top = a + (b - a) * fx, bottom = c + (d - c) * fx;
                double v = top + (bottom - top) * fy;
                _laneCost[y * Width + x] = 2 + (int)(2 * v + 0.5);
            }
    }

    /// The town box: the whole map at scale 1; at a bigger scale the 128 x 80 box around the centre (as InTown).
    (int X0, int Y0, int X1, int Y1) TownBox() => SizeFactor == 1
        ? (1, 1, Width - 2, Height - 2)
        : (Math.Max(1, _cx - 63), Math.Max(1, _cy - 39), Math.Min(Width - 2, _cx + 63), Math.Min(Height - 2, _cy + 39));

    double DistFromCentre(int x, int y) => Math.Sqrt((x - _cx) * (x - _cx) + (y - _cy) * (y - _cy));

    /// The cost of one lane step onto (x, y); 0 = blocked. Roads 1, grass 2..10, water 12 (a bridge), anything else blocked.
    int OrganicCost(int x, int y)
    {
        switch (this[x, y])
        {
            case Tile.Road or Tile.Bridge: return 1;
            case Tile.Grass: return _laneCost![y * Width + x];
            case Tile.Water: return OrganicWater;
            default: return 0;
        }
    }

    /// The eight lane directions, clockwise from north: even indices are orthogonal, odd ones diagonal.
    static readonly int[] LaneDx = { 0, 1, 1, 1, 0, -1, -1, -1 };
    static readonly int[] LaneDy = { -1, -1, 0, 1, 1, 1, 0, -1 };
    const int LaneNoDirection = 8;      // the search state of the start tile: no move has arrived yet
    const int LaneTurnPenalty = 4;      // added when a move changes the direction of the one before it (costs are x10 / x14)

    /// The corner a diagonal lane step from (px, py) to (nx, ny) lays: the cheaper of its two orthogonal corners that are
    /// passable (ties go to the horizontal-first corner, (nx, py)). Returns the corner's tile index, or -1 when neither is
    /// passable, in which case the step is not allowed (a diagonal may not slip between two walls).
    int DiagonalCorner(int px, int py, int nx, int ny, bool leaveBox)
    {
        int hc = CornerCost(nx, py, leaveBox), vc = CornerCost(px, ny, leaveBox);
        if (hc == 0 && vc == 0) return -1;
        return vc == 0 || (hc != 0 && hc <= vc) ? py * Width + nx : ny * Width + px;
    }

    /// The lane cost of a corner tile: its OrganicCost, or 0 (blocked) outside the town box when the lane must stay in it.
    int CornerCost(int x, int y, bool leaveBox) => !leaveBox && !InTown(x, y) ? 0 : OrganicCost(x, y);

    /// Least-cost path from (sx, sy) to (gx, gy) over the lane costs, then laid with Road. Stays inside the town box unless
    /// leaveBox. Returns false when there is no path. Existing roads cost 1, so later lanes join the earlier ones.
    /// Lanes move in eight directions (stage 8b, O.1b): an orthogonal step costs 10 x the tile cost, a diagonal one 14 x.
    /// A diagonal step lays its cheaper corner too, so the road stays 4-connected. A move that changes direction costs
    /// LaneTurnPenalty more, which makes lanes bend smoothly rather than zigzag. The turn penalty is approximate: each tile
    /// remembers the direction of the move that gave it its best cost, and the next move is charged against that one (an
    /// exact (tile, direction) search had 9 times the states and made generation about 5 times slower).
    bool OrganicLane(int sx, int sy, int gx, int gy, bool leaveBox)
    {
        if (gx < 1 || gy < 1 || gx > Width - 2 || gy > Height - 2) return false;
        if (!leaveBox && !InTown(gx, gy)) return false;
        int n = Width * Height, start = sy * Width + sx, goal = gy * Width + gx;
        var dist = new int[n];
        var prev = new int[n];
        var arrived = new int[n];           // the direction of the move that reached each tile at its best cost
        Array.Fill(dist, int.MaxValue);
        Array.Fill(prev, -1);
        var queue = new PriorityQueue<int, int>();
        dist[start] = 0;
        arrived[start] = LaneNoDirection;
        queue.Enqueue(start, 0);
        while (queue.TryDequeue(out int cur, out int d))
        {
            if (cur == goal) break;
            if (d > dist[cur]) continue;
            int px = cur % Width, py = cur / Width, from = arrived[cur];
            for (int k = 0; k < 8; k++)
            {
                int nx = px + LaneDx[k], ny = py + LaneDy[k];
                if (nx < 1 || ny < 1 || nx > Width - 2 || ny > Height - 2) continue;
                if (!leaveBox && !InTown(nx, ny)) continue;
                int c = OrganicCost(nx, ny);
                if (c == 0) continue;
                bool diagonal = (k & 1) == 1;
                if (diagonal && DiagonalCorner(px, py, nx, ny, leaveBox) < 0) continue;
                int step = diagonal ? 14 * c : 10 * c;
                if (from != LaneNoDirection && from != k) step += LaneTurnPenalty;
                int id = ny * Width + nx, nd = d + step;
                if (nd < dist[id])
                {
                    dist[id] = nd;
                    prev[id] = cur;
                    arrived[id] = k;
                    queue.Enqueue(id, nd);
                }
            }
        }
        if (dist[goal] == int.MaxValue) return false;

        // the tiles to lay: the path, and for each diagonal step its corner (chosen before anything is laid)
        var path = new List<int>();
        for (int t = goal; t >= 0; t = prev[t]) path.Add(t);
        path.Reverse();
        var toLay = new List<int>(path);
        for (int i = 1; i < path.Count; i++)
        {
            int ax = path[i - 1] % Width, ay = path[i - 1] / Width, bx = path[i] % Width, by = path[i] / Width;
            if (ax != bx && ay != by)
            {
                int corner = DiagonalCorner(ax, ay, bx, by, leaveBox);
                toLay.Add(corner);
            }
        }
        foreach (int t in toLay) Road(t % Width, t / Width);
        return true;
    }

    /// Branch lanes: from a random road tile within 35 tiles of the centre (outside the plaza) to a random grass tile 10 to 22
    /// tiles away and farther from the centre. Tries are capped, so a bad draw just makes fewer branches.
    void OrganicBranches(Random rng, int count)
    {
        var starts = new List<(int X, int Y)>();
        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
                if (_t[y * Width + x] == Tile.Road && !InPlaza(x, y) && DistFromCentre(x, y) <= 35) starts.Add((x, y));
        if (starts.Count == 0) return;
        int made = 0;
        for (int attempt = 0; attempt < 200 && made < count; attempt++)
        {
            var (sx, sy) = starts[rng.Next(starts.Count)];
            double ds = DistFromCentre(sx, sy);
            int tx = -1, ty = -1;
            for (int k = 0; k < 60; k++)
            {
                int ex = rng.Next(-22, 23), ey = rng.Next(-22, 23);
                double r = Math.Sqrt(ex * ex + ey * ey);
                if (r < 10 || r > 22) continue;
                int x = sx + ex, y = sy + ey;
                if (x < 1 || y < 1 || x > Width - 2 || y > Height - 2) continue;
                if (_t[y * Width + x] != Tile.Grass || !InTown(x, y) || DistFromCentre(x, y) <= ds) continue;
                tx = x; ty = y;
                break;
            }
            if (tx < 0) continue;
            if (OrganicLane(sx, sy, tx, ty, false)) made++;
        }
    }
}
