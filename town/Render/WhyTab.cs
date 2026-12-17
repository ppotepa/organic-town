using Raylib_cs;
using Town.Sim;

namespace Town.Render;

/// <summary>Why: the terms behind the selected NPC's last decision, how the brain has done so far, and its learned values.</summary>
public sealed class WhyTab
{
    const int BarW = 40, ColStep = 52, BarH = 8, Row = 16;
    const int ColStepImag = 44, ColTotalImag = 62 + 5 * 44 + 4;   // with the imagined column the bars sit closer
    const int ColTerms = 62, ColTotal = 272;                 // x offsets: first bar, total number
    const int GridLabelW = 44, GridRow = 15;
    static readonly string[] OptNames = { "Home", "Work", "Buy", "Tavern", "Stroll" };
    static readonly string[] TermNames = { "value", "memory", "drives", "habit" };

    public void Draw(PanelContext c, int y)
    {
        int x = c.X, w = c.W;
        var n = c.Npc; var sim = c.Sim;
        if (sim.Cfg.Policy == PolicyKind.Rules)
        {
            Ui.Wrapped("decisions by rules (start with Policy=Brain to see the brain)", x, y, 58, 13, 11, Palette.Dim, true);
            return;
        }
        var why = n.LastWhy;
        if (why == null)
        {
            Ui.Text("no decision yet", x, y, 12, Palette.Dim);
            return;
        }

        // Header: when and what was chosen, and whether habit made the choice.
        string head = $"Last decision {Ui.When(why.Tick)}: {why.Chosen}";
        Ui.Text(head, x, y, 13, Palette.Gold);
        if (why.FromHabit) Ui.Text("(habit)", x + Raylib.MeasureText(head, 13) + 6, y + 2, 11, Palette.Dim);
        y += 18;
        int startHour = why.Ctx.TimeBin * 4;
        Ui.Text($"situation: {startHour}-{startHour + 4}h, most pressing: {why.Ctx.Need}", x, y, 11, Palette.Text);
        y += 18;

        // Terms table: one row per option offered; bars run from -5 (left) to +5 (right) around a centre line.
        Ui.Text("option", x, y, 10, Palette.Dim);
        bool imag = sim.Cfg.BrainImagine;
        int step = imag ? ColStepImag : ColStep, total = imag ? ColTotalImag : ColTotal;
        for (int k = 0; k < TermNames.Length; k++) Ui.Text(TermNames[k], x + ColTerms + k * step, y, 10, Palette.Dim);
        if (imag) Ui.Text("imag.", x + ColTerms + 4 * step, y, 10, Palette.Dim);
        Ui.Text("total", x + total, y, 10, Palette.Dim);
        y += 14;
        foreach (var t in why.Terms)
        {
            bool chosen = t.Opt == why.Chosen;
            if (chosen) Raylib.DrawRectangle(x - 2, y - 1, w + 4, Row, Palette.WithAlpha(new Color(70, 110, 190, 255), 0.45));
            Ui.Text(t.Opt.ToString(), x, y + 2, 11, chosen ? Palette.Gold : Palette.Text);
            DrawTerm(x + ColTerms, y + 4, t.Value);
            DrawTerm(x + ColTerms + step, y + 4, t.Memory);
            DrawTerm(x + ColTerms + 2 * step, y + 4, t.Drives);
            DrawTerm(x + ColTerms + 3 * step, y + 4, t.Habit);
            if (imag) DrawTerm(x + ColTerms + 4 * step, y + 4, t.Imagined);
            Ui.Text($"{t.Total:F2}", x + total, y + 2, 11, chosen ? Palette.Gold : Palette.Text);
            y += Row;
        }
        y += 6;

        // Outcome of the brain so far.
        var b = n.Brain;
        if (b != null)
        {
            double fromHabit = b.Decisions > 0 ? (double)b.HabitDecisions / b.Decisions : 0;
            double meanReward = b.Updates > 0 ? b.RewardSum / b.Updates : 0;
            Ui.Text($"decisions {b.Decisions}, from habit {fromHabit:P0}, mean reward {meanReward:F3}", x, y, 11, Palette.Text);
            if (sim.Cfg.BrainTraces)
            {
                y += 15;
                Ui.Text($"traces: {b.RingCount} recent decisions share the credit", x, y, 11, Palette.Dim);
                y += 13;
                Ui.Text($"(patience {n.Patience:F2}, discount {0.6 + 0.35 * n.Patience:F2})", x, y, 11, Palette.Dim);
            }
        }
        y += 20;

        // Learned values: rows are time bins, columns options; colour red below zero, green above, full at +-2.
        Ui.Text("learned values", x, y, 11, Palette.Gold);
        y += 16;
        if (b == null) { Ui.Text("no brain state yet", x, y, 11, Palette.Dim); return; }
        int cellW = (w - GridLabelW) / OptNames.Length;
        for (int o = 0; o < OptNames.Length; o++) Ui.Text(OptNames[o], x + GridLabelW + o * cellW + 2, y, 10, Palette.Dim);
        y += 13;
        int curBin = Math.Clamp(TownClock.Hour(sim.Tick) / 4, 0, Context.TimeBins - 1);
        for (int bin = 0; bin < Context.TimeBins; bin++)
        {
            Ui.Text($"{bin * 4}-{bin * 4 + 4}h", x, y + 2, 10, Palette.Dim);
            int ctxIndex = new Context(bin, why.Ctx.Need).Index * BrainState.Options;
            for (int o = 0; o < OptNames.Length; o++)
            {
                var rect = new Rectangle(x + GridLabelW + o * cellW, y, cellW - 2, GridRow - 1);
                double q = b.Q[ctxIndex + o];
                double s = Math.Clamp(q / 2, -1, 1);
                var fill = s >= 0 ? Palette.Mix(Palette.BarBack, Palette.Good, s) : Palette.Mix(Palette.BarBack, Palette.Bad, -s);
                Raylib.DrawRectangleRec(rect, fill);
                string val = $"{q:F2}";
                int vw = Raylib.MeasureText(val, 10);
                Ui.Text(val, (int)(rect.X + (rect.Width - vw) / 2), (int)rect.Y + 2, 10, Palette.Text);
                if (bin == curBin) Raylib.DrawRectangleLinesEx(rect, 2, Palette.Gold);
            }
            y += GridRow;
        }
    }

    /// A bar centred on zero, filled green to the right for positive and red to the left for negative, clamped to +-5.
    static void DrawTerm(int x, int y, double v)
    {
        Raylib.DrawRectangle(x, y, BarW, BarH, Palette.BarBack);
        int mid = x + BarW / 2;
        int len = (int)Math.Round(Math.Clamp(v, -5, 5) / 5 * (BarW / 2));
        if (len > 0) Raylib.DrawRectangle(mid, y, len, BarH, Palette.Good);
        else if (len < 0) Raylib.DrawRectangle(mid + len, y, -len, BarH, Palette.Bad);
        Raylib.DrawRectangle(mid, y - 1, 1, BarH + 2, Palette.Dim);
    }
}
