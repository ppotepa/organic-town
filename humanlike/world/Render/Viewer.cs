using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using HumanLikeWorld.Sim;
using Raylib_cs;

namespace HumanLikeWorld.Render;

/// <summary>Live window: map, selected-humanlike memory overlays, side panel and charts.</summary>
public static class Viewer
{
    public static void Run(Simulation sim) => new Session(sim).Run();

    sealed class Session
    {
        const int WinW = 1570, WinH = 860, MapX = 10, MapY = 44, MapW = 1150, MapH = 770, PanelX = 1170, PanelW = 395;
        static readonly int[] Speeds = { 1, 5, 15, 60, 240, 1000, 4000 };

        Simulation _sim;
        readonly Config _cfg;
        readonly MapView _map;
        readonly PanelView _panel;
        readonly Charts _charts;
        RecallSnapshot[] _recalls;
        int _speedIdx = 2, _selected = 0;
        bool _paused, _help, _showCharts = true;
        double _acc, _alpha = 1;
        int _lastSeason;
        double _seasonFlash = -10;
        // Statistics shown in the header and printed by the auto-close test.
        double _tickWindowStart; long _tickWindowCount; double _actualTps;
        long _totalSteps, _frames;
        readonly Stopwatch _frameClock = new();

        public Session(Simulation sim)
        {
            _sim = sim; _cfg = sim.Cfg;
            _map = new MapView(_cfg, MapX, MapY, MapW, MapH);
            _panel = new PanelView(_cfg, PanelX, MapY, PanelW);
            _charts = new Charts(_cfg.HumanLikeCount);
            _recalls = NewRecalls();
        }

        RecallSnapshot[] NewRecalls() =>
            _sim.HumanLikes.Select(a => new RecallSnapshot(a.Brain.Molecules + 1)).ToArray();

        public void Run()
        {
            double autoClose = double.TryParse(Environment.GetEnvironmentVariable("HUMANLIKE_AUTOCLOSE_SECONDS"),
                NumberStyles.Float, CultureInfo.InvariantCulture, out var ac) ? ac : -1;
            bool screenshot = Environment.GetEnvironmentVariable("HUMANLIKE_SCREENSHOT") == "1";
            if (int.TryParse(Environment.GetEnvironmentVariable("HUMANLIKE_SPEED_INDEX"), out var si)) _speedIdx = Math.Clamp(si, 0, Speeds.Length - 1);
            if (screenshot)
            {
                _selected = Math.Min(70, _sim.HumanLikes.Count - 1); _speedIdx = 3;
                for (int i = 0; i < 2500; i++) StepOnce(0); // warm up so memories exist
            }

            Raylib.SetConfigFlags(ConfigFlags.VSyncHint);
            Raylib.InitWindow(WinW, WinH, "HumanLike world: memory at work");
            Raylib.SetTargetFPS(60);
            Raylib.SetExitKey(KeyboardKey.Null);
            double start = Raylib.GetTime(), end = start; bool shot = false;
            _lastSeason = _sim.Season; _tickWindowStart = start;

            while (!Raylib.WindowShouldClose())
            {
                double wall = Raylib.GetTime();
                _frameClock.Restart();
                HandleInput();
                Advance(Math.Min(Raylib.GetFrameTime(), 0.1), wall);
                _charts.Update(_sim, wall);
                Render(wall);
                _frames++; end = wall;

                if (screenshot && !shot && wall - start > 3 && (_recalls[_selected].Valid && wall - _recalls[_selected].WallTime < 0.5 || wall - start > 10))
                {
                    var img = Raylib.LoadImageFromScreen();
                    Raylib.ExportImage(img, Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "Render", "screenshot.png"));
                    Raylib.UnloadImage(img); shot = true;
                }
                if (autoClose > 0 && wall - start > autoClose) break;
            }
            Raylib.CloseWindow();
            if (autoClose > 0)
            {
                double el = Math.Max(0.001, end - start);
                Console.WriteLine($"speed {Speeds[_speedIdx]} ticks/s: {_frames / el:0.0} fps, {(double)_totalSteps / Math.Max(1, _frames):0.0} steps/frame, {_totalSteps / el:0} ticks/s actual");
            }
        }

        void HandleInput()
        {
            if (Raylib.IsKeyPressed(KeyboardKey.Space)) _paused = !_paused;
            if (Raylib.IsKeyPressed(KeyboardKey.Up) || Raylib.IsKeyPressed(KeyboardKey.Equal) || Raylib.IsKeyPressed(KeyboardKey.KpAdd))
                _speedIdx = Math.Min(Speeds.Length - 1, _speedIdx + 1);
            if (Raylib.IsKeyPressed(KeyboardKey.Down) || Raylib.IsKeyPressed(KeyboardKey.Minus) || Raylib.IsKeyPressed(KeyboardKey.KpSubtract))
                _speedIdx = Math.Max(0, _speedIdx - 1);
            if (Raylib.IsKeyPressed(KeyboardKey.H)) _help = !_help;
            if (Raylib.IsKeyPressed(KeyboardKey.G)) _showCharts = !_showCharts;
            if (Raylib.IsKeyPressed(KeyboardKey.Tab) || Raylib.IsKeyPressed(KeyboardKey.N)) _selected = (_selected + 1) % _sim.HumanLikes.Count;
            if (Raylib.IsKeyPressed(KeyboardKey.P)) _selected = (_selected + _sim.HumanLikes.Count - 1) % _sim.HumanLikes.Count;
            if (Raylib.IsKeyPressed(KeyboardKey.R)) Reset();
            if (Raylib.IsMouseButtonPressed(MouseButton.Left))
            {
                var m = Raylib.GetMousePosition();
                if (_map.Contains(m)) { int i = _map.Pick(m); if (i >= 0) _selected = i; }
            }
        }

        void Reset()
        {
            _sim = new Simulation(_cfg);
            _recalls = NewRecalls();
            _acc = 0; _lastSeason = 0; _alpha = 1;
        }

        /// <summary>Fixed-timestep accumulator with a time budget per frame.</summary>
        void Advance(double dt, double wall)
        {
            int tps = Speeds[_speedIdx];
            if (_paused) { _alpha = 1; return; }
            _acc += dt * tps;
            long budget = Stopwatch.Frequency * 11 / 1000;
            int steps = 0;
            while (_acc >= 1)
            {
                StepOnce(wall);
                _acc -= 1; steps++;
                if (_frameClock.ElapsedTicks > budget) { _acc = Math.Min(_acc, 1); break; } // frame budget hit: drop the backlog
            }
            _totalSteps += steps; _tickWindowCount += steps;
            _alpha = tps <= 120 ? Math.Clamp(_acc, 0, 1) : 1;
            if (wall - _tickWindowStart >= 0.5)
            {
                _actualTps = _tickWindowCount / (wall - _tickWindowStart);
                _tickWindowStart = wall; _tickWindowCount = 0;
            }
        }

        void StepOnce(double wall)
        {
            _sim.Step();
            // Keep our own copy of each humanlike's latest place recall.
            for (int i = 0; i < _sim.HumanLikes.Count; i++)
            {
                var rec = _sim.HumanLikes[i].Brain.LastRecall;
                if (rec.Kind == TraceKind.Place && rec.Tick == _sim.Tick) _recalls[i].Capture(_sim.HumanLikes[i].Brain, wall);
            }
            if (_sim.Season != _lastSeason) { _lastSeason = _sim.Season; _seasonFlash = Raylib.IsWindowReady() ? Raylib.GetTime() : 0; }
        }

        void Render(double wall)
        {
            Raylib.BeginDrawing();
            Raylib.ClearBackground(Palette.Background);
            _map.Draw(_sim, _selected, _recalls[_selected], _alpha, wall);
            DrawHeader();
            int y = _panel.Draw(_sim, _sim.HumanLikes[_selected], _recalls[_selected], wall);
            if (_showCharts)
            {
                int h = Math.Min(140, (WinH - y - 20) / 2);
                if (h > 60) _charts.Draw(_sim, _selected, PanelX + 10, WinH - 2 * h - 16, PanelW - 20, h);
            }
            if (wall - _seasonFlash < 2.5)
            {
                double f = 1 - (wall - _seasonFlash) / 2.5;
                Raylib.DrawRectangle(MapX, MapY, MapW, 44, Palette.WithAlpha(Palette.Gold, 0.25 * f));
                Ui.Text($"SEASON {_sim.Season}: food values reshuffled", MapX + 14, MapY + 10, 24, Palette.WithAlpha(Color.White, f));
            }
            if (_help) DrawHelp();
            Raylib.EndDrawing();
        }

        void DrawHeader()
        {
            long deaths = 0;
            foreach (var a in _sim.HumanLikes) deaths += a.Stats.Deaths;
            int left = _cfg.SeasonLength - _sim.Tick % _cfg.SeasonLength;
            string state = _paused ? "  PAUSED" : "";
            Ui.Text($"tick {_sim.Tick}   season {_sim.Season} (next in {left})   speed {Speeds[_speedIdx]} t/s (actual {_actualTps:0})   {Raylib.GetFPS()} fps   deaths {deaths}{state}",
                MapX, 10, 16, _paused ? Palette.Gold : Palette.Text);
            Ui.Text("true value:", MapX + 760, 12, 12, Palette.Dim);
            _map.DrawLegend(_sim, MapX + 835, 11);
            Ui.Text("H: help", Raylib.GetScreenWidth() - 64, 12, 12, Palette.Dim);
            Ui.Text("Selected humanlike's memory: ring = seen ripe, hollow = eaten; blue/gold lines = molecules binding slots (gold = chosen)",
                MapX, MapY + MapH + 3, 12, Palette.Dim);
        }

        void DrawHelp()
        {
            Raylib.DrawRectangle(0, 0, WinW, WinH, new Color(0, 0, 0, 200));
            string[] lines =
            {
                "Space  pause / resume", "Up, +  faster       Down, -  slower", "R  reset the world", "Tab, N  next humanlike     P  previous humanlike",
                "Click  select the nearest humanlike", "G  show / hide the performance charts", "H  close this help", "",
                "HumanLike color and size: brain capacity (small dark purple -> large yellow)",
                "White ring: selected humanlike, white square: its vision",
                "Filled dots: places it remembers as ripe; hollow: remembered as eaten; fainter = weaker memory",
                "Gold dashed line + diamond: goal taken from memory; green line: goal seen",
                "Blue/gold lines: molecules of the last place recall; thickness = molecules bound; gold = chosen",
                "Small square bushes: dim while regrowing; legend + / - = true value this season",
            };
            for (int i = 0; i < lines.Length; i++) Ui.Text(lines[i], 300, 150 + i * 30, 20, Palette.Text);
        }
    }
}
