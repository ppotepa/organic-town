using System.Numerics;
using Raylib_cs;
using Town.Sim;

namespace Town.Render;

/// Stage 13.1: the cemetery (Cfg.Graves): grass, low wall with a gate, path, headstones, mounds, funerals.
public sealed partial class MapView
{
    static readonly Color CemGrass = new(74, 128, 62, 255), CemGrassDark = new(60, 108, 52, 90);
    static readonly Color CemWall = new(190, 190, 184, 255), CemPath = new(200, 184, 140, 255);
    static readonly Color CemStone = new(150, 152, 158, 255), CemStoneEdge = new(70, 72, 80, 255);
    static readonly Color CemMound = new(112, 78, 48, 255), CemTree = new(34, 84, 46, 255), CemTrunk = new(80, 56, 36, 255);

    // Painted over the building every frame; graves sit in rows inside the walls, off the gate path. Past the last place they wrap.
    void DrawCemetery(TownSim sim)
    {
        Building? cem = null;
        foreach (var b in sim.Map.Buildings) if (b.Placed && b.Kind == BuildingKind.Cemetery) { cem = b; break; }
        if (cem is null) return;
        float s = Cam.Scale;
        var r = BuildingRect(cem);
        if (r.X > X + W || r.Y > Y + H || r.X + r.Width < X || r.Y + r.Height < Y) return;

        // Grass, then a faint checker so the plot reads as a lawn.
        Raylib.DrawRectangleRec(r, CemGrass);
        for (int ty = 1; ty < cem.H - 1; ty++)
            for (int tx = 1; tx < cem.W - 1; tx++)
                if (((tx + ty) & 1) == 0) Raylib.DrawRectangleV(S(cem.X + tx, cem.Y + ty), new Vector2(s, s), CemGrassDark);

        // Low wall, 1 tile wide, with a gap at the door tile.
        for (int tx = 0; tx < cem.W; tx++)
            for (int ty = 0; ty < cem.H; ty++)
            {
                if (tx > 0 && tx < cem.W - 1 && ty > 0 && ty < cem.H - 1) continue;
                int wx = cem.X + tx, wy = cem.Y + ty;
                var p = S(wx, wy);
                if (wx == cem.DoorX && wy == cem.DoorY) { Raylib.DrawRectangleV(p, new Vector2(s, s), CemPath); continue; }
                Raylib.DrawRectangleV(p, new Vector2(s, s), CemWall);
                if (s >= 8) Raylib.DrawRectangleLinesEx(new Rectangle(p.X, p.Y, s, s), 1, CemStoneEdge with { A = 110 });
            }

        // Path from the gate inward, along the door's column or row.
        bool vertical = cem.DoorY == cem.Y || cem.DoorY == cem.Y + cem.H - 1;
        if (vertical)
        {
            int dy = cem.DoorY == cem.Y ? 1 : -1;
            for (int ty = cem.DoorY + dy; ty > cem.Y && ty < cem.Y + cem.H - 1; ty += dy)
                Raylib.DrawRectangleV(S(cem.DoorX, ty), new Vector2(s, s), CemPath);
        }
        else
        {
            int dx = cem.DoorX == cem.X ? 1 : -1;
            for (int tx = cem.DoorX + dx; tx > cem.X && tx < cem.X + cem.W - 1; tx += dx)
                Raylib.DrawRectangleV(S(tx, cem.DoorY), new Vector2(s, s), CemPath);
        }

        // Places: every inner tile except the path, laid out in rows.
        var places = new List<(int X, int Y)>();
        for (int ty = cem.Y + 1; ty < cem.Y + cem.H - 1; ty++)
            for (int tx = cem.X + 1; tx < cem.X + cem.W - 1; tx++)
            {
                if (vertical ? tx == cem.DoorX : ty == cem.DoorY) continue;
                places.Add((tx, ty));
            }
        int n = places.Count;
        var list = sim.GraveList;
        int tick = sim.Tick, day = TownClock.TicksPerDay;

        // Empty places: a slightly darker patch, so the capacity shows.
        int used = Math.Min(list.Count, n);
        for (int i = used; i < n; i++)
        {
            var p = S(places[i].X + 0.2, places[i].Y + 0.2);
            Raylib.DrawRectangleV(p, new Vector2(s * 0.6f, s * 0.6f), new Color(48, 92, 44, 130));
        }

        // Headstones; a fresh grave (under 2 days) has a brown mound in front of its stone.
        int hover = -1;
        var mouse = Ui.Mouse;
        for (int k = 0; k < list.Count && n > 0; k++)
        {
            var (gx, gy) = places[k % n];
            var rec = list[k];
            var o = S(gx, gy);
            if (tick - rec.DiedTick < 2 * day)
                Raylib.DrawEllipse((int)(o.X + s * 0.5f), (int)(o.Y + s * 0.78f), s * 0.34f, s * 0.2f, CemMound);
            var stone = new Rectangle(o.X + s * 0.22f, o.Y + s * 0.1f, s * 0.56f, s * 0.6f);
            Raylib.DrawRectangleRounded(stone, 0.5f, 4, CemStone);
            Raylib.DrawRectangleRoundedLinesEx(stone, 0.5f, 4, s >= 14 ? 1.5f : 1f, CemStoneEdge);
            if (Cam.Zoom >= 2)
            {
                float cx = stone.X + stone.Width / 2, cy = stone.Y + stone.Height * 0.5f, a = s * 0.16f;
                Raylib.DrawLineEx(new Vector2(cx - a, cy - s * 0.04f), new Vector2(cx + a, cy - s * 0.04f), 1.5f, CemStoneEdge);
                Raylib.DrawLineEx(new Vector2(cx, cy - a * 1.4f), new Vector2(cx, cy + a * 1.2f), 1.5f, CemStoneEdge);
                if (Raylib.CheckCollisionPointRec(mouse, new Rectangle(o.X, o.Y, s, s))) hover = k;
            }
        }

        // Trees (yews) at the inner corners.
        float tr = Math.Max(2f, s * 0.38f);
        foreach (var (tx, ty) in new[] { (cem.X + 1, cem.Y + 1), (cem.X + cem.W - 2, cem.Y + 1), (cem.X + 1, cem.Y + cem.H - 2), (cem.X + cem.W - 2, cem.Y + cem.H - 2) })
        {
            if (vertical ? tx == cem.DoorX : ty == cem.DoorY) continue;
            var c = S(tx + 0.5, ty + 0.5);
            Ui.Circle(new Vector2(c.X, c.Y + tr * 0.2f), tr * 0.2f, CemTrunk);
            Ui.Circle(new Vector2(c.X, c.Y - tr * 0.1f), tr, CemTree);
        }

        // Funerals: the hour is start..start+60 (start = death tick + 1 day + 14:00); the label shows from 12:00.
        GraveRecord? fun = null; bool on = false;
        foreach (var g in list)
        {
            int start = g.DiedTick + day + 14 * 60;
            if (tick >= start && tick < start + 60) { fun = g; on = true; }
            else if (!on && tick >= start - 120 && tick < start) fun = g;
        }
        if (fun is not null)
        {
            if (on) Raylib.DrawRectangleLinesEx(BuildingRect(cem, s * 0.4f), Math.Max(2f, s * 0.2f), new Color(255, 230, 140, 190));
            int size = (int)Math.Clamp(9 + Cam.Zoom * 1.5, 10, 18);
            string txt = on ? $"funeral of {fun.Name}" : $"funeral of {fun.Name}, 14:00";
            int tw = Raylib.MeasureText(txt, size);
            int lx = (int)(r.X + r.Width / 2 - tw / 2), ly = (int)(r.Y - size - 6) - LabelSize() - 4;
            Raylib.DrawRectangle(lx - 3, ly - 1, tw + 6, size + 3, new Color(20, 20, 28, 200));
            Ui.Text(txt, lx, ly, size, new Color(255, 230, 140, 255));
        }

        // Tooltip on a hovered headstone (zoom 2 and up).
        if (hover >= 0)
        {
            var g = list[hover];
            string[] lines = { g.Name, $"died day {g.DiedTick / day + 1}", string.IsNullOrEmpty(g.Cause) ? "" : g.Cause };
            int w = 0, cnt = 0;
            foreach (var l in lines) if (l.Length > 0) { w = Math.Max(w, Raylib.MeasureText(l, 12)); cnt++; }
            int tx0 = (int)mouse.X + 14, ty0 = (int)mouse.Y + 14;
            Raylib.DrawRectangle(tx0, ty0, w + 10, cnt * 15 + 6, new Color(20, 20, 28, 235));
            int yy = ty0 + 3;
            foreach (var l in lines) if (l.Length > 0) { Ui.Text(l, tx0 + 5, yy, 12, Palette.Text); yy += 15; }
        }
    }
}
