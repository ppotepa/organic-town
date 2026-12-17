using System;
using System.Collections.Generic;

namespace Town.Sim;

public sealed class Paths
{
    const ushort NoSteps = ushort.MaxValue;
    static readonly int[] Dx = { 0, 1, 0, -1 };
    static readonly int[] Dy = { -1, 0, 1, 0 };

    readonly int _w, _h;
    readonly int[] _mc;            // move cost per tile (int.MaxValue = blocked)
    readonly int[][] _cost;
    readonly ushort[][] _steps;
    readonly int[] _door;

    public Paths(Map map)
    {
        _w = map.Width;
        _h = map.Height;
        int n = _w * _h;
        _mc = new int[n];
        for (int y = 0; y < _h; y++)
            for (int x = 0; x < _w; x++)
                _mc[y * _w + x] = map.MoveCost(x, y);

        int count = map.Buildings.Count;
        _cost = new int[count][];
        _steps = new ushort[count][];
        _door = new int[count];

        for (int b = 0; b < count; b++) _door[b] = map.Buildings[b].Placed ? map.Buildings[b].DoorY * _w + map.Buildings[b].DoorX : -1;
        // Reserved lots (stage 8b) have no door yet: they share one "unreachable from everywhere" field.
        int[]? noCost = null; ushort[]? noSteps = null;
        for (int b = 0; b < count; b++)
        {
            if (_door[b] >= 0) continue;
            if (noCost == null) { noCost = new int[n]; Array.Fill(noCost, int.MaxValue); noSteps = new ushort[n]; Array.Fill(noSteps, NoSteps); }
            _cost[b] = noCost; _steps[b] = noSteps!;
        }
        // One search per building, independent of the others: they run in parallel (each writes only its own arrays,
        // so the result is the same as in sequence). At map scale 2 the daily rebuild took ~70 ms in one thread.
        System.Threading.Tasks.Parallel.For(0, count,
            () => (Buckets: new[] { new List<int>(), new List<int>(), new List<int>(), new List<int>() }, Order: new List<int>(n)),
            (b, _, local) => { if (_door[b] >= 0) Search(b, n, local.Buckets, local.Order); return local; },
            _ => { });
    }

    void Search(int b, int n, List<int>[] buckets, List<int> order)
    {
        {
            int door = _door[b];
            var dist = new int[n];
            Array.Fill(dist, int.MaxValue);
            var steps = new ushort[n];
            Array.Fill(steps, NoSteps);
            order.Clear();

            dist[door] = 0;
            buckets[0].Add(door);
            int pending = 1, d = 0;
            while (pending > 0)
            {
                var bk = buckets[d & 3];
                while (bk.Count > 0)
                {
                    int u = bk[bk.Count - 1];
                    bk.RemoveAt(bk.Count - 1);
                    pending--;
                    if (dist[u] != d) continue;
                    order.Add(u);
                    int ux = u % _w, uy = u / _w;
                    int nd = d + _mc[u];
                    for (int k = 0; k < 4; k++)
                    {
                        int vx = ux + Dx[k], vy = uy + Dy[k];
                        if ((uint)vx >= (uint)_w || (uint)vy >= (uint)_h) continue;
                        int v = vy * _w + vx;
                        if (_mc[v] == int.MaxValue || nd >= dist[v]) continue;
                        dist[v] = nd;
                        buckets[nd & 3].Add(v);
                        pending++;
                    }
                }
                d++;
            }

            // steps follow the same tie-break as NextStep; order is by non-decreasing cost
            foreach (int u in order)
            {
                if (u == door) { steps[u] = 0; continue; }
                int nx = Next(dist, u);
                steps[u] = (ushort)(steps[nx] + 1);
            }
            _cost[b] = dist;
            _steps[b] = steps;
        }
    }

    int Next(int[] dist, int u)
    {
        int ux = u % _w, uy = u / _w;
        for (int k = 0; k < 4; k++)
        {
            int vx = ux + Dx[k], vy = uy + Dy[k];
            if ((uint)vx >= (uint)_w || (uint)vy >= (uint)_h) continue;
            int v = vy * _w + vx;
            if (dist[v] == int.MaxValue || _mc[v] == int.MaxValue) continue;
            if (dist[v] + _mc[v] == dist[u]) return v;
        }
        return u;
    }

    bool Valid(int b, int x, int y) =>
        (uint)b < (uint)_cost.Length && (uint)x < (uint)_w && (uint)y < (uint)_h;

    public int Cost(int buildingId, int x, int y) =>
        Valid(buildingId, x, y) ? _cost[buildingId][y * _w + x] : int.MaxValue;

    public int Steps(int buildingId, int x, int y)
    {
        if (!Valid(buildingId, x, y)) return int.MaxValue;
        ushort s = _steps[buildingId][y * _w + x];
        return s == NoSteps ? int.MaxValue : s;
    }

    public (int X, int Y) NextStep(int buildingId, int x, int y)
    {
        if (!Valid(buildingId, x, y)) return (x, y);
        var dist = _cost[buildingId];
        int u = y * _w + x;
        if (dist[u] == int.MaxValue || dist[u] == 0) return (x, y);
        int v = Next(dist, u);
        return (v % _w, v / _w);
    }
}
