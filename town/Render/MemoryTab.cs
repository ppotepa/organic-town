using Raylib_cs;
using Town.Sim;

namespace Town.Render;

/// <summary>Memory: every trace of the NPC, grouped by kind, filterable and scrollable.</summary>
public sealed class MemoryTab
{
    const int Row = 15;
    const int Kinds = 13;                                             // by MemoKind: Place, Stock, Person, Route, Animal, Rule, Outcome, Promise, Story, Incident, Category, Remedy, Price
    const int PerRow = 7;
    readonly bool[] _show = { true, true, true, true, true, true, true, true, true, true, true, true, true };
    static readonly string[] KindNames = { "Places", "Stock", "People", "Routes", "Animals", "Rules", "Outcomes", "Promises", "Stories", "Incidents", "Categories", "Remedies", "Prices" };
    static readonly string[] ButtonNames = { "Place", "Stock", "Ppl", "Route", "Anim", "Rule", "Out", "Prom", "Story", "Inc", "Cat", "Cure", "Price" };
    static readonly string[] Tags = { "Pl", "St", "Pe", "Rt", "An", "Ru", "Ou", "Pr", "Lg", "In", "Ca", "Re", "$" };   // Lg: legend (story)
    readonly Scroller _scroll = new();
    readonly int[] _counts = new int[Kinds];

    public void Draw(PanelContext c, int y)
    {
        int x = c.X, w = c.W;
        var m = c.Npc.Mem; var sim = c.Sim;
        var counts = _counts; Array.Clear(counts);
        for (int i = 0; i < m.Count; i++) counts[(int)m.Items[i].Kind]++;
        int bw = (w - 72) / PerRow;
        for (int k = 0; k < Kinds; k++)
        {
            // Two rows of buttons (packet 14.3; seven a row since the Price kind of 16.3): the name on the first line and the count below it, both centred.
            var rect = new Rectangle(x + (k % PerRow) * (bw + 2), y + (k / PerRow) * 24, bw, 22);
            bool clicked = Ui.Button(rect, "", _show[k], 8);
            Color ink = _show[k] ? Color.White : Palette.Text;
            string name = ButtonNames[k], count = counts[k].ToString();
            Ui.Text(name, (int)(rect.X + (rect.Width - Raylib.MeasureText(name, 8)) / 2), (int)rect.Y + 3, 8, ink);
            Ui.Text(count, (int)(rect.X + (rect.Width - Raylib.MeasureText(count, 8)) / 2), (int)rect.Y + 12, 8, ink);
            if (clicked) _show[k] = !_show[k];
        }
        if (Ui.Button(new Rectangle(x + PerRow * (bw + 2), y, w - PerRow * (bw + 2), 46), "K: rt", c.ShowRoutes, 11)) c.ShowRoutes = !c.ShowRoutes;
        y += 52;
        Ui.Text("subject", x + 22, y, 10, Palette.Dim);
        Ui.Text("value", x + 100, y, 10, Palette.Dim); Ui.Text("observed", x + 172, y, 10, Palette.Dim);
        Ui.Text("source", x + 226, y, 10, Palette.Dim);
        bool att = m.EncodingAttention;
        Ui.Text("strength", x + (att ? 300 : 316), y, 10, Palette.Dim);
        if (att) Ui.Text("clarity", x + 350, y, 10, Palette.Dim);
        y += 13;

        var view = new Rectangle(x, y, w, c.Bottom - y - 6);
        int rows = 0;
        for (int k = 0; k < Kinds; k++) if (_show[k] && counts[k] > 0) rows += counts[k] + 1;
        _scroll.Handle(view, rows * Row);
        Raylib.BeginScissorMode((int)view.X, (int)view.Y, (int)view.Width, (int)view.Height);
        int r = 0;
        for (int k = 0; k < Kinds; k++)
        {
            if (!_show[k] || counts[k] == 0) continue;
            int ry = (int)(view.Y + r * Row - _scroll.Offset);
            if (ry > -Row && ry < view.Y + view.Height) Ui.Text($"{KindNames[k]} ({counts[k]})", x, ry + 2, 11, Palette.Gold);
            r++;
            for (int i = 0; i < m.Count; i++)
            {
                if ((int)m.Items[i].Kind != k) continue;
                ry = (int)(view.Y + r * Row - _scroll.Offset);
                r++;
                if (ry < view.Y - Row || ry > view.Y + view.Height) continue;
                DrawRow(c, i, x, ry, w - 6, view);
            }
        }
        Raylib.EndScissorMode();
        Ui.ScrollBar(view, _scroll.Offset, rows * Row);
    }

    static void DrawRow(PanelContext c, int slot, int x, int y, int w, Rectangle view)
    {
        var sim = c.Sim; var m = c.Npc.Mem;
        ref var t = ref m.Items[slot];
        var rect = new Rectangle(x, y, w, Row);
        if (Ui.Hover(rect) && Ui.Hover(view))
        {
            Raylib.DrawRectangleRec(rect, new Color(60, 70, 100, 160));
            if (t.Kind == MemoKind.Person) c.HoverNpc = t.Subject;
            else if (t.Kind == MemoKind.Route) c.HoverRoute = slot;
            else if (t.Kind == MemoKind.Animal) { c.HoverAnimal = t.Subject; if (Ui.Click(rect)) c.PickAnimal = t.Subject; }
            else if (t.Kind is not (MemoKind.Outcome or MemoKind.Promise or MemoKind.Story or MemoKind.Incident or MemoKind.Category or MemoKind.Remedy)) c.HoverBuilding = t.Subject;
            if (t.Kind == MemoKind.Person && Ui.Click(rect)) c.Select = t.Subject;
        }
        bool route = t.Kind == MemoKind.Route;
        string name = t.Kind == MemoKind.Person ? sim.People[t.Subject].Name : t.Kind == MemoKind.Animal ? sim.Animals[t.Subject].Name : route ? $"{sim.BName(t.From)} > {sim.BName(t.Subject)}"
            : t.Kind == MemoKind.Rule ? $"{sim.BName(t.Subject)} {t.From * 2:00}-{t.From * 2 + 2:00}h"
            : t.Kind == MemoKind.Outcome ? $"{(Option)t.Subject} {t.From / Context.Needs * 4:00}h {(Need)(t.From % Context.Needs)}"
            : t.Kind == MemoKind.Promise ? (t.Subject >= 0 ? $"owe {sim.People[t.Subject].Name}" : "owe the bank")
            : t.Kind == MemoKind.Incident ? (t.From >= 0 && t.From < sim.People.Count ? $"crime {t.Subject}: {sim.People[t.From].Name}" : $"crime {t.Subject}")
            : t.Kind == MemoKind.Story ? $"story of {sim.Stories[t.Subject].DeadName}"
            : t.Kind == MemoKind.Category ? t.Subject switch
            {
                0 => $"food shops {t.From * 2:00}-{t.From * 2 + 2:00}h",
                1 => $"{sim.BName(t.From)} steals",
                2 => "animals",
                _ => $"category {t.Subject}",
            }
            : t.Kind == MemoKind.Remedy ? $"remedy {t.Subject}"
            : sim.BName(t.Subject);
        Ui.Text(Tags[(int)t.Kind], x + 2, y + 2, 11, Palette.Dim);
        Ui.Text(name, x + 22, y + 2, route ? 10 : 11, Palette.Text);
        string val; Color vc;
        switch (t.Kind)
        {
            case MemoKind.Stock: val = t.Value > 0.5 ? "had goods" : "sold out"; vc = t.Value > 0.5 ? Palette.Good : Palette.Bad; break;
            case MemoKind.Person: val = $"affinity {t.Value:0.00}"; vc = new Color(240, 110, 180, 255); break;
            case MemoKind.Route: val = $"{t.Value:0}t"; vc = new Color(90, 220, 200, 255); break;
            case MemoKind.Animal: val = t.Value > 0.5 ? "dangerous" : "harmless"; vc = t.Value > 0.5 ? Palette.Bad : Palette.Good; break;
            case MemoKind.Rule: val = $"goods {t.Value:P0} ({t.Count})"; vc = Palette.Mix(Palette.Bad, Palette.Good, t.Value); break;
            case MemoKind.Outcome: val = $"reward {t.Value:+0.00;-0.00} +{t.Count}m"; vc = t.Value >= 0 ? Palette.Good : Palette.Bad; break;
            case MemoKind.Promise: val = $"{t.Value:0} due {Ui.When(t.Count)}"; vc = Palette.Bad; break;
            case MemoKind.Incident: val = $"sure {t.Value:0.00}"; vc = Palette.Bad; break;
            case MemoKind.Category: val = $"{t.Value:0.00} ({t.Count})"; vc = new Color(150, 200, 255, 255); break;
            case MemoKind.Remedy: val = $"helps {t.Value:0.00}"; vc = Palette.Mix(Palette.Bad, Palette.Good, t.Value); break;
            case MemoKind.Story: val = $"day {t.Value:0} told {t.Count}x"; vc = new Color(200, 160, 255, 255); break;
            default: val = "known"; vc = Palette.Dim; break;
        }
        Ui.Text(val, x + (route ? 140 : 100), y + 2, 11, vc);
        if (t.Kind != MemoKind.Rule) Ui.Text(Ui.When(t.ObservedAt), x + 172, y + 2, 10, Palette.Dim);
        if (t.Source >= 0 && m.SourceMemory && !m.SourceRemembered(slot, sim.Tick))
            Ui.Text(m.SourceText(slot, sim.Tick, id => sim.People[id].Name), x + 226, y + 2, 10, Palette.Dim);  // teller forgotten (stage 1.3)
        else
            Ui.Text(t.Kind == MemoKind.Rule ? "summary" : t.Source < 0 ? "seen" : $"heard: {sim.People[t.Source].Name}", x + 226, y + 2, 10, t.Source < 0 ? Palette.Text : new Color(240, 170, 90, 255));
        double eff = m.Effective(slot, sim.Tick);
        // With attention on, the strength bar gets narrower to leave room for the blur text and the clarity bar at the right
        // (the row is only ~375 px wide and the scrollbar takes the rest).
        bool att = m.EncodingAttention;
        Ui.Bar(x + (att ? 304 : 316), y + 4, att ? 20 : 40, 7, eff / 5, t.Pinned ? Palette.Gold : new Color(90, 150, 240, 255));
        if (att && t.Kind != MemoKind.Route)  // routes are never encoded, so they have no clarity
        {
            if ((t.Kind == MemoKind.Stock || t.Kind == MemoKind.Animal) && t.BlurMinutes > 0)
                Ui.Text($"±{t.BlurMinutes}m", x + 326, y + 3, 8, Palette.Dim);
            Ui.Bar(x + 350, y + 5, 22, 6, t.Clarity, Palette.Mix(Palette.Bad, Palette.Good, t.Clarity));
        }
        if (t.Pinned) Ui.Text("*", att ? x + 326 : x + w - 8, y + 1, 12, Palette.Gold);
    }
}
