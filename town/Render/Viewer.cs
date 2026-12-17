using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using Raylib_cs;
using Town.Sim;

namespace Town.Render;

/// <summary>Live window: town map, selected NPC's mental map and memory, side panel.</summary>
public static class Viewer
{
    public static void Run(TownSim sim) => new Session(sim).Run();

    sealed class Session
    {
        const int MapX = 8, MapY = 42, PanelX = 1176, PanelW = 400, WinW = 1584, WinH = 800;
        static readonly int[] Speeds = { 1, 5, 15, 60, 240, 1000, 4000 };

        TownSim _sim;
        MapView _map = null!;
        PanelView _panel = null!;
        readonly Popup _popup = new();
        NpcSnapshot[] _snaps;
        int _speedIdx = 2, _selected, _selAnimal = -1;
        bool _paused, _help, _bigMap;
        double _jumpZoom = 2;
        int _tavernIdx = -1;
        double _acc, _alpha = 1;
        double _windowStart; long _windowCount; double _actualTps;
        long _totalSteps, _frames;
        readonly Stopwatch _frameClock = new();

        public Session(TownSim sim) { _sim = sim; _snaps = NewSnaps(); }

        // One slot per possible NPC (Cap); a slot's snapshot is made when its NPC first exists.
        NpcSnapshot[] NewSnaps() => new NpcSnapshot[_sim.Cap];
        NpcSnapshot Snap(int i) => _snaps[i] ??= new NpcSnapshot(_sim.People[i].Mem.Capacity);

        // The next living NPC from `from` in steps of `step` (wraps around); `from` if nobody is alive.
        int NextLiving(int from, int step)
        {
            int n = _sim.People.Count;
            for (int k = 1; k <= n; k++)
            {
                int i = (((from + step * k) % n) + n) % n;
                if (_sim.People[i].Alive) return i;
            }
            return from;
        }

        static double Env(string name, double fallback) =>
            double.TryParse(Environment.GetEnvironmentVariable(name), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : fallback;

        public void Run()
        {
            double autoClose = Env("TOWN_AUTOCLOSE_SECONDS", -1);
            _speedIdx = Math.Clamp((int)Env("TOWN_SPEED_INDEX", _speedIdx), 0, Speeds.Length - 1);
            bool screenshot = Environment.GetEnvironmentVariable("TOWN_SCREENSHOT") == "1";
            if (screenshot)
            {
                // Two simulated days plus the morning to 18:00, so the tavern is busy and memories are rich.
                // Stage 13: TOWN_SHOT_DAY and TOWN_SHOT_HOUR move the moment (e.g. day 10 for graves, a Sunday 10:30 for mass).
                int shotDay = (int)Env("TOWN_SHOT_DAY", 2), shotHour = (int)Env("TOWN_SHOT_HOUR", 18);
                while (_sim.Tick < shotDay * TownClock.TicksPerDay + shotHour * 60) StepOnce();
                _selected = Math.Min(80, _sim.People.Count - 1); _paused = true;
            }

            Raylib.InitWindow(WinW, WinH, "Town: what each NPC remembers");
            Raylib.SetTargetFPS(60);
            Raylib.SetExitKey(KeyboardKey.Null);
            _map = new MapView(_sim.Map, MapX, MapY, _sim.Cap);
            // Big maps (wider than 128): start at 12 px a tile on screen, centred on the plaza; 0 still shows the whole map.
            _bigMap = _sim.Map.Width > 128;
            _jumpZoom = _bigMap ? Math.Max(1, MapView.BigTilePx / _map.TileSize) : 2;
            if (Env("TOWN_ZOOM", 1) > 1) _map.Cam.Set(Env("TOWN_ZOOM", 1), 50, 40);
            else if (_bigMap) _map.Cam.Set(_jumpZoom, _sim.Map.CentreX, _sim.Map.CentreY);
            _panel = new PanelView(PanelX, 42, PanelW, WinH - 8);
            double start = Raylib.GetTime(), end = start;
            _windowStart = start;

            while (!Raylib.WindowShouldClose())
            {
                double wall = Raylib.GetTime();
                _frameClock.Restart();
                Ui.BeginFrame();
                HandleKeys();
                Advance(Math.Min(Raylib.GetFrameTime(), 0.1), wall);
                Render(wall);
                _frames++; end = wall;
                if (screenshot && TakeShots()) break;
                if (autoClose > 0 && wall - start > autoClose) break;
            }
            _map.Unload();
            Raylib.CloseWindow();
            if (autoClose > 0)
            {
                double el = Math.Max(0.001, end - start);
                Console.WriteLine($"render {_renderMs:0.0} ms; speed {Speeds[_speedIdx]} ticks/s: {_frames / el:0.0} fps, {(double)_totalSteps / Math.Max(1, _frames):0.0} steps/frame, {_totalSteps / el:0} ticks/s actual");
            }
        }

        void HandleKeys()
        {
            if (Raylib.IsKeyPressed(KeyboardKey.Space)) _paused = !_paused;
            if (Raylib.IsKeyPressed(KeyboardKey.Up) || Raylib.IsKeyPressed(KeyboardKey.Equal) || Raylib.IsKeyPressed(KeyboardKey.KpAdd))
                _speedIdx = Math.Min(Speeds.Length - 1, _speedIdx + 1);
            if (Raylib.IsKeyPressed(KeyboardKey.Down) || Raylib.IsKeyPressed(KeyboardKey.Minus) || Raylib.IsKeyPressed(KeyboardKey.KpSubtract))
                _speedIdx = Math.Max(0, _speedIdx - 1);
            if (Raylib.IsKeyPressed(KeyboardKey.H)) _help = !_help;
            if (Raylib.IsKeyPressed(KeyboardKey.One)) _panel.Tab = 0;
            if (Raylib.IsKeyPressed(KeyboardKey.Two)) _panel.Tab = 1;
            if (Raylib.IsKeyPressed(KeyboardKey.Three)) _panel.Tab = 2;
            if (Raylib.IsKeyPressed(KeyboardKey.Four)) _panel.Tab = 3;
            if (Raylib.IsKeyPressed(KeyboardKey.S) || Raylib.IsKeyPressed(KeyboardKey.Period)) StepMinute();
            if (Raylib.IsKeyPressed(KeyboardKey.J)) SkipHour();
            if (Raylib.IsKeyPressed(KeyboardKey.Escape)) _popup.Close();
            if (Raylib.IsKeyPressed(KeyboardKey.Home) || Raylib.IsKeyPressed(KeyboardKey.Zero) || Raylib.IsKeyPressed(KeyboardKey.Kp0)) _map.Cam.Reset();
            if (Raylib.IsKeyPressed(KeyboardKey.F)) _map.Cam.Follow = !_map.Cam.Follow;
            if (Raylib.IsKeyPressed(KeyboardKey.K)) _panel.Ctx.ShowRoutes = !_panel.Ctx.ShowRoutes;
            if (Raylib.IsKeyPressed(KeyboardKey.C)) _map.Mode = (MapView.ColorMode)(((int)_map.Mode + 1) % 3);
            if (Raylib.IsKeyPressed(KeyboardKey.M)) _map.ShowFeelings = !_map.ShowFeelings;
            if (Raylib.IsKeyPressed(KeyboardKey.Five)) _panel.Tab = 4;
            if (Raylib.IsKeyPressed(KeyboardKey.Six)) _panel.Tab = 5;
            if (Raylib.IsKeyPressed(KeyboardKey.Eight)) _panel.Tab = 7;
            if (Raylib.IsKeyPressed(KeyboardKey.B)) _panel.Ctx.ShowBrain = !_panel.Ctx.ShowBrain;
            if (Raylib.IsKeyPressed(KeyboardKey.W)) NextAnimal();
            if (Raylib.IsKeyPressed(KeyboardKey.Tab) || Raylib.IsKeyPressed(KeyboardKey.N)) _selected = NextLiving(_selected, 1);
            if (Raylib.IsKeyPressed(KeyboardKey.P)) _selected = NextLiving(_selected, -1);
            if (Raylib.IsKeyPressed(KeyboardKey.R)) Reset();
            // Jump keys: G plaza, E cemetery, I church, T next tavern, Z selected NPC.
            if (Raylib.IsKeyPressed(KeyboardKey.G)) JumpTo(_sim.Map.CentreX + 0.5, _sim.Map.CentreY + 0.5);
            if (Raylib.IsKeyPressed(KeyboardKey.E)) JumpToKind(BuildingKind.Cemetery);
            if (Raylib.IsKeyPressed(KeyboardKey.I)) JumpToKind(BuildingKind.Church);
            if (Raylib.IsKeyPressed(KeyboardKey.T) && _sim.Taverns.Length > 0)
            {
                _tavernIdx = (_tavernIdx + 1) % _sim.Taverns.Length;
                var tb = _sim.Map.Buildings[_sim.Taverns[_tavernIdx]];
                JumpTo(tb.X + tb.W / 2.0, tb.Y + tb.H / 2.0);
            }
            if (Raylib.IsKeyPressed(KeyboardKey.Z)) { var w = _map.WorldPosOf(_selected); JumpTo(w.X, w.Y); }
        }

        // Centre the camera on a world point, keeping the zoom but never showing less than the jump zoom.
        void JumpTo(double x, double y) { _map.Cam.Follow = false; _map.Cam.CenterOn(x, y, _jumpZoom); }

        void JumpToKind(BuildingKind kind)
        {
            var b = _sim.Map.Buildings.FirstOrDefault(q => q.Placed && q.Kind == kind);
            if (b != null) JumpTo(b.X + b.W / 2.0, b.Y + b.H / 2.0);
        }

        // W: select the next living animal.
        void NextAnimal()
        {
            int n = _sim.Animals.Count;
            for (int k = 1; k <= n; k++)
            {
                int i = ((_selAnimal < 0 ? -1 : _selAnimal) + k + n) % n;
                if (!_sim.Animals[i].Dead) { _selAnimal = i; _panel.Tab = 5; return; }
            }
        }

        void StepMinute() { StepOnce(); _alpha = 1; }

        void SkipHour()
        {
            do StepOnce(); while (_sim.Tick % 60 != 0);
            _alpha = 1;
        }

        double _lastClick = -1; Vector2 _lastClickAt;

        // A click on the map: a dot selects its NPC (double-click also centres and zooms on it),
        // a building opens the list of its occupants.
        void MapClick(double wall)
        {
            _map.MinimapInput();
            if (!Ui.Pressed || Ui.Consumed || !_map.Contains(Ui.Mouse)) return;
            bool dbl = wall - _lastClick < 0.35 && Vector2.Distance(_lastClickAt, Ui.Mouse) < 8;
            _lastClick = wall; _lastClickAt = Ui.Mouse;
            int i = _map.NpcAt(_sim, Ui.Mouse);
            if (i >= 0)
            {
                _selected = i; _selAnimal = -1; _popup.Close();
                if (dbl) { var w = _map.WorldPosOf(i); _map.Cam.CenterOn(w.X, w.Y, 3); }
                return;
            }
            int an = _map.AnimalAt(_sim, Ui.Mouse);
            if (an >= 0) { _selAnimal = an; _panel.Tab = 5; _popup.Close(); return; }
            int br = _map.BridgeAt(_sim, Ui.Mouse);
            if (br >= 0) { _sim.SetBridgeClosed(br, !_sim.IsBridgeClosed(br)); return; }
            int b = _map.PickBuilding(_sim, Ui.Mouse);
            if (b >= 0 && _sim.Occupants(b).Count > 0) _popup.Open(b, Ui.Mouse); else _popup.Close();
        }

        void Tooltip()
        {
            if (!_map.Contains(Ui.Mouse) || _popup.Covers(Ui.Mouse)) return;
            int i = _map.NpcAt(_sim, Ui.Mouse);
            if (i < 0) { AnimalTooltip(); return; }
            var n = _sim.People[i];
            string[] lines =
            {
                $"{n.Name}  ({n.Job})",
                $"{n.Activity}{(n.Inside >= 0 ? " in " + _sim.BName(n.Inside) : "")}",
                $"goal: {n.Goal}{(n.GoalBuilding >= 0 ? " -> " + _sim.BName(n.GoalBuilding) : "")}",
                $"hunger {n.Hunger:0}  coins {n.Money:0}  brain {n.Mem.Capacity}",
                $"mood {n.Mood}  ({n.P.Describe()})",
            };
            int w = 0;
            foreach (var l in lines) w = Math.Max(w, Raylib.MeasureText(l, 12));
            int x = (int)Math.Min(Ui.Mouse.X + 14, WinW - w - 20), y = (int)Math.Min(Ui.Mouse.Y + 14, WinH - 70);
            Raylib.DrawRectangle(x, y, w + 12, lines.Length * 15 + 8, new Color(10, 12, 18, 235));
            Raylib.DrawRectangleLines(x, y, w + 12, lines.Length * 15 + 8, new Color(150, 190, 255, 255));
            for (int k = 0; k < lines.Length; k++) Ui.Text(lines[k], x + 6, y + 4 + k * 15, 12, k == 0 ? Palette.Gold : Palette.Text);
        }

        void AnimalTooltip()
        {
            int ai = _map.AnimalAt(_sim, Ui.Mouse);
            if (ai < 0) return;
            var a = _sim.Animals[ai];
            string[] lines =
            {
                $"{a.Name}  ({a.Species})  {a.State}",
                a.Cause,
                $"health {a.Health:0}/{a.MaxHealth:0}  hunger {a.Brain.Hunger:0.00}  fear {a.Brain.Fear:0.00}",
                _panel.DescribeAnimal(a),
            };
            int w = 0;
            foreach (var l in lines) w = Math.Max(w, Raylib.MeasureText(l, 12));
            int x = (int)Math.Min(Ui.Mouse.X + 14, WinW - w - 20), y = (int)Math.Min(Ui.Mouse.Y + 14, WinH - 70);
            Raylib.DrawRectangle(x, y, w + 12, lines.Length * 15 + 8, new Color(10, 12, 18, 235));
            Raylib.DrawRectangleLines(x, y, w + 12, lines.Length * 15 + 8, new Color(150, 190, 255, 255));
            for (int k = 0; k < lines.Length; k++) Ui.Text(lines[k], x + 6, y + 4 + k * 15, 12, k == 0 ? Palette.OfSpecies(a.Species) : Palette.Text);
        }

        int _shotStep, _shotWait;

        // Test mode: Overview, Memory and Interactions screenshots; returns true when all are taken.
        bool _wildReady;

        // Runs the paused sim forward until a hunt is active and a call was just made (for the wildlife screenshots).
        void FindHunt()
        {
            _wildReady = true;
            for (int i = 0; i < 6 * TownClock.TicksPerDay; i++)
            {
                StepOnce();
                bool hunt = false, call = false;
                foreach (var h in _sim.Hunts) if (h.Active && h.Members.Count >= 2) { hunt = true; break; }
                foreach (var c in _sim.Calls) if (_sim.Tick - c.Tick <= 4) { call = true; break; }
                if (hunt && call) break;
            }
            foreach (var h in _sim.Hunts)
                if (h.Active) { _selAnimal = h.Target; _selected = h.Leader; break; }
            if (_selAnimal < 0) _selAnimal = Math.Max(0, _sim.Animals.FindIndex(a => !a.Dead));
        }

        // Test mode: one screenshot per step; returns true when all are taken.
        bool TakeShots()
        {
            string[] names = { "screenshot.png", "screenshot-memory.png", "screenshot-log.png", "screenshot-zoom.png", "screenshot-routes.png", "screenshot-personality.png", "screenshot-feelings.png", "screenshot-wild.png", "screenshot-animal.png", "screenshot-why.png", "screenshot-town.png", "screenshot-law.png" };
            if (_shotStep >= 7 && !_wildReady) FindHunt();
            _panel.Tab = _shotStep switch { 0 => 0, 1 => 1, 2 => 2, 3 => 0, 4 => 1, 5 => 4, 6 => 0, 9 => 6, 10 => 3, 11 => 7, _ => 5 };
            _map.ShowFeelings = _shotStep == 6;
            _panel.Ctx.ShowRoutes = _shotStep == 4;
            _panel.Ctx.ShowBrain = _shotStep == 8;
            if (_shotStep >= 4 && _shotStep < 7) _map.Cam.Reset();
            if (_shotStep >= 7 && _selAnimal >= 0)
            {
                var an = _sim.Animals[_selAnimal];
                _map.Cam.Set(_shotStep == 7 ? 3 : 2, an.X + 0.5, an.Y + 0.5);
            }
            if (_shotStep == 3)
            {
                // Zoom 3x onto the plaza (centroid of Bakery, Market and Tavern), or onto the first building of the kind in
                // TOWN_SHOT_FOCUS (stage 13: e.g. Cemetery, Church).
                var bs = _sim.Map.Buildings;
                var focus = Environment.GetEnvironmentVariable("TOWN_SHOT_FOCUS");
                var fb = Enum.TryParse<BuildingKind>(focus, true, out var fk) ? bs.FirstOrDefault(b => b.Placed && b.Kind == fk) : null;
                if (fb != null) _map.Cam.Set(3, fb.X + fb.W / 2.0, fb.Y + fb.H / 2.0);
                else
                {
                    double cx = 0, cy = 0;
                    foreach (int id in new[] { _sim.Bakery, _sim.Market, _sim.Tavern }) { cx += bs[id].X + bs[id].W / 2.0; cy += bs[id].Y + bs[id].H / 2.0; }
                    _map.Cam.Set(3, cx / 3, cy / 3);
                }
            }
            if (++_shotWait < 4) return false;   // let the new tab render for a few frames
            _shotWait = 0;
            var img = Raylib.LoadImageFromScreen();
            Raylib.ExportImage(img, Path.Combine(ShotDir(), names[_shotStep]));
            Raylib.UnloadImage(img);
            return ++_shotStep >= names.Length;
        }

        static string ShotDir()
        {
            var env = Environment.GetEnvironmentVariable("TOWN_SHOT_DIR");   // stage 13: workers write shots outside the repo
            if (!string.IsNullOrEmpty(env)) { Directory.CreateDirectory(env); return env; }
            for (var d = new DirectoryInfo(Directory.GetCurrentDirectory()); d != null; d = d.Parent)
                if (File.Exists(Path.Combine(d.FullName, "Render", "Viewer.cs"))) return Path.Combine(d.FullName, "Render");
            return Directory.GetCurrentDirectory();
        }

        void Reset()
        {
            _sim = new TownSim(_sim.Cfg);
            _snaps = NewSnaps();
            _acc = 0; _alpha = 1; _selected = 0; _selAnimal = -1; _popup.Close();
        }

        /// <summary>Fixed-timestep accumulator with a time budget per frame.</summary>
        void Advance(double dt, double wall)
        {
            int tps = Speeds[_speedIdx];
            if (_paused) { _alpha = 1; return; }
            _acc += dt * tps;
            // Sim budget: what is left of a 60 fps frame after drawing (smoothed), between 4 and 10 ms (stage 13: 11 ms
            // plus the last step's overrun and the snapshots of 400 people left the big town at 56-57 fps).
            double budgetMs = Math.Clamp(15.5 - _renderMs, 4, 10);
            long budget = (long)(Stopwatch.Frequency * budgetMs / 1000);
            int steps = 0;
            while (_acc >= 1)
            {
                StepOnce();
                _acc -= 1; steps++;
                if (_frameClock.ElapsedTicks > budget) { _acc = Math.Min(_acc, 1); break; } // budget hit: drop the backlog
            }
            _totalSteps += steps; _windowCount += steps;
            _alpha = tps <= 120 ? Math.Clamp(_acc, 0, 1) : 1;
            if (wall - _windowStart >= 0.5)
            {
                _actualTps = _windowCount / (wall - _windowStart);
                _windowStart = wall; _windowCount = 0;
            }
        }

        void StepOnce()
        {
            _sim.Step();
            for (int i = 0; i < _sim.People.Count; i++) Snap(i).Update(_sim, _sim.People[i]);
            if (!_sim.People[_selected].Alive) _selected = NextLiving(_selected, 1); // the selected NPC died
        }

        double _renderMs = 4;

        void Render(double wall)
        {
            long t0 = Stopwatch.GetTimestamp();
            Raylib.BeginDrawing();
            Raylib.ClearBackground(Palette.Background);
            bool mouseOnMap = _map.Contains(Ui.Mouse) && !_popup.Covers(Ui.Mouse);
            var fw = _map.WorldPosOf(_selected);
            _map.Cam.Update(Raylib.GetFrameTime(), mouseOnMap, fw.X, fw.Y);
            _map.RefreshTiles(_sim);
            _map.SelAnimal = _selAnimal; _map.ShowBrain = _panel.Ctx.ShowBrain && _selAnimal >= 0; _map.SpeedMinPerSec = Speeds[_speedIdx];
            _map.ShowRoutes = _panel.Ctx.ShowRoutes; _map.HoverRoute = _panel.Ctx.HoverRoute; _map.HoverBridge = _panel.Ctx.HoverBridge;
            _map.Draw(_sim, _selected, _alpha);
            _map.DrawLegend(_sim, MapX, MapY + _map.H + 4);

            var cmd = TimeBar.Draw(_sim, Speeds, _speedIdx, _paused, _actualTps, WinW);
            if (cmd.TogglePause) _paused = !_paused;
            if (cmd.Speed >= 0) { _speedIdx = cmd.Speed; _paused = false; }
            if (cmd.StepMinute) StepMinute();
            if (cmd.SkipHour) SkipHour();

            _panel.Ctx.SelAnimal = _selAnimal;
            _panel.Draw(_sim, _sim.People[_selected], Snap(_selected), wall);
            var ctx = _panel.Ctx;
            if (ctx.Select >= 0 && ctx.Select < _sim.People.Count && _sim.People[ctx.Select].Alive) { _selected = ctx.Select; _selAnimal = -1; }
            if (ctx.PickAnimal >= 0) _selAnimal = ctx.PickAnimal;
            int picked = _popup.Draw(_sim, _selected);
            if (picked >= 0) _selected = picked;
            MapClick(wall);
            int hb = ctx.HoverBuilding >= 0 ? ctx.HoverBuilding : ctx.PinBuilding;
            _map.DrawHighlights(_sim, hb, ctx.HoverNpc, wall);
            _map.DrawAnimalHighlight(ctx.HoverAnimal, wall);
            Tooltip();
            if (_help) DrawHelp();
            _renderMs += (Stopwatch.GetElapsedTime(t0).TotalMilliseconds - _renderMs) * 0.1;
            Raylib.EndDrawing();
        }

        void DrawHelp()
        {
            Raylib.DrawRectangle(0, 0, WinW, WinH, new Color(0, 0, 0, 215));
            string[] lines =
            {
                "Space  pause / resume", "Up, +  faster       Down, -  slower", "R  reset the town", "Tab, N  next NPC     P  previous NPC",
                "Click  a dot to select; a building lists the people inside", "K  all remembered routes of the NPC on the map   click a bridge: close / open", "M  place feelings of the NPC on the map   C  cycle colors: activity / brain / mood", "6  wild tab   W  next animal   B  brain map of the selected animal   click an animal to select it", "1-8  tabs (5 = personality map, 7 = why this choice, 8 = law)   S/.  step 1 minute   J  skip to next hour   Esc  close popup   wheel  scroll lists", "C  color by activity / brain size", "Map: red dot = a theft, orange dot = a fight in the last day (fades with age)", "Map: light stone road = paved from a busy trail; dim road = fading (unused 3+ nights); gold ring = town centre", "G  jump to the plaza   E  cemetery   I  church   T  next tavern   Z  selected NPC   F  follow   0  fit the whole map", "H  close this help", "",
                "Selected NPC (white ring) on the map:",
                "  yellow line = route to its goal, white frame = goal building, H / W = home / work",
                "  green frame = building it remembers; darkened with ? = it has never seen it",
                "Panel: memory clocks show when it saw each shop with goods (green) or sold out (red);",
                "  hollow dots were heard from gossip; the white line is the time now.",
                "  Last decision: belief = attention-weighted mean of the bound episodes; sink = prior share.",
            };
            for (int i = 0; i < lines.Length; i++) Ui.Text(lines[i], 300, 150 + i * 28, 20, Palette.Text);
        }
    }
}
