using System.Numerics;
using Raylib_cs;
using Town.Sim;

namespace Town.Render;

/// <summary>The town map with zoom: tile texture with day/night tint, NPCs, overlays of the selected NPC, minimap.</summary>
public sealed partial class MapView
{
    /// The map area on screen: 9 px per tile on the 128 x 80 map (1152 x 720 px). Bigger maps get smaller tiles so that
    /// the whole map still fits this area at zoom 1: 4.5 px per tile at 256 x 160 (MapScale 2).
    public const int AreaW = 128 * 9, AreaH = 80 * 9;
    public const float BigTilePx = 12f;
    public readonly float TileSize;
    /// Pixels per tile in the baked texture: max(TileSize, 12), so big maps stay sharp when zoomed in (9 on the 128 x 80 map).
    public readonly float BakePx;
    readonly int _texW, _texH;
    public readonly int X, Y, W, H;
    public readonly Camera Cam;
    readonly int _mapW, _mapH;
    readonly RenderTexture2D _tiles;
    readonly Vector2[] _pos;            // screen position of every NPC this frame
    readonly Rectangle[] _hit;          // screen hit rectangle of every NPC this frame
    readonly string?[] _bubble;         // cached speech text per NPC, rebuilt when the NPC talks again
    readonly int[] _bubbleTick;
    public enum ColorMode { Activity, Brain, Mood }
    public ColorMode Mode;
    public bool ShowRoutes, ShowFeelings;
    public int HoverRoute = -1, HoverBridge = -1;
    const int MiniW = 192, MiniH = 120;
    bool _miniDrag;

    public MapView(Town.Sim.Map map, int x, int y, int npcCount)
    {
        TileSize = Math.Min((float)AreaW / map.Width, (float)AreaH / map.Height);
        X = x; Y = y; W = (int)Math.Round(map.Width * TileSize); H = (int)Math.Round(map.Height * TileSize); _mapW = map.Width; _mapH = map.Height;
        _pos = new Vector2[npcCount]; _hit = new Rectangle[npcCount];
        _bubble = new string?[npcCount]; _bubbleTick = new int[npcCount];
        Array.Fill(_bubbleTick, -1);
        BakePx = Math.Max(TileSize, BigTilePx); _texW = (int)Math.Round(map.Width * BakePx); _texH = (int)Math.Round(map.Height * BakePx);
        Cam = new Camera(map.Width, map.Height, TileSize, new Rectangle(x, y, W, H));
        _tiles = Raylib.LoadRenderTexture(_texW, _texH);
        RebuildTiles(map, null, 0);   // the roads of the sim are read at the first refresh (the first hour is always rebuilt)
        Raylib.SetTextureFilter(_tiles.Texture, TextureFilter.Point);
    }

    Town.Sim.Map? _tileMap; int _tileHour = -1;

    // Stage 8b, O.4: roads paved from trails are a lighter, warmer stone; a road fades (dimmer, towards grass) from its
    // 3rd quiet night, by quiet nights / 6 (RoadDecay turns it to grass at 6).
    static readonly Color PavedStone = new(212, 188, 146, 255);
    const int FadingFrom = 3, FadeOver = 6;

    /// <summary>Re-bakes the tile texture once per game hour (and for a new map) so worn trails show up; at most twice a
    /// real second (stage 13: at 4000 min/s the big map was re-baked a dozen times a second, 41 000 tiles each).</summary>
    public void RefreshTiles(TownSim sim)
    {
        double now = Raylib.GetTime();
        if (sim.Map != _tileMap || (sim.Tick / 60 != _tileHour && now - _lastBake >= 0.5))
        {
            _lastBake = now;
            RebuildTiles(sim.Map, sim, sim.Tick / 60);
        }
    }
    double _lastBake = double.NegativeInfinity;

    void RebuildTiles(Town.Sim.Map map, TownSim? sim, int hour)
    {
        _tileMap = map; _tileHour = hour; _bakeSim = sim;
        var sand = new Color(200, 172, 112, 255);
        var grass = Palette.OfTile(Town.Sim.Tile.Grass);
        var season = sim is not null && sim.Cfg.Seasons ? sim.Season : Season.Spring;
        _season = season;
        EnsureGardenMask(map);
        Raylib.BeginTextureMode(_tiles);
        for (int ty = 0; ty < map.Height; ty++)
            for (int tx = 0; tx < map.Width; tx++)
            {
                var t = map[tx, ty];
                var c = Palette.OfTile(t);
                if (t == Town.Sim.Tile.Grass || t == Town.Sim.Tile.Field)
                {
                    // Worn grass: sandy on trails, a faint tint with alpha by wear below that.
                    if (map.IsTrail(tx, ty)) c = Palette.Mix(c, sand, 0.75);
                    else { float w = map.Wear(tx, ty); if (w > 10) c = Palette.Mix(c, sand, Math.Min(0.45, (w - 10) / 70.0)); }
                }
                else if (t == Town.Sim.Tile.Road && sim is not null)
                {
                    if (sim.WasPaved(tx, ty)) c = PavedStone;
                    int quiet = sim.QuietNights(tx, ty);
                    if (quiet >= FadingFrom) c = Palette.Mix(c, grass, Math.Min(1.0, quiet / (double)FadeOver));
                }
                if (t == Town.Sim.Tile.Grass && !map.IsTrail(tx, ty) && IsBank(map, tx, ty)) c = Palette.Mix(c, BankSand, 0.8);   // 13.11: sandy bank
                c = SeasonTint(c, t, season);
                int j = ((tx * 73856093) ^ (ty * 19349663)) % 9 - 4; // small per-tile variation for texture
                if (BakeSceneryTile(map, tx, ty, t, c, j, hour)) continue;
                Raylib.DrawRectangleRec(new Rectangle(tx * BakePx, ty * BakePx, BakePx, BakePx),
                    new Color(Math.Clamp(c.R + j, 0, 255), Math.Clamp(c.G + j, 0, 255), Math.Clamp(c.B + j, 0, 255), 255));
            }
        Raylib.EndTextureMode();
    }

    public void Unload() { Raylib.UnloadRenderTexture(_tiles); if (_mmReady) Raylib.UnloadRenderTexture(_mm); }

    public bool Contains(Vector2 p) => p.X >= X && p.Y >= Y && p.X < X + W && p.Y < Y + H;

    Rectangle MiniRect => new(X + W - MiniW - 8, Y + H - MiniH - 8, MiniW, MiniH);
    public bool OverMinimap(Vector2 p) => Cam.ZoomedIn && Raylib.CheckCollisionPointRec(p, MiniRect);

    /// <summary>Click or drag on the minimap jumps the camera there. Call before the map's own click handling.</summary>
    public void MinimapInput()
    {
        if (!Cam.ZoomedIn) { _miniDrag = false; return; }
        var r = MiniRect;
        if (Ui.Pressed && !Ui.Consumed && Raylib.CheckCollisionPointRec(Ui.Mouse, r)) { _miniDrag = true; Ui.Consumed = true; }
        if (!Raylib.IsMouseButtonDown(MouseButton.Left)) _miniDrag = false;
        if (!_miniDrag) return;
        Cam.Follow = false;
        Cam.CenterOn((Ui.Mouse.X - r.X) / MiniW * _mapW, (Ui.Mouse.Y - r.Y) / MiniH * _mapH);
    }

    /// <summary>Tile-unit position of an NPC as of the last drawn frame (for follow / centring).</summary>
    public (double X, double Y) WorldPosOf(int npc) => Cam.ToWorld(_pos[npc]);

    /// <summary>Daylight 0.3 (night) .. 1 (day), smooth over the hours, brightest at 13:00.</summary>
    public static double Daylight(int tick)
    {
        double h = tick % TownClock.TicksPerDay / 60.0;
        double v = 0.5 + 0.75 * Math.Cos((h - 13) / 24 * 2 * Math.PI);
        return Math.Clamp(v, 0, 1) * 0.7 + 0.3;
    }

    /// <summary>The NPC under the mouse (outdoor dots win over indoor ones), or -1. Works at any zoom.</summary>
    public int NpcAt(TownSim sim, Vector2 mouse)
    {
        if (OverMinimap(mouse)) return -1;
        int best = -1; float bd = float.MaxValue;
        for (int i = 0; i < _hit.Length && i < sim.People.Count; i++)
        {
            if (!sim.People[i].Alive || !Raylib.CheckCollisionPointRec(mouse, _hit[i])) continue;
            float d = Vector2.DistanceSquared(_pos[i], mouse);
            if (sim.People[i].Inside >= 0) d += 400; // prefer outdoor dots when both are in range
            if (d < bd) { bd = d; best = i; }
        }
        return best;
    }

    /// <summary>The building under the mouse (by footprint), or -1.</summary>
    public int PickBuilding(TownSim sim, Vector2 mouse)
    {
        if (OverMinimap(mouse)) return -1;
        var (ux, uy) = Cam.ToWorld(mouse);
        int tx = (int)Math.Floor(ux), ty = (int)Math.Floor(uy);
        foreach (var b in sim.Map.Buildings)
            if (b.Placed && tx >= b.X && tx < b.X + b.W && ty >= b.Y && ty < b.Y + b.H) return b.Id;
        return -1;
    }

    Vector2 S(double ux, double uy) => Cam.ToScreen(ux, uy);

    Rectangle BuildingRect(Building b, float pad = 0)
    {
        var a = S(b.X, b.Y); float p = Cam.Scale;
        return new Rectangle(a.X - pad, a.Y - pad, b.W * p + 2 * pad, b.H * p + 2 * pad);
    }

    public void Draw(TownSim sim, int selected, double alpha)
    {
        RefreshMentalMap(sim, sim.People[selected]);
        Raylib.BeginScissorMode(X, Y, W, H);
        double light = Daylight(sim.Tick);
        var tint = Palette.Mix(new Color(80, 90, 150, 255), Color.White, light);
        var v = Cam.Visible();
        Raylib.DrawTexturePro(_tiles.Texture,
            // Render textures are stored bottom-up: the visible rows [Y0, Y0+H) sit at [H-(Y0+H), H-Y0) in the texture.
            new Rectangle((float)(v.X0 * BakePx), (float)(_texH - (v.Y0 + v.H) * BakePx), (float)(v.W * BakePx), (float)(-v.H * BakePx)),
            new Rectangle(X, Y, W, H), Vector2.Zero, 0, tint);

        var sel = sim.People[selected];
        DrawBuildingLooks(sim, light);            // stage 13.3: roofs and signs by kind (Render/MapView.Buildings.cs)
        DrawScenery(sim, light);                  // packet 13.11 (Render/MapView.Scenery.cs)
        DrawBuildingLabels(sim, light);
        DrawPlots(sim);
        DrawMentalMap(sim, sel);                  // Render/MapView.Buildings.cs
        if (sim.Cfg.Graves) DrawCemetery(sim);    // stage 13.1 (Render/MapView.Cemetery.cs)
        if (sim.Cfg.Church) DrawChurch(sim);      // stage 13.2 (Render/MapView.Church.cs)
        if (sim.Cfg.Doctor) DrawDoctorCross(sim);
        if (sim.Cfg.Signposts) DrawSignposts(sim);
        if (sim.Cfg.MarketDay) DrawMerchant(sim);
        if (sim.Cfg.Fires) DrawFires(sim);
        if (ShowFeelings) DrawFeelings(sim, sel);
        if (ShowBrain) DrawBrain(sim);
        DrawRoute(sim, sel);
        DrawRemembered(sim, sel);
        DrawBridges(sim);
        if (sim.Cfg.Floods) DrawFloods(sim);
        if (sim.Cfg.Organic) DrawCentre(sim);
        if (sim.Cfg.Livestock) DrawHerds(sim);     // packet 17.6 (Render/MapView.Herds.cs)
        DrawFestivalBack(sim);                     // packet 19.3 (Render/MapView.Festival.cs)
        DrawNpcs(sim, selected, alpha);
        DrawFestivalFront(sim);
        DrawAnimals(sim, alpha);
        DrawHunts(sim);
        DrawConversation(sim, sel);
        DrawRelationLines(sim, sel);
        if (sim.Cfg.Families) DrawPartnerLine(sim, sel);
        DrawCalls(sim);
        DrawLawMarks(sim);                        // packet 14.3 (Render/MapView.Law.cs)
        if (sim.Cfg.Bandits) DrawBand(sim);
        DrawBubbles(sim, selected);
        if (sim.Cfg.Goods || MarketView.Shown(sim)) DrawGoodsTooltip(sim);   // packet 15.6 (Render/MapView.Goods.cs)
        if (light < 0.95) Raylib.DrawRectangle(X, Y, W, H, new Color(10, 15, 50, (int)((1 - light) * 70)));
        DrawNightLights(sim, light);              // packet 13.11
        if (Cam.ZoomedIn) DrawMinimap(sim, selected);
        Raylib.EndScissorMode();
    }

    // Stage 9: a dot where each crime of the last 24 hours happened: red for a theft, orange for a fight, fading with age.
    // Incidents are appended in tick order, so the scan stops at the first one older than the window.
    void DrawIncidents(TownSim sim)
    {
        int window = TownClock.TicksPerDay;
        float r = Math.Clamp(Cam.Scale * 0.3f, 3, 7);
        for (int i = sim.Incidents.Count - 1; i >= 0; i--)
        {
            var inc = sim.Incidents[i];
            double age = sim.Tick - inc.Tick;
            if (age > window) break;
            var p = S(inc.X + 0.5, inc.Y + 0.5);
            if (p.X < X - r || p.X > X + W + r || p.Y < Y - r || p.Y > Y + H + r) continue;
            var col = inc.Kind == IncidentKind.Fight ? new Color(255, 150, 40, 255) : new Color(235, 60, 60, 255);
            double fade = 1 - age / window;
            Ui.Circle(p, r + 1, Palette.WithAlpha(Color.Black, 0.6 * fade));
            Ui.Circle(p, r, Palette.WithAlpha(col, 0.25 + 0.75 * fade));
        }
    }

    void DrawMinimap(TownSim sim, int selected)
    {
        var r = MiniRect;
        Raylib.DrawRectangle((int)r.X - 2, (int)r.Y - 2, MiniW + 4, MiniH + 4, new Color(0, 0, 0, 200));
        Raylib.DrawTexturePro(_tiles.Texture, new Rectangle(0, 0, _texW, -_texH), r, Vector2.Zero, 0, Color.White);
        var v = Cam.Visible();
        float sx = MiniW / (float)_mapW, sy = MiniH / (float)_mapH;
        Raylib.DrawRectangleLinesEx(new Rectangle(r.X + (float)v.X0 * sx, r.Y + (float)v.Y0 * sy, (float)v.W * sx, (float)v.H * sy), 1.5f, Color.White);
        var w = Cam.ToWorld(_pos[selected]);
        Ui.Circle(new Vector2(r.X + (float)w.X * sx, r.Y + (float)w.Y * sy), 2.5f, Palette.Gold);
    }

    // Size of a building name label; the church and cemetery event labels sit one label height above it.
    internal int LabelSize() => (int)Math.Clamp(11 + Cam.Zoom * 2, 12, 22);

    static int LabelPriority(BuildingKind k) => k switch
    {
        BuildingKind.Bakery or BuildingKind.Market or BuildingKind.Tavern or BuildingKind.Church or BuildingKind.Cemetery => 0,
        BuildingKind.House => 2,
        _ => 1,
    };

    readonly List<Rectangle> _labelBoxes = new();

    // Draws a label on a dark box unless it would overlap one already drawn this frame.
    bool PlaceLabel(string text, int tx, int ty, int size, Color col, byte boxAlpha)
    {
        int w = Raylib.MeasureText(text, size);
        var box = new Rectangle(tx - 2, ty - 1, w + 4, size + 2);
        foreach (var o in _labelBoxes) if (Raylib.CheckCollisionRecs(box, o)) return false;
        _labelBoxes.Add(box);
        Raylib.DrawRectangleRec(box, new Color((byte)0, (byte)0, (byte)0, boxAlpha));
        Ui.Text(text, tx + 1, ty + 1, size, new Color((byte)0, (byte)0, (byte)0, (byte)200));   // shadow
        Ui.Text(text, tx, ty, size, col);
        return true;
    }

    void DrawBuildingLabels(TownSim sim, double light)
    {
        var col = Palette.WithAlpha(Color.White, 0.75 + 0.25 * light);
        double z = Cam.Zoom;
        int size = LabelSize();
        int hsize = z >= 2 ? Math.Min(size, 14) : 10;
        var houseCol = Palette.WithAlpha(Color.White, z >= 2 ? 0.7 : 0.7);
        _labelBoxes.Clear();
        for (int pass = 0; pass < 3; pass++)
        {
            foreach (var b in sim.Map.Buildings)
            {
                if (!b.Placed || LabelPriority(b.Kind) != pass) continue;   // a reserved lot has no footprint yet
                var r = BuildingRect(b);
                if (r.X > X + W || r.Y > Y + H || r.X + r.Width < X || r.Y + r.Height < Y - size - 4) continue;   // off screen
                if (b.Kind == BuildingKind.House)
                {
                    string id = b.Id.ToString();
                    if (z >= 2) PlaceLabel(id, (int)r.X + 3, (int)(r.Y + r.Height) - hsize - 2, hsize, houseCol, 90);
                    else PlaceLabel(id, (int)r.X + 7, (int)(r.Y + r.Height) - hsize - 1, hsize, houseCol, 70);
                    continue;
                }
                int w = Raylib.MeasureText(b.Name, size);
                int tx = (int)(r.X + (r.Width - w) / 2), ty = (int)r.Y - size - 2;
                PlaceLabel(b.Name, tx, ty, size, col, 130);
            }
        }
    }

    // Stage 8.2: an unbuilt plot is a dashed outline with no roof (its walls and floor are dimmed); an open site shows
    // its progress (Progress / Needed) as a bar over the plot. A finished house is drawn like any other house.
    void DrawPlots(TownSim sim)
    {
        var cfg = sim.Cfg;
        if (!(cfg.Plots || cfg.Construction)) return;
        var line = new Color(235, 205, 110, 210);
        foreach (var b in sim.Map.Buildings)
        {
            if (!b.Placed || b.Kind != BuildingKind.Plot) continue;
            var r = BuildingRect(b);
            Raylib.DrawRectangleRec(r, new Color(20, 26, 20, 120));
            var tl = new Vector2(r.X, r.Y); var tr = new Vector2(r.X + r.Width, r.Y);
            var br = new Vector2(r.X + r.Width, r.Y + r.Height); var bl = new Vector2(r.X, r.Y + r.Height);
            Ui.Dashed(tl, tr, 1, line); Ui.Dashed(tr, br, 1, line); Ui.Dashed(br, bl, 1, line); Ui.Dashed(bl, tl, 1, line);
        }
        foreach (var s in sim.Sites)
        {
            if (!s.Open || s.Done) continue;
            var r = BuildingRect(sim.Map.Buildings[s.Plot]);
            float frac = (float)Math.Clamp(s.Progress / BuildingSite.Needed, 0, 1);
            int bx = (int)r.X + 2, by = (int)(r.Y + 2), bw = (int)r.Width - 4, bh = 5;
            Ui.Bar(bx, by, bw, bh, frac, Palette.Gold);
            Raylib.DrawRectangleLines(bx, by, bw, bh, Color.Black);
        }
    }

    // A plus of two bars, the upright longer than the crossbar; thickness and arms scale with the tile size.
    void Cross(Vector2 c, float arm, Color col)
    {
        float thick = Math.Max(2f, arm * 0.4f);
        Raylib.DrawRectangleRec(new Rectangle(c.X - thick / 2, c.Y - arm, thick, 2 * arm), col);
        Raylib.DrawRectangleRec(new Rectangle(c.X - arm * 0.6f, c.Y - arm * 0.5f - thick / 2, arm * 1.2f, thick), col);
    }

    // Stage 11.1 (Cfg.Doctor): a small red cross on the doctor's house (the surgery).
    void DrawDoctorCross(TownSim sim)
    {
        int d = sim.DoctorId;
        if (d < 0 || !sim.People[d].Alive) return;
        var b = sim.Map.Buildings[sim.People[d].Home];
        if (!b.Placed) return;
        var r = BuildingRect(b);
        var c = new Vector2(r.X + r.Width / 2, r.Y + r.Height / 2);
        float arm = Math.Max(3f, Cam.Scale * 0.3f);
        Cross(new Vector2(c.X + 1, c.Y + 1), arm, Color.Black);
        Cross(c, arm, new Color(235, 50, 50, 255));
    }

    // Stage 11.5 (Cfg.Fires): a burnt house has a dark roof; a burning house has flames over its roof, more and taller with
    // its level (0 to 1), flickering with the tick.
    void DrawFires(TownSim sim)
    {
        var dark = new Color(22, 20, 20, 255);
        foreach (int house in sim.BurntHouses())
        {
            var b = sim.Map.Buildings[house];
            if (b.Placed) Raylib.DrawRectangleRec(BuildingRect(b), dark);
        }
        float s = Cam.Scale;
        foreach (var (house, level) in sim.ActiveFires())
        {
            var b = sim.Map.Buildings[house];
            if (!b.Placed) continue;
            var r = BuildingRect(b);
            float lv = (float)level;
            Raylib.DrawRectangleRec(r, new Color(255, 90, 30, (int)(90 * lv)));
            int flames = 3 + (int)Math.Round(3 * lv);
            float baseY = r.Y + r.Height * 0.6f, half = Math.Max(1.5f, s * 0.22f);
            for (int i = 0; i < flames; i++)
            {
                float fx = r.X + (i + 0.5f) / flames * r.Width;
                float flick = 0.85f + 0.15f * MathF.Sin(sim.Tick * 0.9f + i * 2.1f);
                float hgt = s * (0.6f + 1.6f * lv) * flick;
                // Vertices in the winding that Raylib fills (as the speech-bubble tail): base, base, tip.
                Raylib.DrawTriangle(new Vector2(fx - half, baseY), new Vector2(fx + half, baseY), new Vector2(fx, baseY - hgt), new Color(230, 60, 30, 235));
                Raylib.DrawTriangle(new Vector2(fx - half * 0.5f, baseY), new Vector2(fx + half * 0.5f, baseY), new Vector2(fx, baseY - hgt * 0.6f), new Color(255, 220, 80, 230));
            }
        }
    }

    // Stage 11.5 (Cfg.Floods): blue water over the closed tiles of a flooded bridge, and a small bar for the repair done.
    void DrawFloods(TownSim sim)
    {
        int w = sim.Map.Width;
        float p = Cam.Scale;
        var water = new Color(40, 115, 220, 210);
        var ripple = new Color(170, 215, 255, 210);
        foreach (var (bridge, repaired) in sim.ActiveFloods())
        {
            Vector2? first = null;
            foreach (int t in sim.BridgeTiles(bridge))
            {
                var a = S(t % w, t / w);
                first ??= a;
                Raylib.DrawRectangleRec(new Rectangle(a.X, a.Y, p, p), water);
                for (int k = 1; k <= 2; k++)
                    Raylib.DrawLineEx(new Vector2(a.X + p * 0.2f, a.Y + p * k / 3f), new Vector2(a.X + p * 0.8f, a.Y + p * k / 3f), 1, ripple);
            }
            if (first is not Vector2 f) continue;
            int bx = (int)f.X, by = (int)f.Y - 6, bw = (int)Math.Max(14, p * 3);
            Ui.Bar(bx, by, bw, 4, repaired, Palette.Gold);
            Raylib.DrawRectangleLines(bx, by, bw, 4, Color.Black);
        }
    }

    // Stage 10.3: a tiny signpost (a post with a board) on each signpost's tile (Cfg.Signposts).
    void DrawSignposts(TownSim sim)
    {
        float s = Cam.Scale, pad = s;
        float thick = Math.Max(1f, s / 8);
        Color wood = new(120, 84, 48, 255), board = new(230, 210, 160, 255);
        foreach (var (x, y) in sim.SignpostPosts)
        {
            var p = S(x + 0.5, y + 0.5);
            if (p.X < X - pad || p.X > X + W + pad || p.Y < Y - pad || p.Y > Y + H + pad) continue;
            Raylib.DrawLineEx(new Vector2(p.X, p.Y + s * 0.4f), new Vector2(p.X, p.Y - s * 0.4f), thick, wood);
            Raylib.DrawRectangleRec(new Rectangle(p.X, p.Y - s * 0.4f, s * 0.5f, s * 0.3f), board);
            Raylib.DrawRectangleLinesEx(new Rectangle(p.X, p.Y - s * 0.4f, s * 0.5f, s * 0.3f), 1, wood);
        }
    }

    // Stage 10.1: the merchant's cart on the tile just outside the Market door, while the merchant is there (8:00 to 16:00
    // on a market day, Cfg.MarketDay).
    void DrawMerchant(TownSim sim)
    {
        if (!sim.MerchantHere(sim.Tick)) return;
        var b = sim.Map.Buildings[sim.Market];
        if (!b.Placed) return;
        // The tile outside the door: the side of the footprint the door is on (bottom, top, left, else right).
        int tx = b.DoorX + 1, ty = b.DoorY;
        if (b.DoorY >= b.Y + b.H - 1) ty = b.DoorY + 1;
        else if (b.DoorY <= b.Y) ty = b.DoorY - 1;
        else if (b.DoorX <= b.X) tx = b.DoorX - 1;
        var p = S(tx + 0.5, ty + 0.5);
        float s = Cam.Scale;
        Color wood = new(120, 84, 48, 255), awning = new(200, 70, 60, 255);
        float bw = Math.Max(4, s * 0.8f), bh = Math.Max(3, s * 0.4f);
        var body = new Rectangle(p.X - bw / 2, p.Y - bh / 2 + s * 0.1f, bw, bh);
        Raylib.DrawRectangleRec(body, wood);
        Raylib.DrawRectangleLinesEx(body, 1, Color.Black);
        Raylib.DrawRectangleRec(new Rectangle(body.X, body.Y - s * 0.22f, bw, s * 0.22f), awning);
        float wr = Math.Max(1.2f, s * 0.12f);
        Ui.Circle(new Vector2(body.X + wr + 1, body.Y + bh), wr, Color.Black);
        Ui.Circle(new Vector2(body.X + bw - wr - 1, body.Y + bh), wr, Color.Black);
    }

    // Stage 7.2: a thin line from the selected NPC to its partner.
    void DrawPartnerLine(TownSim sim, Npc sel)
    {
        if (sel.Partner < 0 || !sim.People[sel.Partner].Alive) return;
        Raylib.DrawLineEx(_pos[sel.Id], _pos[sel.Partner], 1, new Color(255, 170, 210, 170));
    }

    // The selected NPC's feelings about places: green = positive, red = negative, alpha by strength.
    void DrawFeelings(TownSim sim, Npc sel)
    {
        int size = (int)Math.Clamp(9 + Cam.Zoom * 1.5, 10, 18);
        foreach (var b in sim.Map.Buildings)
        {
            if (!b.Placed) continue;
            float f = sel.PlaceFeeling[b.Id];
            if (Math.Abs(f) < 0.02f) continue;
            var c = f > 0 ? new Color(60, 230, 110, 255) : new Color(240, 60, 60, 255);
            var r = BuildingRect(b);
            float a = Math.Min(1, Math.Abs(f));
            Raylib.DrawRectangleRec(r, Palette.WithAlpha(c, 0.12 + 0.45 * a));
            Raylib.DrawRectangleLinesEx(r, 2, Palette.WithAlpha(c, 0.5 + 0.5 * a));
            if (Cam.Zoom >= 2)
            {
                string t = $"{f:+0.00;-0.00}";
                int w = Raylib.MeasureText(t, size);
                Raylib.DrawRectangle((int)(r.X + r.Width / 2) - w / 2 - 2, (int)(r.Y + r.Height / 2) - size / 2 - 1, w + 4, size + 2, new Color(0, 0, 0, 170));
                Ui.Text(t, (int)(r.X + r.Width / 2) - w / 2, (int)(r.Y + r.Height / 2) - size / 2, size, c);
            }
        }
    }

    void MarkBuilding(Building b, string tag, Color c)
    {
        var r = BuildingRect(b);
        int s = (int)Math.Clamp(9 + Cam.Zoom * 1.5, 10, 18);
        Raylib.DrawRectangle((int)r.X + 1, (int)r.Y + 1, s + 3, s + 3, new Color(0, 0, 0, 170));
        Ui.Text(tag, (int)r.X + 3, (int)r.Y + 2, s, c);
    }

    // Route to the goal: follow the pathfinder's next step from the NPC's tile (capped).
    void DrawRoute(TownSim sim, Npc sel)
    {
        DrawRouteClear(sim, sel);
    }


    // Remembered routes of the selected NPC: all of them (K), the hovered one, and the one being followed.
    void DrawRemembered(TownSim sim, Npc sel)
    {
        var m = sel.Mem;
        float thick = 1.5f + (float)Cam.Zoom * 0.5f;
        if (ShowRoutes)
            for (int i = 0; i < m.Count; i++)
            {
                if (m.Items[i].Kind != MemoKind.Route || i == sel.RouteSlot || i == HoverRoute) continue;
                double a = 0.15 + 0.55 * Math.Min(1, m.Effective(i, sim.Tick) / 2);
                DrawTiles(sim, m.RouteTiles(i), thick, Palette.WithAlpha(new Color(90, 220, 200, 255), a));
            }
        if (sel.RouteSlot >= 0 && sel.RouteSlot < m.Count)
            DrawTiles(sim, m.RouteTiles(sel.RouteSlot), thick + 1.5f, new Color(120, 255, 120, 235));
        if (HoverRoute >= 0 && HoverRoute < m.Count && m.Items[HoverRoute].Kind == MemoKind.Route)
        {
            DrawTiles(sim, m.RouteTiles(HoverRoute), thick + 2, Color.White);
            Raylib.DrawRectangleLinesEx(BuildingRect(sim.Map.Buildings[m.Items[HoverRoute].From], 2), 2, Color.White);
            Raylib.DrawRectangleLinesEx(BuildingRect(sim.Map.Buildings[m.Items[HoverRoute].Subject], 2), 2, Color.White);
        }
    }

    void DrawTiles(TownSim sim, ReadOnlySpan<int> tiles, float thick, Color c)
    {
        int w = sim.Map.Width;
        if (tiles.Length == 0) return;
        var prev = S(tiles[0] % w + 0.5, tiles[0] / w + 0.5);
        for (int i = 1; i < tiles.Length; i++)
        {
            var p = S(tiles[i] % w + 0.5, tiles[i] / w + 0.5);
            Raylib.DrawLineEx(prev, p, thick, c);
            prev = p;
        }
    }

    /// <summary>Index of the bridge under the screen point, or -1.</summary>
    public int BridgeAt(TownSim sim, Vector2 mouse)
    {
        if (!Contains(mouse) || OverMinimap(mouse)) return -1;
        var (ux, uy) = Cam.ToWorld(mouse);
        int tile = (int)Math.Floor(uy) * sim.Map.Width + (int)Math.Floor(ux);
        for (int i = 0; i < sim.BridgeCount; i++)
            foreach (int t in sim.BridgeTiles(i)) if (t == tile) return i;
        return -1;
    }

    // Closed bridges get a red barrier; the hovered bridge is outlined.
    void DrawBridges(TownSim sim)
    {
        int w = sim.Map.Width; float p = Cam.Scale;
        int hover = HoverBridge >= 0 ? HoverBridge : BridgeAt(sim, Ui.Mouse);
        for (int i = 0; i < sim.BridgeCount; i++)
        {
            bool closed = sim.IsBridgeClosed(i);
            if (!closed && i != hover) continue;
            foreach (int t in sim.BridgeTiles(i))
            {
                var a = S(t % w, t / w);
                var r = new Rectangle(a.X, a.Y, p, p);
                if (closed)
                {
                    Raylib.DrawRectangleRec(r, new Color(200, 30, 30, 110));
                    Raylib.DrawLineEx(new Vector2(a.X, a.Y), new Vector2(a.X + p, a.Y + p), 2, new Color(255, 70, 70, 255));
                    Raylib.DrawLineEx(new Vector2(a.X + p, a.Y), new Vector2(a.X, a.Y + p), 2, new Color(255, 70, 70, 255));
                }
                if (i == hover) Raylib.DrawRectangleLinesEx(r, 2, Color.White);
            }
        }
    }

    // Stage 8b, O.4: a small ring (black edge, gold line) on the centre of an organic town.
    void DrawCentre(TownSim sim)
    {
        var p = S(sim.Map.CentreX + 0.5, sim.Map.CentreY + 0.5);
        float r = (float)Math.Clamp(Cam.Scale * 0.6, 4, 9);
        Raylib.DrawCircleLines((int)p.X, (int)p.Y, r + 1, Color.Black);
        Raylib.DrawCircleLines((int)p.X, (int)p.Y, r, Palette.WithAlpha(Palette.Gold, 0.85));
    }

    float NpcRadius => (float)Math.Min(10, 3 + (Cam.Zoom - 1) * 1.4);

    // Illness: a thin green-grey ring round a sick NPC's dot.
    static readonly Color SickRing = new(120, 160, 130, 255);

    // Stage 11: a green-yellow centre on a sick NPC's dot (Cfg.Contagion; an exposed NPC has no symptoms, so no mark), and a
    // tiny wobble above the right shoulder of an NPC that is drunk (Intox above 0.3, Cfg.Alcohol).
    static readonly Color SickCentre = new(190, 235, 60, 255), DrunkWobble = new(205, 140, 255, 240);

    void HealthMarks(TownSim sim, Npc n, Vector2 p, float r)
    {
        if (sim.Cfg.Contagion && n.HState == HealthState.Sick)
        {
            float rr = Math.Max(1.5f, r * 0.6f);
            Ui.Circle(p, rr + 1, Color.Black);
            Ui.Circle(p, rr, SickCentre);
        }
        if (sim.Cfg.Alcohol && n.Intox > 0.3)
        {
            float x0 = p.X + r + 2, y0 = p.Y - r - 4;
            float t = (float)Raylib.GetTime() * 6;
            var prev = new Vector2(x0, y0);
            for (int k = 1; k <= 4; k++)
            {
                var q = new Vector2(x0 + k * 2.2f, y0 + MathF.Sin(t + k * 1.6f) * 1.6f);
                Raylib.DrawLineEx(prev, q, 1.2f, DrunkWobble);
                prev = q;
            }
        }
    }

    // Stage 11.4 (Cfg.Strangers): a visiting stranger wears a travelling cloak, shown as a violet ring round its dot.
    static readonly Color CloakRing = new(190, 120, 255, 255);

    static void StrangerMark(Vector2 p, float r)
    {
        Raylib.DrawCircleLines((int)p.X, (int)p.Y, r + 3.5f, Color.Black);
        Raylib.DrawCircleLines((int)p.X, (int)p.Y, r + 3f, CloakRing);
    }

    // Stage 11.4 (Cfg.Bandits): the band while it is out, one dark-red marker showing its size; while it is on its way in,
    // a dashed line from it to the house it is after.
    static readonly Color BandRed = new(150, 22, 26, 255), BandLine = new(210, 60, 60, 210);

    void DrawBand(TownSim sim)
    {
        if (sim.ActiveBand is not TownSim.BandView b) return;
        var p = S(b.X + 0.5, b.Y + 0.5);
        if (p.X < X - 20 || p.Y < Y - 20 || p.X > X + W + 20 || p.Y > Y + H + 20) return;
        if (b.Phase == 0)
        {
            var door = sim.Map.Buildings[b.House];
            Ui.Dashed(p, S(door.DoorX + 0.5, door.DoorY + 0.5), 1.5f, BandLine, 4);
        }
        float rad = Math.Clamp(Cam.Scale * 0.45f, 5, 9);
        Ui.Circle(p, rad + 1, Color.Black);
        Ui.Circle(p, rad, BandRed);
        string count = TownSim.BandSize.ToString();
        int fs = (int)Math.Max(9, rad * 1.3f);
        Ui.Text(count, (int)(p.X - Raylib.MeasureText(count, fs) / 2f), (int)(p.Y - fs / 2f), fs, Color.White);
    }

    void DrawNpcs(TownSim sim, int selected, double alpha)
    {
        float a = (float)alpha, r = NpcRadius;
        bool detail = Cam.Zoom >= 2, names = Cam.Zoom >= 3;
        var people = sim.People;
        TrackPurchases(sim);
        for (int i = 0; i < people.Count; i++)
        {
            var n = people[i];
            if (!n.Alive || n.Inside >= 0) continue;
            var p = S(n.PrevX + (n.X - n.PrevX) * a + 0.5, n.PrevY + (n.Y - n.PrevY) * a + 0.5);
            _pos[i] = p;
            float hr = Math.Max(r + 3, 7);
            _hit[i] = new Rectangle(p.X - hr, p.Y - hr * 1.6f, hr * 2, hr * 2.6f);
            if (p.X < X - 20 || p.Y < Y - 20 || p.X > X + W + 20 || p.Y > Y + H + 20) continue;
            if (detail) { if (!DrawCart(sim, n, p, r)) { DrawRider(sim, n, p, r); Body(n, p, r); JobClothes(n, p, r); CraftPeople(sim, n, p, r); CarriedItems(sim, n, p, r); } } else Dot(n, p, r);
            HealthMarks(sim, n, p, r);
            if (n.IsStranger) StrangerMark(p, r);
            if (sim.Cfg.Illness && n.Sick) Raylib.DrawCircleLines((int)p.X, (int)p.Y, r + 1.5f, SickRing);
            if (detail)
            {
                float isz = 4 + (float)Cam.Zoom, iy = p.Y - r * 2.4f - 3;
                Icon(n.Activity, p.X - isz * 0.7f, iy, isz);
                Ui.Face(p.X + isz * 0.9f, iy, isz * 0.6f, n.Mood);
            }
            bool hurt = detail && n.Health < 99.5;
            if (hurt)
            {
                Raylib.DrawRectangle((int)p.X - 10, (int)(p.Y + r + 2), 20, 4, Color.Black);
                Raylib.DrawRectangle((int)p.X - 9, (int)(p.Y + r + 3), (int)(18 * Math.Clamp(n.Health / 100, 0, 1)), 2, n.Health > 50 ? Palette.Good : n.Health > 25 ? Palette.Gold : Palette.Bad);
            }
            if (names) { Label(n.Name, p.X, p.Y + r + (hurt ? 8 : 3), i == selected); HoverJob(n, p, r, hurt); }
            int qs = (int)Math.Clamp(10 + Cam.Zoom * 2, 12, 22), qy = (int)(p.Y - r * (detail ? 4.6f : 2.2f)) - 6;
            if (n.Wayfinding) Ui.Text("?", (int)p.X - 3, qy, qs, new Color(255, 150, 60, 255));
            // Working memory: an interruption made it forget why it came (shown for a short while, to the right of a wayfinding mark).
            if (sim.Cfg.WorkingMemory && n.ForgotAt >= 0 && sim.Tick - n.ForgotAt < 60)
                Ui.Text("?", (int)p.X + (n.Wayfinding ? 6 : -3), qy, qs, Palette.Gold);
        }
        DrawIndoors(sim);
        var s = _pos[selected];
        Raylib.DrawCircleLines((int)s.X, (int)s.Y, r + 4, Color.White);
        Raylib.DrawCircleLines((int)s.X, (int)s.Y, r + 5, Color.Black);
    }

    // Indoors: a packed grid of dots, or named rows when zoomed in far enough.
    void DrawIndoors(TownSim sim)
    {
        float p = Cam.Scale;
        foreach (var b in sim.Map.Buildings)
        {
            if (!b.Placed) continue;
            var occ = sim.Occupants(b.Id);
            if (occ.Count == 0) continue;
            var o = S(b.X + 1, b.Y + 1);
            float iw = (b.W - 2) * p, ih = (b.H - 2) * p;
            if (Cam.Zoom >= 3 && iw >= 56)
            {
                const int rowH = 11; float colW = 76;
                int cols = Math.Max(1, (int)(iw / colW)), rows = Math.Max(1, (int)(ih / rowH));
                for (int k = 0; k < occ.Count; k++)
                {
                    int cell = Math.Min(k, cols * rows - 1);
                    var n = _sel(sim, occ[k]);
                    var q = new Vector2(o.X + 4 + cell / rows * colW, o.Y + 4 + cell % rows * rowH);
                    _pos[occ[k]] = new Vector2(q.X + 3, q.Y + 5);
                    _hit[occ[k]] = new Rectangle(q.X - 2, q.Y - 1, colW - 4, rowH);
                    if (q.X < X - colW || q.Y < Y - 20 || q.X > X + W || q.Y > Y + H) continue;
                    Ui.Circle(_pos[occ[k]], 3, Palette.OfActivity(n.Activity));
                    HealthMarks(sim, n, _pos[occ[k]], 3);
                    if (n.IsStranger) StrangerMark(_pos[occ[k]], 3);
                    Ui.Text(n.Name, (int)q.X + 8, (int)q.Y, 10, Palette.Text);
                }
            }
            else
            {
                int step = (int)(5 + (Cam.Zoom - 1) * 2.5);
                int cols = Math.Max(1, (int)(iw / step)), rows = Math.Max(1, (int)(ih / step));
                for (int k = 0; k < occ.Count; k++)
                {
                    int cell = Math.Min(k, cols * rows - 1);
                    var q = new Vector2(o.X + step / 2f + cell % cols * step, o.Y + step / 2f + cell / cols * step);
                    _pos[occ[k]] = q;
                    _hit[occ[k]] = new Rectangle(q.X - step / 2f, q.Y - step / 2f, step, step);
                    if (q.X < X - 20 || q.Y < Y - 20 || q.X > X + W + 20 || q.Y > Y + H + 20) continue;
                    Dot(_sel(sim, occ[k]), q, step * 0.38f);
                    HealthMarks(sim, _sel(sim, occ[k]), q, step * 0.38f);
                    if (_sel(sim, occ[k]).IsStranger) StrangerMark(q, step * 0.38f);
                }
            }
        }
    }

    static Npc _sel(TownSim sim, int id) => sim.People[id];

    static readonly Color Skin = new(250, 222, 190, 255);

    // A small figure: body in the activity (or brain) color, a lighter head on top.
    void Body(Npc n, Vector2 p, float r)
    {
        var c = BodyColor(n);
        Ui.Circle(new Vector2(p.X, p.Y + r * 0.15f), r + 1, Color.Black);
        Ui.Circle(new Vector2(p.X, p.Y + r * 0.15f), r, c);
        var head = new Vector2(p.X, p.Y - r * 1.15f);
        Ui.Circle(head, r * 0.6f + 1, Color.Black);
        Ui.Circle(head, r * 0.6f, Skin);
    }

    Color BodyColor(Npc n) => Mode switch
    {
        ColorMode.Brain => Palette.Ramp(Math.Log2(n.Mem.Capacity / 8.0) / 7.0),
        ColorMode.Mood => Palette.OfMood(n.Mood),
        _ => Palette.OfActivity(n.Activity),
    };

    void Dot(Npc n, Vector2 p, float r)
    {
        Ui.Circle(p, r + 1, Color.Black);
        Ui.Circle(p, r, BodyColor(n));
    }

    static void Label(string s, float x, float y, bool selected)
    {
        int w = Raylib.MeasureText(s, 10);
        Raylib.DrawRectangle((int)(x - w / 2f) - 2, (int)y - 1, w + 4, 12, new Color(0, 0, 0, selected ? 200 : 120));
        Ui.Text(s, (int)(x - w / 2f), (int)y, 10, selected ? Palette.Gold : Palette.Text);
    }

    // Activity icons drawn from primitives; s is the icon size in pixels, (x, y) its centre.
    static void Icon(Activity a, float x, float y, float s)
    {
        switch (a)
        {
            case Activity.Sleeping:
                Ui.Text("zzz", (int)(x - s * 0.9f), (int)(y - s * 0.5f), (int)Math.Max(9, s * 1.3f), new Color(150, 180, 255, 255));
                break;
            case Activity.Working: // hammer
                Raylib.DrawLineEx(new Vector2(x - s * 0.4f, y + s * 0.5f), new Vector2(x + s * 0.3f, y - s * 0.3f), 2, new Color(170, 120, 70, 255));
                Raylib.DrawRectangle((int)(x - s * 0.1f), (int)(y - s * 0.6f), (int)(s * 0.8f), (int)(s * 0.4f), new Color(190, 190, 200, 255));
                break;
            case Activity.Eating: // bread loaf
                Raylib.DrawEllipse((int)x, (int)y, s * 0.7f, s * 0.45f, new Color(222, 170, 90, 255));
                Raylib.DrawEllipseLines((int)x, (int)y, s * 0.7f, s * 0.45f, new Color(120, 80, 30, 255));
                break;
            case Activity.Socialising: // cup
                Raylib.DrawRectangle((int)(x - s * 0.35f), (int)(y - s * 0.4f), (int)(s * 0.6f), (int)(s * 0.8f), new Color(240, 200, 90, 255));
                Raylib.DrawCircleLines((int)(x + s * 0.35f), (int)y, s * 0.25f, new Color(240, 200, 90, 255));
                break;
            case Activity.Shopping:
                Ui.Text("$", (int)(x - s * 0.3f), (int)(y - s * 0.6f), (int)Math.Max(9, s * 1.3f), Palette.Gold);
                break;
            case Activity.Hunting: // spear
                Raylib.DrawLineEx(new Vector2(x - s * 0.5f, y + s * 0.6f), new Vector2(x + s * 0.5f, y - s * 0.6f), 2, new Color(190, 150, 100, 255));
                Ui.Circle(new Vector2(x + s * 0.5f, y - s * 0.6f), 2.2f, new Color(230, 60, 50, 255));
                break;
            case Activity.Fleeing:
                Ui.Text("!!", (int)(x - s * 0.5f), (int)(y - s * 0.6f), (int)Math.Max(9, s * 1.3f), new Color(255, 255, 120, 255));
                break;
            case Activity.Resting:
                Ui.Text("~", (int)(x - s * 0.3f), (int)(y - s * 0.6f), (int)Math.Max(9, s * 1.3f), new Color(190, 150, 240, 255));
                break;
        }
    }

    // Thin lines from the selected NPC to its friends (green) and enemies (red).
    void DrawRelationLines(TownSim sim, Npc sel)
    {
        if (!sim.Cfg.Relations) return;
        var a = _pos[sel.Id];
        for (int o = 0; o < sim.People.Count; o++)
        {
            if (o == sel.Id || !sim.People[o].Alive) continue;
            bool fr = sim.IsFriend(sel, o);
            if (!fr && !sim.IsEnemy(sel, o)) continue;
            Raylib.DrawLineEx(a, _pos[o], 1, fr ? new Color(90, 200, 120, 120) : new Color(235, 90, 90, 120));
        }
    }

    // A line to the partner of a conversation the selected NPC had in the last 30 minutes.
    void DrawConversation(TownSim sim, Npc sel)
    {
        if (sel.TalkingWith < 0 || sim.Tick - sel.TalkTick > 30) return;
        var a = _pos[sel.Id]; var b = _pos[sel.TalkingWith];
        Raylib.DrawLineEx(a, b, 2, new Color(245, 90, 170, 230));
        Raylib.DrawCircleLines((int)b.X, (int)b.Y, NpcRadius + 4, new Color(245, 90, 170, 255));
    }

    // Speech bubbles: what an NPC heard in its last conversation. Always for the selected NPC and its partner,
    // for other outdoor NPCs only when zoomed in and the talk was recent. A bubble that would overlap one already drawn
    // is stacked above it, or skipped (and counted as "+n" at the speaker) when the stack would be too tall.
    void DrawBubbles(TownSim sim, int selected)
    {
        var sel = sim.People[selected];
        int shown = 0;
        var boxes = new List<Rectangle>();
        int skipped = 0; Vector2 skipAt = default;
        // The main bubbles first so they always win their place.
        for (int pass = 0; pass < 2; pass++)
            for (int i = 0; i < sim.People.Count; i++)
            {
                var n = sim.People[i];
                if (!n.Alive || n.TalkTick < 0) continue;
                int age = sim.Tick - n.TalkTick;
                bool main = i == selected || i == sel.TalkingWith && sim.Tick - sel.TalkTick <= 30;
                if (main != (pass == 0)) continue;
                if (!(main ? age <= 30 : Cam.Zoom >= 3 && age <= 5 && n.Inside < 0 && shown < 12)) continue;
                var p = _pos[i];
                if (p.X < X || p.Y < Y || p.X > X + W || p.Y > Y + H) continue;
                if (!main) shown++;
                string text = BubbleText(n);
                float by = p.Y - NpcRadius * (Cam.Zoom >= 2 ? 3.6f : 1.4f) - 22;
                int w = Raylib.MeasureText(text, 10) + 10;
                int guard = 0;
                bool placed = false;
                while (guard++ < 3)
                {
                    var box = new Rectangle(p.X - w / 2f, by - 12, w, 16);
                    Rectangle? hit = null;
                    foreach (var o in boxes) if (Raylib.CheckCollisionRecs(box, o)) { hit = o; break; }
                    if (hit is null) { boxes.Add(box); DrawBubble(p.X, by, text); placed = true; break; }
                    by = hit.Value.Y - 4;   // stack above the one in the way
                }
                if (!placed && main) { DrawBubble(p.X, by, text); }   // the selected NPC's bubble always shows
                else if (!placed) { if (skipped++ == 0) skipAt = p; }
            }
        if (skipped > 0) Ui.Text($"+{skipped}", (int)skipAt.X + 6, (int)skipAt.Y - 16, 11, Palette.Gold);
    }

    static void DrawBubble(float x, float y, string text)
    {
        int w = Raylib.MeasureText(text, 10) + 10;
        var r = new Rectangle(x - w / 2f, y - 12, w, 16);
        Raylib.DrawRectangleRounded(r, 0.4f, 4, new Color(250, 250, 245, 235));
        Raylib.DrawTriangle(new Vector2(x - 4, y + 3.5f), new Vector2(x, y + 9), new Vector2(x + 4, y + 3.5f), new Color(250, 250, 245, 235));
        Ui.Text(text, (int)r.X + 5, (int)y - 9, 10, new Color(30, 30, 40, 255));
    }

    // "Bakery had goods at 16:33", cut out of the Talked event; cached until the NPC talks again.
    string BubbleText(Npc n)
    {
        if (_bubbleTick[n.Id] == n.TalkTick) return _bubble[n.Id]!;
        _bubbleTick[n.Id] = n.TalkTick;
        string text = "chatting";
        for (int k = 0; k < n.LogCount; k++)
        {
            var e = n.RecentEvent(k);
            if (e.Kind != EventKind.Talked || e.Tick != n.TalkTick) continue;
            int i = e.Text.IndexOf("heard ", StringComparison.Ordinal);
            if (i >= 0)
            {
                string rest = e.Text.Substring(i + 6);
                int d = rest.IndexOf(" (day", StringComparison.Ordinal);
                text = "heard: " + (d >= 0 ? rest.Substring(0, d) : rest);
            }
            break;
        }
        _bubble[n.Id] = text;
        return text;
    }

    /// <summary>Pulsing highlight of a building or an NPC (hovered memory rows, clicked events). Draw last.</summary>
    public void DrawHighlights(TownSim sim, int building, int npc, double wall)
    {
        float pulse = 0.6f + 0.4f * (float)Math.Sin(wall * 8);
        var col = new Color(255, 255, 255, (int)(255 * pulse));
        Raylib.BeginScissorMode(X, Y, W, H);
        if (building >= 0)
        {
            var r = BuildingRect(sim.Map.Buildings[building], 3);
            Raylib.DrawRectangleRec(r, new Color(255, 255, 255, 40));
            Raylib.DrawRectangleLinesEx(r, 3, col);
        }
        if (npc >= 0 && sim.People[npc].Alive)
        {
            var p = _pos[npc];
            Raylib.DrawCircleLines((int)p.X, (int)p.Y, NpcRadius + 6, col);
            Raylib.DrawCircleLines((int)p.X, (int)p.Y, NpcRadius + 7, col);
        }
        Raylib.EndScissorMode();
    }

    public static readonly string[] MoodNames = { "joyful", "content", "calm", "tired", "sad", "frustrated", "anxious" };
    static readonly string[] LegendNames = { "walking", "sleeping", "resting", "working", "eating", "shopping", "socialising", "hunting", "fleeing" };

    const string HintText = "wheel zoom, right-drag pan, F follow, 0 fit, M feelings, B brain map, G plaza, E cemetery, I church, T tavern, Z NPC, H help";
    static void DrawHints(int x, int y) => Ui.Text(HintText, x, y, 12, Palette.Dim);

    public void DrawLegend(TownSim sim, int x, int y)
    {
        if (Mode == ColorMode.Mood)
        {
            int mx = x;
            for (int i = 0; i < 7; i++)
            {
                Ui.Face(mx + 6, y + 6, 6, (Mood)i);
                Ui.Text(MoodNames[i], mx + 16, y, 12, Palette.Text);
                mx += 24 + Raylib.MeasureText(MoodNames[i], 12);
            }
            DrawHints(x, y + 18);
            return;
        }
        if (Mode == ColorMode.Brain)
        {
            Ui.Text("brain size:", x, y, 12, Palette.Dim);
            for (int i = 0; i < 100; i++) Raylib.DrawRectangle(x + 70 + i, y, 1, 12, Palette.Ramp(i / 99.0));
            Ui.Text("8", x + 70, y + 14, 10, Palette.Dim);
            Ui.Text("1024 slots", x + 140, y + 14, 10, Palette.Dim);
            DrawHints(x, y + 30);
            return;
        }
        var names = LegendNames;
        int cx = x;
        for (int i = 0; i < names.Length; i++)
        {
            Raylib.DrawCircle(cx + 5, y + 6, 4, Palette.OfActivity((Activity)i));
            Ui.Text(names[i], cx + 13, y, 12, Palette.Text);
            cx += 20 + Raylib.MeasureText(names[i], 12);
        }
        cx += 14;
        string[] sp = { "deer", "boar", "wolf" };
        for (int i = 0; i < 3; i++)
        {
            Raylib.DrawCircle(cx + 5, y + 6, 4, Palette.OfSpecies((Species)i));
            Ui.Text(sp[i], cx + 13, y, 12, Palette.Text);
            cx += 20 + Raylib.MeasureText(sp[i], 12);
        }
        string[] ck = { "alarm", "hunt", "position", "help" };
        for (int i = 0; i < 4; i++)
        {
            Raylib.DrawCircleLines(cx + 14, y + 6, 5, Palette.OfCall((CallKind)i));
            Ui.Text(ck[i] + " call", cx + 22, y, 12, Palette.Text);
            cx += 34 + Raylib.MeasureText(ck[i] + " call", 12);
        }
        Ui.Text($"zoom {Cam.Zoom:0.0}x", cx + 10, y, 12, Palette.Dim);
        y += 15;
        DrawHints(x, y);
        // Stage 11.4: the outsiders' marks go on the hint row, after the hints, and only when their switches are on.
        cx = x + Raylib.MeasureText(HintText, 12) + 20;
        if (sim.Cfg.Strangers)
        {
            const string stranger = "stranger";
            Raylib.DrawCircleLines(cx + 5, y + 6, 6, CloakRing);
            Ui.Text(stranger, cx + 16, y, 12, Palette.Text);
            cx += 26 + Raylib.MeasureText(stranger, 12);
        }
        if (sim.Cfg.Bandits)
        {
            const string band = "bandits (n = size, dashed = coming)";
            Ui.Circle(new Vector2(cx + 5, y + 6), 5, BandRed);
            Ui.Text(band, cx + 16, y, 12, Palette.Text);
        }
    }
}
