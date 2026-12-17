namespace Town.Sim;

public sealed partial class TownSim
{
    // ---------------------------------------------------------------- acting

    void Walk(Npc n)
    {
        WalkOnce(n);
        if (RideAgain(n)) { _riding2 = true; try { WalkOnce(n); } finally { _riding2 = false; } }   // 17.4: a rider on a road steps twice
    }

    void WalkOnce(Npc n)
    {
        if (n.GoalBuilding < 0) return;
        if (n.TripTo != n.GoalBuilding) StartTrip(n);   // new trip, or the goal changed on the way
        if (SlowStall(n)) { n.Activity = n.Fleeing ? Activity.Fleeing : Activity.Walking; return; }   // stage 8b
        int w = Map.Width;
        int nx = n.X, ny = n.Y;

        if (n.RouteSlot >= 0)
        {
            // Follow the remembered route tile by tile.
            var tiles = n.Mem.RouteTiles(n.RouteSlot);
            if (n.RouteIndex + 1 < tiles.Length)
            {
                int t = tiles[n.RouteIndex + 1];
                if (Map.Walkable(t % w, t / w))
                {
                    nx = t % w; ny = t / w; n.RouteIndex++;
                    DayBin(DayRouteSteps, 1);   // stage 8b measure: a step on a remembered route, and whether it is on slow ground
                    if ((Map[nx, ny] is Tile.Grass or Tile.Field) && !Map.IsTrail(nx, ny)) DayBin(DayRouteSlowSteps, 1);
                }
                else
                {
                    // The way I remember is blocked: forget it and find another.
                    n.Stats.Blocked++;
                    n.Emo.Feel(-0.25, 0.3, $"way to {BName(n.GoalBuilding)} blocked", Tick);
                    n.AddEvent(new NpcEvent(Tick, EventKind.Blocked, $"way to {BName(n.GoalBuilding)} blocked at ({t % w},{t / w}): finding another", -1, n.GoalBuilding));
                    n.Mem.Remove(n.RouteSlot);
                    n.RouteSlot = -1; n.Wayfinding = true;
                }
            }
            else { n.RouteSlot = -1; n.Wayfinding = true; } // route ended early (should not happen)
        }
        if (n.RouteSlot < 0)
        {
            // Wayfinding: a sense of direction towards the goal, with occasional wrong turns.
            (nx, ny) = OrganicStep(n);
            if (n.Wayfinding && n.Rng.NextDouble() < Cfg.WrongTurn)
            {
                Span<(int, int)> opts = stackalloc (int, int)[4];
                int k = 0;
                foreach (var (dx, dy) in Dirs)
                {
                    int ax = n.X + dx, ay = n.Y + dy;
                    if (Map.Walkable(ax, ay) && Paths.Cost(n.GoalBuilding, ax, ay) != int.MaxValue) opts[k++] = (ax, ay);
                }
                if (k > 0) { (nx, ny) = opts[n.Rng.Next(k)]; n.Stats.WrongTurns++; }
            }
            if (nx == n.X && ny == n.Y && !Map.Walkable(n.X, n.Y))
                foreach (var (dx, dy) in Dirs) // standing on a tile that just closed: step off it
                    if (Map.Walkable(n.X + dx, n.Y + dy)) { nx = n.X + dx; ny = n.Y + dy; break; }
        }

        if (nx != n.X || ny != n.Y) { n.Stats.Steps++; n.TripTiles.Add(ny * w + nx); if (Cfg.Trails || Cfg.RoadDecay) Map.Trample(nx, ny); }   // road use needs footsteps even without trails (review of 8b)
        n.X = nx; n.Y = ny;
        n.Activity = n.Fleeing ? Activity.Fleeing : Activity.Walking;
        Notice(n);
        if (Cfg.WorkingMemory && n.Agenda.Count > 0) PassingByCue(n);
        if (Cfg.Signposts) SignpostSee(n);   // stage 10.3
        var g = Map.Buildings[n.GoalBuilding];
        if (n.X == g.DoorX && n.Y == g.DoorY)
        {
            EndTrip(n);
            if (Cfg.WorkingMemory) AgendaArrived(n);
            if (n.Goal == Goal.Stroll) { n.Goal = Goal.None; return; }
            Enter(n, n.GoalBuilding);
        }
    }

    static readonly (int, int)[] Dirs = [(1, 0), (-1, 0), (0, 1), (0, -1)];

    /// A step that is not perfectly optimal: impatient people pull straight at the door (cutting over grass),
    /// everyone wobbles a little, and nobody steps straight back. Falls back to the best path on long trips.
    (int, int) OrganicStep(Npc n)
    {
        int goal = n.GoalBuilding;
        int here = Paths.Cost(goal, n.X, n.Y);
        if (here == int.MaxValue || here == 0 || n.TripTiles.Count > n.TripBudget) return Paths.NextStep(goal, n.X, n.Y);
        var g = Map.Buildings[goal];
        double u = Cfg.Beeline * (1.3 - n.P.C);
        int back = n.TripTiles.Count >= 2 ? n.TripTiles[^2] : -1;
        int bx = n.X, by = n.Y; double best = double.MaxValue;
        foreach (var (dx, dy) in Dirs)
        {
            int x = n.X + dx, y = n.Y + dy;
            if (!Map.Walkable(x, y) || y * Map.Width + x == back) continue;
            int c = Paths.Cost(goal, x, y);
            if (c == int.MaxValue) continue;
            double s = (1 - u) * c + u * 2 * (Math.Abs(x - g.DoorX) + Math.Abs(y - g.DoorY)) + Cfg.Meander * 0.5 * Gumbel(n.Rng);
            if (s < best) { best = s; bx = x; by = y; }
        }
        return best == double.MaxValue ? Paths.NextStep(goal, n.X, n.Y) : (bx, by);
    }

    void StartTrip(Npc n)
    {
        bool fresh = n.TripTo < 0;                       // left a building just now (TripFrom set by Leave)
        if (fresh) n.TripStartTick = Tick;
        if (!fresh) n.TripFrom = -1;                     // goal changed mid-way: this trip has no clean start
        n.TripTo = n.GoalBuilding;
        n.RouteSlot = n.TripFrom >= 0 ? n.Mem.RouteSlot(n.TripFrom, n.GoalBuilding) : -1;
        n.RouteIndex = 0;
        n.Wayfinding = n.RouteSlot < 0;
        int st = Paths.Steps(n.GoalBuilding, n.X, n.Y);
        n.TripBudget = st == int.MaxValue ? 400 : 2 * st + 30;
        if (n.TripTiles.Count == 0) n.TripTiles.Add(n.Y * Map.Width + n.X);
        if (n.RouteSlot >= 0) n.Stats.RouteTrips++; else n.Stats.WayfindingTrips++;
    }

    /// Arrived: remember the way (with loops removed), if the trip started at a building.
    void EndTrip(Npc n)
    {
        n.Stats.Trips++;
        n.Stats.TripSteps += n.TripTiles.Count - 1;
        if (n.TripFrom >= 0) { DayBin(DayTrips, 1); DayBin(DayTripMinutes, Tick - n.TripStartTick); }   // clean trips only (8b measure)
        if (n.TripFrom >= 0 && n.TripFrom != n.GoalBuilding && n.Goal != Goal.Stroll)
        {
            var tiles = EraseLoops(n.TripTiles);
            bool isNew = n.Mem.RouteSlot(n.TripFrom, n.GoalBuilding) < 0;
            if (n.Mem.StoreRoute(n.TripFrom, n.GoalBuilding, tiles, Tick))
            {
                n.Stats.RoutesLearned++;
                n.Emo.Feel(0.04, 0, $"learned the way to {BName(n.GoalBuilding)}", Tick);
                n.AddEvent(new NpcEvent(Tick, EventKind.Route,
                    $"{(isNew ? "learned" : "found a shorter")} way {BName(n.TripFrom)} -> {BName(n.GoalBuilding)} ({tiles.Length - 1} tiles, walked {n.TripTiles.Count - 1})", -1, n.GoalBuilding));
            }
        }
        n.TripFrom = -1; n.TripTo = -1; n.RouteSlot = -1; n.Wayfinding = false;
        n.TripTiles.Clear();
    }

    /// Remove the detours that came back to a tile already visited: what remains is the way itself.
    static int[] EraseLoops(List<int> path)
    {
        var result = new List<int>(path.Count);
        var at = new Dictionary<int, int>();
        foreach (int t in path)
        {
            if (at.TryGetValue(t, out int i))
            {
                for (int k = i + 1; k < result.Count; k++) at.Remove(result[k]);
                result.RemoveRange(i + 1, result.Count - i - 1);
            }
            else { at[t] = result.Count; result.Add(t); }
        }
        return result.ToArray();
    }

    /// Doors within sight are remembered as places.
    void Notice(Npc n)
    {
        RefreshDoors();
        int v = Cfg.Vision;
        int cx0 = Math.Clamp((n.X - v) / GridCell, 0, _doorW - 1), cx1 = Math.Clamp((n.X + v) / GridCell, 0, _doorW - 1);
        int cy0 = Math.Clamp((n.Y - v) / GridCell, 0, _doorH - 1), cy1 = Math.Clamp((n.Y + v) / GridCell, 0, _doorH - 1);
        var seen = _noticeIds; seen.Clear();
        for (int cy = cy0; cy <= cy1; cy++)
            for (int cx = cx0; cx <= cx1; cx++)
                foreach (int id in _doorCells![cy * _doorW + cx])
                {
                    var b = Map.Buildings[id];
                    if (Math.Abs(b.DoorX - n.X) <= v && Math.Abs(b.DoorY - n.Y) <= v) seen.Add(id);
                }
        if (seen.Count == 0) return;
        if (seen.Count > 1) seen.Sort();   // buildings are noticed in id order, as before
        foreach (int id in seen)
        {
            if (n.Mem.KnowsPlace(id)) continue;   // checked here, one at a time: an earlier Store may have pushed a trace out
            var b = Map.Buildings[id];
            n.Mem.Store(new Memo { Kind = MemoKind.Place, Subject = b.Id, Value = 1, ObservedAt = Tick, Source = -1 }, Tick);
            if (b.Kind != BuildingKind.House)
            {
                n.AddEvent(new NpcEvent(Tick, EventKind.Discovered, $"noticed {b.Name}", -1, b.Id));
                n.Emo.Feel(0.12 * n.P.O, 0.15 * n.P.O, $"discovered {b.Name}", Tick);
            }
        }
    }

    void Enter(Npc n, int b)
    {
        n.Inside = b; _inside[b].Add(n.Id); n.JustEntered = true; n.Fleeing = false;
        if (!n.Mem.KnowsPlace(b))
            n.Mem.Store(new Memo { Kind = MemoKind.Place, Subject = b, Value = 1, ObservedAt = Tick, Source = -1 }, Tick);
    }

    void Leave(Npc n)
    {
        _inside[n.Inside].Remove(n.Id);
        var b = Map.Buildings[n.Inside];
        n.TripFrom = n.Inside; n.TripTo = -1; n.TripTiles.Clear();
        n.X = b.DoorX; n.Y = b.DoorY; n.Inside = -1;
    }
}
