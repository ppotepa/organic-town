namespace HumanLike;

/// <summary>
/// Attention computed by chemistry instead of arithmetic.
///
/// One attention row = one QUERY molecule species (ligand) in solution and one RECEPTOR per key
/// on a surface. The receptor for key j binds the ligand with free energy
///
///     ΔG_j = −kT · s_j,     s_j = q·k_j / √d   (the attention score)
///
/// Binding is diffusion-limited, so every free ligand finds every receptor at the same rate kOn.
/// Unbinding is where the score lives: a good match holds on longer,
///
///     kOff_j = (kOn / c) · e^{−s_j}
///
/// where c is the receptor excess (effective receptor concentration times the affinity scale).
/// Detailed balance then gives the equilibrium occupancy
///
///     P(bound to j) = c·e^{s_j} / (1 + c·Σ_k e^{s_k}),     P(free) = 1 / (1 + c·Σ_k e^{s_k}).
///
/// Among bound ligands that is exactly softmax(s). The free ligands act as an extra "null key"
/// with logit −ln c, the "attention sink"; with c = 1 the row is e^{s}/(1 + Σ e^{s}), the
/// "softmax plus one" proposed for transformers. Temperature τ = T/T₀ divides the scores.
/// </summary>
public static class Chemistry
{
    /// Exact equilibrium. Returns occupancy per receptor (bound) and the free fraction.
    public static (double[] Bound, double Free) Equilibrium(ReadOnlySpan<double> scores, double c, double tau = 1)
    {
        double max = double.NegativeInfinity;
        foreach (var s in scores) max = Math.Max(max, s / tau);
        // Work relative to the best score so e^{s} never overflows: multiply numerator and denominator by e^{−max}.
        var w = new double[scores.Length];
        double sum = 0;
        for (int j = 0; j < scores.Length; j++) { w[j] = c * Math.Exp(scores[j] / tau - max); sum += w[j]; }
        double free = Math.Exp(-max);
        double z = free + sum;
        for (int j = 0; j < w.Length; j++) w[j] /= z;
        return (w, free / z);
    }

    public static double[] Softmax(ReadOnlySpan<double> s)
    {
        double max = double.NegativeInfinity;
        foreach (var x in s) max = Math.Max(max, x);
        var p = new double[s.Length];
        double sum = 0;
        for (int j = 0; j < s.Length; j++) { p[j] = Math.Exp(s[j] - max); sum += p[j]; }
        for (int j = 0; j < s.Length; j++) p[j] /= sum;
        return p;
    }

    /// Stochastic kinetics (Gillespie algorithm) of n independent ligands, all free at t = 0.
    /// Time is measured in units of 1/kOn. Calls observe(t, counts) at each requested time;
    /// counts[j] = ligands bound to receptor j, counts[m] = free ligands. observe returns false to stop early.
    public static void Simulate(double[] scores, double c, int n, double[] times, Random rng,
                                Func<double, int[], bool> observe)
    {
        int m = scores.Length;
        var kOff = scores.Select(s => Math.Exp(-s) / c).ToArray();
        var counts = new int[m + 1];
        counts[m] = n;
        double t = 0;
        int next = 0;
        while (next < times.Length)
        {
            // Total event rate: every free ligand can bind any of m receptors, every bound one can leave.
            double bindRate = (double)counts[m] * m;
            double total = bindRate;
            for (int j = 0; j < m; j++) total += counts[j] * kOff[j];

            double dt = -Math.Log(1.0 - rng.NextDouble()) / total;
            while (next < times.Length && t + dt > times[next])
                if (!observe(times[next++], counts)) return;
            t += dt;
            if (next >= times.Length) break;

            double r = rng.NextDouble() * total;
            if (r < bindRate)
            {
                int j = Math.Min(m - 1, (int)(r / counts[m])); // equal on-rates: receptor chosen uniformly
                counts[m]--; counts[j]++;
            }
            else
            {
                r -= bindRate;
                int j = 0;
                while (j < m - 1 && r >= counts[j] * kOff[j]) { r -= counts[j] * kOff[j]; j++; }
                counts[j]--; counts[m]++;
            }
        }
    }

    /// Equilibrium snapshot of n ligands: each one independently is free or bound to receptor j
    /// with the equilibrium probabilities. Exact for independent molecules at equilibrium.
    public static int[] Snapshot(double[] bound, double free, int n, Random rng)
    {
        int m = bound.Length;
        var counts = new int[m + 1];
        for (int i = 0; i < n; i++)
        {
            double r = rng.NextDouble();
            int j = 0;
            while (j < m && r >= bound[j]) { r -= bound[j]; j++; }
            counts[j]++; // j == m means free (remaining probability mass)
        }
        return counts;
    }

    public static double TotalVariation(double[] p, double[] q)
    {
        double d = 0;
        for (int i = 0; i < p.Length; i++) d += Math.Abs(p[i] - q[i]);
        return d / 2;
    }
}
