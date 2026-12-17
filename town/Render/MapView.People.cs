using System.Numerics;
using Raylib_cs;
using Town.Sim;

namespace Town.Render;

// Packet 13.12: job clothing, carried things (loaf, spear, badge), a clearer route and the job name on hover.
public sealed partial class MapView
{
    // One distinct clothing colour per job (None: no clothing, the plain activity body).
    static Color JobColor(Job j) => j switch
    {
        Job.Baker => new Color(245, 230, 190, 255),     // cream
        Job.Farmer => new Color(70, 170, 70, 255),      // green
        Job.Smith => new Color(70, 70, 78, 255),        // dark grey
        Job.Vendor => new Color(30, 170, 170, 255),     // teal
        Job.Barkeep => new Color(150, 70, 190, 255),    // purple
        Job.Guard => new Color(50, 100, 220, 255),      // blue
        Job.Priest => new Color(15, 15, 18, 255),       // black
        Job.Doctor => new Color(245, 245, 245, 255),    // white
        Job.Builder => new Color(235, 140, 40, 255),    // orange
        Job.Woodcutter => new Color(130, 85, 45, 255),  // brown
        Job.Quarrier => new Color(150, 160, 170, 255),  // stone grey-blue
        Job.Teacher => new Color(200, 70, 130, 255),    // magenta
        Job.Banker => new Color(200, 170, 60, 255),     // mustard
        Job.Gatherer => new Color(128, 128, 40, 255),   // olive
        Job.Orchardist => new Color(215, 90, 100, 255), // pinkish red
        _ => default,
    };

    // Viewer-only purchase tracking: the tick at which each NPC's Purchases counter last grew.
    int[] _lastBuyCount = Array.Empty<int>();
    long[] _lastBuyTick = Array.Empty<long>();
    const long LoafMinutes = 60;

    void TrackPurchases(TownSim sim)
    {
        var ppl = sim.People;
        if (_lastBuyCount.Length != ppl.Count)
        {
            _lastBuyCount = new int[ppl.Count];
            _lastBuyTick = new long[ppl.Count];
            for (int i = 0; i < ppl.Count; i++) { _lastBuyCount[i] = (int)ppl[i].Stats.Purchases; _lastBuyTick[i] = long.MinValue / 2; }
        }
        for (int i = 0; i < ppl.Count; i++)
        {
            int c = (int)ppl[i].Stats.Purchases;
            if (c > _lastBuyCount[i]) _lastBuyTick[i] = sim.Tick;
            _lastBuyCount[i] = c;
        }
    }

    bool CarriesLoaf(TownSim sim, Npc n)
        => n.Id < _lastBuyTick.Length && sim.Tick - _lastBuyTick[n.Id] <= LoafMinutes && n.Activity != Activity.Eating;

    // Job clothing over the activity body: a coloured torso patch (lower body) plus job extras. The activity colour stays
    // in the outline ring and the body upper part.
    void JobClothes(Npc n, Vector2 p, float r)
    {
        var jc = JobColor(n.Job);
        if (jc.A == 0) return;
        var c = new Vector2(p.X, p.Y + r * 0.2f);
        Ui.Circle(c, r * 0.82f + 1, Color.Black);
        Ui.Circle(c, r * 0.82f, jc);
        var head = new Vector2(p.X, p.Y - r * 1.15f);
        switch (n.Job)
        {
            case Job.Baker: // white cap
                Raylib.DrawRectangle((int)(head.X - r * 0.55f), (int)(head.Y - r * 0.9f), (int)Math.Max(3, r * 1.1f), (int)Math.Max(2, r * 0.5f), Color.White);
                break;
            case Job.Doctor: // red cross mark
                {
                    float t = Math.Max(1.5f, r * 0.22f), l = r * 0.4f;
                    Raylib.DrawLineEx(new Vector2(c.X - l, c.Y), new Vector2(c.X + l, c.Y), t, new Color(220, 30, 30, 255));
                    Raylib.DrawLineEx(new Vector2(c.X, c.Y - l), new Vector2(c.X, c.Y + l), t, new Color(220, 30, 30, 255));
                }
                break;
            case Job.Priest: // thin white collar
                Raylib.DrawRectangle((int)(head.X - 1), (int)(head.Y + r * 0.55f), 2, 2, Color.White);
                break;
        }
    }

    // Things carried at zoom >= 2: a loaf after a purchase, a spear on a hunt, a badge on guard patrol.
    void CarriedItems(TownSim sim, Npc n, Vector2 p, float r)
    {
        float k = Math.Max(1f, r / 4f);
        if (sim.Cfg.Goods && n.CarryAmount > 0) DrawSack(n, p, r);
        if (CarriesLoaf(sim, n))
        {
            var lp = new Vector2(p.X + r + 2, p.Y + r * 0.4f);
            Raylib.DrawEllipse((int)lp.X, (int)lp.Y, 3.2f * k, 2.1f * k, new Color(222, 170, 90, 255));
            Raylib.DrawEllipseLines((int)lp.X, (int)lp.Y, 3.2f * k, 2.1f * k, new Color(110, 70, 25, 255));
        }
        if (n.Activity == Activity.Hunting)
        {
            var a = new Vector2(p.X - r - 2, p.Y + r * 1.2f);
            var b = new Vector2(p.X - r + 1, p.Y - r * 2.2f);
            Raylib.DrawLineEx(a, b, 2f, new Color(190, 150, 100, 255));
            Ui.Circle(b, 1.8f * k, new Color(225, 225, 235, 255));
        }
        if (n.Job == Job.Guard && n.PatrolPaid >= 0)
        {
            var bp = new Vector2(p.X - r * 0.35f, p.Y + r * 0.25f);
            float s = Math.Max(2.2f, r * 0.45f);
            Ui.Circle(bp, s + 1, Color.Black);
            Ui.Circle(bp, s, new Color(250, 215, 70, 255));
        }
    }

    // Job name next to the name label, only for the hovered figure (the caller checks that a label is drawn).
    void HoverJob(Npc n, Vector2 p, float r, bool hurt)
    {
        if (n.Job == Job.None || !Raylib.CheckCollisionPointRec(Ui.Mouse, _hit[n.Id])) return;
        string s = n.Job.ToString().ToLowerInvariant();
        int x = (int)(p.X + Raylib.MeasureText(n.Name, 10) / 2f + 5), y = (int)(p.Y + r + (hurt ? 8 : 3));
        int w = Raylib.MeasureText(s, 10);
        Raylib.DrawRectangle(x - 2, y - 1, w + 4, 12, new Color(0, 0, 0, 200));
        var jc = JobColor(n.Job);
        Ui.Text(s, x, y, 10, jc.R + jc.G + jc.B < 150 ? Color.White : jc);
    }

    // Route with a dark outline, thicker line, direction arrows every few tiles and a ring at the goal door.
    void DrawRouteClear(TownSim sim, Npc sel)
    {
        if (sel.GoalBuilding < 0) return;
        int x = sel.X, y = sel.Y;
        float thick = 3 + (float)Cam.Zoom * 0.5f;
        var col = new Color(255, 245, 120, 235);
        var edge = new Color(20, 15, 5, 230);
        var pts = new List<Vector2> { S(x + 0.5, y + 0.5) };
        for (int i = 0; i < 400; i++)
        {
            var (nx, ny) = sim.Paths.NextStep(sel.GoalBuilding, x, y);
            if (nx == x && ny == y) break;
            x = nx; y = ny;
            pts.Add(S(x + 0.5, y + 0.5));
        }
        for (int i = 1; i < pts.Count; i++) Raylib.DrawLineEx(pts[i - 1], pts[i], thick + 2.5f, edge);
        for (int i = 1; i < pts.Count; i++) Raylib.DrawLineEx(pts[i - 1], pts[i], thick, col);
        float asz = Math.Max(4f, thick * 1.6f);
        for (int i = 4; i < pts.Count; i += 4)
        {
            var d = pts[i] - pts[i - 1];
            if (d.LengthSquared() < 1e-4f) continue;
            d = Vector2.Normalize(d);
            var nrm = new Vector2(-d.Y, d.X);
            var tip = pts[i] + d * asz * 0.6f;
            var l = pts[i] - d * asz * 0.5f + nrm * asz * 0.6f;
            var rr = pts[i] - d * asz * 0.5f - nrm * asz * 0.6f;
            Raylib.DrawTriangle(tip, rr, l, edge);
            var tip2 = pts[i] + d * asz * 0.35f;
            var l2 = pts[i] - d * asz * 0.35f + nrm * asz * 0.4f;
            var r2 = pts[i] - d * asz * 0.35f - nrm * asz * 0.4f;
            Raylib.DrawTriangle(tip2, r2, l2, col);
        }
        var b = sim.Map.Buildings[sel.GoalBuilding];
        var dp = S(b.DoorX + 0.5, b.DoorY + 0.5);
        float rad = Math.Max(5f, (float)Cam.Scale * 0.7f);
        Raylib.DrawCircleLines((int)dp.X, (int)dp.Y, rad + 1.5f, Color.Black);
        Raylib.DrawCircleLines((int)dp.X, (int)dp.Y, rad, new Color(255, 245, 120, 255));
        Raylib.DrawCircleLines((int)dp.X, (int)dp.Y, rad - 1, new Color(255, 245, 120, 255));
    }
}
