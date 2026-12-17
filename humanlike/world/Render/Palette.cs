using System.Numerics;
using Raylib_cs;

namespace HumanLikeWorld.Render;

/// <summary>Colors and small drawing helpers shared by all views.</summary>
public static class Palette
{
    public static readonly Color Background = new(18, 20, 26, 255);
    public static readonly Color MapBack = new(26, 30, 38, 255);
    public static readonly Color PanelBack = new(24, 27, 34, 255);
    public static readonly Color Text = new(225, 228, 235, 255);
    public static readonly Color Dim = new(130, 138, 152, 255);
    public static readonly Color Good = new(90, 200, 120, 255);
    public static readonly Color Bad = new(235, 90, 90, 255);
    public static readonly Color Gold = new(255, 205, 60, 255);
    public static readonly Color BarBack = new(48, 52, 62, 255);

    static readonly Color[] Species =
    {
        new(230, 25, 75, 255), new(60, 180, 75, 255), new(255, 225, 25, 255), new(67, 99, 216, 255),
        new(245, 130, 48, 255), new(145, 30, 180, 255), new(70, 240, 240, 255), new(240, 50, 230, 255),
        new(188, 246, 12, 255), new(250, 190, 190, 255), new(0, 128, 128, 255), new(154, 99, 36, 255),
    };

    static readonly Color[] Viridis =
    {
        new(68, 1, 84, 255), new(59, 82, 139, 255), new(33, 145, 140, 255), new(94, 201, 98, 255), new(253, 231, 37, 255),
    };

    public static Color SpeciesColor(int s) => Species[s % Species.Length];

    /// <summary>Viridis ramp, t in [0, 1].</summary>
    public static Color Ramp(double t)
    {
        t = Math.Clamp(t, 0, 1) * (Viridis.Length - 1);
        int i = Math.Min((int)t, Viridis.Length - 2);
        float f = (float)(t - i);
        var a = Viridis[i]; var b = Viridis[i + 1];
        return new Color((int)(a.R + (b.R - a.R) * f), (int)(a.G + (b.G - a.G) * f), (int)(a.B + (b.B - a.B) * f), 255);
    }

    public static Color WithAlpha(Color c, double alpha) => new(c.R, c.G, c.B, (int)(Math.Clamp(alpha, 0, 1) * 255));

    public static Color Mix(Color c, Color to, double f) => new(
        (int)(c.R + (to.R - c.R) * f), (int)(c.G + (to.G - c.G) * f), (int)(c.B + (to.B - c.B) * f), c.A);
}

/// <summary>Tiny immediate-mode drawing helpers.</summary>
public static class Ui
{
    public static void Text(string s, int x, int y, int size, Color c) => Raylib.DrawText(s, x, y, size, c);

    public static void Bar(int x, int y, int w, int h, double frac, Color fill)
    {
        Raylib.DrawRectangle(x, y, w, h, Palette.BarBack);
        Raylib.DrawRectangle(x, y, (int)(w * Math.Clamp(frac, 0, 1)), h, fill);
    }

    public static void Dashed(Vector2 a, Vector2 b, float thick, Color c, float dash = 6)
    {
        var d = b - a; float len = d.Length();
        if (len < 1) return;
        d /= len;
        for (float t = 0; t < len; t += dash * 2)
            Raylib.DrawLineEx(a + d * t, a + d * Math.Min(t + dash, len), thick, c);
    }
}
