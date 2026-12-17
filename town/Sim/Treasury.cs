namespace Town.Sim;

/// <summary>
/// Stage 8.5: rent from tenants to the owners of their houses (Cfg.Rent), a daily tax into the town's treasury and
/// poor relief paid out of it (Cfg.Taxes). Houses without an owner belong to the town (Owner −1), and rent paid to
/// the town goes into the treasury. Everything is iterated in id order, so no randomness is needed.
/// </summary>
public sealed partial class TownSim
{
    /// The town's treasury: taxes, and rent from houses the town owns.
    public double Treasury;
    /// Rent payments made, and rents missed (the tenant had less than one coin).
    public long RentPaid, RentMissed;
    /// Coins taken in tax, and coins and count of relief payments.
    public double TaxCollected, ReliefPaid;
    public long ReliefCount;

    const double RentPerDay = 1, RentMissDrop = 0.05;   // coins a tenant pays each day; affinity lost per missed rent
    const double TaxRate = 0.02, TaxFloor = 5;          // share of money paid as tax; only money above this is taxed
    bool _ownersSet;

    partial void TreasuryDay()
    {
        if (Cfg.Rent) Rent();
        if (Cfg.Taxes)
        {
            Tax();
            Relief();
        }
    }

    /// On the first day: each house with living residents and no owner is owned by its lowest-id resident.
    void AssignOwners()
    {
        _ownersSet = true;
        for (int b = 0; b < Map.Buildings.Count; b++)
        {
            if (Map.Buildings[b].Kind != BuildingKind.House || Owner[b] != -1) continue;
            foreach (var n in People)
                if (n.Alive && n.Home == b) { Owner[b] = n.Id; break; }   // People is in id order
        }
    }

    void Rent()
    {
        if (!_ownersSet) AssignOwners();
        for (int b = 0; b < Map.Buildings.Count; b++)
        {
            if (Map.Buildings[b].Kind != BuildingKind.House) continue;
            // An owner who has died leaves the house to the town.
            if (Owner[b] >= 0 && !People[Owner[b]].Alive) Owner[b] = -1;
            int owner = Owner[b];
            foreach (var tenant in People)
            {
                if (!tenant.Alive || tenant.Home != b || tenant.Id == owner || !IsAdult(tenant)) continue;
                if (tenant.Money >= RentPerDay)
                {
                    tenant.Money -= RentPerDay; RentPaid++;
                    if (owner >= 0) People[owner].Money += RentPerDay;
                    else Treasury += RentPerDay;
                }
                else
                {
                    RentMissed++;
                    if (owner >= 0) SetAffinity(People[owner], tenant, -RentMissDrop);
                }
            }
        }
    }

    void Tax()
    {
        foreach (var n in People)
        {
            if (!n.Alive || !IsAdult(n) || n.Money <= TaxFloor) continue;
            double tax = TaxRate * (n.Money - TaxFloor);   // on what is above the floor (review of 8.5)
            n.Money -= tax; Treasury += tax; TaxCollected += tax;
        }
    }

    /// A hungry NPC with no food and too little money gets the price of one purchase from the treasury, if it holds that much.
    void Relief()
    {
        double cost = Cfg.Price * Cfg.BuyAmount;
        foreach (var n in People)
        {
            if (!n.Alive || n.IsStranger || n.Hunger < Cfg.HungryAt || n.Pantry != 0 || n.Money >= cost || Treasury < cost) continue;
            Treasury -= cost; n.Money += cost; ReliefPaid += cost; ReliefCount++;
        }
    }
}
