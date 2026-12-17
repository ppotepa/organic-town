using System.Numerics;
using Raylib_cs;
using Town.Sim;

namespace Town.Render;

/// <summary>People: a scatter of the whole town by personality, feeling or brain size, plus mood statistics.</summary>
public sealed class PeopleTab
{
    static readonly string[] AxisNames = { "O", "C", "E", "A", "N", "Val", "Brain" };
    static readonly string[] AxisLong = { "Openness", "Conscientiousness", "Extraversion", "Agreeableness", "Neuroticism", "Valence", "Brain size (log)" };
    int _ax = 2, _ay = 4;                       // default: Extraversion x Neuroticism
    float[] _xs = Array.Empty<float>(), _ys = Array.Empty<float>(), _sorted = Array.Empty<float>();
    readonly int[] _moodCount = new int[7];
    readonly List<int> _live = new();           // ids of the living, in id order; the plot's points are indexed by position here

    static float Value(Npc n, int axis) => axis switch
    {
        < 5 => n.P[axis],
        5 => (float)n.Emo.V,
        _ => (float)(Math.Log2(n.Mem.Capacity / 8.0) / 7.0),
    };

    public void Draw(PanelContext c, int y)
    {
        int x = c.X, w = c.W; var sim = c.Sim;
        _live.Clear();
        for (int i = 0; i < sim.People.Count; i++) if (sim.People[i].Alive) _live.Add(i);
        int count = _live.Count;
        if (_xs.Length != count) { _xs = new float[count]; _ys = new float[count]; _sorted = new float[count]; }

        AxisRow(ref _ax, "X", x, y); y += 24;
        AxisRow(ref _ay, "Y", x, y); y += 28;

        float x0 = float.MaxValue, x1 = float.MinValue, y0 = float.MaxValue, y1 = float.MinValue;
        for (int j = 0; j < count; j++)
        {
            var n = sim.People[_live[j]];
            _xs[j] = Value(n, _ax); _ys[j] = Value(n, _ay);
            x0 = Math.Min(x0, _xs[j]); x1 = Math.Max(x1, _xs[j]); y0 = Math.Min(y0, _ys[j]); y1 = Math.Max(y1, _ys[j]);
        }
        Pad(ref x0, ref x1); Pad(ref y0, ref y1);

        var plot = new Rectangle(x + 30, y, w - 36, 300);
        Raylib.DrawRectangleRec(plot, new Color(30, 34, 44, 255));
        for (int g = 1; g < 4; g++)
        {
            Raylib.DrawLine((int)(plot.X + plot.Width * g / 4), (int)plot.Y, (int)(plot.X + plot.Width * g / 4), (int)(plot.Y + plot.Height), new Color(44, 48, 60, 255));
            Raylib.DrawLine((int)plot.X, (int)(plot.Y + plot.Height * g / 4), (int)(plot.X + plot.Width), (int)(plot.Y + plot.Height * g / 4), new Color(44, 48, 60, 255));
        }
        int hover = -1; float bd = 9 * 9;
        for (int j = 0; j < count; j++)
        {
            var p = new Vector2(plot.X + (_xs[j] - x0) / (x1 - x0) * plot.Width, plot.Y + plot.Height - (_ys[j] - y0) / (y1 - y0) * plot.Height);
            var n = sim.People[_live[j]];
            Raylib.DrawCircleV(p, 4, Color.Black);
            Raylib.DrawCircleV(p, 3.3f, Palette.OfMood(n.Mood));
            if (n.Id == c.Npc.Id) { Raylib.DrawCircleLines((int)p.X, (int)p.Y, 7, Color.White); Raylib.DrawCircleLines((int)p.X, (int)p.Y, 8, Color.Black); }
            float d = Vector2.DistanceSquared(p, Ui.Mouse);
            if (d < bd) { bd = d; hover = n.Id; }
        }
        // Axis labels with the plotted ranges.
        Ui.Text($"{x0:0.00}", (int)plot.X, (int)(plot.Y + plot.Height + 2), 10, Palette.Dim);
        Ui.Text($"{AxisLong[_ax]}  {x1:0.00}", (int)(plot.X + plot.Width) - 12 - Raylib.MeasureText($"{AxisLong[_ax]}  {x1:0.00}", 10) + 12, (int)(plot.Y + plot.Height + 2), 10, Palette.Dim);
        Ui.Text($"{y1:0.00}", x, (int)plot.Y, 10, Palette.Dim);
        Ui.Text($"{y0:0.00}", x, (int)(plot.Y + plot.Height) - 10, 10, Palette.Dim);
        Ui.Text(AxisNames[_ay], x + 4, (int)(plot.Y + plot.Height / 2) - 5, 11, Palette.Text);
        if (hover >= 0 && Raylib.CheckCollisionPointRec(Ui.Mouse, plot))
        {
            c.HoverNpc = hover;
            if (Ui.Click(plot)) c.Select = hover;
        }
        y = (int)(plot.Y + plot.Height) + 16;

        MoodCounts(sim, x, w, y); y += 40;
        MeanByThird(sim, x, w, y); y += 17 + 45 + 8;
        y = Family(sim, c.Npc, x, w, y);
        y = Economy(sim, c.Npc, x, w, y);
        Relations(sim, c.Npc, x, w, y);

        if (hover >= 0 && Raylib.CheckCollisionPointRec(Ui.Mouse, plot)) Tooltip(sim.People[hover]);
    }

    void AxisRow(ref int axis, string label, int x, int y)
    {
        Ui.Text(label, x, y + 5, 12, Palette.Dim);
        for (int i = 0; i < AxisNames.Length; i++)
            if (Ui.Button(new Rectangle(x + 18 + i * 52, y, 49, 20), AxisNames[i], axis == i, 11)) axis = i;
    }

    static void Pad(ref float lo, ref float hi)
    {
        if (hi - lo < 1e-3f) { lo -= 0.5f; hi += 0.5f; return; }
        float p = (hi - lo) * 0.06f; lo -= p; hi += p;
    }

    void MoodCounts(TownSim sim, int x, int w, int y)
    {
        Array.Clear(_moodCount);
        foreach (var n in sim.People) if (n.Alive) _moodCount[(int)n.Mood]++;
        Ui.Text("Moods in town", x, y, 12, Palette.Text); y += 16;
        int cx = x;
        for (int i = 0; i < 7; i++)
        {
            Ui.Face(cx + 6, y + 6, 6, (Mood)i);
            string t = $"{_moodCount[i]}";
            Ui.Text(t, cx + 15, y + 1, 12, Palette.Text);
            cx += 24 + Raylib.MeasureText(t, 12) + 16;
        }
    }

    // Mean valence of the lowest, middle and highest third of the town on the chosen X axis.
    void MeanByThird(TownSim sim, int x, int w, int y)
    {
        Ui.Text($"Mean valence by {AxisLong[_ax]} (thirds of the town)", x, y, 12, Palette.Text); y += 17;
        Array.Copy(_xs, _sorted, _xs.Length);
        Array.Sort(_sorted);
        int n = _sorted.Length;
        if (n == 0) return;
        float t1 = _sorted[n / 3], t2 = _sorted[2 * n / 3];
        Span<double> sum = stackalloc double[3]; Span<int> cnt = stackalloc int[3];
        for (int i = 0; i < n; i++)
        {
            int g = _xs[i] < t1 ? 0 : _xs[i] < t2 ? 1 : 2;
            sum[g] += sim.People[_live[i]].Emo.V; cnt[g]++;
        }
        string[] names = { "low", "middle", "high" };
        int mid = x + 60 + (w - 120) / 2;
        for (int g = 0; g < 3; g++)
        {
            double m = cnt[g] > 0 ? sum[g] / cnt[g] : 0;
            Ui.Text($"{names[g]} ({cnt[g]})", x, y, 11, Palette.Dim);
            Raylib.DrawRectangle(x + 60, y + 1, w - 120, 10, Palette.BarBack);
            int len = (int)(m * (w - 120) / 2);
            Raylib.DrawRectangle(len >= 0 ? mid : mid + len, y + 1, Math.Abs(len), 10, m >= 0 ? Palette.Good : new Color(240, 110, 90, 255));
            Raylib.DrawLine(mid, y, mid, y + 12, Palette.Text);
            Ui.Text($"{m:+0.00;-0.00}", x + w - 54, y, 11, Palette.Text);
            y += 15;
        }
    }

    // Family of the selected NPC (stage 7): partner, parents, living children, birth day, grief. Only what applies;
    // with the switches off nothing is drawn and the returned y is the one passed in.
    static int Family(TownSim sim, Npc n, int x, int w, int y)
    {
        var cfg = sim.Cfg;
        var lines = new List<string>();
        if (cfg.Families && n.Partner >= 0 && sim.People[n.Partner].Alive) lines.Add($"partner {sim.People[n.Partner].Name}");
        if (cfg.Births)
        {
            var parents = new List<string>();
            if (n.Mother >= 0) parents.Add(sim.People[n.Mother].Name);
            if (n.Father >= 0) parents.Add(sim.People[n.Father].Name);
            if (parents.Count > 0) lines.Add("parents " + string.Join(", ", parents));
            var kids = sim.People.Where(o => o.Alive && (o.Mother == n.Id || o.Father == n.Id)).Select(o => o.Name).ToList();
            if (kids.Count > 0) lines.Add("children " + string.Join(", ", kids));
            if (n.BornTick >= 0) lines.Add($"born day {n.BornTick / TownClock.TicksPerDay + 1}");
        }
        if (cfg.Mourning && n.D.Grief > 1) lines.Add($"grief {n.D.Grief:0}");
        if (lines.Count == 0 && !cfg.Sexes) return y;
        if (cfg.Sexes) { Ui.Text($"{n.Name} {(n.Sex == Sex.F ? "F" : "M")}", x, y, 12, Palette.Text); y += 16; }
        foreach (var t in lines) y = Flow(t, x, y, w, 11, Palette.Dim);
        return y + 4;
    }

    // Stage 8 for the selected NPC: savings and debt (Bank, debt also with Loans), skill as a percentage (Skills) and the
    // buildings it owns (Rent, Plots or Construction). Only what applies; with the switches off the returned y is the one passed in.
    static int Economy(TownSim sim, Npc n, int x, int w, int y)
    {
        var cfg = sim.Cfg;
        var parts = new List<string>();
        if (cfg.Bank) parts.Add($"savings {n.Savings:0.0}");
        if (cfg.Bank || cfg.Loans) parts.Add($"debt {n.Debt:0.0}");
        if (cfg.Skills) parts.Add($"skill {Skill(n) * 100:0}%");
        var owned = new List<string>();
        if (cfg.Rent || cfg.Plots || cfg.Construction)
            for (int b = 0; b < sim.Owner.Length; b++)
                if (sim.Owner[b] == n.Id) owned.Add(sim.Map.Buildings[b].Name);
        if (parts.Count == 0 && owned.Count == 0) return y;

        string line = "";
        foreach (var t in parts)
        {
            string next = line.Length == 0 ? t : line + "  " + t;
            if (line.Length > 0 && Raylib.MeasureText(next, 11) > w) { Ui.Text(line, x, y, 11, Palette.Dim); y += 14; next = t; }
            line = next;
        }
        if (line.Length > 0) { Ui.Text(line, x, y, 11, Palette.Dim); y += 14; }
        if (owned.Count > 0) y = Flow("owns " + string.Join(", ", owned), x, y, w, 11, Palette.Dim);
        return y + 4;
    }

    // Skill of one NPC (0 to 1), the same curve as TownSim.SkillWork; SkillTau is 3 x 480 ticks in Sim/Skills.cs.
    static double Skill(Npc n) => 1 - Math.Exp(-n.Practice / (3 * 480.0));

    // Draws text in lines no wider than w, breaking only at ", "; returns the y below the last line.
    static int Flow(string text, int x, int y, int w, int size, Color c)
    {
        string line = "";
        foreach (var part in text.Split(", "))
        {
            string next = line.Length == 0 ? part : line + ", " + part;
            if (line.Length > 0 && Raylib.MeasureText(next, size) > w) { Ui.Text(line + ",", x, y, size, c); y += 14; next = part; }
            line = next;
        }
        if (line.Length > 0) { Ui.Text(line, x, y, size, c); y += 14; }
        return y;
    }

    // Trust and relations of the selected NPC; only the parts whose switch is on.
    static void Relations(TownSim sim, Npc n, int x, int w, int y)
    {
        var cfg = sim.Cfg; var st = n.Stats;
        var parts = new List<string>();
        if (cfg.Relations) parts.Add($"reputation {sim.Reputation(n.Id):+0.00;-0.00}");
        if (cfg.TalkAnywhere) parts.Add($"street talks {st.StreetTalks}  work talks {st.WorkTalks}");
        if (cfg.Relations) parts.Add($"quarrels {st.Quarrels}  gifts {st.Gifts}");
        if (cfg.Trust) parts.Add($"checked {st.Confirmed}/{st.Checked} right");
        bool liar = cfg.Lies && TownSim.IsLiar(n);
        if (parts.Count == 0 && !liar) return;
        Ui.Text($"{n.Name}", x, y, 12, Palette.Text); y += 16;
        string line = "";
        foreach (var t in parts)
        {
            string next = line.Length == 0 ? t : line + "  " + t;
            if (line.Length > 0 && Raylib.MeasureText(next, 11) > w) { Ui.Text(line, x, y, 11, Palette.Dim); y += 14; next = t; }
            line = next;
        }
        if (line.Length > 0) { Ui.Text(line, x, y, 11, Palette.Dim); y += 14; }
        if (liar) { Ui.Text($"lies told {st.LiesTold}", x, y, 11, Palette.Bad); y += 14; }
        y += 4;
        bool tr = cfg.Trust && n.TrustIn != null, rel = cfg.Relations;
        if (!tr && !rel) return;
        int rows = 0;
        for (int o = 0; o < sim.People.Count && rows < 8; o++)
        {
            if (o == n.Id || !sim.People[o].Alive) continue;
            float t = tr ? n.TrustIn![o * 2 + (int)Topic.Stock] : TownSim.TrustStart;
            bool fr = rel && sim.IsFriend(n, o), en = rel && sim.IsEnemy(n, o);
            if (!fr && !en && Math.Abs(t - TownSim.TrustStart) < 1e-4f) continue;
            Ui.Text(sim.People[o].Name, x, y, 11, Palette.Text);
            if (tr)
            {
                int bx = x + w / 2 - 20;
                Raylib.DrawRectangle(bx, y + 2, 60, 8, Palette.BarBack);
                bool unchanged = Math.Abs(t - TownSim.TrustStart) < 1e-4f;
                Raylib.DrawRectangle(bx, y + 2, (int)(60 * Math.Clamp(t, 0, 1)), 8, unchanged ? Palette.Dim : Palette.Good);
            }
            if (fr) Ui.Text("friend", x + w - 50, y, 11, Palette.Good);
            else if (en) Ui.Text("enemy", x + w - 50, y, 11, Palette.Bad);
            y += 14; rows++;
        }
    }

    void Tooltip(Npc n)
    {
        string[] lines =
        {
            $"{n.Name}  ({n.Job})  {n.Mood}",
            $"{AxisLong[_ax]} {Value(n, _ax):0.00}   {AxisLong[_ay]} {Value(n, _ay):0.00}",
            n.P.Describe(),
        };
        int w = 0;
        foreach (var l in lines) w = Math.Max(w, Raylib.MeasureText(l, 12));
        int x = (int)Math.Min(Ui.Mouse.X + 14, Raylib.GetScreenWidth() - w - 20), y = (int)Math.Min(Ui.Mouse.Y + 14, Raylib.GetScreenHeight() - 60);
        Raylib.DrawRectangle(x, y, w + 12, lines.Length * 15 + 8, new Color(10, 12, 18, 235));
        Raylib.DrawRectangleLines(x, y, w + 12, lines.Length * 15 + 8, new Color(150, 190, 255, 255));
        for (int k = 0; k < lines.Length; k++) Ui.Text(lines[k], x + 6, y + 4 + k * 15, 12, k == 0 ? Palette.Gold : Palette.Text);
    }
}
