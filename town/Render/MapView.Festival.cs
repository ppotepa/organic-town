using System.Numerics;
using Raylib_cs;
using Town.Sim;

namespace Town.Render;

// Packet 19.3: a festival at the market of each district: garlands round the square, stalls in the colours of the shops,
// a halo under everybody who came, notes above those who stand and dance, and the festival's name above the venue.
// Shown from 11:00 (setting up) to 23:00. No allocations per frame.
public sealed partial class MapView
{
    static readonly Color[] Bunting = { new(230, 70, 70, 255), new(250, 205, 60, 255), new(80, 170, 230, 255), new(90, 200, 120, 255), new(240, 240, 240, 255) };

    // (fraction of the width, stalls' widths, fraction of the height, stalls' heights) from the top left corner of the garland
    static readonly (float, float, float, float)[] StallAt = { (0.15f, 0, 0, -1.4f), (0.6f, 0, 0, -1.4f), (0.15f, 0, 1, 0.4f), (0.6f, 0, 1, 0.4f), (0, -1.2f, 0.4f, 0), (1, 0.2f, 0.4f, 0) };
    static readonly Color[] StallColor =
    {
        Palette.RoofOf(BuildingKind.Bakery), Palette.RoofOf(BuildingKind.Farm), Palette.RoofOf(BuildingKind.Tavern),
        Palette.RoofOf(BuildingKind.Workshop), Palette.RoofOf(BuildingKind.Orchard), Palette.RoofOf(BuildingKind.Market),
    };

    static bool FestivalVisible(TownSim sim)
    {
        if (!sim.Cfg.Festivals || sim.FestivalToday == FestivalKind.None) return false;
        int h = TownClock.Hour(sim.Tick);
        return h >= 11 && h < 23;
    }

    /// <summary>Under the people: stalls and garlands round every venue.</summary>
    void DrawFestivalBack(TownSim sim)
    {
        if (!FestivalVisible(sim)) return;
        float p = Cam.Scale;
        foreach (int id in sim.FestivalVenues)
        {
            var b = sim.Map.Buildings[id];
            var tl = S(b.X - 1, b.Y - 1);
            float rw = (b.W + 2) * p, rh = (b.H + 2) * p;
            // stalls: two above, two below, one on each side, their awnings in the colours of the shops
            float sw = Math.Max(5f, p * 1.8f), sh = Math.Max(4f, p * 1.0f);
            for (int i = 0; i < StallAt.Length; i++)
            {
                var (ax, bx, ay, by) = StallAt[i];
                float sx = tl.X + ax * rw + bx * sw, sy = tl.Y + ay * rh + by * sh;
                Raylib.DrawRectangle((int)sx, (int)(sy + sh * 0.35f), (int)sw, (int)(sh * 0.65f), new Color(110, 78, 50, 255));
                int stripes = 4; float stw = sw / stripes;
                for (int k = 0; k < stripes; k++)
                    Raylib.DrawRectangle((int)(sx + k * stw), (int)sy, (int)Math.Ceiling(stw), (int)(sh * 0.4f), (k & 1) == 0 ? StallColor[i] : Color.White);
            }
            // garlands: a string with small flags along the top and bottom edge (sagging between the posts)
            int n = Math.Max(4, (int)(rw / Math.Max(6f, p * 0.9f)));
            for (int side = 0; side < 2; side++)
            {
                float y0 = tl.Y + side * rh;
                var prev = new Vector2(tl.X, y0);
                for (int i = 1; i <= n; i++)
                {
                    float fx = (float)i / n, sag = MathF.Abs(MathF.Sin(fx * MathF.PI * (n / 2f))) * Math.Max(2f, p * 0.35f);
                    var cur = new Vector2(tl.X + fx * rw, y0 + sag);
                    Raylib.DrawLineEx(prev, cur, 1f, new Color(60, 50, 40, 220));
                    Raylib.DrawRectangle((int)cur.X - 1, (int)cur.Y, (int)Math.Max(3f, p * 0.35f), (int)Math.Max(3f, p * 0.45f), Bunting[(i + side) % Bunting.Length]);
                    prev = cur;
                }
            }
        }
    }

    /// <summary>Over the people: a halo for each guest, notes over those who dance, the name above the venue.</summary>
    void DrawFestivalFront(TownSim sim)
    {
        if (!FestivalVisible(sim)) return;
        float p = Cam.Scale, t = (float)Raylib.GetTime();
        float r = NpcRadius;
        var people = sim.People;
        for (int i = 0; i < people.Count; i++)
        {
            var n = people[i];
            if (!n.Alive || n.Inside >= 0 || n.Goal != Goal.Festival) continue;
            var s = S(n.X + 0.5, n.Y + 0.5);
            if (s.X < X - 20 || s.Y < Y - 20 || s.X > X + W + 20 || s.Y > Y + H + 20) continue;
            Raylib.DrawCircle((int)s.X, (int)s.Y, r + 3, new Color(255, 214, 120, 60));
            if (n.X == n.PrevX && n.Y == n.PrevY && Cam.Zoom >= 1.5 && ((i + (int)(t * 2)) & 3) == 0)
            {
                // a note: head and stem, bobbing
                float bob = MathF.Sin(t * 4 + i) * 2, nx = s.X + 5, ny = s.Y - r * 3.5f - 4 + bob;
                Raylib.DrawCircle((int)nx, (int)ny + 4, 2.2f, new Color(250, 240, 120, 255));
                Raylib.DrawLineEx(new Vector2(nx + 2, ny + 4), new Vector2(nx + 2, ny - 4), 1.5f, new Color(250, 240, 120, 255));
                Raylib.DrawLineEx(new Vector2(nx + 2, ny - 4), new Vector2(nx + 5, ny - 2), 1.5f, new Color(250, 240, 120, 255));
            }
        }
        string name = sim.FestivalName;
        int w = Raylib.MeasureText(name, 13);
        foreach (int id in sim.FestivalVenues)
        {
            var b = sim.Map.Buildings[id];
            var c = S(b.X + b.W / 2.0, b.Y - 2.2);
            if (c.X < X - 100 || c.Y < Y - 30 || c.X > X + W + 100 || c.Y > Y + H + 30) continue;
            Raylib.DrawRectangle((int)c.X - w / 2 - 4, (int)c.Y - 9, w + 8, 18, new Color(40, 20, 20, 200));
            Ui.Text(name, (int)c.X - w / 2, (int)c.Y - 7, 13, Palette.Gold);
        }
    }
}
