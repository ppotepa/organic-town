using System.Numerics;
using Raylib_cs;
using Town.Sim;

namespace Town.Render;

/// <summary>Wildlife layer of the map: animals, their brain map, calls and hunt lines.</summary>
public sealed partial class MapView
{
    public bool ShowBrain;
    public int SelAnimal = -1, HoverAnimal = -1;
    public double SpeedMinPerSec = 15;
    Vector2[] _apos = Array.Empty<Vector2>();
    Rectangle[] _ahit = Array.Empty<Rectangle>();
    float[] _face = Array.Empty<float>();
    readonly Dictionary<long, string> _callText = new();

    void EnsureAnimalArrays(int n)
    {
        if (_apos.Length >= n) return;
        int old = _face.Length;
        Array.Resize(ref _apos, n + 16); Array.Resize(ref _ahit, n + 16); Array.Resize(ref _face, n + 16);
        for (int i = old; i < _face.Length; i++) _face[i] = 1;
    }

    /// <summary>The living animal under the mouse, or -1.</summary>
    public int AnimalAt(TownSim sim, Vector2 mouse)
    {
        if (OverMinimap(mouse)) return -1;
        int best = -1; float bd = float.MaxValue;
        for (int i = 0; i < sim.Animals.Count && i < _ahit.Length; i++)
        {
            if (sim.Animals[i].Dead || !Raylib.CheckCollisionPointRec(mouse, _ahit[i])) continue;
            float d = Vector2.DistanceSquared(_apos[i], mouse);
            if (d < bd) { bd = d; best = i; }
        }
        return best;
    }

    public (double X, double Y) AnimalWorldPos(int a) => Cam.ToWorld(_apos[a]);

    float AnimalSize => Cam.Zoom >= 2 ? 3.5f + (float)Cam.Zoom * 1.6f : 3.4f;

    void DrawAnimals(TownSim sim, double alpha)
    {
        EnsureAnimalArrays(sim.Animals.Count);
        float a = (float)alpha, s = AnimalSize;
        bool detail = Cam.Zoom >= 2;
        for (int i = 0; i < sim.Animals.Count; i++)
        {
            var an = sim.Animals[i];
            if (an.Dead) continue;
            var p = S(an.PrevX + (an.X - an.PrevX) * a + 0.5, an.PrevY + (an.Y - an.PrevY) * a + 0.5);
            _apos[i] = p;
            _ahit[i] = new Rectangle(p.X - s * 1.4f, p.Y - s * 1.2f, s * 2.8f, s * 2.4f);
            if (an.X != an.PrevX) _face[i] = an.X > an.PrevX ? 1 : -1;
            if (p.X < X - 30 || p.Y < Y - 30 || p.X > X + W + 30 || p.Y > Y + H + 30) continue;
            float f = _face[i];
            var col = Palette.OfSpecies(an.Species);
            if (detail) DrawBeast(an.Species, p, s, f, col); else DrawMini(an.Species, p, s, col);
            if (an.State == AnimalState.Fleeing)   // motion lines behind
                for (int k = -1; k <= 1; k++)
                    Raylib.DrawLineEx(new Vector2(p.X - f * s * 1.3f, p.Y + k * s * 0.5f), new Vector2(p.X - f * s * 2.4f, p.Y + k * s * 0.5f), 1.5f, new Color(255, 255, 255, 200));
            if (an.State is AnimalState.Chasing or AnimalState.Attacking)
            {
                Raylib.DrawCircleLines((int)p.X, (int)p.Y, s * 1.5f, new Color(240, 50, 40, 255));
                Raylib.DrawCircleLines((int)p.X, (int)p.Y, s * 1.5f + 1, new Color(240, 50, 40, 255));
                Vector2? target = an.State == AnimalState.Attacking
                    ? (an.Target >= 0 && an.Target < _pos.Length ? _pos[an.Target] : null)
                    : (an.Target >= 0 && an.Target < sim.Animals.Count && !sim.Animals[an.Target].Dead ? _apos[an.Target] : null);
                if (target is Vector2 t) Raylib.DrawLineEx(p, t, 1.5f, new Color(240, 50, 40, 200));
            }
            if (an.State == AnimalState.Resting && detail) Ui.Text("z", (int)(p.X + s), (int)(p.Y - s * 1.8f), 10, new Color(170, 190, 255, 255));
            if (Cam.Zoom >= 3) Label(an.Name, p.X, p.Y + s * 1.1f, i == SelAnimal);
            if (i == SelAnimal)
            {
                Raylib.DrawCircleLines((int)p.X, (int)p.Y, s * 1.9f, Color.White);
                Raylib.DrawCircleLines((int)p.X, (int)p.Y, s * 1.9f + 1, Color.Black);
            }
        }
    }

    // Small glyphs for the overview: circle (deer), square (boar), triangle (wolf).
    static void DrawMini(Species sp, Vector2 p, float s, Color col)
    {
        switch (sp)
        {
            case Species.Deer:
                Ui.Circle(p, s + 1, Color.Black); Ui.Circle(p, s, col); break;
            case Species.Boar:
                Raylib.DrawRectangle((int)(p.X - s - 1), (int)(p.Y - s - 1), (int)(2 * s + 2), (int)(2 * s + 2), Color.Black);
                Raylib.DrawRectangle((int)(p.X - s), (int)(p.Y - s), (int)(2 * s), (int)(2 * s), col); break;
            default:
                Raylib.DrawTriangle(new Vector2(p.X, p.Y - s - 2), new Vector2(p.X - s - 2, p.Y + s), new Vector2(p.X + s + 2, p.Y + s), Color.Black);
                Raylib.DrawTriangle(new Vector2(p.X, p.Y - s), new Vector2(p.X - s, p.Y + s - 1), new Vector2(p.X + s, p.Y + s - 1), col); break;
        }
    }

    // Detailed side views: body, head facing f (+1 right, -1 left), legs and species features.
    static void DrawBeast(Species sp, Vector2 p, float s, float f, Color col)
    {
        var dark = Palette.Mix(col, Color.Black, 0.55);
        float rx = sp == Species.Boar ? s * 1.25f : s * 1.1f, ry = sp == Species.Boar ? s * 0.75f : s * 0.6f;
        float lw = Math.Max(1.5f, s * 0.2f);
        // legs
        for (int k = -1; k <= 1; k += 2)
            Raylib.DrawLineEx(new Vector2(p.X + k * rx * 0.55f, p.Y + ry * 0.6f), new Vector2(p.X + k * rx * 0.55f, p.Y + ry + s * 0.7f), lw, dark);
        Raylib.DrawEllipse((int)p.X, (int)p.Y, rx + 1, ry + 1, Color.Black);
        Raylib.DrawEllipse((int)p.X, (int)p.Y, rx, ry, col);
        var head = new Vector2(p.X + f * rx * 0.95f, p.Y - ry * (sp == Species.Deer ? 1.0f : 0.25f));
        float hr = s * (sp == Species.Boar ? 0.5f : 0.4f);
        if (sp == Species.Deer) Raylib.DrawLineEx(new Vector2(p.X + f * rx * 0.6f, p.Y - ry * 0.3f), head, lw * 1.6f, col); // neck
        Ui.Circle(head, hr + 1, Color.Black);
        Ui.Circle(head, hr, col);
        Ui.Circle(new Vector2(head.X + f * hr * 0.35f, head.Y - hr * 0.2f), Math.Max(1, hr * 0.2f), Color.Black); // eye
        switch (sp)
        {
            case Species.Deer: // antlers and a white tail
                Raylib.DrawLineEx(new Vector2(head.X, head.Y - hr), new Vector2(head.X - f * hr * 0.3f, head.Y - hr * 2.4f), lw * 0.8f, new Color(120, 90, 60, 255));
                Raylib.DrawLineEx(new Vector2(head.X - f * hr * 0.3f, head.Y - hr * 1.7f), new Vector2(head.X + f * hr * 0.6f, head.Y - hr * 2.2f), lw * 0.8f, new Color(120, 90, 60, 255));
                Ui.Circle(new Vector2(p.X - f * rx, p.Y - ry * 0.3f), Math.Max(1.5f, s * 0.22f), Color.White);
                break;
            case Species.Boar: // tusk, snout, bristles
                Ui.Circle(new Vector2(head.X + f * hr * 0.9f, head.Y + hr * 0.3f), hr * 0.45f, new Color(150, 120, 110, 255));
                Raylib.DrawLineEx(new Vector2(head.X + f * hr * 0.6f, head.Y + hr * 0.5f), new Vector2(head.X + f * hr * 1.1f, head.Y - hr * 0.2f), 1.5f, Color.White);
                Raylib.DrawLineEx(new Vector2(p.X - rx * 0.7f, p.Y - ry), new Vector2(p.X + rx * 0.7f, p.Y - ry), lw, dark);
                break;
            default: // ears and a tail
                Raylib.DrawTriangle(new Vector2(head.X - hr * 0.8f, head.Y - hr * 0.6f), new Vector2(head.X - hr * 0.2f, head.Y - hr * 1.9f), new Vector2(head.X + hr * 0.3f, head.Y - hr * 0.8f), col);
                Raylib.DrawLineEx(new Vector2(p.X - f * rx, p.Y - ry * 0.2f), new Vector2(p.X - f * rx * 1.8f, p.Y + ry * 0.6f), lw * 1.4f, dark);
                break;
        }
    }

    // The selected animal's brain: danger cells red, food cells green, alpha by value, 8x8 tiles each.
    void DrawBrain(TownSim sim)
    {
        if (SelAnimal < 0 || SelAnimal >= sim.Animals.Count) return;
        var br = sim.Animals[SelAnimal].Brain;
        int cs = AnimalBrain.Cell;
        float size = cs * Cam.Scale;
        for (int cy = 0; cy < br.CH; cy++)
            for (int cx = 0; cx < br.CW; cx++)
            {
                var o = S(cx * cs, cy * cs);
                if (o.X > X + W || o.Y > Y + H || o.X + size < X || o.Y + size < Y) continue;
                int i = cy * br.CW + cx;
                var r = new Rectangle(o.X, o.Y, size, size);
                float f = Math.Min(1, br.Food[i]), d = Math.Min(1, br.Danger[i]);
                if (f > 0.02f) Raylib.DrawRectangleRec(r, new Color(60, 230, 90, (int)(f * 120)));
                if (d > 0.02f) Raylib.DrawRectangleRec(r, new Color(240, 40, 40, (int)(d * 150)));
                Raylib.DrawRectangleLinesEx(r, 1, new Color(255, 255, 255, 22));
            }
    }

    // Calls: a ring growing to the call's range. It lasts about half a real second at the current speed.
    void DrawCalls(TownSim sim)
    {
        double life = Math.Clamp(SpeedMinPerSec * 0.6, 3, 60);
        int bubbles = 0;
        foreach (var c in sim.Calls)
        {
            double age = sim.Tick - c.Tick;
            if (age > life) continue;
            double p = age / life;
            var col = Palette.OfCall(c.Kind);
            double fade = c.Kind == CallKind.Position ? 0.35 : 1;
            var pos = S(c.X + 0.5, c.Y + 0.5);
            float rad = (float)(c.Range * Cam.Scale * Math.Sqrt(p));
            if (pos.X + rad < X || pos.X - rad > X + W || pos.Y + rad < Y || pos.Y - rad > Y + H) continue;
            Ui.Circle(pos, rad, Palette.WithAlpha(col, 0.07 * (1 - p) * fade));
            Raylib.DrawCircleLines((int)pos.X, (int)pos.Y, rad, Palette.WithAlpha(col, (1 - p) * fade));
            Raylib.DrawCircleLines((int)pos.X, (int)pos.Y, rad - 1, Palette.WithAlpha(col, (1 - p) * fade));
            if (Cam.Zoom >= 2 && c.Kind != CallKind.Position && p < 0.8 && bubbles < 6 && c.From >= 0 && c.From < _pos.Length)
            {
                bubbles++;
                var q = _pos[c.From];
                DrawBubble(q.X, q.Y - NpcRadius * 3.6f - 40, CallText(sim, c));
            }
        }
        if (_callText.Count > 400) _callText.Clear();
    }

    // The shout, cut out of the caller's Called event ("shouted: ..."); cached per call.
    string CallText(TownSim sim, Call c)
    {
        long key = (long)c.Tick * 1024 + c.From;
        if (_callText.TryGetValue(key, out var t)) return t;
        t = c.Kind.ToString().ToLowerInvariant() + "!";
        var n = sim.People[c.From];
        for (int k = 0; k < n.LogCount; k++)
        {
            var e = n.RecentEvent(k);
            if (e.Kind != EventKind.Called || e.Tick != c.Tick) continue;
            int i = e.Text.IndexOf(": ", StringComparison.Ordinal);
            t = i >= 0 ? e.Text.Substring(i + 2) : e.Text;
            if (t.Length > 34) t = t.Substring(0, 33) + "...";
            break;
        }
        _callText[key] = t;
        return t;
    }

    // Hunters: a thin line to the target and a spear in the hand.
    void DrawHunts(TownSim sim)
    {
        foreach (var n in sim.People)
        {
            if (n.HuntTarget < 0 || n.HuntTarget >= sim.Animals.Count || sim.Animals[n.HuntTarget].Dead) continue;
            var p = _pos[n.Id]; var t = _apos[n.HuntTarget];
            Raylib.DrawLineEx(p, t, 1, new Color(235, 70, 60, 150));
            float r = NpcRadius;
            Raylib.DrawLineEx(new Vector2(p.X + r, p.Y + r * 0.5f), new Vector2(p.X + r * 2.4f, p.Y - r * 1.8f), 1.5f, new Color(200, 160, 100, 255));
            Ui.Circle(new Vector2(p.X + r * 2.4f, p.Y - r * 1.8f), 2, new Color(235, 60, 50, 255));
        }
    }

    public void DrawAnimalHighlight(int animal, double wall)
    {
        if (animal < 0 || animal >= _apos.Length) return;
        float pulse = 0.6f + 0.4f * (float)Math.Sin(wall * 8);
        var col = new Color(255, 255, 255, (int)(255 * pulse));
        Raylib.BeginScissorMode(X, Y, W, H);
        Raylib.DrawCircleLines((int)_apos[animal].X, (int)_apos[animal].Y, AnimalSize * 2.2f, col);
        Raylib.DrawCircleLines((int)_apos[animal].X, (int)_apos[animal].Y, AnimalSize * 2.2f + 1, col);
        Raylib.EndScissorMode();
    }
}
