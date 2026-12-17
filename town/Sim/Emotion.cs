namespace Town.Sim;

/// Big Five traits, each in [0, 1] (0.5 = average).
public readonly record struct Personality(float O, float C, float E, float A, float N)
{
    public static readonly string[] Names = ["Openness", "Conscientiousness", "Extraversion", "Agreeableness", "Neuroticism"];

    public float this[int i] => i switch { 0 => O, 1 => C, 2 => E, 3 => A, _ => N };

    public static Personality Draw(Random rng)
    {
        float T() => (float)Math.Clamp(0.5 + 0.2 * Gauss(rng), 0, 1);
        return new Personality(T(), T(), T(), T(), T());
    }

    static double Gauss(Random r) => Math.Sqrt(-2 * Math.Log(1 - r.NextDouble())) * Math.Cos(2 * Math.PI * r.NextDouble());

    /// Short description of the strongest traits, e.g. "curious, anxious".
    public string Describe()
    {
        var parts = new List<string>();
        void Add(float v, string hi, string lo) { if (v > 0.68) parts.Add(hi); else if (v < 0.32) parts.Add(lo); }
        Add(O, "curious", "conventional");
        Add(C, "diligent", "careless");
        Add(E, "outgoing", "reserved");
        Add(A, "trusting", "suspicious");
        Add(N, "anxious", "steady");
        return parts.Count == 0 ? "average" : string.Join(", ", parts);
    }
}

public enum Mood : byte { Joyful, Content, Calm, Tired, Sad, Frustrated, Anxious }

/// Core affect (Russell's circumplex): valence V in [−1, 1], arousal in [0, 1]. Both drift back to a
/// resting point set by personality; events push them (appraisal as prediction error).
public sealed class Emotion
{
    public double V, Arousal;
    public double RestV, RestA;
    public readonly double Tau;                  // minutes to fall back about 63% of the way to rest
    readonly double _negGain, _posGain;
    public string Cause = "";                    // what moved the feeling most recently
    public int CauseTick = -1;

    /// Valence every 10 minutes for the last day (index = (tick / 10) % 144).
    public readonly float[] History = new float[144];

    public Emotion(Personality p)
    {
        RestV = 0.1 + 0.3 * (p.E - 0.5) - 0.4 * (p.N - 0.5);
        RestA = 0.2 + 0.2 * p.E;
        Tau = 60 + 120 * p.N;                    // neurotic: slow to calm down (rumination)
        _negGain = 0.6 + 0.8 * p.N;
        _posGain = 0.6 + 0.4 * p.E;
        V = RestV; Arousal = RestA;
        Array.Fill(History, (float)RestV);
    }

    /// One minute: relax towards rest. Hunger lowers the resting valence and raises arousal.
    public void Tick(int tick, double hunger, bool asleep)
    {
        double hungerPull = Math.Max(0, (hunger - 50) / 50);       // 0 at 50, 1 at 100
        double restV = RestV - 0.6 * hungerPull;
        double restA = asleep ? 0.05 : RestA + 0.3 * hungerPull;
        double k = 1 - Math.Exp(-1 / Tau);
        V += (restV - V) * k;
        Arousal += (restA - Arousal) * (asleep ? 3 * k : k);
        if (tick % 10 == 0) History[tick / 10 % History.Length] = (float)V;
    }

    /// An appraised event: dv is how good or bad it was, da how much it stirred. Reactivity is personal.
    public void Feel(double dv, double da, string cause, int tick)
    {
        V = Math.Clamp(V + dv * (dv < 0 ? _negGain : _posGain), -1, 1);
        Arousal = Math.Clamp(Arousal + da * (dv < 0 ? _negGain : 1), 0, 1);
        if (Math.Abs(dv) >= 0.05 || da >= 0.1) { Cause = cause; CauseTick = tick; }
    }

    public Mood Mood(double hunger, bool asleep)
    {
        if (asleep) return Sim.Mood.Tired;
        if (V > 0.25) return Arousal > 0.5 ? Sim.Mood.Joyful : Sim.Mood.Content;
        if (V < -0.25)
        {
            if (Arousal <= 0.45) return Sim.Mood.Sad;
            return hunger >= 60 ? Sim.Mood.Anxious : Sim.Mood.Frustrated;
        }
        return Arousal < 0.12 ? Sim.Mood.Tired : Sim.Mood.Calm;
    }
}
