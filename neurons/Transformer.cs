namespace Neurons;

/// <summary>
/// Jeden blok transformera (wariant "pre-norm", jak w GPT-2):
///
///   x = x + Attention(LayerNorm(x))     tokeny wymieniają się informacją
///   x = x + MLP(LayerNorm(x))           każdy token "przemyśliwa" ją osobno
///
/// "x +" to połączenie rezydualne: blok dopisuje poprawkę, zamiast nadpisywać x.
/// </summary>
public sealed class TransformerBlock
{
    readonly int _d, _heads;
    public readonly Tensor Ln1G, Ln1B, Wq, Wk, Wv, Wo, Ln2G, Ln2B, W1, B1, W2, B2;

    /// Opcjonalna podmiana softmaxu uwagi (tylko do inferencji), np. "chemiczna" uwaga
    /// z projektu humanlike/. Dostaje surowe wyniki Q·Kᵀ/√dh [T, T], zwraca wagi uwagi.
    public Func<Tensor, Tensor>? AttentionKernel { get; set; }

    /// Macierze uwagi z ostatniego przebiegu (po jednej na głowicę) do wizualizacji.
    public Tensor[] LastAttention { get; private set; } = [];

    public TransformerBlock(int d, int heads, Random rng)
    {
        if (d % heads != 0) throw new ArgumentException("d musi być podzielne przez liczbę głowic");
        _d = d; _heads = heads;
        double s = 1 / Math.Sqrt(d);
        Ln1G = Tensor.Filled(1, d, 1); Ln1B = new Tensor(1, d);
        Wq = Tensor.Randn(d, d, rng, s); Wk = Tensor.Randn(d, d, rng, s);
        Wv = Tensor.Randn(d, d, rng, s); Wo = Tensor.Randn(d, d, rng, s);
        Ln2G = Tensor.Filled(1, d, 1); Ln2B = new Tensor(1, d);
        W1 = Tensor.Randn(d, 4 * d, rng, s); B1 = new Tensor(1, 4 * d);
        W2 = Tensor.Randn(4 * d, d, rng, 1 / Math.Sqrt(4 * d)); B2 = new Tensor(1, d);
    }

    public IEnumerable<Tensor> Parameters() => [Ln1G, Ln1B, Wq, Wk, Wv, Wo, Ln2G, Ln2B, W1, B1, W2, B2];

    /// x: [T, d], jeden wiersz na token.
    public Tensor Forward(Tensor x)
    {
        // ---------- 1. SELF-ATTENTION ----------
        var h = x.LayerNorm(Ln1G, Ln1B);
        // Każdy token tworzy trzy wektory:
        //   Q (query)  "czego szukam?"
        //   K (key)    "co oferuję?"
        //   V (value)  "co przekażę, jeśli ktoś mnie wybierze?"
        var q = h.MatMul(Wq);
        var k = h.MatMul(Wk);
        var v = h.MatMul(Wv);

        int dh = _d / _heads;
        var headOut = new Tensor[_heads];
        var att = new Tensor[_heads];
        for (int hd = 0; hd < _heads; hd++)
        {
            // Każda głowica pracuje na swoim kawałku wektora (dh wymiarów).
            var qh = q.SliceCols(hd * dh, dh);
            var kh = k.SliceCols(hd * dh, dh);
            var vh = v.SliceCols(hd * dh, dh);

            // scores[i, j] = Q_i · K_j / √dh  : jak bardzo token i "pasuje" do tokenu j
            var scores = qh.MatMul(kh.Transpose()).Scale(1 / Math.Sqrt(dh));
            // softmax z maską: wiersz i to rozkład prawdopodobieństwa po tokenach 0..i
            att[hd] = AttentionKernel is null ? scores.CausalSoftmax() : AttentionKernel(scores);
            // wynik i = Σ_j att[i, j] · V_j  : średnia ważona wartości
            headOut[hd] = att[hd].MatMul(vh);
        }
        LastAttention = att;
        x = x.Add(Tensor.ConcatCols(headOut).MatMul(Wo)); // połączenie rezydualne

        // ---------- 2. MLP (feed-forward), osobno dla każdego tokenu ----------
        h = x.LayerNorm(Ln2G, Ln2B);
        var mlp = h.MatMul(W1).Add(B1).Relu().MatMul(W2).Add(B2);
        return x.Add(mlp); // połączenie rezydualne
    }
}

/// <summary>
/// Mały GPT: tokeny -> wektory -> N bloków transformera -> logity następnego tokenu.
/// </summary>
public sealed class TinyGpt
{
    public readonly int Vocab, D, MaxLen;
    public readonly TransformerBlock[] Blocks;
    readonly Tensor _tokEmb, _posEmb, _lnG, _lnB, _wOut, _bOut;

    public TinyGpt(int vocab, int d, int heads, int layers, int maxLen, Random rng)
    {
        Vocab = vocab; D = d; MaxLen = maxLen;
        _tokEmb = Tensor.Randn(vocab, d, rng, 0.5);  // wektor dla każdego tokenu
        _posEmb = Tensor.Randn(maxLen, d, rng, 0.5); // wektor dla każdej pozycji
        Blocks = Enumerable.Range(0, layers).Select(_ => new TransformerBlock(d, heads, rng)).ToArray();
        _lnG = Tensor.Filled(1, d, 1); _lnB = new Tensor(1, d);
        _wOut = Tensor.Randn(d, vocab, rng, 1 / Math.Sqrt(d)); _bOut = new Tensor(1, vocab);
    }

    public List<Tensor> Parameters()
    {
        var ps = new List<Tensor> { _tokEmb, _posEmb };
        foreach (var b in Blocks) ps.AddRange(b.Parameters());
        ps.AddRange([_lnG, _lnB, _wOut, _bOut]);
        return ps;
    }

    public int ParameterCount => Parameters().Sum(p => p.Data.Length);

    /// ids: [T] -> logity [T, Vocab]. Wiersz t to przewidywanie tokenu na pozycji t+1.
    public Tensor Forward(int[] ids)
    {
        if (ids.Length > MaxLen) throw new ArgumentException("za długa sekwencja");
        int[] positions = Enumerable.Range(0, ids.Length).ToArray();
        // Attention sam w sobie nie zna kolejności, więc dodajemy wektor pozycji.
        var x = Tensor.Embed(_tokEmb, ids).Add(Tensor.Embed(_posEmb, positions));
        foreach (var block in Blocks) x = block.Forward(x);
        return x.LayerNorm(_lnG, _lnB).MatMul(_wOut).Add(_bOut);
    }

    /// Generowanie zachłanne: dopisuje po jednym najbardziej prawdopodobnym tokenie.
    public int[] Generate(int[] prompt, int count)
    {
        var seq = new List<int>(prompt);
        for (int n = 0; n < count; n++)
        {
            var logits = Forward(seq.ToArray());
            int last = logits.Rows - 1, best = 0;
            for (int j = 1; j < Vocab; j++) if (logits[last, j] > logits[last, best]) best = j;
            seq.Add(best);
        }
        return seq.Skip(prompt.Length).ToArray();
    }
}

/// Adam: spadek gradientu z pędem (m) i adaptacyjną skalą kroku dla każdego parametru (v).
public sealed class Adam(List<Tensor> parameters, double lr, double beta1 = 0.9, double beta2 = 0.999)
{
    readonly double[][] _m = parameters.Select(p => new double[p.Data.Length]).ToArray();
    readonly double[][] _v = parameters.Select(p => new double[p.Data.Length]).ToArray();
    int _t;
    public double Lr { get; set; } = lr;

    public void Step(double gradScale = 1)
    {
        _t++;
        double c1 = 1 - Math.Pow(beta1, _t), c2 = 1 - Math.Pow(beta2, _t);
        for (int p = 0; p < parameters.Count; p++)
        {
            var w = parameters[p];
            for (int i = 0; i < w.Data.Length; i++)
            {
                double g = w.Grad[i] * gradScale;
                _m[p][i] = beta1 * _m[p][i] + (1 - beta1) * g;
                _v[p][i] = beta2 * _v[p][i] + (1 - beta2) * g * g;
                w.Data[i] -= Lr * (_m[p][i] / c1) / (Math.Sqrt(_v[p][i] / c2) + 1e-8);
            }
            Array.Clear(w.Grad);
        }
    }
}
