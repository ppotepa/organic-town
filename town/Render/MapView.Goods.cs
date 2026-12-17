using System.Numerics;
using Raylib_cs;
using Town.Sim;

namespace Town.Render;

// Packet 15.6: goods in the window (only with Cfg.Goods): granary silo, orchard fruit, carried sacks, building goods tooltip.
public sealed partial class MapView
{
    static readonly string[] GoodNames = Array.ConvertAll(Enum.GetNames<Good>(), n => n.ToLowerInvariant());   // all goods of the stage 15-18 enum

    public static Color GoodColor(Good g) => g switch
    {
        Good.Grain => new Color(235, 190, 50, 255),
        Good.Vegetables => new Color(70, 170, 70, 255),
        Good.Fruit => new Color(215, 50, 50, 255),
        Good.Berries => new Color(40, 50, 140, 255),
        Good.Mushrooms => new Color(215, 195, 150, 255),
        Good.Herbs => new Color(150, 220, 130, 255),
        Good.Meat => new Color(130, 30, 35, 255),
        Good.Bread => new Color(245, 230, 190, 255),
        Good.Wood => new Color(130, 85, 45, 255),
        _ => new Color(140, 145, 150, 255),
    };

    public static string GoodName(Good g) => GoodNames[(int)g];

    // Granary: a round silo against the left wall of the roofed area.
    void DrawSilo(Rectangle r)
    {
        float rad = Math.Max(3f, Math.Min(r.Height * 0.4f, r.Width * 0.25f));
        var c = new Vector2(r.X + rad + 1, r.Y + r.Height / 2);
        Ui.Circle(c, rad + 1, new Color(30, 24, 20, 255));
        Ui.Circle(c, rad, new Color(200, 190, 165, 255));
        Ui.Circle(c, rad * 0.55f, new Color(150, 140, 120, 255));
    }

    // Orchard: red dots on each tree row in summer and autumn (the trees themselves are baked tiles and stay green).
    void DrawOrchardFruit(TownSim sim, Building b)
    {
        if (sim.Season is not (Season.Summer or Season.Autumn)) return;
        float p = Cam.Scale;
        if (p < 4) return;
        var fruit = new Color(215, 45, 45, 255);
        float d = Math.Max(1.5f, p * 0.14f);
        for (int yy = b.Y + 2; yy <= b.Y + b.H - 3; yy += 2)
            for (int xx = b.X + 2; xx <= b.X + b.W - 3; xx++)
            {
                if (xx == b.DoorX || yy == b.DoorY) continue;
                var a = S(xx, yy);
                Raylib.DrawRectangle((int)(a.X + p * 0.25f), (int)(a.Y + p * 0.3f), (int)d, (int)d, fruit);
                Raylib.DrawRectangle((int)(a.X + p * 0.65f), (int)(a.Y + p * 0.45f), (int)d, (int)d, fruit);
                Raylib.DrawRectangle((int)(a.X + p * 0.4f), (int)(a.Y + p * 0.7f), (int)d, (int)d, fruit);
            }
    }

    // A small sack above the head of a carrier, coloured by the good.
    void DrawSack(Npc n, Vector2 p, float r)
    {
        float k = Math.Max(1f, r / 4f);
        var c = new Vector2(p.X, p.Y - r * 2.7f - 3 * k);
        Raylib.DrawEllipse((int)c.X, (int)c.Y, 3.4f * k, 3f * k, Color.Black);
        Raylib.DrawEllipse((int)c.X, (int)c.Y, 2.7f * k, 2.4f * k, GoodColor(n.CarryGood));
        Raylib.DrawLineEx(new Vector2(c.X - 1.5f * k, c.Y - 2.6f * k), new Vector2(c.X + 1.5f * k, c.Y - 2.6f * k), 1.5f, new Color(60, 45, 30, 255));
    }

    // Tooltip over a building with goods (zoom >= 1): "grain 34 / 3000" per good above zero.
    void DrawGoodsTooltip(TownSim sim)
    {
        if (!Ui.Hover(new Rectangle(X, Y, W, H))) return;
        for (int i = 0; i < sim.Map.Buildings.Count; i++)
        {
            var b = sim.Map.Buildings[i];
            if (!b.Placed || b.Kind is BuildingKind.Cemetery or BuildingKind.Church or BuildingKind.Plot or BuildingKind.Lot) continue;
            if (!Ui.Hover(BuildingRect(b))) continue;
            var lines = new List<string>();
            if (sim.Inv is not null)
            for (int g = 0; g < TownSim.GoodCount; g++)
            {
                double v = sim.InvAt(i, (Good)g);
                if (v > 0.05) lines.Add($"{GoodNames[g]} {v:0} / {sim.InvCap(i, (Good)g):0}");
            }
            CraftsView.TooltipLines(sim, i, lines);   // packet 18.8: craft, inputs and outputs, horses
            MarketView.TooltipLines(sim, i, lines);   // packet 16.7: till, price, wage, openings
            if (lines.Count == 0) return;
            lines.Insert(0, sim.BName(i));
            int fs = 11, w = 0;
            foreach (var s in lines) w = Math.Max(w, Raylib.MeasureText(s, fs));
            int tx = (int)Ui.Mouse.X + 14, ty = (int)Ui.Mouse.Y + 14, th = lines.Count * (fs + 2) + 6;
            if (tx + w + 10 > X + W) tx = (int)Ui.Mouse.X - w - 24;
            Raylib.DrawRectangle(tx, ty, w + 10, th, new Color(20, 20, 28, 230));
            Raylib.DrawRectangleLines(tx, ty, w + 10, th, new Color(200, 180, 110, 255));
            for (int j = 0; j < lines.Count; j++)
                Ui.Text(lines[j], tx + 5, ty + 4 + j * (fs + 2), fs, j == 0 ? Palette.Gold : Color.White);
            return;
        }
    }
}
