namespace Neurons;

/// <summary>
/// CZĘŚĆ 2: transformer uczy się ODWRACAĆ ciąg cyfr.
///
///   wejście:   3 1 4 1 5 >        (">" to separator)
///   ma dopisać:            5 1 4 1 3
///
/// Model uczy się jak GPT: przewiduje następny token. Żeby trafić, na każdej pozycji
/// wyjścia musi "spojrzeć" na odpowiednią (lustrzaną) cyfrę wejścia. To zadanie
/// wprost dla mechanizmu uwagi, i po treningu widać to w macierzy uwagi.
/// </summary>
public static class TransformerDemo
{
    public const int L = 5;           // długość ciągu
    public const int Sep = 10;        // token separatora
    public const int Vocab = 11;      // cyfry 0-9 + separator

    static string Tok(int t) => t == Sep ? ">" : t.ToString();

    /// Pełna sekwencja: L cyfr, separator, te same cyfry od tyłu.
    public static int[] Sample(Random rng)
    {
        var digits = Enumerable.Range(0, L).Select(_ => rng.Next(10)).ToArray();
        return [.. digits, Sep, .. digits.Reverse()];
    }

    /// Wejście = sekwencja bez ostatniego tokenu, cel = sekwencja przesunięta o 1.
    /// Stratę liczymy tylko tam, gdzie celem jest cyfra wyjścia (wejście jest losowe,
    /// nie da się go przewidzieć).
    public static (int[] input, int[] target, bool[] mask) Example(int[] full)
    {
        var input = full[..^1];
        var target = full[1..];
        var mask = Enumerable.Range(0, target.Length).Select(t => t >= L).ToArray();
        return (input, target, mask);
    }

    public static void Run(int steps = 1500)
    {
        Console.WriteLine("=== CZĘŚĆ 2: transformer uczy się odwracać ciąg ===\n");
        var model = Train(steps, verbose: true);

        Console.WriteLine("\nPrzykłady (ciągi, których model nie widział):");
        var showRng = new Random(123);
        for (int n = 0; n < 5; n++)
        {
            var full = Sample(showRng);
            var prompt = full[..(L + 1)];
            var output = model.Generate(prompt, L);
            bool ok = output.SequenceEqual(full[(L + 1)..]);
            Console.WriteLine($"  {string.Join(" ", prompt.Select(Tok))}  ->  {string.Join(" ", output.Select(Tok))}   {(ok ? "OK" : "BŁĄD")}");
        }

        ShowAttention(model, [3, 1, 4, 1, 5, Sep, 5, 1, 4, 1, 3]);
    }

    /// Zbiór testowy: 200 ciągów z ustalonego ziarna (te same w każdym projekcie).
    public static int[][] TestSet()
    {
        var testRng = new Random(7);
        return Enumerable.Range(0, 200).Select(_ => Sample(testRng)).ToArray();
    }

    /// Trenuje model (seed 42) i go zwraca.
    public static TinyGpt Train(int steps, bool verbose)
    {
        var rng = new Random(42);
        var model = new TinyGpt(Vocab, d: 32, heads: 2, layers: 2, maxLen: 2 * L + 1, rng);
        if (verbose) Console.WriteLine($"Model: d = 32, 2 głowice, 2 bloki, {model.ParameterCount} parametrów\n");

        var testSet = TestSet();

        var opt = new Adam(model.Parameters(), lr: 3e-3);
        const int batch = 16;
        double avg = 0;

        for (int step = 1; step <= steps; step++)
        {
            double batchLoss = 0;
            for (int b = 0; b < batch; b++)
            {
                var (input, target, mask) = Example(Sample(rng));
                var loss = model.Forward(input).CrossEntropy(target, mask);
                loss.Backward();               // gradienty sumują się w parametrach
                batchLoss += loss.Data[0];
            }
            opt.Lr = 3e-3 * Math.Min(1, 2.0 * (steps - step + 1) / steps); // stały, potem liniowo do 0
            opt.Step(1.0 / batch);             // średni gradient z batcha, krok Adama
            avg = step == 1 ? batchLoss / batch : 0.95 * avg + 0.05 * batchLoss / batch;

            if (verbose && (step % 100 == 0 || step == 1))
                Console.WriteLine($"  krok {step,5}   strata = {avg:F4}   trafność (cały ciąg, test) = {Accuracy(model, testSet):P0}");
        }

        return model;
    }

    public static double Accuracy(TinyGpt model, int[][] set)
    {
        int ok = 0;
        foreach (var full in set)
        {
            // Jeden przebieg wystarczy: maska przyczynowa gwarantuje, że pozycja t
            // widzi tylko tokeny 0..t, więc to to samo co generowanie z poprawnym prefiksem.
            var (input, target, mask) = Example(full);
            var logits = model.Forward(input);
            bool all = true;
            for (int t = 0; t < target.Length && all; t++)
            {
                if (!mask[t]) continue;
                int best = 0;
                for (int j = 1; j < Vocab; j++) if (logits[t, j] > logits[t, best]) best = j;
                all = best == target[t];
            }
            if (all) ok++;
        }
        return (double)ok / set.Length;
    }

    /// Rysuje macierz uwagi: wiersz = token, który "patrzy", kolumna = token, na który patrzy.
    static void ShowAttention(TinyGpt model, int[] full)
    {
        var ids = full[..^1];
        model.Forward(ids);
        const string shades = " .:-=+*#%@";
        Console.WriteLine("\nMacierz uwagi (im ciemniej, tym większa waga). Wiersz = kto patrzy, kolumna = na kogo.");
        Console.WriteLine("Wiersz z tokenem na pozycji t przewiduje token na pozycji t+1.");
        for (int layer = 0; layer < model.Blocks.Length; layer++)
        {
            var heads = model.Blocks[layer].LastAttention;
            for (int h = 0; h < heads.Length; h++)
            {
                var a = heads[h];
                Console.WriteLine($"\n  blok {layer + 1}, głowica {h + 1}");
                Console.WriteLine("        " + string.Join(" ", ids.Select(Tok)));
                for (int i = 0; i < a.Rows; i++)
                {
                    var row = string.Join(" ", Enumerable.Range(0, a.Cols).Select(j =>
                        j > i ? "·" : shades[Math.Min(shades.Length - 1, (int)(a[i, j] * shades.Length))].ToString()));
                    string next = i >= L ? $"  -> ma przewidzieć {Tok(full[i + 1])}" : "";
                    Console.WriteLine($"    {Tok(ids[i]),2}  {row}{next}");
                }
            }
        }
    }
}
