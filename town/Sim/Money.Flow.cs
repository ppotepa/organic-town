namespace Town.Sim;

/// <summary>
/// Stage 16.1: the closed circulation of money (Cfg.ClosedMoney). Wages come from the workplace's till, sales go into the
/// shop's till, deliveries are paid by the receiving building, pensions and relief come from the treasury, owners get half
/// of a till's surplus once a day. The bank's vault holds the deposits (Savings are claims on it). Strangers and
/// newcomers bring money in (Imported); raiders take it out (Exported).
/// </summary>
public sealed partial class TownSim
{
    /// Real money kept by the bank (deposits minus withdrawals and loans plus repayments); may dip below 0 through interest.
    public double Vault;
    /// Money-conservation error for experiments: 0 (within 1e-6) when every flow goes through people, tills, the treasury and the vault.
    public double MoneyError => MoneyCheck();

    double[] _wageDebt = [];                              // per building: wages owed by its till
    double _treasuryWageDebt;                             // wages owed by the treasury (guards, workers with no workplace)
    readonly List<(int From, int To, double Amt)> _owed = [];   // deliveries not yet paid: To owes From
    int _yardId = -2;

    partial void MoneyElsewhere(ref double sum) { sum += Vault; }

    /// A building's till, grown when new buildings were placed.
    public ref double TillOf(int b)
    {
        if (b >= Till.Length) { Array.Resize(ref Till, Math.Max(Map.Buildings.Count, b + 1)); }
        return ref Till[b];
    }

    double[] WageDebt(int b)
    {
        if (b >= _wageDebt.Length) Array.Resize(ref _wageDebt, Math.Max(Map.Buildings.Count, b + 1));
        return _wageDebt;
    }

    /// Wholesale price of a good at a supplying building (16.2 replaces it with market prices).
    double WholesalePrice(int b, Good g) => Cfg.Crafts && !Edible(g) && g != Good.Grain ? 0.6 * PriceOf(g)   // 18.2: craft goods at their own price
        : Cfg.MarketPrices ? MarketWholesale(g) : 0.6 * Cfg.Price;

    /// Who pays n: a building's till, or -1 for the treasury (guards, no workplace).
    static int PayerOf(Npc n) => n.Job == Job.Guard || n.Work < 0 ? -1 : n.Work;

    partial void MoneyInit()
    {
        if (Cfg.Barter && Cfg.Goods && !Cfg.ClosedMoney) BarterInit();   // 16.6
        if (!Cfg.ClosedMoney) return;
        Imported = 0; Exported = 0;
        Till = new double[Map.Buildings.Count];
        _wageDebt = new double[Map.Buildings.Count];
        foreach (var n in People)
        {
            if (!n.IsStranger) n.Money = Cfg.StartMoney;
            if (n.Work >= 0) Till[n.Work] = Cfg.StartTill;
        }
        Treasury = Cfg.StartTreasury;
        MoneyAtStart = TotalMoney();
    }

    /// Pay n an amount of wage from its payer; what cannot be paid is owed (and paid first next time).
    void PayWageAmount(Npc n, double amount)
    {
        int b = PayerOf(n);
        double avail = b >= 0 ? TillOf(b) : Treasury;
        double due = n.WageOwed + amount;
        double pay = Math.Min(Math.Max(avail, 0), due);
        double owed = due - pay;
        double delta = owed - n.WageOwed;
        n.WageOwed = owed;
        if (delta != 0) { if (b >= 0) WageDebt(b)[b] += delta; else _treasuryWageDebt += delta; }
        if (pay <= 0) return;
        if (b >= 0) TillOf(b) -= pay; else Treasury -= pay;
        n.Money += pay;
    }

    partial void PayWage(Npc n, double workFactor)
    {
        if (!Cfg.ClosedMoney) return;   // Barter: no coins (16.6)
        PayWageAmount(n, (Cfg.MarketPrices ? Wage(PayerOf(n)) : Cfg.WagePerTick) * workFactor);
    }

    /// A patrol or a doctor's hour (outside Inside's wage line) paid like any wage.
    void PayWageHour(Npc n, double amount) { if (Cfg.ClosedMoney) PayWageAmount(n, amount); else n.Money += amount; }

    /// Money came into building b's till: pay its workers' debts (Id order), then deliveries owed by b.
    void Settle(int b)
    {
        if (b < 0) return;
        if (b < _wageDebt.Length && _wageDebt[b] > 1e-9)
            foreach (var n in People)
            {
                if (n.WageOwed <= 0 || PayerOf(n) != b || !n.Alive) continue;
                double pay = Math.Min(TillOf(b), n.WageOwed);
                if (pay <= 0) break;
                TillOf(b) -= pay; n.Money += pay; n.WageOwed -= pay; _wageDebt[b] -= pay;
            }
        for (int i = 0; i < _owed.Count && TillOf(b) > 0; i++)
        {
            var (f, t, a) = _owed[i];
            if (t != b) continue;
            double pay = Math.Min(TillOf(b), a);
            TillOf(b) -= pay; TillOf(f) += pay;
            if (a - pay <= 1e-9) { _owed.RemoveAt(i); i--; } else _owed[i] = (f, t, a - pay);
        }
    }

    partial void PaySale(Npc n, int b, int units, double price)
    {
        TillOf(b) += units * price;
        Settle(b);
    }

    partial void PayPension(Npc n)
    {
        double pay = Math.Min(Cfg.Pension, Math.Max(Treasury, 0));
        Treasury -= pay; n.Money += pay;
    }

    partial void PayDelivery(Npc carrier, int from, int to, Good g, double amount)
    {
        if (from < 0 || to < 0 || from == to) return;
        double due = amount * WholesalePrice(from, g);
        // The treasury buys grain for the town's reserve: a granary short of coins is topped up from it (review of 16.1:
        // a granary has no workers, so its till starts empty and the farms were never paid in full).
        if (Map.Buildings[to].Kind == BuildingKind.Granary && TillOf(to) < due && Treasury > 0)
        {
            double top = Math.Min(Treasury, due - Math.Max(TillOf(to), 0));
            Treasury -= top; TillOf(to) += top;
        }
        double pay = Math.Min(Math.Max(TillOf(to), 0), due);
        TillOf(to) -= pay; TillOf(from) += pay;
        if (due - pay > 1e-9)
        {
            int i = _owed.FindIndex(o => o.From == from && o.To == to);
            if (i >= 0) _owed[i] = (from, to, _owed[i].Amt + due - pay); else _owed.Add((from, to, due - pay));
        }
        Settle(from);
    }

    /// Money paid to the Yard for materials and builders (town growth, paving); without a Yard it stays in the treasury.
    void ToYard(double amount)
    {
        if (_yardId == -2) _yardId = Map.OfKind(BuildingKind.Yard).Select(b => b.Id).DefaultIfEmpty(-1).First();
        if (_yardId < 0) { Treasury += amount; return; }
        TillOf(_yardId) += amount; Settle(_yardId);
    }

    /// Who owns workplace b: the treasury (granary, market, exchange) or its oldest living worker (null = treasury).
    Npc? WorkplaceOwner(int b)
    {
        var k = Map.Buildings[b].Kind;
        if (k is BuildingKind.Granary or BuildingKind.Market or BuildingKind.Exchange) return null;
        Npc? best = null;
        foreach (var n in People)
            if (n.Alive && PayerOf(n) == b && (best == null || n.Age > best.Age)) best = n;
        return best;
    }

    partial void MoneyDay()
    {
        if (Cfg.Barter && Cfg.Goods && !Cfg.ClosedMoney) BarterDay();   // 16.6
        if (!Cfg.ClosedMoney) return;
        // Forget the dead's wage debts, recount the rest.
        Array.Clear(_wageDebt); _treasuryWageDebt = 0;
        foreach (var n in People)
        {
            if (!n.Alive) { n.WageOwed = 0; continue; }
            if (n.WageOwed > 0) { int p = PayerOf(n); if (p >= 0) WageDebt(p)[p] += n.WageOwed; else _treasuryWageDebt += n.WageOwed; }
        }
        // The treasury pays what it owes (guards, workers without a workplace).
        if (_treasuryWageDebt > 0)
            foreach (var n in People)
            {
                if (!n.Alive || n.WageOwed <= 0 || PayerOf(n) >= 0 || Treasury <= 0) continue;
                double pay = Math.Min(Treasury, n.WageOwed);
                Treasury -= pay; n.Money += pay; n.WageOwed -= pay;
            }
        // Tills: debts first, then half the surplus over 5 days of wages to the owner.
        int count = Map.Buildings.Count;
        for (int b = 0; b < count; b++)
        {
            if (b >= Till.Length || Till[b] <= 0) continue;
            Settle(b);
            int workers = 0; Job job = Job.None;
            foreach (var n in People) if (n.Alive && PayerOf(n) == b) { workers++; job = n.Job; }
            if (workers == 0) continue;
            var (s, e) = Shift(job);
            double threshold = 5 * workers * Cfg.WagePerTick * Math.Max(e - s, 1) * 60;
            double surplus = Till[b] - threshold;
            if (surplus <= 0 || _wageDebt.Length > b && _wageDebt[b] > 1e-9) continue;
            double share = surplus / 2;
            var owner = WorkplaceOwner(b);
            Till[b] -= share;
            if (owner != null) owner.Money += share; else Treasury += share;
        }
    }
}
