using Raylib_cs;
using Town.Sim;

namespace Town.Render;

/// <summary>Overview: needs, stats, both shop beliefs side by side, shop memory clocks, last decision.</summary>
public sealed class OverviewTab
{
    readonly Scroller _scroll = new();
    float _contentH;   // height of the whole tab as drawn last frame

    // The tab scrolls as a whole: with drives, working memory and illness rows on it can be taller than the window.
    public void Draw(PanelContext c, int y)
    {
        var view = new Rectangle(c.X - 10, y, c.W + 20, c.Bottom - y);
        _scroll.Handle(view, _contentH);
        int top = y - (int)_scroll.Offset;
        Raylib.BeginScissorMode((int)view.X, (int)view.Y, (int)view.Width, (int)view.Height);
        int end = Body(c, top);
        Raylib.EndScissorMode();
        _contentH = end - top;
        Ui.ScrollBar(view, _scroll.Offset, _contentH);
    }

    int Body(PanelContext c, int y)
    {
        int x = c.X, w = c.W;
        var n = c.Npc; var sim = c.Sim; var m = n.Mem;
        Ui.LabeledBar("hunger", x, y, w, n.Hunger / 100, n.Hunger > 90 ? Palette.Bad : n.Hunger > 60 ? Palette.Gold : Palette.Good, $"{n.Hunger:0}"); y += 14;
        Ui.LabeledBar("social", x, y, w, n.Social / 100, new Color(240, 110, 180, 255), $"{n.Social:0}"); y += 14;
        Ui.LabeledBar("memory", x, y, w, (double)m.Count / m.Capacity, new Color(90, 150, 240, 255), $"{m.Count}/{m.Capacity}"); y += 14;
        var hc = n.Health > 50 ? Palette.Good : n.Health > 25 ? Palette.Gold : Palette.Bad;
        bool sick = c.Sim.Cfg.Illness && n.Sick;
        if (sick)
        {
            // The label is wider than the usual one, so this row's bar starts further right; the right edge stays put.
            int bx = x + Raylib.MeasureText("health (sick)", 11) + 6;
            Ui.Text("health (sick)", x, y, 11, Palette.Bad);
            Ui.Bar(bx, y + 1, x + w - 60 - bx, 10, n.Health / 100, hc);
            Ui.Text($"{n.Health:0}", x + w - 54, y, 11, Palette.Text);
        }
        else Ui.LabeledBar("health", x, y, w, n.Health / 100, hc, $"{n.Health:0}");
        y += 15;
        if (sick)
        {
            int left = n.SickUntil - sim.Tick;
            Ui.Text(left > 0 ? $"sick, better in ~{(left + 59) / 60}h" : "sick, better soon", x, y, 10, Palette.Dim); y += 13;
        }
        // Stage 11: the illness state, intoxication and remedy beliefs held (each only with its switch on).
        if (sim.Cfg.Contagion || sim.Cfg.Alcohol || sim.Cfg.Remedies)
        {
            var health = new List<string>();
            if (sim.Cfg.Contagion) health.Add($"illness: {n.HState.ToString().ToLowerInvariant()}");
            if (sim.Cfg.Alcohol) health.Add($"intox {n.Intox:0.00}");
            if (sim.Cfg.Remedies)
            {
                int beliefs = 0;
                for (int i = 0; i < m.Count; i++) if (m.Items[i].Kind == MemoKind.Remedy && m.Items[i].Value > 0) beliefs++;
                health.Add($"remedy beliefs {beliefs}");
            }
            Ui.Text(string.Join("   ", health), x, y, 11, Palette.Text); y += 14;
        }
        if (c.Sim.Cfg.UseDrives)
        {
            var d = n.D;
            Ui.LabeledBar("fatigue", x, y, w, d.Fatigue / 100, d.Fatigue > 70 ? Palette.Gold : new Color(140, 160, 230, 255), $"{d.Fatigue:0}"); y += 14;
            Ui.LabeledBar("fear", x, y, w, d.Safety / 100, d.Safety > 50 ? Palette.Bad : new Color(120, 200, 170, 255), $"{d.Safety:0}"); y += 14;
            Ui.LabeledBar("curiosity", x, y, w, d.Curiosity / 100, new Color(200, 140, 240, 255), $"{d.Curiosity:0}"); y += 14;
            y += 1;
        }
        string attention = m.EncodingAttention ? $"  attention {m.AttentionBudget:0.00}" : "";
        Ui.Text($"coins {n.Money:0.0}   pantry {n.Pantry}   stores {m.Stores}   forgets {m.Forgets}{attention}", x, y, 12, Palette.Text); y += 15;
        string at = n.Inside >= 0 ? $" in {sim.BName(n.Inside)}" : "";
        string goal = n.GoalBuilding >= 0 ? $" -> {sim.BName(n.GoalBuilding)}" : "";
        Ui.Text($"{n.Activity}{at}   goal: {n.Goal}{goal}", x, y, 12, Palette.Gold); y += 15;
        if (n.IsStranger)   // stage 11.4: the visit number so far, from the visit record
        {
            int visit = 0;
            foreach (var (who, v, _) in sim.StrangerVisits) if (who == n.Id) visit = v;
            string stranger = visit == 0 ? "stranger, no visit yet" : $"stranger, visit {visit}" + (n.Alive ? ", in town" : ", away");
            Ui.Text(stranger, x, y, 12, Palette.Gold); y += 15;
        }
        if (c.Sim.Cfg.WorkingMemory) y = AgendaBlock(c, y);
        var s = n.Stats;
        Ui.Text($"meals {s.Meals}  purchases {s.Purchases}  failed trips {s.FailedTrips}  steps {s.Steps}", x, y, 11, Palette.Dim); y += 13;
        Ui.Text($"gossip heard {s.GossipHeard} told {s.GossipTold}  hungry {s.HungryTicks}  starving {s.StarvingTicks} min", x, y, 11, Palette.Dim); y += 13;
        Ui.Text($"hunts joined {s.HuntsJoined} won {s.HuntsWon}  injuries {s.Injuries}{(n.HuntTarget >= 0 ? $"  HUNTING {sim.Animals[n.HuntTarget].Name}" : n.Fleeing ? "  FLEEING" : "")}", x, y, 11, n.HuntTarget >= 0 || n.Fleeing ? Palette.Bad : Palette.Dim); y += 13;
        Ui.Text($"trips {s.Trips} (route {s.RouteTrips}, search {s.WayfindingTrips}) wrong turns {s.WrongTurns} blocked {s.Blocked} learned {s.RoutesLearned}", x, y, 11, Palette.Dim); y += 13;
        string way = n.Wayfinding ? "wayfinding: no remembered route, searching" : n.RouteSlot >= 0 ? $"following remembered route {sim.BName(m.Items[n.RouteSlot].From)} > {sim.BName(m.Items[n.RouteSlot].Subject)}" : "";
        if (way.Length > 0) Ui.Text(way, x, y, 11, n.Wayfinding ? new Color(255, 150, 60, 255) : new Color(90, 220, 200, 255));
        y += 16;

        Ui.Text("Beliefs: will the shop have goods when I arrive?", x, y, 12, Palette.Text); y += 16;
        int half = w / 2;
        Belief(c, c.Snap.Belief[0], sim.Bakery, x, y, half - 8);
        Belief(c, c.Snap.Belief[1], sim.Market, x + half + 4, y, half - 4);
        y += 88;

        Ui.Text("When does it have goods? (memory, by time of day)", x, y, 12, Palette.Text); y += 16;
        y = Strip(c, sim.Bakery, "Bakery", y);
        y = Strip(c, sim.Market, "Market", y);
        Raylib.DrawCircle(x + 4, y + 5, 3, Palette.Good); Ui.Text("had goods", x + 11, y, 10, Palette.Dim);
        Raylib.DrawCircle(x + 74, y + 5, 3, Palette.Bad); Ui.Text("sold out", x + 81, y, 10, Palette.Dim);
        Raylib.DrawCircleLines(x + 136, y + 5, 3, Palette.Text); Ui.Text("heard from gossip", x + 143, y, 10, Palette.Dim);
        Ui.Text("fainter = weaker", x + 252, y, 10, Palette.Dim);
        y += 20;

        y = Personality(c, y);
        y = Feelings(c, y);
        Ui.Text("Last decision", x, y, 12, Palette.Text); y += 16;
        for (int k = 0; k < n.LogCount; k++)
        {
            var e = n.RecentEvent(k);
            if (e.Kind != EventKind.Decided) continue;
            Ui.Text($"{Ui.When(e.Tick)}", x, y, 11, Palette.Dim); y += 13;
            int lines = Ui.Wrapped(e.Text, x, y, (int)(w / 5.4), 13, 11, Palette.Gold, true);
            return y + lines * 13;
        }
        Ui.Text("none yet", x, y, 11, Palette.Dim);
        return y + 13;
    }

    static readonly string[] TraitShort = { "Openness", "Conscient.", "Extraversion", "Agreeable.", "Neuroticism" };

    // Five trait bars (0.5 = average) and a one-line description.
    static int Personality(PanelContext c, int y)
    {
        int x = c.X, w = c.W; var n = c.Npc;
        Ui.Text($"Personality: {n.P.Describe()}", x, y, 12, Palette.Text); y += 15;
        for (int i = 0; i < 5; i++)
        {
            Ui.Text(TraitShort[i], x, y, 10, Palette.Dim);
            Ui.Bar(x + 78, y + 1, w - 130, 8, n.P[i], new Color(140, 170, 240, 255));
            Raylib.DrawLine(x + 78 + (w - 130) / 2, y, x + 78 + (w - 130) / 2, y + 9, Palette.Dim);
            Ui.Text($"{n.P[i]:0.00}", x + w - 36, y, 10, Palette.Text);
            y += 11;
        }
        Ui.Text("Patience", x, y, 10, Palette.Dim);
        Ui.Bar(x + 78, y + 1, w - 130, 8, n.Patience, new Color(140, 170, 240, 255));
        Raylib.DrawLine(x + 78 + (w - 130) / 2, y, x + 78 + (w - 130) / 2, y + 9, Palette.Dim);
        Ui.Text($"{n.Patience:0.00}", x + w - 36, y, 10, Palette.Text);
        y += 11;
        return y + 6;
    }

    // Circumplex (valence x arousal) with the current and the resting point, mood text and a 24 h valence sparkline.
    static int Feelings(PanelContext c, int y)
    {
        int x = c.X, w = c.W; var n = c.Npc; var e = n.Emo;
        var mood = n.Mood;
        Ui.Face(x + 7, y + 7, 7, mood);
        Ui.Text($"Feeling {mood.ToString().ToLowerInvariant()}  (valence {e.V:+0.00;-0.00}, arousal {e.Arousal:0.00})", x + 20, y, 12, Palette.OfMood(mood));
        y += 15;
        string cause = e.CauseTick >= 0 ? $"{e.Cause}, {AgeText(c.Sim.Tick - e.CauseTick)}" : "no event yet";
        Ui.Text(cause, x, y, 11, Palette.Dim);
        y += 15;

        const int S = 84;
        Raylib.DrawRectangle(x, y, S, S, new Color(34, 38, 48, 255));
        Raylib.DrawLine(x + S / 2, y, x + S / 2, y + S, Palette.BarBack);
        Raylib.DrawLine(x, y + S / 2, x + S, y + S / 2, Palette.BarBack);
        Ui.Text("+", x + S - 9, y + S / 2 - 12, 10, Palette.Dim);
        Ui.Text("-", x + 2, y + S / 2 - 12, 10, Palette.Dim);
        Ui.Text("arousal", x + 2, y + 1, 9, Palette.Dim);
        var rest = new System.Numerics.Vector2(x + (float)(e.RestV + 1) / 2 * S, y + S - (float)e.RestA * S);
        var cur = new System.Numerics.Vector2(x + (float)(e.V + 1) / 2 * S, y + S - (float)e.Arousal * S);
        Ui.Dashed(rest, cur, 1, Palette.Dim, 3);
        Raylib.DrawCircleLines((int)rest.X, (int)rest.Y, 4, Palette.Text);
        Raylib.DrawCircleV(cur, 4, Palette.OfMood(mood));
        Raylib.DrawCircleLines((int)cur.X, (int)cur.Y, 5, Color.Black);
        Ui.Text("o rest   * now", x, y + S + 1, 9, Palette.Dim);

        // Valence over the last 24 hours (History is a ring indexed by (tick / 10) % 144).
        int sx = x + S + 16, sw = w - S - 16, sh = S;
        Ui.Text("valence, last 24 h", sx, y - 1, 10, Palette.Dim);
        int top = y + 11, hgt = sh - 11;
        Raylib.DrawRectangle(sx, top, sw, hgt, new Color(34, 38, 48, 255));
        Raylib.DrawLine(sx, top + hgt / 2, sx + sw, top + hgt / 2, Palette.Dim);
        int cur10 = c.Sim.Tick / 10 % e.History.Length;
        float px = 0, py = 0;
        for (int i = 0; i < e.History.Length; i++)
        {
            float v = e.History[(cur10 + 1 + i) % e.History.Length];
            float qx = sx + i * (sw - 1f) / (e.History.Length - 1), qy = top + (1 - (v + 1) / 2) * hgt;
            if (i > 0) Raylib.DrawLineEx(new System.Numerics.Vector2(px, py), new System.Numerics.Vector2(qx, qy), 1.5f, v >= 0 ? Palette.Good : new Color(240, 110, 90, 255));
            px = qx; py = qy;
        }
        Ui.Text("-24h", sx + 2, top + hgt - 11, 9, Palette.Dim);
        Ui.Text("now", sx + sw - 20, top + hgt - 11, 9, Palette.Dim);
        return y + S + 14;
    }

    static string AgeText(int d) => d < 60 ? $"{d} min ago" : $"{d / 60.0:0.0} h ago";

    // Working memory: the intentions held now ("Buy -> Bakery  after work  (why: ...)") and, for a while after an
    // interruption, the one it made the NPC forget.
    static int AgendaBlock(PanelContext c, int y)
    {
        int x = c.X, w = c.W; var n = c.Npc; var sim = c.Sim;
        var items = n.Agenda.Items;
        Ui.Text($"Agenda ({items.Count}/{n.Agenda.Capacity})", x, y, 12, Palette.Text); y += 15;
        if (items.Count == 0) { Ui.Text("nothing planned", x, y, 11, Palette.Dim); y += 13; }
        foreach (var it in items)
        {
            Ui.Text(Fit($"{it.Goal} -> {sim.BName(it.Building)}  {CueText(it.Cue)}  (why: {it.Why})", 11, w), x, y, 11, Palette.Text);
            y += 13;
        }
        if (n.ForgotAt >= 0 && sim.Tick - n.ForgotAt < 120)
        {
            Ui.Text(Fit($"forgot why I came: {n.ForgotWhat}", 11, w), x, y, 11, Palette.Gold); y += 13;
        }
        return y + 3;
    }

    static string CueText(IntentCue cue) => cue switch
    {
        IntentCue.AfterWork => "after work",
        IntentCue.Evening => "evening",
        IntentCue.PassingBy => "passing by",
        _ => "now",
    };

    // Trims s with "..." so that it fits maxW pixels at the given size.
    static string Fit(string s, int size, int maxW)
    {
        if (Raylib.MeasureText(s, size) <= maxW) return s;
        int k = s.Length;
        while (k > 1 && Raylib.MeasureText(s.Substring(0, k) + "...", size) > maxW) k--;
        return s.Substring(0, k) + "...";
    }

    // One shop's belief: value, sink share and the three strongest episodes with their attention weights.
    static void Belief(PanelContext c, BeliefSnapshot b, int shop, int x, int y, int w)
    {
        Ui.Text(c.Sim.BName(shop), x, y, 12, Palette.Gold);
        if (!b.Valid) { Ui.Text("never asked", x, y + 14, 11, Palette.Dim); return; }
        string val = $"{b.Result:0.00}";
        Ui.Text(val, x + 52, y, 12, Palette.Text);
        int barX = x + 86;
        bool sure = c.Npc.Mem.UseConfidence && b.Confidence >= 0;
        if (sure)
        {
            var (word, wc) = b.Confidence >= 0.6 ? ("sure", Palette.Good) : b.Confidence >= 0.3 ? ("I think", Palette.Gold) : ("not sure", new Color(240, 170, 90, 255));
            int wx = x + 52 + Raylib.MeasureText(val, 12) + 6;
            Ui.Text(word, wx, y + 2, 10, wc);
            barX = wx + Raylib.MeasureText(word, 10) + 8;
        }
        Ui.Bar(barX, y + 2, x + w - barX, 9, b.Result, Palette.Good);
        if (sure) Ui.Bar(barX, y + 12, x + w - barX, 2, b.Confidence, new Color(180, 160, 255, 255));  // thin: how sure
        int d = c.Sim.Tick - b.Tick;
        Ui.Text($"{(d < 60 ? $"{d}m" : $"{d / 60}h")} ago, sink {b.Sink:0.00}, {b.Count} bound", x, y + 14, 10, Palette.Dim);
        Span<int> top = stackalloc int[3];
        int nTop = 0;
        for (int i = 0; i < b.Count; i++)
        {
            int pos = nTop;
            while (pos > 0 && b.Weight[top[pos - 1]] < b.Weight[i]) pos--;
            if (pos >= top.Length) continue;
            for (int j = Math.Min(nTop, top.Length - 1); j > pos; j--) top[j] = top[j - 1];
            top[pos] = i; if (nTop < top.Length) nTop++;
        }
        for (int k = 0; k < nTop; k++)
        {
            int i = top[k];
            bool had = b.Value[i] > 0.5;
            int ry = y + 28 + k * 13;
            Ui.Text($"{Ui.Clock(b.Tod[i])} {(had ? "goods" : "out")}{(b.Heard[i] ? "~" : "")}", x, ry, 10, had ? Palette.Good : Palette.Bad);
            Ui.Bar(x + 76, ry + 2, w - 106, 7, b.Weight[i] / Math.Max(0.05, b.Weight[top[0]]), had ? Palette.Good : Palette.Bad);
            Ui.Text($"{b.Weight[i]:0.00}", x + w - 28, ry, 10, Palette.Text);
        }
    }

    static int Strip(PanelContext c, int shop, string name, int y)
    {
        int x = c.X, h = 30, stripX = x + 44, stripW = c.W - 44;
        var sim = c.Sim; var m = c.Npc.Mem;
        Ui.Text(name, x, y + 9, 11, Palette.Dim);
        Raylib.DrawRectangle(stripX, y, stripW, h, new Color(34, 38, 48, 255));
        for (int hr = 0; hr <= 24; hr += 6)
        {
            int hx = stripX + hr * stripW / 24;
            Raylib.DrawLine(hx, y, hx, y + h, Palette.BarBack);
            if (hr < 24) Ui.Text($"{hr:00}", hx + 2, y + h + 1, 9, Palette.Dim);
        }
        for (int i = 0; i < m.Count; i++)
        {
            ref var memo = ref m.Items[i];
            if (memo.Kind != MemoKind.Stock || memo.Subject != shop) continue;
            float px = stripX + memo.TimeOfDay * (float)stripW / TownClock.TicksPerDay;
            float py = y + 5 + (i * 7 % 5) * 5;  // vertical jitter so overlapping episodes stay visible
            double a = 0.25 + 0.75 * Math.Min(1, m.Effective(i, sim.Tick));
            var col = Palette.WithAlpha(memo.Value > 0.5 ? Palette.Good : Palette.Bad, a);
            if (memo.Source >= 0) Raylib.DrawCircleLines((int)px, (int)py, 3, col);
            else Raylib.DrawCircle((int)px, (int)py, 3, col);
        }
        int nowX = stripX + sim.Tick % TownClock.TicksPerDay * stripW / TownClock.TicksPerDay;
        Raylib.DrawLine(nowX, y - 2, nowX, y + h + 2, Color.White);
        return y + h + 13;
    }
}
