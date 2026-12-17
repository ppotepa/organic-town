using Neurons;

namespace HumanLike;

/// <summary>Experiments for chemical attention. Every number printed here is computed, not assumed.</summary>
public static class ChemistryDemo
{
    /// Experiment A: the equilibrium of competitive binding IS softmax (plus a sink).
    public static void EquilibriumIsSoftmax()
    {
        Console.WriteLine("--- A. Competitive binding at equilibrium vs softmax ---\n");
        double[] s = [2.0, -1.0, 0.5, 3.0, -2.0, 1.0];
        var p = Chemistry.Softmax(s);
        Console.WriteLine("  scores s          " + string.Join(" ", s.Select(x => $"{x,7:F2}")));
        Console.WriteLine("  softmax(s)        " + string.Join(" ", p.Select(x => $"{x,7:F4}")));
        foreach (double c in new[] { 1.0, 10.0, 1e3, 1e6 })
        {
            var (bound, free) = Chemistry.Equilibrium(s, c);
            double sumB = bound.Sum();
            var cond = bound.Select(b => b / sumB).ToArray();
            Console.WriteLine($"  bound/Σbound c={c,-5:G3}" + string.Join(" ", cond.Select(x => $"{x,7:F4}"))
                + $"   max|Δ| = {cond.Zip(p, (a, b) => Math.Abs(a - b)).Max():E1}   free = {free:F4}");
        }
        Console.WriteLine("\n  Among bound ligands the distribution equals softmax for every c (to rounding).");
        Console.WriteLine("  The free fraction is an extra 'sink' key; c = 1 gives e^s / (1 + Σe^s).\n");
    }

    /// Experiment B: how long does the chemistry take to reach the softmax? (Gillespie kinetics)
    public static void Kinetics()
    {
        Console.WriteLine("--- B. Kinetics: time to equilibrium (Gillespie, 20 000 ligands, c = 100) ---\n");
        Console.WriteLine("  Time unit = 1/kOn, the time a free ligand needs to hit one receptor.");
        double[] times = [0.1, 1, 10, 100, 1e3, 1e4, 1e5, 1e6];
        Console.WriteLine("  scale σ   " + string.Join("", times.Select(t => $"{"t=" + t.ToString("G1"),9}")) + "   t(TV<0.02)");
        var g = new double[] { 0.8, -0.3, 1.5, -1.2, 0.1, -0.7 }; // fixed score pattern, scaled by σ
        foreach (double sigma in new[] { 0.5, 1, 2, 3, 4 })
        {
            var s = g.Select(x => sigma * x).ToArray();
            var p = Chemistry.Softmax(s);
            var tv = new List<double>();
            Chemistry.Simulate(s, 100, 20_000, times, new Random(1), (t, counts) =>
            {
                int bound = counts.Take(s.Length).Sum();
                var q = counts.Take(s.Length).Select(n => bound == 0 ? 0 : (double)n / bound).ToArray();
                tv.Add(Chemistry.TotalVariation(p, q));
                return true;
            });
            int first = tv.FindIndex(x => x < 0.02);
            Console.WriteLine($"  σ = {sigma,-4}  " + string.Join("", tv.Select(x => $"{x,9:F3}"))
                + $"   {(first < 0 ? "> 1e6" : times[first].ToString("G1")),8}");
        }
        Console.WriteLine("\n  Sharper attention (larger σ) needs longer: strong binders let go slowly, so the");
        Console.WriteLine("  chemistry pays for a confident decision in time.");
        Console.WriteLine("  The small floor that remains is molecular noise (20 000 molecules).\n");

        Console.WriteLine("  The receptor excess c is a speed knob. Measured time to TV < 0.02 vs the residence");
        Console.WriteLine("  time of the strongest binder, 1/kOff(best) = c·e^{s_max}:");
        Console.WriteLine("       c   σ   s_max    measured   c·e^{s_max}   ratio   free fraction");
        foreach (double c in new[] { 1.0, 10, 100 })
            foreach (double sigma in new[] { 1.0, 2, 4 })
            {
                var s = g.Select(x => sigma * x).ToArray();
                double sMax = s.Max(), pred = c * Math.Exp(sMax);
                double t = TimeToSoftmax(s, c);
                Console.WriteLine($"  {c,6}  {sigma,2}  {sMax,6:F1}  {t,10:G3}  {pred,12:G3}  {t / pred,6:F2}   {Chemistry.Equilibrium(s, c).Free,8:F4}");
            }
        Console.WriteLine("\n  Equilibration time is proportional to c and within a small factor of c·e^{s_max}: lowering c");
        Console.WriteLine("  makes the chemistry faster (c = 1 is 100× faster than c = 100), at the");
        Console.WriteLine("  price of more free (unused) ligand, i.e. a stronger attention sink.\n");
    }

    /// First time (units of 1/kOn, log grid with 10 points per decade) at which the bound
    /// distribution is within total variation tvLimit of softmax. All ligands start free.
    public static double TimeToSoftmax(double[] s, double c, double tvLimit = 0.02, int n = 20_000, int seed = 1)
    {
        var p = Chemistry.Softmax(s);
        var times = Enumerable.Range(0, 81).Select(k => Math.Pow(10, -1 + k * 0.1)).ToArray();
        double found = double.PositiveInfinity;
        Chemistry.Simulate(s, c, n, times, new Random(seed), (t, counts) =>
        {
            int bound = counts.Take(s.Length).Sum();
            if (bound > 0 && Chemistry.TotalVariation(p, counts.Take(s.Length).Select(k => (double)k / bound).ToArray()) < tvLimit)
            {
                found = t;
                return false; // reached the softmax: stop simulating
            }
            return true;
        });
        return found;
    }

    /// The reference row used by the budget (σ = 2).
    public static double[] ReferenceRow() => new[] { 0.8, -0.3, 1.5, -1.2, 0.1, -0.7 }.Select(x => 2 * x).ToArray();

    /// Experiment C: molecular noise. A finite number of molecules gives a noisy softmax.
    public static void Noise()
    {
        Console.WriteLine("--- C. Molecular noise: N molecules sampled at equilibrium ---\n");
        double[] s = [1.6, -0.6, 3.0, -2.4, 0.2, -1.4];
        var (bound, free) = Chemistry.Equilibrium(s, 1e3);
        double sumB = bound.Sum();
        var p = bound.Select(b => b / sumB).ToArray();
        var rng = new Random(2);
        Console.WriteLine("       N   mean TV   TV·√N");
        foreach (int n in new[] { 10, 100, 1_000, 10_000, 100_000 })
        {
            double mean = 0; const int trials = 200;
            for (int k = 0; k < trials; k++)
            {
                var counts = Chemistry.Snapshot(bound, free, n, rng);
                int b = counts.Take(s.Length).Sum();
                mean += Chemistry.TotalVariation(p, counts.Take(s.Length).Select(x => (double)x / b).ToArray());
            }
            mean /= trials;
            Console.WriteLine($"  {n,7}   {mean,7:F4}   {mean * Math.Sqrt(n),5:F2}");
        }
        Console.WriteLine("\n  Error falls as 1/√N (TV·√N constant): 100× more molecules, 10× less noise.\n");
    }

    /// Installs chemical attention in every block of a trained transformer.
    /// molecules = 0 means the exact equilibrium (infinitely many molecules).
    /// Largest |score| seen by an installed kernel: the binding energy range the molecules need, in kT.
    public static double MaxAbsScore;

    public static void Install(TinyGpt model, int molecules, double c, double tau, Random rng)
    {
        foreach (var block in model.Blocks)
            block.AttentionKernel = scores =>
            {
                var o = new Tensor(scores.Rows, scores.Cols);
                for (int i = 0; i < scores.Rows; i++)
                {
                    var row = new double[i + 1];
                    for (int j = 0; j <= i; j++) { row[j] = scores[i, j]; MaxAbsScore = Math.Max(MaxAbsScore, Math.Abs(row[j])); }
                    var (bound, free) = Chemistry.Equilibrium(row, c, tau);
                    if (molecules == 0)
                        for (int j = 0; j <= i; j++) o[i, j] = bound[j];
                    else
                    {
                        // The released value is proportional to how many molecules sit on each receptor.
                        var counts = Chemistry.Snapshot(bound, free, molecules, rng);
                        for (int j = 0; j <= i; j++) o[i, j] = (double)counts[j] / molecules;
                    }
                }
                return o;
            };
    }

    public static void Uninstall(TinyGpt model)
    {
        foreach (var block in model.Blocks) block.AttentionKernel = null;
    }

    /// Experiment D: a trained transformer whose attention is done by molecules.
    /// Returns the smallest molecule count per attention row that keeps ≥ 99% accuracy.
    public static int ChemicalTransformer()
    {
        Console.WriteLine("--- D. Transformer with chemical attention ---\n");
        Console.WriteLine("  Training the reference transformer (neurons/, backprop, 400 steps)...");
        var model = TransformerDemo.Train(400, verbose: false);
        var test = TransformerDemo.TestSet();
        Console.WriteLine($"  arithmetic softmax:                  accuracy {TransformerDemo.Accuracy(model, test),6:P1}\n");

        MaxAbsScore = 0;
        Install(model, 0, 1e3, 1, new Random(0));
        Console.WriteLine($"  chemistry, exact equilibrium, c=1e3: accuracy {TransformerDemo.Accuracy(model, test),6:P1}");
        Console.WriteLine($"    largest |score| on the test set: {MaxAbsScore:F1}, so binding energies up to {MaxAbsScore:F1} kT"
            + " (antibodies reach ~25 kT)");
        Install(model, 0, 1, 1, new Random(0));
        Console.WriteLine($"  chemistry, exact, c=1 (strong sink): accuracy {TransformerDemo.Accuracy(model, test),6:P1}\n");

        Console.WriteLine("  molecules per attention row (c = 1e3, body temperature):");
        int minN = -1;
        foreach (int n in new[] { 1, 2, 3, 5, 10, 20, 50, 100, 1000 })
        {
            Install(model, n, 1e3, 1, new Random(n));
            double acc = TransformerDemo.Accuracy(model, test);
            if (acc >= 0.99 && minN < 0) minN = n;
            Console.WriteLine($"    N = {n,5}   accuracy {acc,6:P1}");
        }

        Console.WriteLine("\n  temperature (τ = T/T_body, exact equilibrium): fever flattens attention");
        foreach (double tau in new[] { 0.5, 1, 1.5, 2, 3, 5 })
        {
            Install(model, 0, 1e3, tau, new Random(0));
            Console.WriteLine($"    τ = {tau,-4}   accuracy {TransformerDemo.Accuracy(model, test),6:P1}");
        }
        Uninstall(model);
        Console.WriteLine();
        return minN;
    }
}
