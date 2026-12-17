using System.Numerics;
using Raylib_cs;
using Town.Sim;

namespace Town.Render;

/// <summary>Colors shared by all views.</summary>
public static class Palette
{
    public static readonly Color Background = new(18, 20, 26, 255);
    public static readonly Color PanelBack = new(24, 27, 34, 255);
    public static readonly Color Text = new(225, 228, 235, 255);
    public static readonly Color Dim = new(130, 138, 152, 255);
    public static readonly Color Good = new(90, 200, 120, 255);
    public static readonly Color Bad = new(235, 90, 90, 255);
    public static readonly Color Gold = new(255, 205, 60, 255);
    public static readonly Color BarBack = new(48, 52, 62, 255);
    public static readonly Color Water = new(45, 100, 175, 255);

    static readonly Color[] TileColors =
    {
        new(76, 132, 72, 255),   // Grass
        new(158, 148, 128, 255), // Road
        new(46, 98, 172, 255),   // Water
        new(150, 105, 62, 255),  // Bridge
        new(28, 82, 42, 255),    // Tree
        new(122, 122, 128, 255), // Rock
        new(112, 82, 50, 255),   // Fence
        new(92, 72, 62, 255),    // Wall
        new(196, 176, 146, 255), // Floor
        new(235, 195, 95, 255),  // Door
        new(218, 188, 84, 255),  // Field
    };

    static readonly Color[] ActivityColors =
    {
        new(235, 235, 240, 255), // Walking
        new(70, 100, 230, 255),  // Sleeping
        new(160, 110, 220, 255), // Resting
        new(245, 140, 50, 255),  // Working
        new(90, 210, 110, 255),  // Eating
        new(250, 220, 60, 255),  // Shopping
        new(245, 90, 170, 255),  // Socialising
        new(200, 60, 40, 255),   // Hunting
        new(255, 255, 120, 255), // Fleeing
    };

    static readonly Color[] Viridis =
    {
        new(68, 1, 84, 255), new(59, 82, 139, 255), new(33, 145, 140, 255), new(94, 201, 98, 255), new(253, 231, 37, 255),
    };

    /// <summary>Roof colour of a building kind (stage 13.3).</summary>
    public static Color RoofOf(BuildingKind k) => k switch
    {
        BuildingKind.House => new Color(160, 80, 60, 255),
        BuildingKind.Bakery => new Color(215, 150, 70, 255),
        BuildingKind.Market => new Color(60, 150, 140, 255),
        BuildingKind.Tavern => new Color(120, 70, 150, 255),
        BuildingKind.Farm => new Color(150, 120, 60, 255),
        BuildingKind.Workshop => new Color(90, 100, 115, 255),
        BuildingKind.Bank => new Color(60, 100, 70, 255),
        BuildingKind.Guardhouse => new Color(50, 70, 140, 255),
        BuildingKind.Yard => new Color(110, 85, 55, 255),
        BuildingKind.Granary => new Color(175, 140, 80, 255),
        BuildingKind.ForagerHut => new Color(95, 120, 70, 255),
        _ => new Color(120, 120, 120, 255),
    };

    public static Color OfTile(Tile t) => TileColors[(int)t];
    static readonly Color[] MoodColors =
    {
        new(255, 214, 60, 255),  // Joyful
        new(110, 205, 110, 255), // Content
        new(100, 190, 225, 255), // Calm
        new(160, 145, 190, 255), // Tired
        new(70, 105, 215, 255),  // Sad
        new(232, 70, 60, 255),   // Frustrated
        new(245, 150, 50, 255),  // Anxious
    };

    static readonly Color[] SpeciesColors = { new(208, 164, 106, 255), new(110, 84, 70, 255), new(160, 162, 172, 255) };
    static readonly Color[] CallColors = { new(255, 150, 40, 255), new(235, 60, 50, 255), new(230, 230, 230, 255), new(240, 60, 200, 255) };
    public static Color OfSpecies(Species s) => SpeciesColors[(int)s];
    public static Color OfCall(CallKind k) => CallColors[(int)k];
    public static Color OfMood(Mood m) => MoodColors[(int)m];
    public static Color OfActivity(Activity a) => ActivityColors[(int)a];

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

    /// <summary>A filled circle like Raylib.DrawCircleV, but with only as many segments as the radius needs
    /// (edge within about 0.1 px of a true circle, 12..36; DrawCircleV always uses 36, which dominates the cost of small dots).</summary>
    public static void Circle(Vector2 c, float r, Color col)
    {
        int seg = r <= 1.5f ? 12 : Math.Clamp((int)MathF.Ceiling(MathF.PI / MathF.Acos(1 - 0.1f / r)), 12, 36);
        Raylib.DrawCircleSector(c, r, 0, 360, seg, col);
    }

    public static void Bar(int x, int y, int w, int h, double frac, Color fill)
    {
        Raylib.DrawRectangle(x, y, w, h, Palette.BarBack);
        Raylib.DrawRectangle(x, y, (int)(w * Math.Clamp(frac, 0, 1)), h, fill);
    }

    public static void Dashed(Vector2 a, Vector2 b, float thick, Color c, float dash = 5)
    {
        var d = b - a; float len = d.Length();
        if (len < 1) return;
        d /= len;
        for (float t = 0; t < len; t += dash * 2)
            Raylib.DrawLineEx(a + d * t, a + d * Math.Min(t + dash, len), thick, c);
    }

    public static string Clock(int minuteOfDay) => $"{minuteOfDay / 60:00}:{minuteOfDay % 60:00}";
    public static string When(int tick) => $"d{tick / TownClock.TicksPerDay + 1} {Clock(tick % TownClock.TicksPerDay)}";

    // Per-frame mouse state. Widgets consume the click so that the map below does not also react to it.
    public static Vector2 Mouse;
    public static bool Pressed, Consumed;
    public static float Wheel;

    public static void BeginFrame()
    {
        Mouse = Raylib.GetMousePosition();
        Pressed = Raylib.IsMouseButtonPressed(MouseButton.Left);
        Wheel = Raylib.GetMouseWheelMove();
        Consumed = false;
    }

    public static bool Hover(Rectangle r) => Raylib.CheckCollisionPointRec(Mouse, r);

    /// <summary>Takes the click if it lands on r.</summary>
    public static bool Click(Rectangle r)
    {
        if (!Pressed || Consumed || !Hover(r)) return false;
        Consumed = true;
        return true;
    }

    public static bool Button(Rectangle r, string label, bool active, int size = 12)
    {
        bool hot = Hover(r);
        var back = active ? new Color(70, 110, 190, 255) : hot ? new Color(62, 68, 84, 255) : new Color(42, 46, 58, 255);
        Raylib.DrawRectangleRec(r, back);
        Raylib.DrawRectangleLinesEx(r, 1, active ? new Color(150, 190, 255, 255) : new Color(70, 76, 92, 255));
        int w = Raylib.MeasureText(label, size);
        Text(label, (int)(r.X + (r.Width - w) / 2), (int)(r.Y + (r.Height - size) / 2), size, active ? Color.White : Palette.Text);
        return Click(r);
    }

    public static void LabeledBar(string label, int x, int y, int w, double frac, Color c, string value)
    {
        Text(label, x, y, 11, Palette.Dim);
        Bar(x + 52, y + 1, w - 112, 10, frac, c);
        Text(value, x + w - 54, y, 11, Palette.Text);
    }

    /// <summary>Draws s wrapped to maxChars per line (or only counts the lines); returns the number of lines.</summary>
    public static int Wrapped(string s, int x, int y, int maxChars, int lineH, int size, Color c, bool draw)
    {
        int start = 0, lines = 0;
        while (start < s.Length)
        {
            int end = Math.Min(start + maxChars, s.Length);
            if (end < s.Length)
            {
                int sp = s.LastIndexOf(' ', end, end - start);
                if (sp > start) end = sp;
            }
            if (draw) Text(s.Substring(start, end - start), x, y + lines * lineH, size, c);
            lines++;
            start = end;
            while (start < s.Length && s[start] == ' ') start++;
        }
        return Math.Max(1, lines);
    }

    public static void ScrollBar(Rectangle view, float offset, float contentH)
    {
        if (contentH <= view.Height) return;
        float th = Math.Max(16, view.Height * view.Height / contentH);
        float ty = view.Y + (view.Height - th) * offset / (contentH - view.Height);
        Raylib.DrawRectangle((int)(view.X + view.Width - 4), (int)view.Y, 4, (int)view.Height, new Color(34, 38, 48, 255));
        Raylib.DrawRectangle((int)(view.X + view.Width - 4), (int)ty, 4, (int)th, new Color(110, 120, 150, 255));
    }

    /// <summary>A small face glyph for a mood, drawn from primitives; (x, y) is the centre, r the radius.</summary>
    public static void Face(float x, float y, float r, Mood m)
    {
        Raylib.DrawCircleV(new Vector2(x, y), r + 1, Color.Black);
        Raylib.DrawCircleV(new Vector2(x, y), r, Palette.OfMood(m));
        var ink = new Color(25, 25, 30, 255);
        float t = Math.Max(1f, r * 0.14f), e = r * 0.35f, ey = y - r * 0.22f;
        void L(float ax, float ay, float bx, float by) => Raylib.DrawLineEx(new Vector2(x + ax * r, y + ay * r), new Vector2(x + bx * r, y + by * r), t, ink);
        if (m == Mood.Tired) { L(-.55f, -.2f, -.15f, -.2f); L(.15f, -.2f, .55f, -.2f); }
        else
        {
            float er = Math.Max(1f, r * (m == Mood.Anxious ? 0.2f : 0.13f));
            Raylib.DrawCircleV(new Vector2(x - e, ey), er, ink); Raylib.DrawCircleV(new Vector2(x + e, ey), er, ink);
        }
        switch (m)
        {
            case Mood.Joyful: L(-.5f, .25f, -.25f, .6f); L(-.25f, .6f, .25f, .6f); L(.25f, .6f, .5f, .25f); break;
            case Mood.Content: L(-.4f, .3f, 0, .5f); L(0, .5f, .4f, .3f); break;
            case Mood.Calm: L(-.3f, .42f, .3f, .42f); break;
            case Mood.Tired: L(-.15f, .45f, .15f, .45f); break;
            case Mood.Sad: L(-.4f, .6f, 0, .4f); L(0, .4f, .4f, .6f); break;
            case Mood.Frustrated: L(-.6f, -.55f, -.15f, -.35f); L(.6f, -.55f, .15f, -.35f); L(-.4f, .6f, .4f, .6f); break;
            default: L(-.45f, .5f, -.22f, .38f); L(-.22f, .38f, 0, .5f); L(0, .5f, .22f, .38f); L(.22f, .38f, .45f, .5f); break;
        }
    }

    public static Color EventColor(EventKind k) => k switch
    {
        EventKind.Decided => Palette.Gold,
        EventKind.Bought => Palette.Good,
        EventKind.SoldOut => Palette.Bad,
        EventKind.Ate => new Color(245, 140, 50, 255),
        EventKind.Talked => new Color(245, 90, 170, 255),
        EventKind.Route => new Color(90, 220, 200, 255),
        EventKind.Felt => new Color(255, 175, 130, 255),
        EventKind.Spotted => new Color(220, 220, 130, 255),
        EventKind.Called => new Color(255, 150, 40, 255),
        EventKind.Heard => new Color(200, 170, 110, 255),
        EventKind.Hunt => new Color(235, 70, 60, 255),
        EventKind.Killed => new Color(190, 50, 50, 255),
        EventKind.Injured => new Color(255, 100, 120, 255),
        EventKind.Fled => new Color(255, 255, 120, 255),
        EventKind.Blocked => new Color(255, 110, 60, 255),
        EventKind.Discovered => new Color(80, 210, 230, 255),
        EventKind.Worked => new Color(200, 170, 120, 255),
        _ => new Color(100, 130, 240, 255),
    };

    public static string EventGlyph(EventKind k) => k switch
    {
        EventKind.Decided => "?", EventKind.Bought => "$", EventKind.SoldOut => "x", EventKind.Ate => "E",
        EventKind.Talked => "T", EventKind.Discovered => "!", EventKind.Worked => "W", EventKind.Route => "R", EventKind.Felt => "F", EventKind.Spotted => "o", EventKind.Called => "!", EventKind.Heard => "h", EventKind.Hunt => ">", EventKind.Killed => "X", EventKind.Injured => "+", EventKind.Fled => "~", EventKind.Blocked => "#", _ => "Z",
    };
}

/// <summary>Vertical scroll state of a list.</summary>
public sealed class Scroller
{
    public float Offset;

    public void Handle(Rectangle view, float contentH)
    {
        if (Ui.Hover(view) && Ui.Wheel != 0) Offset -= Ui.Wheel * 40;
        Offset = Math.Clamp(Offset, 0, Math.Max(0, contentH - view.Height));
    }
}
