using System.Numerics;
using Raylib_cs;
using Town.Sim;

namespace Town.Render;

// Packet 17.6: herds on the pastures as simple icons (the user: "na razie taka wizualizacja prosta"):
// sheep white, cow spotted, pig pink, hen small and yellow. At most 10 icons per kind; positions come from a hash of the
// pasture, the kind and the index, with a slow drift. No allocations per frame.
public sealed partial class MapView
{
    static readonly Color SheepWhite = new(244, 244, 238, 255), SheepHead = new(60, 56, 54, 255), CowWhite = new(236, 232, 224, 255),
        CowSpot = new(45, 38, 36, 255), PigPink = new(240, 150, 165, 255), HenYellow = new(250, 212, 60, 255), HenBeak = new(235, 120, 40, 255);

    void DrawHerds(TownSim sim)
    {
        float p = Cam.Scale, u = Math.Max(2f, p * 0.45f), t = (float)Raylib.GetTime();
        var v = Cam.Visible();
        foreach (var h in sim.Herds)
        {
            var b = sim.Map.Buildings[h.Building];
            if (!b.Placed || b.X + b.W < v.X0 || b.X > v.X0 + v.W || b.Y + b.H < v.Y0 || b.Y > v.Y0 + v.H) continue;
            for (int k = 0; k < 4; k++)
            {
                int cnt = Math.Min(h.N[k], 10);
                for (int i = 0; i < cnt; i++)
                {
                    uint hs = unchecked((uint)(b.Id * 73856093) ^ (uint)(k * 19349663) ^ (uint)(i * 83492791));
                    hs ^= hs >> 13; hs *= 0x5bd1e995; hs ^= hs >> 15;
                    float rx = (hs & 1023) / 1024f, ry = ((hs >> 10) & 1023) / 1024f, ph = ((hs >> 20) & 255) * 0.1f;
                    double ux = b.X + 1.5 + rx * Math.Max(1, b.W - 3) + (p >= 3 ? MathF.Sin(t * 0.3f + ph) * 0.35f : 0);
                    double uy = b.Y + 1.5 + ry * Math.Max(1, b.H - 3) + (p >= 3 ? MathF.Cos(t * 0.27f + ph) * 0.25f : 0);
                    var s = S(ux, uy);
                    DrawStock((Stock4)k, s, u, (hs & 1) == 0 ? 1 : -1);
                }
            }
        }
    }

    static void DrawStock(Stock4 kind, Vector2 s, float u, int face)
    {
        int cx = (int)s.X, cy = (int)s.Y;
        switch (kind)
        {
            case Stock4.Sheep:
                Raylib.DrawEllipse(cx, cy, u * 1.0f, u * 0.75f, SheepWhite);
                Raylib.DrawCircle((int)(cx + face * u * 0.95f), cy - (int)(u * 0.1f), Math.Max(1f, u * 0.38f), SheepHead);
                break;
            case Stock4.Cow:
                Raylib.DrawEllipse(cx, cy, u * 1.3f, u * 0.85f, CowWhite);
                Raylib.DrawCircle((int)(cx - face * u * 0.4f), (int)(cy - u * 0.2f), Math.Max(1f, u * 0.32f), CowSpot);
                Raylib.DrawCircle((int)(cx + face * u * 0.25f), (int)(cy + u * 0.25f), Math.Max(1f, u * 0.28f), CowSpot);
                Raylib.DrawCircle((int)(cx + face * u * 1.25f), cy, Math.Max(1f, u * 0.4f), CowSpot);
                break;
            case Stock4.Pig:
                Raylib.DrawEllipse(cx, cy, u * 1.0f, u * 0.7f, PigPink);
                Raylib.DrawCircle((int)(cx + face * u * 0.95f), cy, Math.Max(1f, u * 0.38f), PigPink);
                Raylib.DrawCircle((int)(cx + face * u * 1.25f), cy, Math.Max(0.8f, u * 0.14f), new Color(200, 100, 120, 255));
                break;
            default:
                Raylib.DrawCircle(cx, cy, Math.Max(1.2f, u * 0.42f), HenYellow);
                Raylib.DrawCircle((int)(cx + face * u * 0.45f), cy, Math.Max(0.8f, u * 0.14f), HenBeak);
                break;
        }
    }
}
