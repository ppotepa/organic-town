namespace Town.Sim;

/// <summary>
/// Stage 9.5: dogs (Cfg.Dogs). 30% of the houses have a dog, drawn once on the first call over the houses in id order
/// from an own stream. Wolves keep away from a person within 6 tiles of the door of a house with a dog: they drop the
/// target or do not take it, as when the target goes inside. Violence is numbers only.
/// </summary>
public sealed partial class TownSim
{
    const double DogShare = 0.30;
    const int DogRadius = 6;

    bool[]? _dogHouses;
    /// Wolves turned away by a dog: the last tick each one was counted (a run of turn-aways is one episode).
    readonly Dictionary<int, int> _dogTurnedAway = new();

    /// Episodes in which a wolf dropped or did not take a target because a dog house was near it.
    public long DogDeterrals;

    /// 9.5 hook (Sim/Hooks.cs): whether the house (building id) has a dog; the theft stage asks it.
    partial void DogAt(int house, ref bool dog)
    {
        if (HasDog(house)) dog = true;
    }

    /// Whether the house (building id) has a dog. Always false with Cfg.Dogs off.
    public bool HasDog(int b)
    {
        if (!Cfg.Dogs) return false;
        _dogHouses ??= DrawDogs();
        return b >= 0 && b < _dogHouses.Length && _dogHouses[b];
    }

    bool[] DrawDogs()
    {
        var rng = new Random(Cfg.Seed * 179426549 + 71); // own stream: does not move the town's draws
        var dogs = new bool[Map.Buildings.Count];
        foreach (var b in Map.Buildings)
            if (b.Kind == BuildingKind.House) dogs[b.Id] = rng.NextDouble() < DogShare;
        return dogs;
    }

    /// Whether a person at (x, y) is within DogRadius of the door of a house with a dog.
    bool NearDogHouse(int x, int y)
    {
        foreach (var b in Map.Buildings)
            if (b.Kind == BuildingKind.House && HasDog(b.Id) && Dist(b.DoorX, b.DoorY, x, y) <= DogRadius) return true;
        return false;
    }

    /// A wolf that drops or does not take a target near a dog house. Counted once per episode, not once per tick.
    void DogTurnsAway(Animal a)
    {
        if (!_dogTurnedAway.TryGetValue(a.Id, out int last) || Tick - last > 1) DogDeterrals++;
        _dogTurnedAway[a.Id] = Tick;
    }
}
