namespace Town.Sim;

/// <summary>Stage 8.1: helpers for Promise traces (a debt or promise: Subject = the other NPC or −1 = the bank).</summary>
public sealed partial class Memory
{
    /// Lays down an unpinned Promise trace; Value = amount, Count = tick it is due.
    public void StorePromise(int subject, float amount, int due, int now) =>
        Store(new Memo { Kind = MemoKind.Promise, Subject = subject, Value = amount, ObservedAt = now, Count = due, Source = -1 }, now);

    /// Drops every Promise trace to this subject (the debt was paid).
    public void ClearPromises(int subject)
    {
        for (int i = Count - 1; i >= 0; i--)
            if (Items[i].Kind == MemoKind.Promise && Items[i].Subject == subject) Remove(i);
    }
}
