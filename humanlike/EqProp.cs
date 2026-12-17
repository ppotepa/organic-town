// Equilibrium Propagation (Scellier & Bengio 2017) with symmetric nudging (Laborieux et al. 2021).
//
// The picture: a network of units joined by symmetric springs (weights). The whole thing has one number,
// its ENERGY. Left alone, the unit values slide downhill in energy until they stop: that settling is the
// computation ("relaxation"), there is no forward pass. To learn, we GENTLY PULL the output unit toward the
// desired answer (nudging, strength beta), let the system settle again, and watch how every spring
// changes its tension. Each weight only compares the two units at its own ends, between a push-up and a
// push-down experiment. No error wires, no backward pass: the "gradient" is read off the physics.
namespace HumanLike;

public sealed record EqPropResult(
    bool Solved,                   // all 4 XOR cases on the correct side of 0.5 at the end
    double FinalLoss,              // mean C over the 4 cases, free phase
    int Epochs,
    int Units,                     // non-input units
    int Connections,               // number of weights (excluding biases)
    double RelaxStepsPerInference, // mean steps of the free phase at the end of training
    double[][] Outputs);           // final free-phase output per XOR case

/// <summary>
/// Layered symmetric Hopfield-like network. Layer 0 is the clamped input; layers 1..L are free.
/// Energy: E = 1/2 sum s^2 - sum_l rho(s_l)^T W_l rho(s_{l+1}) - sum b.rho(s);  cost C = 1/2||rho(s_out)-y||^2;
/// total F = E + beta*C. rho(s) = clamp(s,0,1).
/// Design choice: states are CLIPPED to [0,1] after every step (projected gradient descent), so rho is
/// the identity on every stored state and rho' = 1 inside the box. A unit stuck on a wall (s=0 or 1)
/// is held there by its own force and leaves it only when the force points inward, so no unit is stuck
/// forever by the rho'=0 outside the box. The nonlinearity lives in these walls.
/// </summary>
public sealed class EnergyNet
{
    public readonly int[] Sizes;       // Sizes[0] = inputs
    public readonly double[][][] W;    // W[l][i][j]: layer l unit i <-> layer l+1 unit j (symmetric, used both ways)
    public readonly double[][] B;      // B[l][j] for layer l >= 1 (B[0] unused)
    public double Dt = 0.4;            // relaxation step size

    public EnergyNet(int[] sizes, Random rng, double wScale = 0.7, double bias0 = 0.0)
    {
        Sizes = sizes;
        int L = sizes.Length - 1;
        W = new double[L][][];
        B = new double[L + 1][];
        for (int l = 0; l < L; l++)
        {
            double a = wScale * Math.Sqrt(6.0 / (sizes[l] + sizes[l + 1]));
            W[l] = new double[sizes[l]][];
            for (int i = 0; i < sizes[l]; i++)
            {
                W[l][i] = new double[sizes[l + 1]];
                for (int j = 0; j < sizes[l + 1]; j++) W[l][i][j] = (rng.NextDouble() * 2 - 1) * a;
            }
        }
        for (int l = 0; l <= L; l++)
        {
            B[l] = new double[sizes[l]];
            if (l > 0) for (int j = 0; j < sizes[l]; j++) B[l][j] = bias0;
        }
    }

    public int Layers => Sizes.Length - 1;
    public int Units { get { int n = 0; for (int l = 1; l < Sizes.Length; l++) n += Sizes[l]; return n; } }
    public int Connections { get { int n = 0; for (int l = 0; l < Layers; l++) n += Sizes[l] * Sizes[l + 1]; return n; } }

    public static double Rho(double s) => s < 0 ? 0 : s > 1 ? 1 : s;

    /// <summary>Fresh state: input layer set to x, all free units zero.</summary>
    public double[][] NewState(double[] x)
    {
        var s = new double[Sizes.Length][];
        for (int l = 0; l < s.Length; l++) s[l] = new double[Sizes[l]];
        Array.Copy(x, s[0], x.Length);
        return s;
    }

    /// <summary>Energy E (without the nudging term) of a state.</summary>
    public double Energy(double[][] s)
    {
        double e = 0;
        for (int l = 1; l < s.Length; l++)
            for (int j = 0; j < s[l].Length; j++)
            {
                double r = Rho(s[l][j]);
                e += 0.5 * s[l][j] * s[l][j] - B[l][j] * r;
            }
        for (int l = 0; l < Layers; l++)
            for (int i = 0; i < Sizes[l]; i++)
            {
                double ri = Rho(s[l][i]);
                for (int j = 0; j < Sizes[l + 1]; j++) e -= ri * W[l][i][j] * Rho(s[l + 1][j]);
            }
        return e;
    }

    public double Cost(double[][] s, double[] y)
    {
        var o = s[Layers];
        double c = 0;
        for (int k = 0; k < o.Length; k++) { double d = Rho(o[k]) - y[k]; c += d * d; }
        return 0.5 * c;
    }

    /// <summary>
    /// Let the system settle: s &lt;- clip(s - dt dF/ds) with F = E + beta*C, until max|ds| &lt; tol or maxSteps.
    /// beta = 0 is the free phase; beta != 0 pulls the output toward y. Returns steps used. Updates in place.
    /// </summary>
    public int Relax(double[][] s, double[] y, double beta, int maxSteps, double tol)
    {
        int L = Layers;
        for (int step = 1; step <= maxSteps; step++)
        {
            double maxD = 0;
            for (int l = 1; l <= L; l++)
            {
                var sl = s[l]; var below = s[l - 1]; var wb = W[l - 1];
                for (int j = 0; j < sl.Length; j++)
                {
                    double drive = B[l][j];                                   // local field on unit j
                    for (int i = 0; i < below.Length; i++) drive += wb[i][j] * Rho(below[i]);
                    if (l < L) { var wa = W[l][j]; var above = s[l + 1]; for (int k = 0; k < above.Length; k++) drive += wa[k] * Rho(above[k]); }
                    double grad = sl[j] - drive;                              // dE/ds_j (rho' = 1 in the box)
                    if (l == L && beta != 0) grad += beta * (Rho(sl[j]) - y[j]); // nudging force toward the target
                    double ns = Rho(sl[j] - Dt * grad);
                    double d = Math.Abs(ns - sl[j]);
                    if (d > maxD) maxD = d;
                    sl[j] = ns;
                }
            }
            if (maxD < tol) return step;
        }
        return maxSteps;
    }

    /// <summary>
    /// Symmetric-nudge EqProp estimate of dC/dW and dC/db at the free equilibrium s0:
    /// g = -(1/2beta)(rho rho^T at +beta  -  rho rho^T at -beta). Local: each entry uses only its two endpoints.
    /// Returns the free-phase steps. gW/gB are overwritten.
    /// </summary>
    public int Gradient(double[] x, double[] y, double beta, int maxSteps, double tol,
                        double[][][] gW, double[][] gB, double[][]? s0Out = null)
    {
        var s0 = NewState(x);
        int steps = Relax(s0, y, 0, maxSteps, tol);
        var sp = Clone(s0); Relax(sp, y, +beta, maxSteps, tol);
        var sm = Clone(s0); Relax(sm, y, -beta, maxSteps, tol);
        double f = -1.0 / (2 * beta);
        for (int l = 0; l < Layers; l++)
            for (int i = 0; i < Sizes[l]; i++)
                for (int j = 0; j < Sizes[l + 1]; j++)
                    gW[l][i][j] = f * (Rho(sp[l][i]) * Rho(sp[l + 1][j]) - Rho(sm[l][i]) * Rho(sm[l + 1][j]));
        for (int l = 1; l <= Layers; l++)
            for (int j = 0; j < Sizes[l]; j++) gB[l][j] = f * (Rho(sp[l][j]) - Rho(sm[l][j]));
        if (s0Out != null) for (int l = 0; l < s0.Length; l++) Array.Copy(s0[l], s0Out[l], s0[l].Length);
        return steps;
    }

    public double[][][] ZeroGradW() { var g = new double[Layers][][]; for (int l = 0; l < Layers; l++) { g[l] = new double[Sizes[l]][]; for (int i = 0; i < Sizes[l]; i++) g[l][i] = new double[Sizes[l + 1]]; } return g; }
    public double[][] ZeroGradB() { var g = new double[Layers + 1][]; for (int l = 0; l <= Layers; l++) g[l] = new double[Sizes[l]]; return g; }

    static double[][] Clone(double[][] s) { var c = new double[s.Length][]; for (int l = 0; l < s.Length; l++) c[l] = (double[])s[l].Clone(); return c; }
    public double[][] CloneState(double[][] s) => Clone(s);
}

public static class EqPropDemo
{
    // XOR with ONE output unit. Targets are 0.1 / 0.9 (not 0 / 1) so the output stays off the wall
    // and keeps feeling the nudge; "correct" means the output is on the right side of 0.5.
    static readonly double[][] X = { new[] { 0.0, 0 }, new[] { 0.0, 1 }, new[] { 1.0, 0 }, new[] { 1.0, 1 } };
    static readonly double[] Y = { 0.1, 0.9, 0.9, 0.1 };

    // Hyperparameters (tuned on seeds 1..10).
    const int Hidden = 12;
    const double Beta = 0.5, Eta = 0.1, Momentum = 0.5;
    const int MaxEpochs = 1500, RelaxMax = 300;
    const double Tol = 1e-6;
    const int DefaultSeed = 1;

    public static EqPropResult Run(bool verbose = true) => Run(verbose, DefaultSeed);

    public static EqPropResult Run(bool verbose, int seed)
    {
        var rng = new Random(seed);
        var net = new EnergyNet(new[] { 2, Hidden, 1 }, rng);
        var gW = net.ZeroGradW(); var gB = net.ZeroGradB();
        var vW = net.ZeroGradW(); var vB = net.ZeroGradB();   // momentum buffers
        int epochs = 0; bool solved = false;

        for (int e = 1; e <= MaxEpochs && !solved; e++)
        {
            epochs = e;
            // Accumulate the local update over the 4 cases, then apply one step.
            var accW = net.ZeroGradW(); var accB = net.ZeroGradB();
            for (int n = 0; n < 4; n++)
            {
                net.Gradient(X[n], new[] { Y[n] }, Beta, RelaxMax, Tol, gW, gB);
                for (int l = 0; l < net.Layers; l++) for (int i = 0; i < net.Sizes[l]; i++) for (int j = 0; j < net.Sizes[l + 1]; j++) accW[l][i][j] += gW[l][i][j] / 4;
                for (int l = 1; l <= net.Layers; l++) for (int j = 0; j < net.Sizes[l]; j++) accB[l][j] += gB[l][j] / 4;
            }
            // w <- w - eta*g  is exactly dW = (eta/2beta)(rho rho+ - rho rho-); momentum just smooths it.
            for (int l = 0; l < net.Layers; l++) for (int i = 0; i < net.Sizes[l]; i++) for (int j = 0; j < net.Sizes[l + 1]; j++)
                { vW[l][i][j] = Momentum * vW[l][i][j] - Eta * accW[l][i][j]; net.W[l][i][j] += vW[l][i][j]; }
            for (int l = 1; l <= net.Layers; l++) for (int j = 0; j < net.Sizes[l]; j++)
                { vB[l][j] = Momentum * vB[l][j] - Eta * accB[l][j]; net.B[l][j] += vB[l][j]; }

            if (e % 10 == 0 || e == 1)
            {
                var (loss, acc, _, _) = Evaluate(net);
                solved = acc == 4 && loss < 0.01;
                if (verbose && (e % 50 == 0 || e == 1 || solved))
                    Console.WriteLine($"  epoch {e,4}  loss {loss:F5}  accuracy {acc}/4");
            }
        }

        var (floss, facc, outs, mean) = Evaluate(net);
        solved = facc == 4;
        if (verbose)
        {
            Console.WriteLine("  XOR truth table (free-phase equilibrium):");
            for (int n = 0; n < 4; n++) Console.WriteLine($"    {X[n][0]:0} {X[n][1]:0} -> {outs[n][0]:F3}  (target {Y[n]:0.0})");
            Console.WriteLine($"  solved={solved}  loss={floss:F5}  relax steps/inference={mean:F1}  units={net.Units}  weights={net.Connections}");
        }
        return new EqPropResult(solved, floss, epochs, net.Units, net.Connections, mean, outs);
    }

    static (double loss, int acc, double[][] outs, double steps) Evaluate(EnergyNet net)
    {
        double loss = 0, steps = 0; int acc = 0; var outs = new double[4][];
        for (int n = 0; n < 4; n++)
        {
            var s = net.NewState(X[n]);
            steps += net.Relax(s, new[] { Y[n] }, 0, RelaxMax, Tol);
            double o = s[net.Layers][0];
            outs[n] = new[] { o };
            loss += net.Cost(s, new[] { Y[n] });
            if ((o > 0.5) == (Y[n] > 0.5)) acc++;
        }
        return (loss / 4, acc, outs, steps / 4);
    }

    /// <summary>
    /// Theory check: the EqProp estimate vs the true gradient dC(s*)/dW from finite differences
    /// (perturb a weight by +-eps, re-relax to a tight fixed point, measure C). Passes if cosine > 0.99.
    /// The theorem needs a true fixed point and a smooth energy, so: tiny tolerance (1e-13), a small random
    /// network with positive biases (0.3) so the free states sit inside (0,1), away from the walls where
    /// rho' jumps. Max relative error is taken over weights whose |gradient| exceeds 1% of the largest one
    /// (tiny entries would only measure noise).
    /// </summary>
    public static bool Check()
    {
        const double beta = 1e-4, eps = 1e-5, tol = 1e-13;
        const int maxSteps = 20000;
        var rng = new Random(7);
        var net = new EnergyNet(new[] { 2, 5, 1 }, rng, wScale: 0.3, bias0: 0.3) { Dt = 0.4 };
        var x = new[] { 0.7, 0.3 }; var y = new[] { 1.0 };

        var gW = net.ZeroGradW(); var gB = net.ZeroGradB();
        var s0 = net.NewState(x);
        net.Gradient(x, y, beta, maxSteps, tol, gW, gB, s0);

        double Cost() { var s = net.NewState(x); net.Relax(s, y, 0, maxSteps, tol); return net.Cost(s, y); }

        var est = new List<double>(); var tru = new List<double>();
        for (int l = 0; l < net.Layers; l++) for (int i = 0; i < net.Sizes[l]; i++) for (int j = 0; j < net.Sizes[l + 1]; j++)
        {
            double w0 = net.W[l][i][j];
            net.W[l][i][j] = w0 + eps; double cp = Cost();
            net.W[l][i][j] = w0 - eps; double cm = Cost();
            net.W[l][i][j] = w0;
            est.Add(gW[l][i][j]); tru.Add((cp - cm) / (2 * eps));
        }
        double dot = 0, na = 0, nb = 0, maxT = 0;
        for (int k = 0; k < est.Count; k++) { dot += est[k] * tru[k]; na += est[k] * est[k]; nb += tru[k] * tru[k]; maxT = Math.Max(maxT, Math.Abs(tru[k])); }
        double cos = dot / Math.Sqrt(na * nb);
        double maxRel = 0;
        for (int k = 0; k < est.Count; k++)
            if (Math.Abs(tru[k]) > 0.01 * maxT) maxRel = Math.Max(maxRel, Math.Abs(est[k] - tru[k]) / Math.Abs(tru[k]));
        bool ok = cos > 0.99;
        Console.WriteLine($"  EqProp vs finite-difference gradient over {est.Count} weights: cosine = {cos:F6}, max relative error = {maxRel:E2} (beta={beta:E0}, eps={eps:E0}) -> {(ok ? "PASS" : "FAIL")} (threshold cosine > 0.99)");
        return ok;
    }
}
