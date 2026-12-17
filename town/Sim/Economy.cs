namespace Town.Sim;

/// <summary>Stage 5.1: prices. A shop asks more when its stock runs low.</summary>
public sealed partial class TownSim
{
    /// Price of one unit at shop b now (when DynamicPrices): Price x (1 + (1 - stock/max)).
    public double PriceAt(int b)
    {
        double max = ShopMax(b);
        if (max <= 0) return Cfg.Price;
        double s = Math.Clamp((double)Stock[b], 0, max);
        return Cfg.Price * (1 + 1.0 * (1 - s / max));
    }
}
