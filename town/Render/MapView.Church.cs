using System.Numerics;
using Raylib_cs;
using Town.Sim;

namespace Town.Render;

/// Stage 13.2: the church (Cfg.Church): stone roof with a ridge, a bell tower with a big cross, mass glow, bell, labels, tooltip.
public sealed partial class MapView
{
    const int ChurchMassStart = 10 * 60, ChurchMassEnd = 11 * 60;   // mirrors the constants in Sim/Church.cs (private there)

    void DrawChurch(TownSim sim)
    {
        float p = Cam.Scale;
        int tod = sim.Tick % TownClock.TicksPerDay;
        bool sunday = TownClock.Weekday(sim.Tick) == 6;
        bool mass = sunday && tod >= ChurchMassStart && tod < ChurchMassEnd;
        bool before = sunday && tod < ChurchMassStart;
        foreach (var b in sim.Map.Buildings)
        {
            if (!b.Placed || b.Kind != BuildingKind.Church) continue;
            var o = BuildingRect(b);
            var a = S(b.X + 1, b.Y + 1);
            var r = new Rectangle(a.X, a.Y, Math.Max(1, b.W - 2) * p, Math.Max(1, b.H - 2) * p);

            // Soft golden glow during mass: a few growing, fainter frames around the building.
            if (mass)
                for (int i = 4; i >= 1; i--)
                    Raylib.DrawRectangleRec(new Rectangle(o.X - i * p * 0.5f, o.Y - i * p * 0.5f, o.Width + i * p, o.Height + i * p), new Color(255, 205, 90, 22));

            // Roof: pale stone with a darker ridge along the long axis.
            var stone = new Color(222, 218, 205, 255);
            Raylib.DrawRectangleRec(r, stone);
            bool horiz = r.Width >= r.Height;
            // The tower sits at the end of the long axis that is nearest the door.
            bool far = horiz ? b.DoorX - b.X >= b.W / 2.0 : b.DoorY - b.Y >= b.H / 2.0;
            float side = Math.Max(2f, Math.Min(Math.Min(r.Width, r.Height), (horiz ? r.Width : r.Height) * 0.4f));
            Rectangle t = horiz
                ? new Rectangle(far ? r.X + r.Width - side : r.X, r.Y + (r.Height - side) / 2, side, side)
                : new Rectangle(r.X + (r.Width - side) / 2, far ? r.Y + r.Height - side : r.Y, side, side);
            if (horiz) Raylib.DrawLineEx(new Vector2(r.X, r.Y + r.Height / 2), new Vector2(r.X + r.Width, r.Y + r.Height / 2), Math.Max(2f, p * 0.25f), new Color(120, 114, 100, 255));
            else Raylib.DrawLineEx(new Vector2(r.X + r.Width / 2, r.Y), new Vector2(r.X + r.Width / 2, r.Y + r.Height), Math.Max(2f, p * 0.25f), new Color(120, 114, 100, 255));
            Raylib.DrawRectangleRec(t, new Color(110, 104, 96, 255));
            Raylib.DrawRectangleLinesEx(t, 1, new Color(50, 46, 44, 255));
            Raylib.DrawRectangleLinesEx(r, 1, new Color(70, 66, 60, 255));
            Raylib.DrawRectangleLinesEx(o, 1, new Color(40, 38, 36, 255));

            // The cross on the tower: at least 9 px tall at zoom 1, larger when zoomed.
            float arm = Math.Max(5f, p * 0.7f);
            var tc = new Vector2(t.X + t.Width / 2, t.Y + t.Height / 2);
            if (Cam.Zoom >= 2) Cross(new Vector2(tc.X + p * 0.25f, tc.Y + p * 0.25f), arm, new Color(0, 0, 0, 120));   // shadow
            Cross(new Vector2(tc.X + 1, tc.Y + 1), arm, Color.Black);
            Cross(tc, arm, new Color(255, 250, 235, 255));

            if (Cam.Zoom >= 2)
            {
                // Facade (the end of the nave away from the tower): rose window; the door arch at the real door.
                var fc = horiz
                    ? new Vector2(far ? r.X + p : r.X + r.Width - p, r.Y + r.Height / 2)
                    : new Vector2(r.X + r.Width / 2, far ? r.Y + p : r.Y + r.Height - p);
                float rr = Math.Max(3f, p * 0.45f);
                Ui.Circle(fc, rr, new Color(60, 80, 150, 255));
                Raylib.DrawCircleLines((int)fc.X, (int)fc.Y, rr, new Color(30, 30, 40, 255));
                Raylib.DrawLineEx(new Vector2(fc.X - rr, fc.Y), new Vector2(fc.X + rr, fc.Y), 1, new Color(230, 200, 90, 255));
                Raylib.DrawLineEx(new Vector2(fc.X, fc.Y - rr), new Vector2(fc.X, fc.Y + rr), 1, new Color(230, 200, 90, 255));
                var d = S(b.DoorX, b.DoorY);
                float dw = p * 0.7f, dh = p * 0.9f;
                var dc = new Vector2(d.X + p / 2, d.Y + p / 2);
                Raylib.DrawRectangleRec(new Rectangle(dc.X - dw / 2, dc.Y - dh / 2 + dw / 2, dw, dh - dw / 2), new Color(60, 40, 25, 255));
                Raylib.DrawCircleSector(new Vector2(dc.X, dc.Y - dh / 2 + dw / 2), dw / 2, 180, 360, 8, new Color(60, 40, 25, 255));
            }

            // Bell next to the tower, swinging during mass (angle from the sim tick, so it is deterministic).
            if (mass)
            {
                var pivot = new Vector2(t.X + t.Width + arm * 0.9f, t.Y - arm * 0.3f);
                if (horiz && far) pivot.X = t.X - arm * 0.9f;
                else if (!horiz) pivot = new Vector2(t.X + t.Width + arm * 0.9f, t.Y + t.Height / 2);
                float ang = (sim.Tick / 3 % 2 == 0 ? 25f : -25f) * MathF.PI / 180f;
                float len = Math.Max(4f, p * 0.7f);
                var tip = new Vector2(pivot.X + MathF.Sin(ang) * len, pivot.Y + MathF.Cos(ang) * len);
                Raylib.DrawLineEx(pivot, tip, 1.5f, new Color(60, 50, 40, 255));
                Ui.Circle(tip, Math.Max(2.5f, p * 0.3f), new Color(240, 190, 60, 255));
                Raylib.DrawCircleLines((int)tip.X, (int)tip.Y, Math.Max(2.5f, p * 0.3f), Color.Black);
            }

            // Labels above the church.
            string? text = mass ? $"mass: {sim.Occupants(b.Id).Count} people"
                         : before ? $"mass at {Ui.Clock(ChurchMassStart)}" : null;
            if (text != null)
            {
                int fs = 11, w = Raylib.MeasureText(text, fs);
                int lx = (int)(o.X + o.Width / 2 - w / 2f), ly = (int)(o.Y - fs - 16 - arm) - LabelSize() - 4;
                Raylib.DrawRectangle(lx - 3, ly - 1, w + 6, fs + 3, new Color(0, 0, 0, 150));
                Ui.Text(text, lx, ly, fs, mass ? new Color(255, 215, 110, 255) : new Color(235, 235, 245, 255));
            }

            // Tooltip with the mouse over the church (zoom >= 2): the priest and the last mass.
            if (Cam.Zoom >= 2 && Ui.Hover(o))
            {
                var lines = new List<string> { b.Name };
                lines.Add(sim.Priest >= 0 ? $"priest: {sim.People[sim.Priest].Name}" : "no priest");
                if (sim.MassAttendance.Count > 0) lines.Add($"last mass: {sim.MassAttendance[^1]} people");
                int fs = 11, w = 0;
                foreach (var s in lines) w = Math.Max(w, Raylib.MeasureText(s, fs));
                int tx = (int)Ui.Mouse.X + 14, ty = (int)Ui.Mouse.Y + 14, th = lines.Count * (fs + 2) + 6;
                Raylib.DrawRectangle(tx, ty, w + 10, th, new Color(20, 20, 28, 230));
                Raylib.DrawRectangleLines(tx, ty, w + 10, th, new Color(200, 180, 110, 255));
                for (int i = 0; i < lines.Count; i++) Ui.Text(lines[i], tx + 5, ty + 4 + i * (fs + 2), fs, Color.White);
            }
        }
    }
}
