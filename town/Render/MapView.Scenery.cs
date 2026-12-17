using System.Numerics;
using Raylib_cs;
using Town.Sim;

namespace Town.Render;

/// Packet 13.11: seasons, river banks and ripples, garden look (all baked hourly), night lights (per frame, buildings and a few lamps only).
public sealed partial class MapView
{
    // Own colours (not in Palette.cs).
    static readonly Color SnowWhite = new(240, 244, 250, 255), AutumnLeaf = new(196, 104, 40, 255), AutumnGrass = new(150, 140, 70, 255),
        SummerGold = new(232, 188, 52, 255), BankSand = new(214, 192, 130, 255), RippleLight = new(150, 200, 235, 255),
        WinterWater = new(40, 70, 120, 255), HedgeGreen = new(52, 112, 50, 255), HedgeDark = new(36, 84, 38, 255),
        SoilBrown = new(110, 78, 50, 255), CropGreen = new(110, 170, 70, 255), RailWood = new(150, 108, 64, 255);

    Season _season; Town.Sim.Map? _gardenMap; bool[]? _gardenIn;   // tiles inside a garden, computed once per map

    /// <summary>Season colour of a baked tile (spring is the default look).</summary>
    static Color SeasonTint(Color c, Town.Sim.Tile t, Season s)
    {
        switch (s)
        {
            case Season.Winter:
                return t switch
                {
                    Town.Sim.Tile.Grass or Town.Sim.Tile.Field => Palette.Mix(c, SnowWhite, 0.65),
                    Town.Sim.Tile.Tree => Palette.Mix(c, SnowWhite, 0.3),
                    Town.Sim.Tile.Rock => Palette.Mix(c, SnowWhite, 0.2),
                    Town.Sim.Tile.Water => Palette.Mix(c, WinterWater, 0.6),
                    _ => c,
                };
            case Season.Autumn:
                return t switch
                {
                    Town.Sim.Tile.Tree => Palette.Mix(c, AutumnLeaf, 0.65),
                    Town.Sim.Tile.Grass => Palette.Mix(c, AutumnGrass, 0.3),
                    _ => c,
                };
            case Season.Summer:
                return t == Town.Sim.Tile.Field ? Palette.Mix(c, SummerGold, 0.55) : c;
            default: return c;
        }
    }

    static bool Near(Town.Sim.Map m, int x, int y, Town.Sim.Tile t)
        => (uint)x < (uint)m.Width && (uint)y < (uint)m.Height && m[x, y] == t;

    /// <summary>A sandy bank on grass next to water.</summary>
    static bool IsBank(Town.Sim.Map m, int x, int y)
        => Near(m, x - 1, y, Town.Sim.Tile.Water) || Near(m, x + 1, y, Town.Sim.Tile.Water) || Near(m, x, y - 1, Town.Sim.Tile.Water) || Near(m, x, y + 1, Town.Sim.Tile.Water);

    /// <summary>Lighter ripples on water, a slowly moving pattern by game hour.</summary>
    static double RippleAt(int tx, int ty, int hour)
    {
        double a = Math.Sin(tx * 0.9 + ty * 0.45 + hour * 0.7), b = Math.Sin(ty * 1.3 - tx * 0.35 + hour * 0.4);
        return a * b;
    }

    /// <summary>Marks grass tiles that lie inside a fenced garden: fences in at least 3 of 4 directions within 6 tiles.</summary>
    void EnsureGardenMask(Town.Sim.Map map)
    {
        if (_gardenMap == map && _gardenIn != null) return;
        _gardenMap = map; _gardenIn = new bool[map.Width * map.Height];
        for (int y = 0; y < map.Height; y++)
            for (int x = 0; x < map.Width; x++)
            {
                if (map[x, y] != Town.Sim.Tile.Grass) continue;
                int hits = 0;
                hits += Ray(map, x, y, 1, 0) + Ray(map, x, y, -1, 0) + Ray(map, x, y, 0, 1) + Ray(map, x, y, 0, -1);
                if (hits >= 3) _gardenIn[y * map.Width + x] = true;
            }
    }

    static int Ray(Town.Sim.Map m, int x, int y, int dx, int dy)
    {
        for (int i = 1; i <= 6; i++)
        {
            int xx = x + dx * i, yy = y + dy * i;
            if ((uint)xx >= (uint)m.Width || (uint)yy >= (uint)m.Height) return 0;
            var t = m[xx, yy];
            if (t == Town.Sim.Tile.Fence) return 1;
            if (t != Town.Sim.Tile.Grass) return 0;
        }
        return 0;
    }

    static readonly Color SeedlingGreen = new(150, 205, 95, 255), StumpBrown = new(120, 78, 40, 255);
    TownSim? _bakeSim;   // the simulation of the bake in progress (set by RebuildTiles)

    /// <summary>Hourly bake of the scenery on one tile; returns true when it drew the tile itself (fence, garden soil).</summary>
    bool BakeSceneryTile(Town.Sim.Map map, int tx, int ty, Town.Sim.Tile t, Color c, int j, int hour)
    {
        float px = BakePx, x0 = tx * px, y0 = ty * px;
        Color J(Color k) => new(Math.Clamp(k.R + j, 0, 255), Math.Clamp(k.G + j, 0, 255), Math.Clamp(k.B + j, 0, 255), 255);
        if (t == Town.Sim.Tile.Fence)
        {
            // thin wooden rails along the fence line, a post in the middle; hedge look would hide the gap, rails keep it readable
            var grass = Palette.OfTile(Town.Sim.Tile.Grass);
            Raylib.DrawRectangleRec(new Rectangle(x0, y0, px, px), J(SeasonTint(grass, Town.Sim.Tile.Grass, _season)));
            bool horiz = Near(map, tx - 1, ty, Town.Sim.Tile.Fence) || Near(map, tx + 1, ty, Town.Sim.Tile.Fence);
            bool vert = Near(map, tx, ty - 1, Town.Sim.Tile.Fence) || Near(map, tx, ty + 1, Town.Sim.Tile.Fence);
            float th = Math.Max(1, px * 0.12f);
            if (horiz || !vert)
            {
                Raylib.DrawRectangleRec(new Rectangle(x0, y0 + px * 0.3f, px, th), RailWood);
                Raylib.DrawRectangleRec(new Rectangle(x0, y0 + px * 0.6f, px, th), RailWood);
            }
            if (vert)
            {
                Raylib.DrawRectangleRec(new Rectangle(x0 + px * 0.3f, y0, th, px), RailWood);
                Raylib.DrawRectangleRec(new Rectangle(x0 + px * 0.6f, y0, th, px), RailWood);
            }
            Raylib.DrawRectangleRec(new Rectangle(x0 + px * 0.4f, y0 + px * 0.2f, px * 0.2f, px * 0.6f), Palette.Mix(RailWood, Color.Black, 0.35));
            return true;
        }
        if (_gardenIn != null && t == Town.Sim.Tile.Grass && _gardenIn[ty * map.Width + tx])
        {
            // tilled rows: soil with a green crop line every other row (snow covers it in winter via the season tint of c)
            Raylib.DrawRectangleRec(new Rectangle(x0, y0, px, px), J(_season == Season.Winter ? Palette.Mix(SoilBrown, SnowWhite, 0.45) : SoilBrown));
            for (int r = 0; r < 3; r++)
            {
                float ry = y0 + px * (0.1f + r * 0.32f);
                bool wint = _season == Season.Winter;
                var crop = wint ? Palette.Mix(CropGreen, SnowWhite, 0.7) : CropGreen;
                Raylib.DrawRectangleRec(new Rectangle(x0 + px * 0.05f, ry, px * 0.9f, Math.Max(1, px * 0.14f)), crop);
            }
            return true;
        }
        if (_bakeSim is { Cfg.LivingForest: true, Biomass: { } bm })   // packet 17.6: tree shade by biomass, stumps
        {
            if (t == Town.Sim.Tile.Tree)
            {
                // seedling (0.3) pale and yellowish green, mature forest (1) the dark palette colour
                double f = Math.Clamp((bm[ty * map.Width + tx] - 0.3) / 0.7, 0, 1);
                Raylib.DrawRectangleRec(new Rectangle(x0, y0, px, px), J(Palette.Mix(Palette.Mix(c, SeedlingGreen, 0.65), Palette.Mix(c, Color.Black, 0.2), f)));
                return true;
            }
            if (t == Town.Sim.Tile.Grass && _bakeSim.IsStump(tx, ty))
            {
                Raylib.DrawRectangleRec(new Rectangle(x0, y0, px, px), J(c));
                Raylib.DrawCircle((int)(x0 + px * 0.5f), (int)(y0 + px * 0.5f), Math.Max(1.5f, px * 0.2f), StumpBrown);
                return true;
            }
        }
        if (t == Town.Sim.Tile.Water)
        {
            double r = RippleAt(tx, ty, hour);
            if (r > 0.55)
            {
                Raylib.DrawRectangleRec(new Rectangle(x0, y0, px, px), J(c));
                var rc = Palette.Mix(c, RippleLight, 0.45);
                Raylib.DrawRectangleRec(new Rectangle(x0 + px * 0.15f, y0 + px * 0.45f, px * 0.7f, Math.Max(1, px * 0.1f)), rc);
                return true;
            }
        }
        return false;
    }

    // ---------------------------------------------------------------- per frame

    /// <summary>Garden-side per-frame scenery, drawn right after the roofs: snow caps on roofs in winter. (Gardens themselves are baked.)</summary>
    void DrawScenery(TownSim sim, double light)
    {
        if (!sim.Cfg.Seasons || sim.Season != Season.Winter) return;
        foreach (var b in sim.Map.Buildings)
        {
            if (!b.Placed || b.Kind is BuildingKind.Cemetery or BuildingKind.Church or BuildingKind.Plot or BuildingKind.Lot or BuildingKind.Farm) continue;
            var a = S(b.X + 1, b.Y + 1); float p = Cam.Scale;
            var r = new Rectangle(a.X, a.Y, Math.Max(1, b.W - 2) * p, Math.Max(1, b.H - 2) * p);
            Raylib.DrawRectangleRec(r, new Color(240, 244, 252, 110));
            Raylib.DrawRectangle((int)r.X, (int)r.Y, (int)r.Width, (int)Math.Max(1, p * 0.35f), new Color(255, 255, 255, 150));
        }
    }

    /// <summary>Night lights, drawn after the night darkening: lit windows of occupied houses, tavern glow, plaza lamps.</summary>
    void DrawNightLights(TownSim sim, double light)
    {
        double night = Math.Clamp((0.85 - light) / 0.4, 0, 1);
        if (night <= 0.02) return;
        int hour = sim.Tick % TownClock.TicksPerDay / 60;
        float p = Cam.Scale;
        var v = Cam.Visible();
        byte na = (byte)(255 * night);
        Raylib.BeginBlendMode(BlendMode.Additive);
        foreach (var b in sim.Map.Buildings)
        {
            if (!b.Placed || b.X + b.W < v.X0 || b.X > v.X0 + v.W || b.Y + b.H < v.Y0 || b.Y > v.Y0 + v.H) continue;
            bool tavernOpen = b.Kind == BuildingKind.Tavern && (hour >= 17 || hour < 2);
            bool lit = tavernOpen || (b.Kind == BuildingKind.House && sim.Occupants(b.Id).Count > 0);
            if (!lit) continue;
            var a = S(b.X + 1, b.Y + 1);
            float rw = Math.Max(1, b.W - 2) * p, rh = Math.Max(1, b.H - 2) * p;
            if (tavernOpen)
            {
                var ctr = new Vector2(a.X + rw / 2, a.Y + rh / 2);
                Raylib.DrawCircleGradient(ctr, Math.Max(rw, rh) * 0.9f, new Color(255, 170, 70, (int)(110 * night)), new Color(255, 170, 70, 0));
            }
            if (p < 3) continue;
            float ws = Math.Max(2, p * 0.4f);
            int n = Math.Clamp(b.W / 3, 1, 3);
            for (int i = 0; i < n; i++)
            {
                float wx = a.X + rw * (i + 0.5f) / n - ws / 2, wy = a.Y + rh - ws * 1.6f;
                Raylib.DrawRectangle((int)wx, (int)wy, (int)ws, (int)ws, new Color((byte)255, (byte)200, (byte)90, na));
            }
        }
        // plaza lamps: four posts around the centre, each with a soft warm circle
        int cx = sim.Map.CentreX, cy = sim.Map.CentreY;
        Span<(int, int)> lamps = stackalloc (int, int)[] { (cx - 5, cy - 4), (cx + 5, cy - 4), (cx - 5, cy + 4), (cx + 5, cy + 4), (cx, cy) };
        foreach (var (lx, ly) in lamps)
        {
            if (!sim.Map.InPlaza(lx, ly)) continue;
            var s = S(lx + 0.5, ly + 0.5);
            Raylib.DrawCircleGradient(s, p * 3.2f, new Color(255, 205, 110, (int)(95 * night)), new Color(255, 205, 110, 0));
            Raylib.DrawCircle((int)s.X, (int)s.Y, Math.Max(1.5f, p * 0.22f), new Color((byte)255, (byte)230, (byte)150, na));
        }
        Raylib.EndBlendMode();
    }
}
