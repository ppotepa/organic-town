using System.Numerics;
using HumanLikeWorld.Sim;
using Raylib_cs;

namespace HumanLikeWorld.Render;

/// <summary>The world map: bushes, humanlikes, and the selected humanlike's memory overlays.</summary>
public sealed class MapView
{
    public readonly int X, Y, W, H;
    readonly float _cell;
    readonly Vector2[] _pos;              // humanlike pixel positions of this frame (also used for picking)
    readonly int _species;

    public MapView(Config cfg, int x, int y, int w, int h)
    {
        X = x; Y = y; W = w; H = h;
        _cell = Math.Min((float)w / cfg.Width, (float)h / cfg.Height);
        _pos = new Vector2[cfg.HumanLikeCount];
        _species = cfg.Species;
    }

    Vector2 Center(double gx, double gy) => new(X + (float)(gx + 0.5) * _cell, Y + (float)(gy + 0.5) * _cell);

    static float Radius(HumanLike a) => 3f + (float)(Math.Log2(a.Brain.Capacity) - 2) * 0.45f;

    public bool Contains(Vector2 p) => p.X >= X && p.Y >= Y && p.X < X + W && p.Y < Y + H;

    /// <summary>Index of the humanlike nearest to the mouse within a few pixels, or -1.</summary>
    public int Pick(Vector2 mouse)
    {
        int best = -1; float bd = 12 * 12;
        for (int i = 0; i < _pos.Length; i++)
        {
            float d = Vector2.DistanceSquared(_pos[i], mouse);
            if (d < bd) { bd = d; best = i; }
        }
        return best;
    }

    public Vector2 PosOf(int i) => _pos[i];

    public void Draw(Simulation sim, int selected, RecallSnapshot recall, double alpha, double wall)
    {
        var cfg = sim.Cfg;
        Raylib.DrawRectangle(X, Y, (int)(cfg.Width * _cell), (int)(cfg.Height * _cell), Palette.MapBack);

        // Bushes: full square when ripe, small and dark while regrowing.
        int tick = sim.Tick;
        foreach (var b in sim.Bushes)
        {
            var c = Palette.SpeciesColor(b.Species);
            var p = Center(b.X, b.Y);
            if (b.IsRipe(tick)) Raylib.DrawRectangle((int)(p.X - 3), (int)(p.Y - 3), 7, 7, c);
            else Raylib.DrawRectangle((int)(p.X - 2), (int)(p.Y - 2), 5, 5, Palette.Mix(c, Palette.MapBack, 0.7));
        }

        // HumanLike positions (interpolated between the last two ticks).
        for (int i = 0; i < sim.HumanLikes.Count; i++)
        {
            var a = sim.HumanLikes[i];
            _pos[i] = Center(a.PrevX + (a.X - a.PrevX) * alpha, a.PrevY + (a.Y - a.PrevY) * alpha);
        }

        if (selected >= 0) DrawSelectedUnder(sim, sim.HumanLikes[selected], recall, wall);

        // HumanLikes: radius and color encode brain size; the thin bar under each one is its energy.
        for (int i = 0; i < sim.HumanLikes.Count; i++)
        {
            var a = sim.HumanLikes[i];
            float r = Radius(a);
            var col = Palette.Ramp((Math.Log2(a.Brain.Capacity) - 2) / 10.0);
            var p = _pos[i];
            Raylib.DrawCircleV(p, r + 1, new Color(0, 0, 0, 200));
            Raylib.DrawCircleV(p, r, col);
            double e = a.Energy / cfg.MaxEnergy;
            Raylib.DrawRectangle((int)(p.X - r), (int)(p.Y + r + 2), (int)(2 * r * Math.Clamp(e, 0, 1)) + 1, 2,
                e > 0.4 ? Palette.Good : Palette.Bad);
        }

        if (selected >= 0)
        {
            var p = _pos[selected];
            Raylib.DrawCircleLinesV(p, Radius(sim.HumanLikes[selected]) + 4, Color.White);
        }
    }

    void DrawSelectedUnder(Simulation sim, HumanLike a, RecallSnapshot recall, double wall)
    {
        var cfg = sim.Cfg;
        var me = _pos[a.Id];
        int now = sim.Tick;

        // Place memories: filled = last seen ripe, hollow = remembered as eaten; alpha = strength.
        var br = a.Brain;
        for (int i = 0; i < br.Count; i++)
        {
            ref var t = ref br.Slots[i];
            if (t.Kind != TraceKind.Place) continue;
            double s = br.EffectiveStrength(i, now);
            var c = Palette.WithAlpha(Palette.SpeciesColor(t.Species), 0.12 + 0.88 * Math.Min(1, s / 2.5));
            var p = Center(t.X, t.Y);
            if (t.Value > 0.5f) { Raylib.DrawCircleV(p, 5, c); Raylib.DrawCircleLinesV(p, 7, Palette.WithAlpha(Color.White, 0.5)); }
            else Raylib.DrawCircleLinesV(p, 5, c);
        }

        // Vision square.
        int v = cfg.Vision;
        Raylib.DrawRectangleLinesEx(new Rectangle(X + (a.X - v) * _cell, Y + (a.Y - v) * _cell, (2 * v + 1) * _cell, (2 * v + 1) * _cell),
            1.5f, new Color(255, 255, 255, 110));

        // Last place recall as molecules: one line per bound slot, width/brightness by molecule count.
        if (recall.Valid)
        {
            double age = wall - recall.WallTime, fade = 1 - age / 1.5;
            if (fade > 0)
            {
                int maxCount = 1;
                for (int k = 0; k < recall.Count; k++) maxCount = Math.Max(maxCount, recall.Bound[k]);
                for (int k = 0; k < recall.Count; k++)
                {
                    float f = (float)recall.Bound[k] / maxCount;
                    var q = Center(recall.X[k], recall.Y[k]);
                    bool chosen = k == recall.ChosenIndex;
                    var c = chosen ? Palette.Gold : new Color(120, 200, 255, 255);
                    Raylib.DrawLineEx(me, q, 1f + 4f * f + (chosen ? 1.5f : 0), Palette.WithAlpha(c, fade * (0.25 + 0.75 * f)));
                    Raylib.DrawCircleV(q, 2 + 3 * f, Palette.WithAlpha(c, fade));
                    if (chosen) Raylib.DrawCircleLinesV(q, 10, Palette.WithAlpha(Palette.Gold, fade));
                }
            }
        }

        // Current target: solid thin line when seen, dashed with a diamond when it came from memory.
        if (a.TargetX >= 0)
        {
            var q = Center(a.TargetX, a.TargetY);
            if (a.TargetFromMemory)
            {
                Ui.Dashed(me, q, 2f, Palette.Gold);
                Raylib.DrawPoly(q, 4, 8, 0, Palette.Gold);
            }
            else Raylib.DrawLineEx(me, q, 1.5f, Palette.Good);
        }
    }

    /// <summary>Compact legend of true species values (ground truth the humanlikes do not see).</summary>
    public void DrawLegend(Simulation sim, int x, int y)
    {
        for (int s = 0; s < _species; s++)
        {
            int px = x + s * 44;
            Raylib.DrawRectangle(px, y + 2, 10, 10, Palette.SpeciesColor(s));
            bool good = sim.SpeciesValue[s] > 0;
            Ui.Text(good ? "+" : "-", px + 14, y, 14, good ? Palette.Good : Palette.Bad);
        }
    }
}
