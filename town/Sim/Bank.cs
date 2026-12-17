namespace Town.Sim;

/// <summary>Stage 8.1 fields: savings, debt and the tick the debt is due.</summary>
public sealed partial class Npc
{
    public double Savings, Debt;
    public int LoanDue = int.MaxValue;
    /// Day of the last errand to the bank (−1 = never).
    public int LastBankDay = -1;
}

/// <summary>
/// Stage 8.1: a bank (Cfg.Bank) with savings and interest, and loans (Cfg.Loans) with a due date. NPCs keep a reserve
/// for food and deposit part of the rest in proportion to their patience; a hungry NPC with nothing may withdraw or
/// borrow. A debt past due is a default: the bank's ledger remembers it and refuses that NPC new loans.
/// </summary>
public sealed partial class TownSim
{
    public long Deposits, Withdrawals, Loans, Repaid, Defaults;
    const double SavingsRate = 0.005, DebtRate = 0.01, LoanSize = 10;
    const int LoanDays = 3;
    int[]? _bankDefaults;          // the bank's ledger: defaults per NPC id
    int _bank = -2;                // -2 = not looked up yet, -1 = none

    int BankId()
    {
        if (_bank == -2) _bank = Map.OfKind(BuildingKind.Bank).Select(b => b.Id).DefaultIfEmpty(-1).First();
        return _bank;
    }

    double Reserve => 3.0 * Cfg.Price * Cfg.BuyAmount;
    public int DefaultsOf(int id) => _bankDefaults != null && id < _bankDefaults.Length ? _bankDefaults[id] : 0;

    bool WantsLoan(Npc n) => Cfg.Loans && (n.Age < 0 || n.Age >= 18) && n.Hunger >= Cfg.HungryAt && n.Pantry == 0 && n.Money < Cfg.Price
        && n.Savings < Cfg.Price && n.Debt <= 0 && DefaultsOf(n.Id) == 0;

    partial void BankCues(Npc n, int hour, bool night, ref bool handled)
    {
        int bank = BankId();
        if (bank < 0 || night) return;
        if (n.Goal == Goal.Home && n.GoalBuilding == bank && n.Inside != bank) { handled = true; return; }   // keep walking there
        if (n.Inside == bank) return;
        int day = Tick / TownClock.TicksPerDay;
        bool go = false;
        if (n.Hunger >= Cfg.HungryAt && n.Pantry == 0 && n.Money < Cfg.Price && (Cfg.Bank && n.Savings >= Cfg.Price || WantsLoan(n))) go = true;
        else if (Cfg.Bank && !AtWorkHours(n) && n.LastBankDay != day && n.Money > Reserve + 10 && n.Hunger < Cfg.HungryAt) go = true;
        else if (Cfg.Bank && Cfg.Loans && !AtWorkHours(n) && n.Debt > 0 && n.LastBankDay != day && n.Money > Reserve + n.Debt) go = true;
        if (!go) return;
        n.LastBankDay = day;
        Set(n, Goal.Home, bank);   // Home to the bank: a walk that ends by entering
        n.AddEvent(new NpcEvent(Tick, EventKind.Decided, "going to the bank", -1, bank));
        handled = true;
    }

    partial void BankVisit(Npc n, int b)
    {
        if (b != BankId()) return;
        if (n.Goal == Goal.Home && n.GoalBuilding == b) { n.Goal = Goal.None; n.NextPlan = Tick; }
        n.LastBankDay = Tick / TownClock.TicksPerDay;
        double reserve = Reserve;
        if (Cfg.Bank)
        {
            double dep = (Saving(n) ? 1.0 : n.Patience) * (n.Money - reserve);
            if (dep >= 1)
            {
                n.Money -= dep; n.Savings += dep; Deposits++; if (Cfg.ClosedMoney) Vault += dep;
                n.AddEvent(new NpcEvent(Tick, EventKind.Decided, $"deposited {dep:F1} at the bank", -1, b));
            }
            if (n.Money < Cfg.Price && n.Savings > 0)
            {
                double w = Math.Min(n.Savings, 2 * reserve);
                if (Cfg.ClosedMoney) { w = Math.Min(w, Math.Max(Vault, 0)); Vault -= w; }   // stage 16.1: the bank pays out only what it holds
                n.Savings -= w; n.Money += w; Withdrawals++;
                n.AddEvent(new NpcEvent(Tick, EventKind.Decided, $"withdrew {w:F1} from the bank", -1, b));
            }
        }
        if (WantsLoan(n) && (!Cfg.ClosedMoney || Vault >= LoanSize))   // stage 16.1: lends only from deposits
        {
            n.Debt += LoanSize; n.Money += LoanSize; Loans++; if (Cfg.ClosedMoney) Vault -= LoanSize;
            n.LoanDue = Tick + LoanDays * TownClock.TicksPerDay;
            n.Mem.StorePromise(-1, (float)n.Debt, n.LoanDue, Tick);
            n.AddEvent(new NpcEvent(Tick, EventKind.Felt, $"borrowed {LoanSize:F0} from the bank, due in {LoanDays} days", -1, b));
        }
        if (n.Debt > 0 && n.Money > reserve + n.Debt)
        {
            n.Money -= n.Debt; Repaid++; if (Cfg.ClosedMoney) Vault += n.Debt;
            n.AddEvent(new NpcEvent(Tick, EventKind.Felt, $"repaid {n.Debt:F1} to the bank", -1, b));
            n.Debt = 0; n.LoanDue = int.MaxValue;
            n.Mem.ClearPromises(-1);
        }
    }

    partial void BankDay()
    {
        _bankDefaults ??= new int[Cap];
        foreach (var n in People)
        {
            if (!n.Alive) continue;
            if (Cfg.Bank) n.Savings *= 1 + SavingsRate;
            if (n.Debt <= 0) continue;
            if (n.LoanDue != int.MaxValue) n.Debt *= 1 + DebtRate;   // a defaulted debt (LoanDue reset) stops growing
            if (Tick <= n.LoanDue) continue;
            // Past due: a default. The ledger remembers it; those who know the NPC think less of it.
            _bankDefaults[n.Id]++; Defaults++;
            n.LoanDue = int.MaxValue;   // counted once per loan; the debt stays
            foreach (var o in People)
                if (o.Alive && o.Id != n.Id && o.Mem.PersonSlot(n.Id) >= 0) SetAffinity(o, n, -0.2);
            n.AddEvent(new NpcEvent(Tick, EventKind.Felt, $"defaulted on a debt of {n.Debt:F1} to the bank", -1, BankId()));
        }
    }
}
