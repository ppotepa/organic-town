using HumanLikeWorld.Sim;
using Raylib_cs;

namespace HumanLikeWorld.Render;

/// <summary>Side panel with the selected humanlike's stats, beliefs and last place recall.</summary>
public sealed class PanelView
{
    readonly int _x, _y, _w;
    readonly double[] _tasteValue, _tasteStrength;
    readonly bool[] _tasteKnown;

    public PanelView(Config cfg, int x, int y, int w)
    {
        _x = x; _y = y; _w = w;
        _tasteValue = new double[cfg.Species]; _tasteStrength = new double[cfg.Species]; _tasteKnown = new bool[cfg.Species];
    }

    /// <summary>Draws the panel and returns the y where it ended.</summary>
    public int Draw(Simulation sim, HumanLike a, RecallSnapshot recall, double wall)
    {
        var cfg = sim.Cfg; var st = a.Stats; var br = a.Brain;
        int x = _x + 10, y = _y + 6, w = _w - 20;
        Raylib.DrawRectangle(_x, _y - 4, _w, 2000, Palette.PanelBack);

        Ui.Text($"HumanLike #{a.Id}", x, y, 22, Palette.Ramp((Math.Log2(br.Capacity) - 2) / 10.0));
        Ui.Text($"{br.Capacity} slots, {br.Molecules} molecules/recall", x + 130, y + 4, 16, Palette.Text);
        y += 28;
        Ui.Text($"Energy {a.Energy:0.0} / {cfg.MaxEnergy:0}", x, y, 14, Palette.Text);
        Ui.Bar(x + 140, y + 2, w - 140, 11, a.Energy / cfg.MaxEnergy, a.Energy / cfg.MaxEnergy > 0.4 ? Palette.Good : Palette.Bad);
        y += 20;
        string tgt = a.TargetX >= 0 ? $"  target ({a.TargetX},{a.TargetY}){(a.TargetFromMemory ? " from memory" : " seen")}" : "";
        Ui.Text($"Action: {a.Action}{tgt}", x, y, 14, a.TargetFromMemory ? Palette.Gold : Palette.Text);
        y += 18;
        Ui.Text($"Life {st.LifeTicks} ticks (best {st.LongestLife})   deaths {st.Deaths}", x, y, 14, Palette.Text);
        y += 18;
        Ui.Text($"Food {st.Food}  Poison {st.Poison}  Unknown {st.Unknown}", x, y, 14, Palette.Text);
        y += 18;
        double baseCost = st.TicksAlive * cfg.BaseMetabolism;
        double share = st.BrainEnergy / Math.Max(1e-9, st.BrainEnergy + baseCost);
        Ui.Text($"Brain energy share {share * 100:0.0}%   recalls {st.Recalls}", x, y, 14, Palette.Text);
        y += 18;
        Ui.Text($"Memory {br.Count}/{br.Capacity}", x, y, 14, Palette.Text);
        Ui.Bar(x + 140, y + 2, w - 140, 11, (double)br.Count / br.Capacity, new Color(90, 150, 230, 255));
        y += 18;
        Ui.Text($"Stores {br.Stores}   forgets {br.Forgets}", x, y, 14, Palette.Text);
        y += 26;

        y = DrawTaste(sim, a, x, y, w);
        y = DrawRecallHistogram(sim, recall, wall, x, y + 6, w);
        return y;
    }

    int DrawTaste(Simulation sim, HumanLike a, int x, int y, int w)
    {
        var br = a.Brain;
        Array.Clear(_tasteKnown);
        for (int i = 0; i < br.Count; i++)
        {
            ref var t = ref br.Slots[i];
            if (t.Kind != TraceKind.Taste) continue;
            _tasteKnown[t.Species] = true; _tasteValue[t.Species] = t.Value;
            _tasteStrength[t.Species] = br.EffectiveStrength(i, sim.Tick);
        }
        Ui.Text("Taste beliefs (remembered vs true now)", x, y, 14, Palette.Dim);
        y += 18;
        for (int s = 0; s < sim.Cfg.Species; s++)
        {
            Raylib.DrawRectangle(x, y + 1, 12, 12, Palette.SpeciesColor(s));
            double truth = sim.SpeciesValue[s];
            string mem; Color mc = Palette.Dim; string flag = "";
            if (_tasteKnown[s])
            {
                double v = _tasteValue[s];
                mem = $"{(v > 0 ? "good" : "bad ")}  str {_tasteStrength[s]:0.00}";
                mc = v > 0 ? Palette.Good : Palette.Bad;
                if (Math.Sign(v) != Math.Sign(truth)) flag = "STALE";
            }
            else mem = "unknown";
            Ui.Text(mem, x + 20, y, 14, mc);
            Ui.Text(truth > 0 ? "true: good" : "true: bad", x + 190, y, 14, truth > 0 ? Palette.Good : Palette.Bad);
            if (flag.Length > 0) Ui.Text(flag, x + 300, y, 14, Palette.Gold);
            y += 17;
        }
        return y;
    }

    static int DrawRecallHistogram(Simulation sim, RecallSnapshot r, double wall, int x, int y, int w)
    {
        const int h = 56;
        if (!r.Valid) { Ui.Text("Place recall: none yet", x, y, 14, Palette.Dim); return y + 20; }
        Ui.Text($"Place recall: {r.Molecules} mol, {r.Free} free, {r.Count} bound, {sim.Tick - r.Tick} ticks ago", x, y, 12, Palette.Dim);
        y += 16;
        Raylib.DrawRectangle(x, y, w, h, Palette.MapBack);
        int bars = r.Count + 1, max = Math.Max(1, r.Free);
        for (int k = 0; k < r.Count; k++) max = Math.Max(max, r.Bound[k]);
        float bw = Math.Min(24f, (w - 4f) / bars);
        for (int k = 0; k < r.Count; k++)
        {
            int bh = (int)((h - 4) * (double)r.Bound[k] / max);
            var c = k == r.ChosenIndex ? Palette.Gold : Palette.SpeciesColor(r.Species[k]);
            Raylib.DrawRectangle((int)(x + 2 + k * bw), y + h - 2 - bh, Math.Max(1, (int)bw - 1), bh, c);
        }
        int fh = (int)((h - 4) * (double)r.Free / max);
        Raylib.DrawRectangle((int)(x + 2 + r.Count * bw), y + h - 2 - fh, Math.Max(1, (int)bw - 1), fh, new Color(150, 150, 160, 255));
        return y + h + 4;
    }
}
