using Raylib_cs;
using Town.Sim;

namespace Town.Render;

/// <summary>What the user asked for with the top-bar buttons this frame.</summary>
public struct TimeCommand
{
    public int Speed;            // index into the speed list, or -1
    public bool TogglePause, StepMinute, SkipHour;
}

/// <summary>Top bar: clock, pause/play, single steps and speed buttons.</summary>
public static class TimeBar
{
    public static TimeCommand Draw(TownSim sim, int[] speeds, int speedIdx, bool paused, double actualTps, int width)
    {
        var cmd = new TimeCommand { Speed = -1 };
        Raylib.DrawRectangle(0, 0, width, 36, new Color(30, 34, 44, 255));
        string clock = TownClock.Format(sim.Tick);
        // Stage 10: with the calendar on, the weekday goes next to the day number ("day 4 Thu, 10:32"); the default bar is unchanged.
        if (sim.Cfg.Calendar || sim.Cfg.MarketDay || sim.Cfg.Church)
            clock = $"day {sim.Tick / TownClock.TicksPerDay + 1} {TownClock.WeekdayNames[TownClock.Weekday(sim.Tick)]}, {TownClock.Hour(sim.Tick):00}:{sim.Tick % 60:00}";
        Ui.Text(clock, 10, 6, 24, Palette.Gold);
        int x = 10 + Raylib.MeasureText(clock, 24) + 18;
        if (Ui.Button(new Rectangle(x, 5, 60, 26), paused ? "Play" : "Pause", paused, 13)) cmd.TogglePause = true;
        x += 66;
        if (Ui.Button(new Rectangle(x, 5, 44, 26), "+1m", false, 13)) cmd.StepMinute = true;
        x += 48;
        if (Ui.Button(new Rectangle(x, 5, 44, 26), "+1h", false, 13)) cmd.SkipHour = true;
        x += 60;
        for (int i = 0; i < speeds.Length; i++)
        {
            if (Ui.Button(new Rectangle(x, 5, 46, 26), speeds[i].ToString(), i == speedIdx && !paused, 13)) cmd.Speed = i;
            x += 48;
        }
        if (sim.Cfg.Seasons)
        {
            string sw = sim.Season.ToString() + (sim.Raining ? " - rain" : "");
            Ui.Text(sw, 10 + Raylib.MeasureText(clock, 24) - Raylib.MeasureText(sw, 11) + 0, 26, 11, sim.Raining ? new Color(110, 160, 235, 255) : Palette.Dim);
        }
        Ui.Text($"min/s (actual {actualTps:0})   {Raylib.GetFPS()} fps   Space pause, H help", x + 6, 11, 12, Palette.Dim);
        return cmd;
    }
}
