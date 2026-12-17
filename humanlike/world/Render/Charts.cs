using HumanLikeWorld.Sim;
using Raylib_cs;

namespace HumanLikeWorld.Render;

/// <summary>Performance versus brain size for all humanlikes; refreshed twice a second.</summary>
public sealed class Charts
{
    readonly double[] _food, _deaths;
    double _lastUpdate = -1;

    public Charts(int n) { _food = new double[n]; _deaths = new double[n]; }

    public void Update(Simulation sim, double wall)
    {
        if (wall - _lastUpdate < 0.5) return;
        _lastUpdate = wall;
        for (int i = 0; i < sim.HumanLikes.Count; i++)
        {
            var st = sim.HumanLikes[i].Stats;
            double alive = Math.Max(1, st.TicksAlive);
            _food[i] = st.Food * 1000.0 / alive;
            _deaths[i] = st.Deaths * 10000.0 / alive;
        }
    }

    public void Draw(Simulation sim, int selected, int x, int y, int w, int h)
    {
        Scatter(sim, _food, "Food eaten per 1000 ticks", selected, x, y, w, h);
        Scatter(sim, _deaths, "Deaths per 10k ticks", selected, x, y + h + 8, w, h);
    }

    static void Scatter(Simulation sim, double[] v, string title, int selected, int x, int y, int w, int h)
    {
        Ui.Text(title + "  (x: log2 brain slots)", x, y, 14, Palette.Dim);
        int top = y + 18, ph = h - 18;
        Raylib.DrawRectangle(x, top, w, ph, Palette.MapBack);
        double max = 1e-9;
        foreach (var d in v) max = Math.Max(max, d);
        Ui.Text(max.ToString("0.0"), x + 3, top + 2, 10, Palette.Dim);
        for (int i = 0; i < v.Length; i++)
        {
            double fx = (Math.Log2(sim.HumanLikes[i].Brain.Capacity) - 2) / 10.0;
            int px = x + 6 + (int)(fx * (w - 12));
            int py = top + ph - 5 - (int)(v[i] / max * (ph - 12));
            Raylib.DrawCircle(px, py, 2.5f, Palette.Ramp(fx));
        }
        if (selected >= 0)
        {
            double fx = (Math.Log2(sim.HumanLikes[selected].Brain.Capacity) - 2) / 10.0;
            int px = x + 6 + (int)(fx * (w - 12));
            int py = top + ph - 5 - (int)(v[selected] / max * (ph - 12));
            Raylib.DrawCircleLines(px, py, 6, Color.White);
        }
    }
}
