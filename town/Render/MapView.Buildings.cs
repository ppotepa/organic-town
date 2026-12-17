using System.Numerics;
using Raylib_cs;
using Town.Sim;

namespace Town.Render;

/// Stage 13.3: how each kind of building looks (roof, sign), and the selected NPC's mental map over the buildings.
public sealed partial class MapView
{
    /// Drawn over the baked tiles, before labels: roofs and signs by building kind. Cemetery, Church, Plot and Lot are drawn elsewhere.
    void DrawBuildingLooks(TownSim sim, double light)
    {
        float p = Cam.Scale;
        bool inside = Cam.Zoom >= 2;                 // zoomed in: the roof turns see-through so people inside stay visible
        double dim = 0.55 + 0.45 * Math.Clamp(light, 0, 1);
        foreach (var b in sim.Map.Buildings)
        {
            if (!b.Placed || b.Kind is BuildingKind.Cemetery or BuildingKind.Church or BuildingKind.Plot or BuildingKind.Lot) continue;
            if (b.Kind == BuildingKind.Orchard) { if (sim.Cfg.Goods) DrawOrchardFruit(sim, b); continue; }   // 15.6: no roof, fruit on the trees
            var roof = Palette.RoofOf(b.Kind);
            roof = new Color((int)(roof.R * dim), (int)(roof.G * dim), (int)(roof.B * dim), inside ? 120 : 245);
            Rectangle r;                              // the roofed area: the interior, walls keep their outline
            if (b.Kind == BuildingKind.Farm)
            {
                int hy = b.DoorY == b.Y ? b.Y : b.Y + b.H - 4;   // the farmhouse sits at the door side of the fenced field
                var a = S(b.X + 2, hy + 1);
                r = new Rectangle(a.X, a.Y, 3 * p, 2 * p);
            }
            else
            {
                var a = S(b.X + 1, b.Y + 1);
                r = new Rectangle(a.X, a.Y, Math.Max(1, b.W - 2) * p, Math.Max(1, b.H - 2) * p);
            }
            Raylib.DrawRectangleRec(r, roof);
            // ridge line and a darker lower edge give the roof some depth
            Raylib.DrawLineEx(new Vector2(r.X, r.Y + r.Height / 2), new Vector2(r.X + r.Width, r.Y + r.Height / 2), 1, new Color(0, 0, 0, 60));
            Raylib.DrawRectangle((int)r.X, (int)(r.Y + r.Height - Math.Max(1, p * 0.2f)), (int)r.Width, (int)Math.Max(1, p * 0.2f), new Color(0, 0, 0, 70));
            if (b.Kind == BuildingKind.House && Cam.Zoom >= 2)
            {
                float cs = p * 0.5f;
                Raylib.DrawRectangle((int)(r.X + r.Width - cs * 1.6f), (int)(r.Y + cs * 0.3f), (int)cs, (int)cs, new Color(70, 60, 58, 255));
            }
            if (b.Kind == BuildingKind.Granary) DrawSilo(r);
            var sc = new Vector2(r.X + r.Width / 2, r.Y + r.Height / 2);
            float ss = Math.Max(7f, Math.Min(Math.Min(r.Width, r.Height) * 0.8f, p * 3.2f));
            if (HasCraftSign(sim, b)) DrawCraftSign(sim, b, sc, ss);   // packet 18.8 (Render/MapView.Crafts.cs)
            else DrawSign(b.Kind, sc, ss, r);
        }
    }

    // A simple sign from primitives, centred at c with side s. Nothing for plain houses.
    static void DrawSign(BuildingKind kind, Vector2 c, float s, Rectangle roof)
    {
        float h = s / 2;
        var ink = new Color(30, 24, 20, 255);
        switch (kind)
        {
            case BuildingKind.Bakery:   // loaf
                Raylib.DrawEllipse((int)c.X, (int)c.Y, h * 0.9f, h * 0.55f, new Color(235, 185, 95, 255));
                Raylib.DrawEllipseLines((int)c.X, (int)c.Y, h * 0.9f, h * 0.55f, ink);
                Raylib.DrawLineEx(new Vector2(c.X - h * 0.3f, c.Y - h * 0.3f), new Vector2(c.X - h * 0.1f, c.Y + h * 0.3f), 1, ink);
                Raylib.DrawLineEx(new Vector2(c.X + h * 0.1f, c.Y - h * 0.3f), new Vector2(c.X + h * 0.3f, c.Y + h * 0.3f), 1, ink);
                break;
            case BuildingKind.Market:   // striped awning
            {
                int n = 5; float sw = roof.Width / n, ah = Math.Min(roof.Height, Math.Max(s * 0.5f, 4f));
                for (int i = 0; i < n; i++)
                    Raylib.DrawRectangleRec(new Rectangle(roof.X + i * sw, c.Y - ah / 2, sw + 0.5f, ah), i % 2 == 0 ? new Color(235, 235, 235, 255) : new Color(210, 60, 55, 255));
                break;
            }
            case BuildingKind.Tavern:   // mug
                Raylib.DrawRectangleRec(new Rectangle(c.X - h * 0.5f, c.Y - h * 0.5f, h, h * 1.1f), new Color(230, 170, 50, 255));
                Raylib.DrawRectangleRec(new Rectangle(c.X - h * 0.5f, c.Y - h * 0.5f, h, h * 0.3f), Color.White);
                Raylib.DrawRectangleLinesEx(new Rectangle(c.X + h * 0.5f, c.Y - h * 0.2f, h * 0.45f, h * 0.6f), 1.5f, new Color(230, 170, 50, 255));
                Raylib.DrawRectangleLinesEx(new Rectangle(c.X - h * 0.5f, c.Y - h * 0.5f, h, h * 1.1f), 1, ink);
                break;
            case BuildingKind.Workshop: // anvil
            {
                var iron = new Color(40, 42, 50, 255);
                Raylib.DrawRectangleRec(new Rectangle(c.X - h * 0.8f, c.Y - h * 0.5f, h * 1.6f, h * 0.45f), iron);
                Raylib.DrawTriangle(new Vector2(c.X + h * 0.8f, c.Y - h * 0.5f), new Vector2(c.X + h * 0.8f, c.Y - h * 0.05f), new Vector2(c.X + h * 1.2f, c.Y - h * 0.5f), iron);
                Raylib.DrawRectangleRec(new Rectangle(c.X - h * 0.35f, c.Y - h * 0.05f, h * 0.7f, h * 0.55f), iron);
                Raylib.DrawRectangleRec(new Rectangle(c.X - h * 0.7f, c.Y + h * 0.5f, h * 1.4f, h * 0.3f), iron);
                break;
            }
            case BuildingKind.Farm:     // sheaf
                for (int i = -1; i <= 1; i++)
                    Raylib.DrawLineEx(new Vector2(c.X + i * h * 0.15f, c.Y + h * 0.6f), new Vector2(c.X + i * h * 0.6f, c.Y - h * 0.7f), 1.5f, new Color(240, 210, 80, 255));
                Raylib.DrawLineEx(new Vector2(c.X - h * 0.5f, c.Y + h * 0.15f), new Vector2(c.X + h * 0.5f, c.Y + h * 0.15f), 1.5f, new Color(150, 90, 40, 255));
                break;
            case BuildingKind.Granary:  // sack
                Raylib.DrawEllipse((int)c.X, (int)(c.Y + h * 0.15f), h * 0.65f, h * 0.7f, new Color(205, 175, 110, 255));
                Raylib.DrawEllipseLines((int)c.X, (int)(c.Y + h * 0.15f), h * 0.65f, h * 0.7f, ink);
                Raylib.DrawLineEx(new Vector2(c.X - h * 0.3f, c.Y - h * 0.5f), new Vector2(c.X + h * 0.3f, c.Y - h * 0.5f), 1.5f, ink);
                break;
            case BuildingKind.ForagerHut: // basket
                Raylib.DrawRectangleRec(new Rectangle(c.X - h * 0.6f, c.Y - h * 0.1f, h * 1.2f, h * 0.7f), new Color(170, 120, 60, 255));
                Raylib.DrawRectangleLinesEx(new Rectangle(c.X - h * 0.6f, c.Y - h * 0.1f, h * 1.2f, h * 0.7f), 1, ink);
                Raylib.DrawLineEx(new Vector2(c.X - h * 0.5f, c.Y - h * 0.1f), new Vector2(c.X, c.Y - h * 0.7f), 1.5f, new Color(120, 80, 40, 255));
                Raylib.DrawLineEx(new Vector2(c.X + h * 0.5f, c.Y - h * 0.1f), new Vector2(c.X, c.Y - h * 0.7f), 1.5f, new Color(120, 80, 40, 255));
                break;
            case BuildingKind.Bank:     // coin
                Ui.Circle(c, h * 0.8f, new Color(255, 215, 70, 255));
                Raylib.DrawCircleLines((int)c.X, (int)c.Y, h * 0.8f, ink);
                Raylib.DrawLineEx(new Vector2(c.X, c.Y - h * 0.4f), new Vector2(c.X, c.Y + h * 0.4f), 1.5f, ink);
                break;
            case BuildingKind.Guardhouse: // shield
                Raylib.DrawRectangleRec(new Rectangle(c.X - h * 0.6f, c.Y - h * 0.7f, h * 1.2f, h * 0.8f), new Color(70, 110, 200, 255));
                Raylib.DrawTriangle(new Vector2(c.X, c.Y + h * 0.8f), new Vector2(c.X + h * 0.6f, c.Y + h * 0.1f), new Vector2(c.X - h * 0.6f, c.Y + h * 0.1f), new Color(70, 110, 200, 255));
                Raylib.DrawLineEx(new Vector2(c.X, c.Y - h * 0.6f), new Vector2(c.X, c.Y + h * 0.5f), 1, Color.White);
                break;
            case BuildingKind.Yard:     // logs
                for (int i = 0; i < 3; i++)
                {
                    float lx = c.X + (i - 1) * h * 0.55f, ly = c.Y + (i == 1 ? -h * 0.35f : h * 0.25f);
                    if (i == 1) lx = c.X;
                    Ui.Circle(new Vector2(lx, ly), h * 0.3f, new Color(150, 100, 55, 255));
                    Ui.Circle(new Vector2(lx, ly), h * 0.14f, new Color(215, 175, 120, 255));
                }
                break;
        }
    }

    // The NPC's mental map: known buildings get a thin, faint green frame; unknown ones a dashed outline and a small "?".
    // The frames and dashes are drawn into a cached texture (map-area sized) that is redrawn only when the selected NPC, the
    // camera, the buildings or what the NPC knows change; the H / W / goal marks are drawn every frame.
    RenderTexture2D _mm; bool _mmReady; ulong _mmKey; bool _mmValid;

    ulong MentalKey(TownSim sim, Npc sel)
    {
        ulong h = 1469598103934665603UL;
        void Mix(ulong v) { h = (h ^ v) * 1099511628211UL; }
        Mix((ulong)sel.Id); Mix((ulong)BitConverter.DoubleToInt64Bits(Cam.Zoom)); Mix((ulong)BitConverter.DoubleToInt64Bits(Cam.Cx)); Mix((ulong)BitConverter.DoubleToInt64Bits(Cam.Cy));
        foreach (var b in sim.Map.Buildings)
        {
            if (!b.Placed) { Mix(0xFFFF); continue; }
            Mix((ulong)(uint)b.X | (ulong)(uint)b.Y << 16 | (ulong)(uint)b.W << 32 | (ulong)(uint)b.H << 44 | (sel.Mem.KnowsPlace(b.Id) ? 1UL << 60 : 0));
        }
        return h;
    }

    // Call before the map's scissor is set: redraws the cached mental-map layer if its key changed.
    void RefreshMentalMap(TownSim sim, Npc sel)
    {
        ulong key = MentalKey(sim, sel);
        if (_mmValid && key == _mmKey) return;
        if (!_mmReady) { _mm = Raylib.LoadRenderTexture(W, H); _mmReady = true; }
        _mmKey = key; _mmValid = true;
        int q = (int)Math.Clamp(8 + Cam.Zoom * 2, 9, 18);
        var dash = new Color(210, 210, 220, 140);
        Raylib.BeginTextureMode(_mm);
        Raylib.ClearBackground(new Color(0, 0, 0, 0));
        Rlgl.PushMatrix(); Rlgl.Translatef(-X, -Y, 0);
        // Keep premultiplied colour and alpha in the layer so blitting it equals drawing the shapes directly.
        Rlgl.SetBlendFactorsSeparate(0x0302, 0x0303, 1, 0x0303, 0x8006, 0x8006);
        Raylib.BeginBlendMode(BlendMode.CustomSeparate);
        foreach (var b in sim.Map.Buildings)
        {
            if (!b.Placed) continue;
            var r = BuildingRect(b);
            if (r.X > X + W || r.Y > Y + H || r.X + r.Width < X || r.Y + r.Height < Y) continue;   // off screen
            if (sel.Mem.KnowsPlace(b.Id)) Raylib.DrawRectangleLinesEx(r, 1, new Color(120, 255, 160, 70));
            else
            {
                var tl = new Vector2(r.X, r.Y); var tr = new Vector2(r.X + r.Width, r.Y);
                var br = new Vector2(r.X + r.Width, r.Y + r.Height); var bl = new Vector2(r.X, r.Y + r.Height);
                Ui.Dashed(tl, tr, 1, dash, 3); Ui.Dashed(tr, br, 1, dash, 3);
                Ui.Dashed(br, bl, 1, dash, 3); Ui.Dashed(bl, tl, 1, dash, 3);
                Raylib.DrawRectangle((int)(r.X + r.Width - q * 0.7f - 1), (int)r.Y + 1, (int)(q * 0.7f), q, new Color(0, 0, 0, 120));
                Ui.Text("?", (int)(r.X + r.Width - q * 0.55f - 1), (int)r.Y + 1, q, new Color(235, 235, 245, 220));
            }
        }
        Raylib.EndBlendMode();
        Rlgl.PopMatrix();
        Raylib.EndTextureMode();
    }

    void DrawMentalMap(TownSim sim, Npc sel)
    {
        if (_mmReady)
        {
            Raylib.BeginBlendMode(BlendMode.AlphaPremultiply);
            Raylib.DrawTexturePro(_mm.Texture, new Rectangle(0, 0, W, -H), new Rectangle(X, Y, W, H), Vector2.Zero, 0, Color.White);
            Raylib.EndBlendMode();
        }
        MarkBuilding(sim.Map.Buildings[sel.Home], "H", Palette.Gold);
        if (sel.Work >= 0) MarkBuilding(sim.Map.Buildings[sel.Work], "W", new Color(255, 150, 60, 255));
        if (sel.GoalBuilding >= 0)
            Raylib.DrawRectangleLinesEx(BuildingRect(sim.Map.Buildings[sel.GoalBuilding], 2), 2, Color.White);
    }
}
