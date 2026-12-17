namespace Town.Sim;

public enum Season : byte { Spring, Summer, Autumn, Winter }

/// <summary>Stage 5.2: seasons and weather. Day d is in season (d / DaysPerSeason) % 4, starting in spring.</summary>
public sealed partial class TownSim
{
    public Season Season => (Season)(Tick / TownClock.TicksPerDay / Math.Max(1, Cfg.DaysPerSeason) % 4);
    /// Is it raining now? Set by WeatherStep.
    public bool Raining { get; private set; }
    /// Hours of rain since the start (stage 18.1: clothes wear more on a day with rain).
    public int RainHours { get; private set; }

    /// Once per tick when Seasons is on. Stub until 5.2.
    Random? _weatherRng;

    void WeatherStep()
    {
        if (Tick % 60 != 0) return;
        _weatherRng ??= new Random(Cfg.Seed * 92821 + 17);
        double pOn = Season switch { Season.Spring => 0.08, Season.Summer => 0.04, Season.Autumn => 0.12, _ => 0.08 };
        double r = _weatherRng.NextDouble();
        if (Raining) { if (r < 0.25) Raining = false; }
        else if (r < pOn) Raining = true;
        if (Raining) RainHours++;
    }

    double HungerFactor() => Season switch { Season.Winter => 1.15, Season.Autumn => 1.05, _ => 1.0 };

    double ProduceFactor() => Season switch { Season.Spring => 1.0, Season.Summer => 1.3, Season.Autumn => 1.1, _ => 0.6 };

    double StrollFactor() => Raining ? 0.3 : 1;
}
