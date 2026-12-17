using Raylib_cs;
using Town.Sim;

namespace Town.Render;

/// <summary>Interactions: the NPC's event log (newest first) and the people it knows.</summary>
public sealed class LogTab
{
    readonly Scroller _scroll = new();
    const int PeopleRows = 8;

    public void Draw(PanelContext c, int y)
    {
        int x = c.X, w = c.W;
        var n = c.Npc; var sim = c.Sim;
        Ui.Text($"Event log ({n.LogCount}, newest first; click: person -> select, place -> highlight)", x, y, 11, Palette.Dim);
        y += 15;
        int peopleH = PeopleRows * 14 + 22;
        var view = new Rectangle(x, y, w, c.Bottom - y - peopleH - 6);
        int chars = (int)((w - 78) / 5.4);
        int total = 0;
        for (int k = 0; k < n.LogCount; k++) total += Math.Max(1, Ui.Wrapped(n.RecentEvent(k).Text, 0, 0, chars, 13, 11, Color.White, false)) * 13 + 3;
        _scroll.Handle(view, total);
        Raylib.BeginScissorMode((int)view.X, (int)view.Y, (int)view.Width, (int)view.Height);
        float ry = view.Y - _scroll.Offset;
        for (int k = 0; k < n.LogCount; k++)
        {
            var e = n.RecentEvent(k);
            int lines = Ui.Wrapped(e.Text, 0, 0, chars, 13, 11, Color.White, false);
            float h = lines * 13 + 3;
            if (ry + h > view.Y && ry < view.Y + view.Height) DrawEvent(c, e, x, (int)ry, w - 6, chars, h, view);
            ry += h;
        }
        Raylib.EndScissorMode();
        Ui.ScrollBar(view, _scroll.Offset, total);

        DrawPeople(c, (int)(view.Y + view.Height + 6));
    }

    static void DrawEvent(PanelContext c, NpcEvent e, int x, int y, int w, int chars, float h, Rectangle view)
    {
        var rect = new Rectangle(x, y, w, h);
        bool clickable = e.Other >= 0 || e.Building >= 0;
        if (clickable && Ui.Hover(rect) && Ui.Hover(view))
        {
            Raylib.DrawRectangleRec(rect, new Color(60, 70, 100, 160));
            if (e.Building >= 0) c.HoverBuilding = e.Building;
            if (e.Other >= 0) c.HoverNpc = e.Other;
            if (Ui.Click(rect))
            {
                if (e.Other >= 0) c.Select = e.Other;
                else { c.PinBuilding = e.Building; c.PinUntil = c.Wall + 3; }
            }
        }
        var col = Ui.EventColor(e.Kind);
        Raylib.DrawRectangle(x, y + 1, 12, 12, Palette.WithAlpha(col, 0.35));
        Ui.Text(Ui.EventGlyph(e.Kind), x + 3, y + 1, 11, col);
        Ui.Text(Ui.When(e.Tick), x + 16, y + 1, 10, Palette.Dim);
        Ui.Wrapped(e.Text, x + 72, y + 1, chars, 13, 11, Palette.Text, true);
    }

    // Top people by affinity; a click selects that NPC.
    static void DrawPeople(PanelContext c, int y)
    {
        int x = c.X, w = c.W;
        var m = c.Npc.Mem; var sim = c.Sim;
        Ui.Text("People known (by affinity)", x, y, 12, Palette.Text); y += 16;
        Span<int> top = stackalloc int[PeopleRows];
        int nTop = 0;
        for (int i = 0; i < m.Count; i++)
        {
            if (m.Items[i].Kind != MemoKind.Person) continue;
            int pos = nTop;
            while (pos > 0 && m.Items[top[pos - 1]].Value < m.Items[i].Value) pos--;
            if (pos >= top.Length) continue;
            for (int j = Math.Min(nTop, top.Length - 1); j > pos; j--) top[j] = top[j - 1];
            top[pos] = i; if (nTop < top.Length) nTop++;
        }
        if (nTop == 0) { Ui.Text("nobody yet", x, y, 11, Palette.Dim); return; }
        double max = Math.Max(1, m.Items[top[0]].Value);
        for (int k = 0; k < nTop; k++)
        {
            ref var p = ref m.Items[top[k]];
            var rect = new Rectangle(x, y, w, 14);
            if (Ui.Hover(rect))
            {
                Raylib.DrawRectangleRec(rect, new Color(60, 70, 100, 160));
                c.HoverNpc = p.Subject;
                if (Ui.Click(rect)) c.Select = p.Subject;
            }
            Ui.Text(sim.People[p.Subject].Name, x + 2, y + 1, 11, Palette.Text);
            Ui.Bar(x + 100, y + 3, w - 160, 8, p.Value / max, new Color(240, 110, 180, 255));
            Ui.Text($"{p.Value:0.00}", x + w - 44, y + 1, 11, Palette.Dim);
            y += 14;
        }
    }
}
