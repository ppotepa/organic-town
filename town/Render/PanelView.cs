using Raylib_cs;
using Town.Sim;

namespace Town.Render;

/// <summary>What a tab needs to draw, and what it reports back (selection and map highlights).</summary>
public sealed class PanelContext
{
    public TownSim Sim = null!;
    public Npc Npc = null!;
    public NpcSnapshot Snap = null!;
    public int X, W, Bottom;
    public int Select = -1, HoverBuilding = -1, HoverNpc = -1, HoverRoute = -1, HoverBridge = -1, HoverAnimal = -1, PickAnimal = -1;   // outputs
    public int SelAnimal = -1;                                   // selected animal (input)
    public bool ShowRoutes, ShowBrain;                                      // draw all remembered routes of the selected NPC
    public int PinBuilding = -1; public double PinUntil;           // building highlighted by a click, until wall time
    public double Wall;
}

/// <summary>Side panel: selected NPC header, tab headers and the active tab.</summary>
public sealed class PanelView
{
    public static readonly string[] TabNames = { "1 Over", "2 Mem", "3 Evts", "4 Town", "5 Folk", "6 Wild", "7 Why", "8 Law" };   // short: eight tabs share 380 px
    readonly int _x, _y, _w;
    int _tab;
    public int Tab { get => _tab; set { if (value != _tab) { _scroll = 0; _tab = value; } } }
    float _scroll; int _contentH;   // vertical scroll of the Town tab (Town and Wild) and its last measured height
    readonly OverviewTab _overview = new();
    readonly MemoryTab _memory = new();
    readonly LogTab _log = new();
    readonly TownTab _town = new();
    readonly PeopleTab _people = new();
    readonly WildTab _wild = new();
    readonly WhyTab _why = new();
    readonly LawTab _law = new();
    public readonly PanelContext Ctx = new();
    public string DescribeAnimal(Animal a) => _wild.DescribePublic(a);

    public PanelView(int x, int y, int w, int bottom)
    {
        _x = x; _y = y; _w = w;
        Ctx.X = x + 10; Ctx.W = w - 20; Ctx.Bottom = bottom;
    }

    public void Draw(TownSim sim, Npc npc, NpcSnapshot snap, double wall)
    {
        var c = Ctx;
        c.Sim = sim; c.Npc = npc; c.Snap = snap; c.Wall = wall;
        c.Select = -1; c.HoverBuilding = -1; c.HoverNpc = -1; c.HoverRoute = -1; c.HoverBridge = -1; c.HoverAnimal = -1; c.PickAnimal = -1;
        Raylib.DrawRectangle(_x, _y, _w, c.Bottom - _y, Palette.PanelBack);
        if (c.PinUntil < wall) c.PinBuilding = -1;
        _town.Sample(sim);

        if (Raylib.IsKeyPressed(KeyboardKey.Seven)) Tab = 6;   // 7 Why (the viewer's own key handler only knows 1-6)
        int y = _y + 6, x = c.X;
        var m = npc.Mem;
        Ui.Text($"#{npc.Id} {npc.Name}   {npc.Job}", x, y, 16, Palette.Text); y += 19;
        Ui.Text($"brain {m.Capacity} slots, {m.Molecules} molecules, {m.Mode}", x, y, 12, Palette.Dim); y += 17;
        int tw = c.W / TabNames.Length;
        for (int i = 0; i < TabNames.Length; i++)
            if (Ui.Button(new Rectangle(x + i * tw, y, tw - 2, 22), TabNames[i], Tab == i, 10)) Tab = i;
        y += 28;
        int viewTop = y, viewH = c.Bottom - y;
        float maxScroll = Math.Max(0, _contentH - viewH);
        if ((Tab == 3 || Tab == 5) && maxScroll > 0 && Ui.Hover(new Rectangle(_x, viewTop, _w, viewH)) && !(Tab == 5 && Ui.Hover(_wild.ListView)) && Ui.Wheel != 0) _scroll -= Ui.Wheel * 40;
        _scroll = Math.Clamp(_scroll, 0, Tab is 3 or 5 ? maxScroll : 0);
        int sy = (int)_scroll;
        Raylib.BeginScissorMode(_x, viewTop, _w, viewH);
        switch (Tab)
        {
            case 0: _overview.Draw(c, y); break;
            case 1: _memory.Draw(c, y); break;
            case 2: _log.Draw(c, y); break;
            case 3: _contentH = _town.Draw(c, y - sy) + sy - viewTop + 8; break;
            case 4: _people.Draw(c, y); break;
            case 5: _contentH = _wild.Draw(c, y - sy) + sy - viewTop + 8; break;
            case 7: _law.Draw(c, y); break;
            default: _why.Draw(c, y); break;
        }
        Raylib.EndScissorMode();
        if ((Tab == 3 || Tab == 5) && maxScroll > 0)
        {
            float th = Math.Max(20, viewH * viewH / (float)_contentH);
            float ty = viewTop + (viewH - th) * (_scroll / maxScroll);
            Raylib.DrawRectangle(_x + _w - 5, viewTop, 3, viewH, new Color(255, 255, 255, 25));
            Raylib.DrawRectangle(_x + _w - 5, (int)ty, 3, (int)th, new Color(255, 255, 255, 120));
        }
    }
}
