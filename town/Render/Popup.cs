using System.Numerics;
using Raylib_cs;
using Town.Sim;

namespace Town.Render;

/// <summary>Small list of the people inside a clicked building; clicking a name selects that NPC.</summary>
public sealed class Popup
{
    const int RowH = 15, MaxRows = 12, W = 220;
    int _building = -1;
    Vector2 _at;
    readonly Scroller _scroll = new();

    Rectangle _box;
    public bool IsOpen => _building >= 0;
    public bool Covers(Vector2 p) => IsOpen && Raylib.CheckCollisionPointRec(p, _box);

    public void Open(int building, Vector2 at) { _building = building; _at = at; _scroll.Offset = 0; }
    public void Close() => _building = -1;

    /// <summary>Draws the popup; returns the NPC picked this frame or -1. Eats clicks inside its rectangle.</summary>
    public int Draw(TownSim sim, int selected)
    {
        if (_building < 0) return -1;
        var occ = sim.Occupants(_building);
        if (occ.Count == 0) { Close(); return -1; }
        int rows = Math.Min(MaxRows, occ.Count);
        float h = 22 + rows * RowH + 4;
        float px = Math.Min(_at.X + 8, Raylib.GetScreenWidth() - W - 8), py = Math.Min(_at.Y + 8, Raylib.GetScreenHeight() - h - 8);
        var box = new Rectangle(px, py, W, h);
        _box = box;
        Raylib.DrawRectangleRec(box, new Color(20, 22, 30, 240));
        Raylib.DrawRectangleLinesEx(box, 1, new Color(150, 190, 255, 255));
        Ui.Text($"{sim.BName(_building)}: {occ.Count} inside", (int)px + 6, (int)py + 4, 12, Palette.Gold);
        var view = new Rectangle(px, py + 20, W, rows * RowH);
        _scroll.Handle(view, occ.Count * RowH);
        int picked = -1;
        Raylib.BeginScissorMode((int)view.X, (int)view.Y, (int)view.Width, (int)view.Height);
        for (int k = 0; k < occ.Count; k++)
        {
            var n = sim.People[occ[k]];
            var row = new Rectangle(px + 2, view.Y + k * RowH - _scroll.Offset, W - 8, RowH);
            if (row.Y + RowH < view.Y || row.Y > view.Y + view.Height) continue;
            bool hot = Ui.Hover(row) && Ui.Hover(view);
            if (hot || n.Id == selected) Raylib.DrawRectangleRec(row, hot ? new Color(70, 90, 140, 200) : new Color(50, 60, 90, 160));
            Raylib.DrawCircle((int)px + 10, (int)row.Y + 7, 3, Palette.OfActivity(n.Activity));
            Ui.Text($"{n.Name}  {n.Job}  {n.Activity}", (int)px + 18, (int)row.Y + 2, 11, Palette.Text);
            if (hot && Ui.Pressed && !Ui.Consumed) picked = n.Id;
        }
        Raylib.EndScissorMode();
        Ui.ScrollBar(view, _scroll.Offset, occ.Count * RowH);
        if (Ui.Click(box) && picked >= 0) Close();
        return picked;
    }
}
