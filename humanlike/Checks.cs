namespace HumanLike;

/// <summary>Automatic checks: each one compares the humanlike mechanism with the textbook arithmetic.</summary>
public static class Checks
{
    public static bool Run()
    {
        Console.WriteLine("=== humanlike checks ===\n");
        bool ok = true;

        // 1. Equilibrium occupancy among bound ligands equals softmax, for any receptor excess c.
        var rng = new Random(11);
        double worst = 0;
        for (int k = 0; k < 1000; k++)
        {
            int m = rng.Next(1, 12);
            var s = Enumerable.Range(0, m).Select(_ => (rng.NextDouble() - 0.5) * 30).ToArray();
            var p = Chemistry.Softmax(s);
            var (bound, free) = Chemistry.Equilibrium(s, Math.Pow(10, rng.Next(-2, 7)));
            double sum = bound.Sum();
            worst = Math.Max(worst, p.Select((x, j) => Math.Abs(x - bound[j] / sum)).Max());
            worst = Math.Max(worst, Math.Abs(sum + free - 1));
        }
        ok &= Report("equilibrium == softmax (1000 random rows, |s| ≤ 15)", worst, 1e-12);

        // 2. Gillespie kinetics converges to the analytic equilibrium (both bound and free fractions).
        double[] sc = [1.0, -0.5, 2.0, 0.0];
        var (b2, f2) = Chemistry.Equilibrium(sc, 3);
        var target = b2.Append(f2).ToArray();
        double tv = 1;
        Chemistry.Simulate(sc, 3, 200_000, [2000], new Random(5), (_, counts) =>
        {
            tv = Chemistry.TotalVariation(target, counts.Select(n => n / 200_000.0).ToArray());
            return false;
        });
        ok &= Report("Gillespie(t = 2000) vs equilibrium, TV (200 000 ligands)", tv, 0.005);

        // 3. Equilibrium snapshot sampler has the right mean.
        var counts3 = new double[target.Length];
        var r3 = new Random(9);
        for (int k = 0; k < 200; k++) { var c = Chemistry.Snapshot(b2, f2, 1000, r3); for (int j = 0; j < c.Length; j++) counts3[j] += c[j] / 200_000.0; }
        ok &= Report("snapshot sampler mean vs equilibrium, TV", Chemistry.TotalVariation(target, counts3), 0.005);

        // 4. Learning by relaxation follows the true gradient.
        ok &= EqPropDemo.Check();

        Console.WriteLine($"\n{(ok ? "ALL PASS" : "FAILURES")}");
        return ok;
    }

    static bool Report(string what, double value, double limit)
    {
        bool ok = value <= limit;
        Console.WriteLine($"  {what,-58} {value:E2} (limit {limit:E0})  {(ok ? "PASS" : "FAIL")}");
        return ok;
    }
}
