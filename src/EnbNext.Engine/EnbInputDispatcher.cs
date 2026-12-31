namespace EnbNext.Engine;

/// <summary>What an input event does (the counted object of 0xC bytes a window has at +0x70, vtable 00AEEF70): its one own slot. The windows
/// (<see cref="EnbInterfaceWindow"/>) are it themselves here, for the object holds nothing but the window.</summary>
public interface IEnbInputAction
{
    /// <summary>vt+8(id) (00540C90 calls the window's vt+0x68): true when the event is used up.</summary>
    bool Do(int id);
}

/// <summary>From an input event to what takes it (0x18 bytes, inpdsp.cpp; made by a view, 006B4480, at its +4): a hash table from the event's key and flags (+0
/// and +2, one number) to a stack of takers. The last one that came has the event; when it goes the one before has it again. The key of a gadget is its number
/// (<see cref="EnbGadget.GetNumber"/>), which the gadget's step writes into the event. <para>+0..+3 hold nothing, +4 the buckets, +0x14 the number of keys. The
/// entries (0xC bytes) and the takers (0x10 bytes) are managed, as the windows are: made when a window opens or a gadget is put into an open one. A search
/// allocates nothing. The reports of retail for a key without a taker (lines 0x20, 0x32, 0x33, 0x47 and 0x68 of 00B6E5A8) have no place here: an entry cannot be
/// without one.</para> Type: +0x18.</summary>
public sealed class EnbInputDispatcher
{
    /// <summary>One taker: +0 whose it is, +4 the id, +8 what is done (counted in retail), +0xC the one before it.</summary>
    private sealed class Taker(object? owner, int id, IEnbInputAction action, Taker? below)
    {
        public readonly object? Owner = owner;
        public readonly int Id = id;
        public readonly IEnbInputAction Action = action;
        public Taker? Below = below;
    }

    /// <summary>+0 the next in the bucket, +4 the key, +8 the last taker.</summary>
    private sealed class Entry(uint key, Entry? next, Taker top)
    {
        public Entry? Next = next;
        public readonly uint Key = key;
        public Taker Top = top;
    }

    private Entry?[] _buckets;

    /// <summary>+0x14: the keys that have a taker.</summary>
    public int Count { get; private set; }

    /// <summary>The buckets now.</summary>
    public int Buckets => _buckets.Length;

    /// <summary>00429630: 193 buckets, the first of the STL's counts (00AE701C) that is not below 100.</summary>
    public EnbInputDispatcher() => _buckets = new Entry?[EnbSignalMap.BucketCount(100)];

    /// <summary>00429800, the destructor: every taker and every entry freed.</summary>
    public void Destroy()
    {
        _buckets = [];
        Count = 0;
    }

    private static uint KeyOf(in EnbInputEvent e) => (uint)e.Flags << 16 | e.Key;

    private Entry? Find(uint key)
    {
        if (_buckets.Length == 0) return null;
        var entry = _buckets[key % (uint)_buckets.Length];
        while (entry is not null && entry.Key != key) entry = entry.Next;
        return entry;
    }

    /// <summary>00429A20(event) (RET 4): what the last taker of the event does with it; nobody: false.</summary>
    public bool Dispatch(ref readonly EnbInputEvent e) => Find(KeyOf(in e)) is { } entry && entry.Top.Action.Do(entry.Top.Id);

    /// <summary>00429AF0(event, action, id) (RET 0x10): the owner takes the event from now on; false when it is one of its takers
    /// already. A new key makes the table larger first (0042B080) when there would be more keys than buckets.</summary>
    public bool Add(ref readonly EnbInputEvent e, IEnbInputAction action, int id, object? owner)
    {
        uint key = KeyOf(in e);
        if (Find(key) is { } entry)
        {
            for (var taker = entry.Top; taker is not null; taker = taker.Below)
                if (ReferenceEquals(taker.Owner, owner)) return false;
            entry.Top = new Taker(owner, id, action, entry.Top);
            return true;
        }
        Grow((uint)Count + 1);
        ref var bucket = ref _buckets[key % (uint)_buckets.Length];
        bucket = new Entry(key, bucket, new Taker(owner, id, action, null));
        Count++;
        return true;
    }

    private void Grow(uint keys)
    {
        if (keys <= (uint)_buckets.Length) return;
        var buckets = new Entry?[EnbSignalMap.BucketCount(keys)];
        foreach (var first in _buckets)
        {
            for (var entry = first; entry is not null;)
            {
                var next = entry.Next;
                ref var bucket = ref buckets[entry.Key % (uint)buckets.Length];
                entry.Next = bucket;
                bucket = entry;
                entry = next;
            }
        }
        _buckets = buckets;
    }

    /// <summary>00429D90(event) -&gt; 00429F60 (RET 8): the owner takes the event no more; false when it did not. The key goes with its last
    /// taker.</summary>
    public bool Remove(ref readonly EnbInputEvent e, object? owner)
    {
        uint key = KeyOf(in e);
        if (Find(key) is not { } entry) return false;
        var taker = entry.Top;
        if (!ReferenceEquals(taker.Owner, owner))
        {
            while (taker.Below is { } below)
            {
                if (ReferenceEquals(below.Owner, owner))
                {
                    taker.Below = below.Below;
                    return true;
                }
                taker = below;
            }
            return false;
        }
        if (taker.Below is { } before)
        {
            entry.Top = before;
            return true;
        }
        ref var at = ref _buckets[key % (uint)_buckets.Length];
        while (at != entry) at = ref at!.Next;
        at = entry.Next;
        Count--;
        return true;
    }
}
