using Raylib_cs;
using Town.Sim;

namespace Town.Render;

/// <summary>Wild: the selected animal (temperament, drives, log), the animal list, active hunts and deaths.</summary>
public sealed class WildTab
{
    static readonly string[] Short = { "Boldness", "Explore", "Activity", "Social", "Aggress." };
    readonly Scroller _list = new();
    readonly Dictionary<int, (Animal A, string Text)> _desc = new();

    // Temperament description, cached per animal (Describe allocates).
    string Describe(Animal a)
    {
        if (_desc.TryGetValue(a.Id, out var d) && ReferenceEquals(d.A, a)) return d.Text;
        string t = a.T.Describe();
        _desc[a.Id] = (a, t);
        return t;
    }

    public string DescribePublic(Animal a) => Describe(a);

    public void Draw(PanelContext c, int y)
    {
        int x = c.X, w = c.W; var sim = c.Sim;
        if (c.SelAnimal < 0 || c.SelAnimal >= sim.Animals.Count)
        {
            Ui.Text("Click an animal on the map or in the list below.", x, y, 12, Palette.Dim);
            y += 20;
        }
        else y = Detail(c, sim.Animals[c.SelAnimal], y);

        y = AnimalList(c, y + 4);
        y = Hunts(c, y + 6);
        Deaths(c, y + 6);
    }

    int Detail(PanelContext c, Animal a, int y)
    {
        int x = c.X, w = c.W; var sim = c.Sim;
        Raylib.DrawCircle(x + 5, y + 7, 5, Palette.OfSpecies(a.Species));
        Ui.Text($"{a.Name}  ({a.Species}, gen {a.Generation})  {(a.Dead ? "DEAD" : a.State.ToString())}", x + 14, y, 13, a.Dead ? Palette.Bad : Palette.Text);
        y += 16;
        Ui.Text($"{Describe(a)};  {a.Cause}", x, y, 11, Palette.Dim); y += 14;
        for (int i = 0; i < 5; i++)
        {
            Ui.LabeledBar(Short[i], x, y, w, a.T[i], new Color(140, 170, 240, 255), $"{a.T[i]:0.00}");
            y += 12;
        }
        var b = a.Brain;
        Ui.LabeledBar("hunger", x, y, w, b.Hunger, new Color(240, 170, 60, 255), $"{b.Hunger:0.00}"); y += 12;
        Ui.LabeledBar("fear", x, y, w, b.Fear, Palette.Bad, $"{b.Fear:0.00}"); y += 12;
        Ui.LabeledBar("fatigue", x, y, w, b.Fatigue, new Color(160, 145, 190, 255), $"{b.Fatigue:0.00}"); y += 12;
        Ui.LabeledBar("health", x, y, w, a.Health / Math.Max(1, a.MaxHealth), Palette.Good, $"{a.Health:0}/{a.MaxHealth:0}"); y += 12;
        Ui.LabeledBar("stamina", x, y, w, a.Stamina, new Color(90, 200, 220, 255), $"{a.Stamina:0.00}"); y += 14;
        Ui.Text($"kills {a.Kills}  bites {a.Bites}  hits taken {a.HitsTaken}  born {Ui.When(a.BornTick)}", x, y, 11, Palette.Dim); y += 15;
        if (Ui.Button(new Rectangle(x, y, 180, 20), "B: brain map on the map", c.ShowBrain, 11)) c.ShowBrain = !c.ShowBrain;
        Ui.Text(c.ShowBrain ? "red = danger, green = food" : "", x + 190, y + 4, 11, Palette.Dim);
        y += 26;
        // Its own event log.
        int rows = Math.Min(5, a.LogCount);
        for (int k = 0; k < rows; k++)
        {
            var e = a.RecentEvent(k);
            var col = Ui.EventColor(e.Kind);
            Ui.Text(Ui.When(e.Tick), x, y, 10, Palette.Dim);
            string t = e.Text.Length > 52 ? e.Text.Substring(0, 51) + "..." : e.Text;
            Ui.Text(t, x + 66, y, 10, col);
            y += 12;
        }
        return y;
    }

    int AnimalList(PanelContext c, int y)
    {
        int x = c.X, w = c.W; var sim = c.Sim;
        int alive = 0;
        foreach (var a in sim.Animals) if (!a.Dead) alive++;
        Ui.Text($"Animals alive {alive} of {sim.Animals.Count}   (click: select)", x, y, 12, Palette.Text); y += 16;
        var view = new Rectangle(x, y, w, 8 * 13);
        _list.Handle(view, alive * 13);
        Raylib.BeginScissorMode((int)view.X, (int)view.Y, (int)view.Width, (int)view.Height);
        int row = 0;
        for (int i = 0; i < sim.Animals.Count; i++)
        {
            var a = sim.Animals[i];
            if (a.Dead) continue;
            float ry = view.Y + row * 13 - _list.Offset; row++;
            if (ry < view.Y - 13 || ry > view.Y + view.Height) continue;
            var rect = new Rectangle(x, ry, w - 6, 13);
            if (Ui.Hover(rect) && Ui.Hover(view))
            {
                Raylib.DrawRectangleRec(rect, new Color(60, 70, 100, 160));
                c.HoverAnimal = i;
                if (Ui.Click(rect)) c.PickAnimal = i;
            }
            if (i == c.SelAnimal) Raylib.DrawRectangleLinesEx(rect, 1, Color.White);
            Raylib.DrawCircle(x + 6, (int)ry + 6, 3, Palette.OfSpecies(a.Species));
            Ui.Text(a.Name, x + 14, (int)ry + 1, 11, Palette.Text);
            Ui.Text(a.State.ToString(), x + 120, (int)ry + 1, 11, a.State is AnimalState.Chasing or AnimalState.Attacking ? Palette.Bad : a.State == AnimalState.Fleeing ? Palette.Gold : Palette.Dim);
            Ui.Bar(x + 210, (int)ry + 3, 80, 7, a.Health / Math.Max(1, a.MaxHealth), Palette.Good);
            Ui.Text($"k{a.Kills}", x + 300, (int)ry + 1, 10, Palette.Dim);
        }
        Raylib.EndScissorMode();
        Ui.ScrollBar(view, _list.Offset, alive * 13);
        return (int)(view.Y + view.Height);
    }

    int Hunts(PanelContext c, int y)
    {
        int x = c.X; var sim = c.Sim;
        int active = 0;
        foreach (var h in sim.Hunts) if (h.Active) active++;
        Ui.Text($"Hunts: {active} active, {sim.Hunts.Count} total   calls made {sim.CallsMade}   injuries {sim.Injuries}", x, y, 12, Palette.Text); y += 16;
        int shown = 0;
        for (int i = sim.Hunts.Count - 1; i >= 0 && shown < 4; i--)
        {
            var h = sim.Hunts[i];
            if (!h.Active && shown >= 2 && active > 0) continue;
            string target = h.Target >= 0 && h.Target < sim.Animals.Count ? sim.Animals[h.Target].Name : "?";
            string state = h.Active ? $"{h.Members.Count} hunting (max {h.MaxSize})" : $"{h.Outcome}";
            Ui.Text($"{Ui.When(h.StartTick)}  {target}  led by {sim.People[h.Leader].Name}: {state}", x, y, 10, h.Active ? Palette.Bad : Palette.Dim);
            y += 12; shown++;
        }
        if (shown == 0) { Ui.Text("no hunts yet", x, y, 10, Palette.Dim); y += 12; }
        return y;
    }

    void Deaths(PanelContext c, int y)
    {
        int x = c.X; var sim = c.Sim;
        Ui.Text($"Animal deaths: {sim.AnimalDeaths.Count}", x, y, 12, Palette.Text); y += 16;
        for (int i = sim.AnimalDeaths.Count - 1, k = 0; i >= 0 && k < 4; i--, k++)
        {
            var d = sim.AnimalDeaths[i];
            Ui.Text($"{Ui.When(d.Died)}  {d.Species}, lived {(d.Died - d.Born) / 60}h: {d.Cause}", x, y, 10, Palette.Dim);
            y += 12;
        }
    }
}
