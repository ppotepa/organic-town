using System.Numerics;
using Raylib_cs;

namespace Town.Render;

/// <summary>
/// Map camera. World coordinates are continuous tile units (tile i spans [i, i+1)); the camera shows
/// a window of the map centred on (Cx, Cy) at Zoom x the base tile size. Zooms smoothly toward the cursor.
/// </summary>
public sealed class Camera
{
    public const double MinZoom = 1, MaxZoom = 6;
    public double Zoom = 1, TargetZoom = 1, Cx, Cy;
    public bool Follow;
    readonly int _mapW, _mapH;
    readonly float _tile;                     // base pixels per tile: 9 on the 128-wide map, 4.5 on the 256-wide one
    readonly Rectangle _view;                 // the map's rectangle on screen
    bool _anchored; Vector2 _anchorScreen; double _ax, _ay;
    bool _panning;

    public Camera(int mapW, int mapH, float tilePx, Rectangle view)
    {
        _mapW = mapW; _mapH = mapH; _tile = tilePx; _view = view;
        Reset();
    }

    public float Scale => (float)(_tile * Zoom);   // pixels per tile
    public bool ZoomedIn => Zoom > 1.02;
    float Ox => _view.X + _view.Width / 2;
    float Oy => _view.Y + _view.Height / 2;

    public void Reset() { Zoom = TargetZoom = 1; Cx = _mapW / 2.0; Cy = _mapH / 2.0; Follow = false; _anchored = false; }

    public void Set(double zoom, double cx, double cy) { Zoom = TargetZoom = zoom; Cx = cx; Cy = cy; _anchored = false; Clamp(); }

    public void CenterOn(double ux, double uy, double minZoom = 1)
    {
        Cx = ux; Cy = uy;
        if (TargetZoom < minZoom) { TargetZoom = minZoom; _anchored = false; }
        Clamp();
    }

    public Vector2 ToScreen(double ux, double uy) => new(Ox + (float)((ux - Cx) * Scale), Oy + (float)((uy - Cy) * Scale));

    public (double X, double Y) ToWorld(Vector2 s) => (Cx + (s.X - Ox) / Scale, Cy + (s.Y - Oy) / Scale);

    /// <summary>Visible world rectangle in tile units.</summary>
    public (double X0, double Y0, double W, double H) Visible()
    {
        double w = _view.Width / Scale, h = _view.Height / Scale;
        return (Cx - w / 2, Cy - h / 2, w, h);
    }

    /// <summary>Wheel zoom toward the cursor, right/middle-drag pan, follow. Call once per frame.</summary>
    public void Update(double dt, bool mouseOnMap, double followX, double followY)
    {
        if (mouseOnMap && Ui.Wheel != 0)
        {
            TargetZoom = Math.Clamp(TargetZoom * Math.Pow(1.2, Ui.Wheel), MinZoom, MaxZoom);
            _anchorScreen = Ui.Mouse; (_ax, _ay) = ToWorld(Ui.Mouse); _anchored = true;
        }
        if (Math.Abs(TargetZoom - Zoom) > 0.002) Zoom += (TargetZoom - Zoom) * Math.Min(1, dt * 14);
        else Zoom = TargetZoom;
        if (_anchored)
        {
            Cx = _ax - (_anchorScreen.X - Ox) / Scale; Cy = _ay - (_anchorScreen.Y - Oy) / Scale;
            if (Zoom == TargetZoom) _anchored = false;
        }

        bool drag = Raylib.IsMouseButtonDown(MouseButton.Right) || Raylib.IsMouseButtonDown(MouseButton.Middle);
        if (!drag) _panning = false;
        else if (!_panning && mouseOnMap && (Raylib.IsMouseButtonPressed(MouseButton.Right) || Raylib.IsMouseButtonPressed(MouseButton.Middle))) _panning = true;
        if (_panning)
        {
            var d = Raylib.GetMouseDelta();
            Cx -= d.X / Scale; Cy -= d.Y / Scale;
            Follow = false;
        }
        else if (Follow)
        {
            double k = Math.Min(1, dt * 8);
            Cx += (followX - Cx) * k; Cy += (followY - Cy) * k;
        }
        Clamp();
    }

    void Clamp()
    {
        double hw = _view.Width / Scale / 2, hh = _view.Height / Scale / 2;
        Cx = hw * 2 >= _mapW ? _mapW / 2.0 : Math.Clamp(Cx, hw, _mapW - hw);
        Cy = hh * 2 >= _mapH ? _mapH / 2.0 : Math.Clamp(Cy, hh, _mapH - hh);
    }
}
