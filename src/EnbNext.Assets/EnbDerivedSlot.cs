namespace EnbNext.Assets;

/// <summary>Data derived from the object that holds this slot, kept by that object instead of in a side table.
/// A slot never takes part in its holder's value equality, and a copy of the holder (a record's <c>with</c>)
/// does not reuse the original's value: the value records the holder it was made for.</summary>
public struct EnbDerivedSlot : IEquatable<EnbDerivedSlot>
{
    private sealed class Holder(object owner, object value)
    {
        public readonly object Owner = owner;
        public readonly object Value = value;
    }
    private Holder? _holder;

    /// <summary>The value made for <paramref name="owner"/>, made now if it has none. When two threads make it at
    /// once, both return the one that was kept.</summary>
    public T Get<TOwner, T>(TOwner owner, Func<TOwner, T> create) where TOwner : class where T : class
    {
        var holder = Volatile.Read(ref _holder);
        if (holder is not null && ReferenceEquals(holder.Owner, owner)) return (T)holder.Value;
        var made = new Holder(owner, create(owner));
        var prior = Interlocked.CompareExchange(ref _holder, made, holder);
        return ReferenceEquals(prior, holder) || prior is null || !ReferenceEquals(prior.Owner, owner) ? (T)made.Value : (T)prior.Value;
    }
    public readonly bool Equals(EnbDerivedSlot other) => true;
    public override readonly bool Equals(object? obj) => obj is EnbDerivedSlot;
    public override readonly int GetHashCode() => 0;
    public override readonly string ToString() => string.Empty;
}
