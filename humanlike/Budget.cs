namespace HumanLike;

/// <summary>
/// Physical budget of the humanlike brain: what fits, how fast it can switch, and what thermodynamics allows.
/// Inputs marked "assumption" are design choices or literature orders of magnitude; the rest is arithmetic.
/// </summary>
public static class Budget
{
    const double KB = 1.380649e-23;       // Boltzmann constant, J/K
    const double TBody = 310;             // K
    static readonly double KT = KB * TBody;
    static readonly double Landauer = KT * Math.Log(2); // minimum energy to erase one bit

    // assumptions
    const double HumanPower = 20, HumanVolumeL = 1.2, HumanEvents = 1e15; // W, L, synaptic events/s (upper estimate)
    const double HumanLikePower = 5, HumanLikeVolumeL = 0.12;
    const double ElementNm = 100, FillFraction = 0.5, ClockHz = 1e6;
    const double IonD = 1e-9;             // m²/s, small ion in water
    const double KOnDiffusion = 1e8;      // 1/(M·s), diffusion-limited binding
    const double ReadoutKT = 10;          // kT dissipated to read and reset one ligand after a decision

    public static void Print(int? moleculesPerRow, EqPropResult? eq, bool kinetics)
    {
        Console.WriteLine("--- E. Physical budget ---\n");
        Console.WriteLine($"  kT at 310 K            {KT:E2} J");
        Console.WriteLine($"  Landauer (kT·ln2)      {Landauer:E2} J per erased bit\n");

        double humanJ = HumanPower / HumanEvents;
        Console.WriteLine($"  human: {HumanPower} W / {HumanEvents:E0} events/s = {humanJ:E1} J per event = {humanJ / Landauer:E1} × Landauer\n");

        Console.WriteLine("  diffusion time t = x²/2D (ions, D = 1e-9 m²/s):");
        foreach (var (label, x) in new[] { ("10 µm (neuron)", 10e-6), ("1 µm", 1e-6), ("100 nm (humanlike element)", 100e-9), ("10 nm", 10e-9) })
            Console.WriteLine($"    {label,-24} {Seconds(x * x / (2 * IonD)),10}");

        double volumeM3 = HumanLikeVolumeL * 1e-3;
        double elements = volumeM3 * FillFraction / Math.Pow(ElementNm * 1e-9, 3);
        double peakOps = elements * ClockHz;
        Console.WriteLine($"\n  humanlike: {HumanLikeVolumeL} L, {ElementNm} nm elements, {FillFraction:P0} filled -> {elements:E1} elements");
        Console.WriteLine($"  all of them at {ClockHz:E0} Hz -> {peakOps:E1} ops/s -> {HumanLikePower / peakOps:E1} J/op = {HumanLikePower / peakOps / Landauer:F3} × Landauer");
        Console.WriteLine("  That is BELOW the Landauer limit: the humanlike cannot run every element at full clock");
        Console.WriteLine("  irreversibly. What the power budget allows:");
        foreach (double x in new[] { 1.0, 30, 1000 })
        {
            double ops = HumanLikePower / (x * Landauer);
            Console.WriteLine($"    at {x,5} × Landauer per op: {ops:E1} ops/s = {ops / peakOps,8:P3} of elements active (human: {HumanEvents:E0})");
        }
        Console.WriteLine("  So the design is sparse (a small fraction active at a time) or mostly reversible.");

        Console.WriteLine("\n  binding speed kOn·c_eff (kOn = 1e8 /M/s):");
        double[] units = kinetics
            ? [ChemistryDemo.TimeToSoftmax(ChemistryDemo.ReferenceRow(), 1), ChemistryDemo.TimeToSoftmax(ChemistryDemo.ReferenceRow(), 100)]
            : [];
        if (kinetics)
            Console.WriteLine($"    (reference row σ = 2 reaches softmax after {units[0]:G3}/kOn at c = 1 and {units[1]:G3}/kOn at c = 100)");
        foreach (var (label, cM) in new[] { ("1 receptor per (100 nm)³ box", 1 / (6.022e23 * 1e-18)), ("tethered, 1 mM", 1e-3), ("tethered, 10 mM", 1e-2) })
        {
            double rate = KOnDiffusion * cM;
            string eqT = kinetics ? $", decision ≈ {Seconds(units[0] / rate)} (c=1) / {Seconds(units[1] / rate)} (c=100)" : "";
            Console.WriteLine($"    {label,-30} c_eff = {cM:E1} M -> 1/kOn = {Seconds(1 / rate)}{eqT}");
        }
        Console.WriteLine("  Free diffusion in a nanoscale box is far too slow; tethering ligand and receptors");
        Console.WriteLine("  (high effective concentration) is what makes µs chemistry possible.");

        if (moleculesPerRow is int n)
        {
            double rowJ = n * ReadoutKT * KT;
            Console.WriteLine($"\n  chemical attention: {n} molecules/row × {ReadoutKT} kT readout = {rowJ:E1} J per attention row");
            Console.WriteLine($"    -> {HumanLikePower / rowJ:E1} attention rows per second on {HumanLikePower} W");
        }
        if (eq is not null)
        {
            double ops = eq.RelaxStepsPerInference * (2.0 * eq.Connections + eq.Units);
            Console.WriteLine($"\n  relaxing network (XOR): {eq.RelaxStepsPerInference:F0} relaxation steps × ({eq.Connections} connections, {eq.Units} units)");
            Console.WriteLine($"    ≈ {ops:E1} elementary updates per inference; at 30 × Landauer: {ops * 30 * Landauer:E1} J");
        }
        Console.WriteLine();
    }

    static string Seconds(double s) => s switch
    {
        >= 1 => $"{s:G3} s",
        >= 1e-3 => $"{s * 1e3:G3} ms",
        >= 1e-6 => $"{s * 1e6:G3} µs",
        _ => $"{s * 1e9:G3} ns",
    };
}
