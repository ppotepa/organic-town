namespace Neurons;

/// <summary>
/// Macierz (Rows x Cols) z automatycznym różniczkowaniem (reverse-mode autograd),
/// czyli to samo, co robi PyTorch, tylko w ~250 liniach.
///
/// Każda operacja (MatMul, Add, Softmax...) tworzy NOWY tensor, który pamięta:
///   - swoich rodziców (z czego powstał),
///   - funkcję _backward, która zna pochodną tej jednej operacji i przekazuje
///     gradient z wyjścia do wejść.
/// Backward() przechodzi ten graf od końca i składa pochodne regułą łańcuchową.
/// </summary>
public sealed class Tensor
{
    public readonly int Rows, Cols;
    public readonly double[] Data;
    public readonly double[] Grad; // dL/d(Data): jak bardzo strata zależy od każdej liczby
    private readonly Tensor[] _parents;
    private Action? _backward;

    public Tensor(int rows, int cols, params Tensor[] parents)
    {
        Rows = rows; Cols = cols;
        Data = new double[rows * cols];
        Grad = new double[rows * cols];
        _parents = parents;
    }

    public double this[int r, int c]
    {
        get => Data[r * Cols + c];
        set => Data[r * Cols + c] = value;
    }

    public static Tensor Randn(int rows, int cols, Random rng, double std)
    {
        var t = new Tensor(rows, cols);
        for (int i = 0; i < t.Data.Length; i++)
        {
            // Box-Muller: dwie liczby z U(0,1) -> jedna z rozkładu normalnego
            double u1 = 1.0 - rng.NextDouble(), u2 = rng.NextDouble();
            t.Data[i] = std * Math.Sqrt(-2 * Math.Log(u1)) * Math.Cos(2 * Math.PI * u2);
        }
        return t;
    }

    public static Tensor Filled(int rows, int cols, double value)
    {
        var t = new Tensor(rows, cols);
        Array.Fill(t.Data, value);
        return t;
    }

    /// Propagacja wsteczna od tego tensora (zwykle: od skalarnej straty).
    public void Backward()
    {
        var order = new List<Tensor>();
        var seen = new HashSet<Tensor>(ReferenceEqualityComparer.Instance);
        void Visit(Tensor t)
        {
            if (!seen.Add(t)) return;
            foreach (var p in t._parents) Visit(p);
            order.Add(t); // sortowanie topologiczne: rodzice przed dziećmi
        }
        Visit(this);

        Array.Fill(Grad, 1.0); // dL/dL = 1
        for (int i = order.Count - 1; i >= 0; i--) order[i]._backward?.Invoke();
    }

    // ===================================================================
    //  Operacje. Każda ma forward (liczy wynik) i backward (pochodną).
    // ===================================================================

    /// C = A·B.   dA = dC·Bᵀ,   dB = Aᵀ·dC
    public Tensor MatMul(Tensor b)
    {
        var a = this;
        if (a.Cols != b.Rows) throw new ArgumentException($"MatMul {a.Rows}x{a.Cols} · {b.Rows}x{b.Cols}");
        int n = a.Rows, k = a.Cols, m = b.Cols;
        var o = new Tensor(n, m, a, b);
        for (int i = 0; i < n; i++)
            for (int p = 0; p < k; p++)
            {
                double av = a.Data[i * k + p];
                for (int j = 0; j < m; j++) o.Data[i * m + j] += av * b.Data[p * m + j];
            }
        o._backward = () =>
        {
            for (int i = 0; i < n; i++)
                for (int p = 0; p < k; p++)
                {
                    double av = a.Data[i * k + p], ga = 0;
                    for (int j = 0; j < m; j++)
                    {
                        double g = o.Grad[i * m + j];
                        ga += g * b.Data[p * m + j];
                        b.Grad[p * m + j] += av * g;
                    }
                    a.Grad[i * k + p] += ga;
                }
        };
        return o;
    }

    /// A + B. Jeśli B ma jeden wiersz, dodajemy go do każdego wiersza A (bias).
    public Tensor Add(Tensor b)
    {
        var a = this;
        bool broadcast = b.Rows == 1 && a.Rows > 1;
        if (b.Cols != a.Cols || (!broadcast && b.Rows != a.Rows))
            throw new ArgumentException($"Add {a.Rows}x{a.Cols} + {b.Rows}x{b.Cols}");
        var o = new Tensor(a.Rows, a.Cols, a, b);
        for (int i = 0; i < a.Rows; i++)
            for (int j = 0; j < a.Cols; j++)
                o[i, j] = a[i, j] + b[broadcast ? 0 : i, j];
        o._backward = () =>
        {
            for (int i = 0; i < a.Rows; i++)
                for (int j = 0; j < a.Cols; j++)
                {
                    double g = o.Grad[i * a.Cols + j];
                    a.Grad[i * a.Cols + j] += g;
                    b.Grad[(broadcast ? 0 : i) * a.Cols + j] += g; // przy broadcast: suma po wierszach
                }
        };
        return o;
    }

    public Tensor Scale(double s)
    {
        var a = this;
        var o = new Tensor(Rows, Cols, a);
        for (int i = 0; i < Data.Length; i++) o.Data[i] = s * a.Data[i];
        o._backward = () => { for (int i = 0; i < a.Data.Length; i++) a.Grad[i] += s * o.Grad[i]; };
        return o;
    }

    /// ReLU(x) = max(0, x). Pochodna: 1 dla x > 0, inaczej 0.
    public Tensor Relu()
    {
        var a = this;
        var o = new Tensor(Rows, Cols, a);
        for (int i = 0; i < Data.Length; i++) o.Data[i] = Math.Max(0, a.Data[i]);
        o._backward = () => { for (int i = 0; i < a.Data.Length; i++) if (a.Data[i] > 0) a.Grad[i] += o.Grad[i]; };
        return o;
    }

    public Tensor Transpose()
    {
        var a = this;
        var o = new Tensor(Cols, Rows, a);
        for (int i = 0; i < Rows; i++) for (int j = 0; j < Cols; j++) o[j, i] = a[i, j];
        o._backward = () =>
        {
            for (int i = 0; i < a.Rows; i++) for (int j = 0; j < a.Cols; j++)
                a.Grad[i * a.Cols + j] += o.Grad[j * a.Rows + i];
        };
        return o;
    }

    /// Wycina kolumny [start, start+count). Służy do podziału na głowice uwagi.
    public Tensor SliceCols(int start, int count)
    {
        var a = this;
        var o = new Tensor(Rows, count, a);
        for (int i = 0; i < Rows; i++) for (int j = 0; j < count; j++) o[i, j] = a[i, start + j];
        o._backward = () =>
        {
            for (int i = 0; i < a.Rows; i++) for (int j = 0; j < count; j++)
                a.Grad[i * a.Cols + start + j] += o.Grad[i * count + j];
        };
        return o;
    }

    /// Skleja tensory obok siebie (wyniki głowic uwagi).
    public static Tensor ConcatCols(params Tensor[] parts)
    {
        int rows = parts[0].Rows, cols = parts.Sum(p => p.Cols);
        var o = new Tensor(rows, cols, parts);
        int off = 0;
        foreach (var p in parts)
        {
            for (int i = 0; i < rows; i++) for (int j = 0; j < p.Cols; j++) o[i, off + j] = p[i, j];
            off += p.Cols;
        }
        o._backward = () =>
        {
            int off2 = 0;
            foreach (var p in parts)
            {
                for (int i = 0; i < rows; i++) for (int j = 0; j < p.Cols; j++)
                    p.Grad[i * p.Cols + j] += o.Grad[i * cols + off2 + j];
                off2 += p.Cols;
            }
        };
        return o;
    }

    /// Softmax po każdym wierszu z MASKĄ PRZYCZYNOWĄ: wiersz i widzi tylko kolumny j <= i
    /// (token nie może podglądać przyszłości). Wiersz sumuje się do 1.
    /// Pochodna softmaxu: dx_j = y_j * (dy_j - Σ_k y_k dy_k)
    public Tensor CausalSoftmax()
    {
        var a = this;
        var o = new Tensor(Rows, Cols, a);
        for (int i = 0; i < Rows; i++)
        {
            int last = Math.Min(i, Cols - 1);
            double max = double.NegativeInfinity;
            for (int j = 0; j <= last; j++) max = Math.Max(max, a[i, j]);
            double sum = 0;
            for (int j = 0; j <= last; j++) { o[i, j] = Math.Exp(a[i, j] - max); sum += o[i, j]; }
            for (int j = 0; j <= last; j++) o[i, j] /= sum;
            // kolumny j > i zostają równe 0 (zamaskowane)
        }
        o._backward = () =>
        {
            for (int i = 0; i < Rows; i++)
            {
                int last = Math.Min(i, Cols - 1);
                double dot = 0;
                for (int j = 0; j <= last; j++) dot += o[i, j] * o.Grad[i * Cols + j];
                for (int j = 0; j <= last; j++)
                    a.Grad[i * Cols + j] += o[i, j] * (o.Grad[i * Cols + j] - dot);
            }
        };
        return o;
    }

    /// LayerNorm po każdym wierszu: x̂ = (x - średnia) / odchylenie,  y = γ·x̂ + β.
    /// Trzyma aktywacje w rozsądnej skali, dzięki czemu głęboka sieć się uczy.
    public Tensor LayerNorm(Tensor gamma, Tensor beta)
    {
        const double eps = 1e-5;
        var a = this;
        int n = Cols;
        var o = new Tensor(Rows, Cols, a, gamma, beta);
        var xhat = new double[Data.Length];
        var inv = new double[Rows];
        for (int i = 0; i < Rows; i++)
        {
            double mu = 0, var = 0;
            for (int j = 0; j < n; j++) mu += a[i, j];
            mu /= n;
            for (int j = 0; j < n; j++) var += (a[i, j] - mu) * (a[i, j] - mu);
            var /= n;
            inv[i] = 1.0 / Math.Sqrt(var + eps);
            for (int j = 0; j < n; j++)
            {
                xhat[i * n + j] = (a[i, j] - mu) * inv[i];
                o[i, j] = gamma.Data[j] * xhat[i * n + j] + beta.Data[j];
            }
        }
        o._backward = () =>
        {
            for (int i = 0; i < Rows; i++)
            {
                double s1 = 0, s2 = 0;
                var dxhat = new double[n];
                for (int j = 0; j < n; j++)
                {
                    double g = o.Grad[i * n + j];
                    gamma.Grad[j] += g * xhat[i * n + j];
                    beta.Grad[j] += g;
                    dxhat[j] = g * gamma.Data[j];
                    s1 += dxhat[j];
                    s2 += dxhat[j] * xhat[i * n + j];
                }
                for (int j = 0; j < n; j++)
                    a.Grad[i * n + j] += inv[i] / n * (n * dxhat[j] - s1 - xhat[i * n + j] * s2);
            }
        };
        return o;
    }

    /// Zanurzenie (embedding): wiersz t wyniku = wiersz table[ids[t]].
    /// To po prostu tablica wektorów, po jednym na każdy token.
    public static Tensor Embed(Tensor table, int[] ids)
    {
        int c = table.Cols;
        var o = new Tensor(ids.Length, c, table);
        for (int t = 0; t < ids.Length; t++)
            Array.Copy(table.Data, ids[t] * c, o.Data, t * c, c);
        o._backward = () =>
        {
            for (int t = 0; t < ids.Length; t++)
                for (int j = 0; j < c; j++) table.Grad[ids[t] * c + j] += o.Grad[t * c + j];
        };
        return o;
    }

    /// Entropia krzyżowa: średnie -log p(poprawny token) po wierszach, gdzie mask[t] = true.
    /// Pochodna po logitach: softmax(logity) - one_hot(cel).
    public Tensor CrossEntropy(int[] targets, bool[] mask)
    {
        var a = this;
        int v = Cols;
        var o = new Tensor(1, 1, a);
        var probs = new double[Data.Length];
        int count = 0; double loss = 0;
        for (int t = 0; t < Rows; t++)
        {
            if (!mask[t]) continue;
            count++;
            double max = double.NegativeInfinity;
            for (int j = 0; j < v; j++) max = Math.Max(max, a[t, j]);
            double sum = 0;
            for (int j = 0; j < v; j++) { probs[t * v + j] = Math.Exp(a[t, j] - max); sum += probs[t * v + j]; }
            for (int j = 0; j < v; j++) probs[t * v + j] /= sum;
            loss -= Math.Log(probs[t * v + targets[t]]);
        }
        o.Data[0] = loss / count;
        o._backward = () =>
        {
            double g = o.Grad[0] / count;
            for (int t = 0; t < Rows; t++)
            {
                if (!mask[t]) continue;
                for (int j = 0; j < v; j++)
                    a.Grad[t * v + j] += g * (probs[t * v + j] - (j == targets[t] ? 1 : 0));
            }
        };
        return o;
    }
}
