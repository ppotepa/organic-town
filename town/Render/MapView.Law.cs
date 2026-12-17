using System.Numerics;
using Raylib_cs;
using Town.Sim;

namespace Town.Render;

// Packet 14.3: the law and the sick on the map, visible at zoom 1 (small dots grow to a minimum size, with a dark outline).
// At most 30 marks of each kind are drawn on screen, the newest on top. Render only: nothing here touches the simulation.
public sealed partial class MapView
{
    const int LawMarks = 30;
    const int ArrestFlashTicks = 120;
    long _seenArrests = -1;
    int _flashTick = -100000;                 // the sim tick of the last arrest seen by the window

    bool OnScreen(Vector2 p, float m) => p.X >= X - m && p.X <= X + W + m && p.Y >= Y - m && p.Y <= Y + H + m;

    void DrawLawMarks(TownSim sim)
    {
        int window = TownClock.TicksPerDay;
        float r = Math.Clamp(Cam.Scale * 0.45f, 5, 9);

        // The sick: a greenish ring around each (the first 30 on screen).
        if (sim.Cfg.Contagion)
        {
            int drawn = 0;
            foreach (var n in sim.People)
            {
                if (drawn >= LawMarks) break;
                if (!n.Alive || n.HState != HealthState.Sick) continue;
                var p = S(n.X + 0.5, n.Y + 0.5);
                if (!OnScreen(p, r)) continue;
                Raylib.DrawRing(p, r - 1.5f, r + 0.5f, 0, 360, 24, new Color(110, 220, 90, 235));
                drawn++;
            }
        }

        // Incidents of the last 24 hours: the newest 30 on screen, oldest drawn first so the newest end on top.
        var marks = new List<(Vector2 P, Incident I)>(LawMarks);
        for (int i = sim.Incidents.Count - 1; i >= 0 && marks.Count < LawMarks; i--)
        {
            var inc = sim.Incidents[i];
            if (sim.Tick - inc.Tick > window) break;
            var p = S(inc.X + 0.5, inc.Y + 0.5);
            if (OnScreen(p, r + 2)) marks.Add((p, inc));
        }
        for (int k = marks.Count - 1; k >= 0; k--)
        {
            var (p, inc) = marks[k];
            double fade = 1 - (double)(sim.Tick - inc.Tick) / window;
            var col = inc.Kind == IncidentKind.Fight ? new Color(255, 150, 40, 255) : new Color(235, 60, 60, 255);
            Ui.Circle(p, r + 1.5f, Palette.WithAlpha(Color.Black, 0.7 * fade + 0.2));
            Ui.Circle(p, r, Palette.WithAlpha(col, 0.35 + 0.65 * fade));
            Raylib.DrawText("!", (int)p.X - 2, (int)p.Y - 5, 10, Color.White);
        }

        // Fires: a pulsing orange ring around each burning house, so that it shows even when the house is a few pixels wide.
        if (sim.Cfg.Fires)
        {
            int drawn = 0;
            foreach (var (house, level) in sim.ActiveFires())
            {
                if (drawn >= LawMarks) break;
                var b = sim.Map.Buildings[house];
                if (!b.Placed) continue;
                var p = S(b.X + b.W / 2.0, b.Y + b.H / 2.0);
                if (!OnScreen(p, 14)) continue;
                float pulse = 0.5f + 0.5f * MathF.Sin(sim.Tick * 0.6f);
                float rr = 8 + 4 * (float)level + 3 * pulse;
                Raylib.DrawRing(p, rr - 2, rr, 0, 360, 24, new Color(255, 110, 30, 230));
                drawn++;
            }
        }

        // Arrests: a flash and a pair of handcuff rings at the guardhouse after each arrest.
        if (sim.Cfg.Police || sim.Cfg.Court)
        {
            if (_seenArrests >= 0 && sim.Arrests > _seenArrests) _flashTick = sim.Tick;
            _seenArrests = sim.Arrests;
            int age = sim.Tick - _flashTick;
            if (age >= 0 && age < ArrestFlashTicks)
            {
                foreach (var g in sim.Map.OfKind(BuildingKind.Guardhouse))
                {
                    if (!g.Placed) continue;
                    var p = S(g.X + g.W / 2.0, g.Y + g.H / 2.0);
                    if (!OnScreen(p, 20)) continue;
                    float t = age / (float)ArrestFlashTicks;
                    var col = Palette.WithAlpha(new Color(120, 190, 255, 255), 1 - t);
                    Raylib.DrawRing(p, 8 + 14 * t, 10 + 14 * t, 0, 360, 28, col);
                    Raylib.DrawRing(new Vector2(p.X - 4, p.Y), 3, 5, 0, 360, 16, Palette.WithAlpha(Color.White, 1 - 0.5 * t));
                    Raylib.DrawRing(new Vector2(p.X + 4, p.Y), 3, 5, 0, 360, 16, Palette.WithAlpha(Color.White, 1 - 0.5 * t));
                    Raylib.DrawLineEx(new Vector2(p.X - 2, p.Y), new Vector2(p.X + 2, p.Y), 1.5f, Palette.WithAlpha(Color.White, 1 - 0.5 * t));
                }
            }
        }
    }
}
