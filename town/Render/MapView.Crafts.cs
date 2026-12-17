using System.Numerics;
using Raylib_cs;
using Town.Sim;

namespace Town.Render;

// Packet 18.8 (+ carts of 17.6): workshop signs by craft, pale clothes, the guard's spear, the carter's cart.
public sealed partial class MapView
{
    static readonly Color Ink = new(30, 24, 20, 255), Iron = new(40, 42, 50, 255);

    /// True when the building has a craft sign (the switches decide); the sign is then drawn instead of DrawSign.
    static bool HasCraftSign(TownSim sim, Building b)
    {
        var cfg = sim.Cfg;
        if (b.Kind == BuildingKind.Workshop) return cfg.Crafts && sim.CraftAt(b.Id) != Craft.None;
        if (b.Kind == BuildingKind.Brewery) return cfg.Crafts;
        if (b.Kind == BuildingKind.Mine) return cfg.Mining;
        return false;
    }

    // Small sign from primitives, centred at c with side s.
    static void DrawCraftSign(TownSim sim, Building b, Vector2 c, float s)
    {
        float h = s / 2;
        if (b.Kind == BuildingKind.Brewery)
        {
            var wood = new Color(150, 100, 55, 255);
            Raylib.DrawRectangleRec(new Rectangle(c.X - h * 0.6f, c.Y - h * 0.7f, h * 1.2f, h * 1.4f), wood);
            Raylib.DrawRectangleLinesEx(new Rectangle(c.X - h * 0.6f, c.Y - h * 0.7f, h * 1.2f, h * 1.4f), 1, Ink);
            Raylib.DrawLineEx(new Vector2(c.X - h * 0.6f, c.Y - h * 0.25f), new Vector2(c.X + h * 0.6f, c.Y - h * 0.25f), 1.5f, Iron);
            Raylib.DrawLineEx(new Vector2(c.X - h * 0.6f, c.Y + h * 0.3f), new Vector2(c.X + h * 0.6f, c.Y + h * 0.3f), 1.5f, Iron);
            return;
        }
        if (b.Kind == BuildingKind.Mine)
        {
            var steel = new Color(190, 195, 205, 255);
            Raylib.DrawLineEx(new Vector2(c.X - h * 0.1f, c.Y - h * 0.6f), new Vector2(c.X + h * 0.5f, c.Y + h * 0.8f), 2f, new Color(130, 85, 45, 255));
            Raylib.DrawLineEx(new Vector2(c.X - h * 0.9f, c.Y - h * 0.2f), new Vector2(c.X, c.Y - h * 0.7f), 2.5f, steel);
            Raylib.DrawLineEx(new Vector2(c.X, c.Y - h * 0.7f), new Vector2(c.X + h * 0.9f, c.Y - h * 0.2f), 2.5f, steel);
            return;
        }
        switch (sim.CraftAt(b.Id))
        {
            case Craft.Smithy:   // anvil
                Raylib.DrawRectangleRec(new Rectangle(c.X - h * 0.8f, c.Y - h * 0.5f, h * 1.6f, h * 0.45f), Iron);
                Raylib.DrawTriangle(new Vector2(c.X + h * 0.8f, c.Y - h * 0.5f), new Vector2(c.X + h * 0.8f, c.Y - h * 0.05f), new Vector2(c.X + h * 1.2f, c.Y - h * 0.5f), Iron);
                Raylib.DrawRectangleRec(new Rectangle(c.X - h * 0.35f, c.Y - h * 0.05f, h * 0.7f, h * 0.55f), Iron);
                Raylib.DrawRectangleRec(new Rectangle(c.X - h * 0.7f, c.Y + h * 0.5f, h * 1.4f, h * 0.3f), Iron);
                break;
            case Craft.Weaver:   // loom: frame with warp threads
            {
                var wood = new Color(150, 100, 55, 255);
                Raylib.DrawRectangleLinesEx(new Rectangle(c.X - h * 0.8f, c.Y - h * 0.7f, h * 1.6f, h * 1.4f), 2, wood);
                for (int i = -2; i <= 2; i++)
                    Raylib.DrawLineEx(new Vector2(c.X + i * h * 0.3f, c.Y - h * 0.65f), new Vector2(c.X + i * h * 0.3f, c.Y + h * 0.65f), 1, new Color(235, 225, 200, 255));
                Raylib.DrawLineEx(new Vector2(c.X - h * 0.75f, c.Y + h * 0.1f), new Vector2(c.X + h * 0.75f, c.Y + h * 0.1f), 2, new Color(200, 70, 70, 255));
                break;
            }
            case Craft.Tailor:   // scissors: two blades and two rings
            {
                var steel = new Color(200, 205, 215, 255);
                Raylib.DrawLineEx(new Vector2(c.X - h * 0.4f, c.Y + h * 0.3f), new Vector2(c.X + h * 0.7f, c.Y - h * 0.8f), 2, steel);
                Raylib.DrawLineEx(new Vector2(c.X + h * 0.4f, c.Y + h * 0.3f), new Vector2(c.X - h * 0.7f, c.Y - h * 0.8f), 2, steel);
                Raylib.DrawCircleLines((int)(c.X - h * 0.5f), (int)(c.Y + h * 0.5f), h * 0.3f, Ink);
                Raylib.DrawCircleLines((int)(c.X + h * 0.5f), (int)(c.Y + h * 0.5f), h * 0.3f, Ink);
                break;
            }
            case Craft.Tannery:   // hide stretched on a frame
            {
                var hide = new Color(165, 110, 65, 255);
                Raylib.DrawRectangleRec(new Rectangle(c.X - h * 0.6f, c.Y - h * 0.7f, h * 1.2f, h * 1.3f), hide);
                Raylib.DrawRectangleRec(new Rectangle(c.X - h * 0.9f, c.Y - h * 0.4f, h * 0.35f, h * 0.4f), hide);
                Raylib.DrawRectangleRec(new Rectangle(c.X + h * 0.55f, c.Y - h * 0.4f, h * 0.35f, h * 0.4f), hide);
                Raylib.DrawRectangleLinesEx(new Rectangle(c.X - h * 0.6f, c.Y - h * 0.7f, h * 1.2f, h * 1.3f), 1, Ink);
                break;
            }
            case Craft.Shoemaker:   // boot
            {
                var leather = new Color(110, 70, 40, 255);
                Raylib.DrawRectangleRec(new Rectangle(c.X - h * 0.5f, c.Y - h * 0.8f, h * 0.55f, h * 1.2f), leather);
                Raylib.DrawRectangleRec(new Rectangle(c.X - h * 0.5f, c.Y + h * 0.1f, h * 1.3f, h * 0.45f), leather);
                Raylib.DrawRectangleRec(new Rectangle(c.X - h * 0.5f, c.Y + h * 0.5f, h * 1.3f, h * 0.2f), Ink);
                break;
            }
            case Craft.Potter:   // jug
            {
                var clay = new Color(200, 120, 70, 255);
                Raylib.DrawEllipse((int)c.X, (int)(c.Y + h * 0.15f), h * 0.7f, h * 0.7f, clay);
                Raylib.DrawEllipseLines((int)c.X, (int)(c.Y + h * 0.15f), h * 0.7f, h * 0.7f, Ink);
                Raylib.DrawRectangleRec(new Rectangle(c.X - h * 0.25f, c.Y - h * 0.8f, h * 0.5f, h * 0.5f), clay);
                Raylib.DrawRectangleLinesEx(new Rectangle(c.X + h * 0.55f, c.Y - h * 0.1f, h * 0.35f, h * 0.5f), 1.5f, clay);
                break;
            }
        }
    }

    // Clothes paler when worn (a pale veil over the torso), the armed guard's spear. Called after JobClothes.
    void CraftPeople(TownSim sim, Npc n, Vector2 p, float r)
    {
        if (sim.Cfg.Wear && n.Clothes < 30)
        {
            var c = new Vector2(p.X, p.Y + r * 0.2f);
            Ui.Circle(c, r * 0.82f, new Color(235, 235, 225, 150));
        }
        if (sim.Cfg.Wear && n.Armed && n.Job == Job.Guard && n.Activity != Activity.Hunting)
        {
            float k = Math.Max(1f, r / 4f);
            var a = new Vector2(p.X - r - 2, p.Y + r * 1.2f);
            var b = new Vector2(p.X - r + 1, p.Y - r * 2.2f);
            Raylib.DrawLineEx(a, b, 2f, new Color(190, 150, 100, 255));
            Ui.Circle(b, 1.8f * k, new Color(225, 225, 235, 255));
        }
    }

    /// A carter on a job (Cfg.Horses): drawn as a cart. Returns true when drawn (the body is then skipped).
    bool DrawCart(TownSim sim, Npc n, Vector2 p, float r)
    {
        if (!sim.Cfg.Horses || n.Job != Job.Carter || !(n.FetchWant > 0 || n.CarryAmount > 0)) return false;
        float k = Math.Max(1f, r / 4f);
        float dir = n.X < n.PrevX ? -1 : 1;
        float bw = 9 * k, bh = 4.5f * k;
        var box = new Rectangle(p.X - bw / 2 - dir * 3 * k, p.Y - bh / 2, bw, bh);
        Raylib.DrawRectangleRec(box, new Color(150, 105, 60, 255));
        Raylib.DrawRectangleLinesEx(box, 1, Ink);
        if (n.CarryAmount > 0)
        {
            var load = new Rectangle(box.X + 1.2f * k, box.Y - 1.8f * k, bw - 2.4f * k, 2.4f * k);
            Raylib.DrawRectangleRec(load, GoodColor(n.CarryGood));
            Raylib.DrawRectangleLinesEx(load, 1, Ink);
        }
        Ui.Circle(new Vector2(box.X + bw * 0.25f, box.Y + bh), 1.6f * k, Ink);
        Ui.Circle(new Vector2(box.X + bw * 0.75f, box.Y + bh), 1.6f * k, Ink);
        DrawHorse(new Vector2(box.X + (dir > 0 ? bw + 3.2f * k : -3.2f * k), p.Y), k, dir);
        return true;
    }

    // A small brown horse seen from the side, facing dir.
    static void DrawHorse(Vector2 c, float k, float dir)
    {
        var brown = new Color(120, 75, 40, 255);
        Raylib.DrawRectangleRec(new Rectangle(c.X - 2.6f * k, c.Y - 1.6f * k, 5.2f * k, 2.8f * k), brown);
        Raylib.DrawRectangleRec(new Rectangle(c.X + dir * 2.4f * k - 0.9f * k, c.Y - 3.2f * k, 1.8f * k, 2.2f * k), brown);   // head
        Raylib.DrawLineEx(new Vector2(c.X - 1.8f * k, c.Y + 1.2f * k), new Vector2(c.X - 1.8f * k, c.Y + 3 * k), 1, Ink);
        Raylib.DrawLineEx(new Vector2(c.X + 1.8f * k, c.Y + 1.2f * k), new Vector2(c.X + 1.8f * k, c.Y + 3 * k), 1, Ink);
        Raylib.DrawLineEx(new Vector2(c.X - dir * 2.6f * k, c.Y - 1.2f * k), new Vector2(c.X - dir * 3.6f * k, c.Y + 0.6f * k), 1.2f, Ink);   // tail
    }

    /// A rider on a road (Cfg.Horses, OwnsHorse, walking): a small horse under the figure.
    void DrawRider(TownSim sim, Npc n, Vector2 p, float r)
    {
        if (!sim.Cfg.Horses || !n.OwnsHorse || n.Activity != Activity.Walking) return;
        float k = Math.Max(1f, r / 4f);
        DrawHorse(new Vector2(p.X, p.Y + r * 0.9f), k * 0.9f, n.X < n.PrevX ? -1 : 1);
    }
}
