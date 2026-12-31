using EnbNext.RetailMath;

namespace EnbNext.Engine;

/// <summary>A member callback (the functor classes over vtables like 00AEEAA8: MemberCallback of sender class, target
/// class, method and event). Its method on the target: vt+0x14 0053D1C0(sender, event) calls method(target)(event,
/// sender). Retail's sender is the key itself, an address; here the key and the object it belongs to (none where the emit has only the
/// key: the group event, or 0).</summary>
public delegate void EnbSignalHandler<TEvent>(object target, ref TEvent e, nuint key, object? sender) where TEvent : struct;

/// <summary>One connected callback: retail's list node (0xC bytes: +0 next, +4 previous, +8 the functor) and its functor
/// (0xC bytes: +0 the vtable, +4 the target, +8 the method), both made by the connect and freed by the disconnect. One
/// object here: the target is a managed window. Type: +0x18.</summary>
public abstract class EnbSignalSlot
{
    /// <summary>+0</summary>
    internal EnbSignalSlot Next;
    /// <summary>+4</summary>
    internal EnbSignalSlot Previous;
    /// <summary>The functor's +4; none in a list's sentinel.</summary>
    internal object? Target;

    /// <summary>CreateListSentinelNode 004F8BD0(0, 0): a node linked to itself.</summary>
    private protected EnbSignalSlot() => Next = Previous = this;
}

/// <summary>The end of a slot list: the list's sentinel node, its functor unset.</summary>
internal sealed class EnbSignalListEnd : EnbSignalSlot;

/// <summary>The callbacks of one event class: vt+8 (0053D130) gives the event's type descriptor, which is this type
/// here.</summary>
public sealed class EnbSignalSlot<TEvent> : EnbSignalSlot where TEvent : struct
{
    /// <summary>The functor's +8.</summary>
    internal readonly EnbSignalHandler<TEvent> Handler;

    /// <summary>0053D030's functor: the target and the method.</summary>
    internal EnbSignalSlot(object target, EnbSignalHandler<TEvent> handler)
    {
        Target = target;
        Handler = handler;
    }

    /// <summary>vt+0x10 = 0053D150(other): the same callback class, target and method.</summary>
    internal bool Is(object target, EnbSignalHandler<TEvent> handler) => ReferenceEquals(Target, target) && Handler == handler;
}

/// <summary>The signal map (0x28 bytes; constructor 004F9350): from the object that sends (its key; 0 is any) to the callbacks connected to it. +4 / +8 / +0xC the emits that run
/// now, +0x10 the hash table (the STL's: +0x18 / +0x1C / +0x20 the buckets, +0x24 the entries). <para>Retail's key is the address of the object that sends. Not only gadgets send
/// on 00BE5EE8: the sliders (0066FC70) and 006748F0 do as well, and they are no gadgets, and 0065F780 sends the group event (GadgetGroupToFrontEvent 00B794F0) with the gadget's
/// group (+8) as the key, which is the window's address: InterfaceScreenBaseCtor 00540A90 and 00540D30 connect that event with themselves as the key. A managed object has no
/// address that stays, so one that sends takes a block of its retail size from the retail heap (<see cref="NewKey"/>) and gives it back where retail frees the object: the next
/// one of that size gets the same key, as in retail, and finds what a table still has under it. The order inside a bucket differs from retail's; nothing but the destructor walks
/// buckets.</para> <para>An emit allocates nothing; a connect makes the slot (and the entry of a new key). The profiler scopes (DAT_00C40488: "SignalMap::connect" 00B75EFC,
/// "SignalMap::disconnect" 00B75F14, "SignalMap::emit" 00B75F30) are not ported. Type: +0x28.</para></summary>
public sealed class EnbSignalMap
{
    /// <summary>One key's callbacks (0x14 bytes: +0 the next in the bucket, +4 the key, +8 the list: +0xC its sentinel,
    /// +0x10 its size).</summary>
    private sealed class Entry
    {
        public Entry? Next;
        public nuint Key;
        public readonly EnbSignalListEnd End = new();
        public int Count;
    }

    /// <summary>A running emit: retail keeps the address of the emit's own next-node variable here, or 0 once its list
    /// went away.</summary>
    private struct RunningEmit
    {
        public EnbSignalSlot? Next;
        public bool Alive;
    }

    /// <summary>00AECB14..00AECB84: the STL's bucket counts.</summary>
    private static ReadOnlySpan<uint> Primes =>
    [
        53, 97, 193, 389, 769, 1543, 3079, 6151, 12289, 24593, 49157, 98317, 196613, 393241, 786433, 1572869, 3145739,
        6291469, 12582917, 25165843, 50331653, 100663319, 201326611, 402653189, 805306457, 1610612741, 3221225473,
        4294967291,
    ];

    /// <summary>+4: the running emits; +8 its end is <see cref="_runningCount"/>, +0xC the length.</summary>
    private RunningEmit[] _running = [];
    private int _runningCount;
    /// <summary>+0x18..+0x20: the buckets.</summary>
    private Entry?[] _buckets;
    /// <summary>+0x24: the keys that have callbacks.</summary>
    public uint Count { get; private set; }

    /// <summary>The key of an object that sends signals, its address in retail: a block of <paramref name="size"/> bytes (retail's size of the
    /// object) on the retail heap, never 0. Nothing is read or written in it.</summary>
    public static unsafe nuint NewKey(uint size) => (nuint)EnbRetailHeap.AllocateMemory(size);

    /// <summary>Where retail frees the object.</summary>
    public static unsafe void FreeKey(nuint key) => EnbRetailHeap.FreeMemory((void*)key);

    /// <summary>GetGlobalSignalMap 0065ECE0 (thunk 0040A993): 00BE5EE8, the interface's map (made on the first call
    /// behind 00BE5EA8, destroyed at the process's exit by 0065ED30).</summary>
    public static readonly EnbSignalMap Interface = new();

    /// <summary>004F7EF0 (thunk 00401802): 00BE57C0, the map of the game's own objects; a game object's key is its
    /// <see cref="EnbClientGameObject.Address"/>.</summary>
    public static readonly EnbSignalMap Game = new();

    /// <summary>00540A20: 00BE5AF0, the map on which windows tell their owners what was done in them; the key is the window's.</summary>
    public static readonly EnbSignalMap Windows = new();

    /// <summary>004F9350: no running emit, 193 buckets (the first count not below 100).</summary>
    public EnbSignalMap() => _buckets = new Entry?[BucketCount(100)];

    /// <summary>The buckets now.</summary>
    public int Buckets => _buckets.Length;

    /// <summary>The callbacks of a key.</summary>
    public int SlotCount(nuint key) => Find(key)?.Count ?? 0;

    internal static uint BucketCount(uint least)
    {
        foreach (uint prime in Primes)
            if (prime >= least) return prime;
        return Primes[^1];
    }

    /// <summary>004F89F0(key): its entry.</summary>
    private Entry? Find(nuint key)
    {
        var entry = _buckets[key % (uint)_buckets.Length];
        while (entry is not null && entry.Key != key) entry = entry.Next;
        return entry;
    }

    /// <summary>SignalMapFindOrAddEntry 004F8F00(key): first the table made large enough for one more
    /// (SignalMapEnsureCapacity 004F9030); then the entry, or a new one at the front of its bucket.</summary>
    private Entry FindOrAdd(nuint key)
    {
        EnsureCapacity(Count + 1);
        nuint bucket = key % (uint)_buckets.Length;
        for (var entry = _buckets[bucket]; entry is not null; entry = entry.Next)
            if (entry.Key == key) return entry;
        var added = new Entry { Key = key, Next = _buckets[bucket] };
        _buckets[bucket] = added;
        Count++;
        return added;
    }

    /// <summary>004F9030(count): more entries than buckets: the next prime not below the count; every bucket's entries,
    /// from its front, go to the front of their new bucket.</summary>
    private void EnsureCapacity(uint count)
    {
        uint old = (uint)_buckets.Length;
        if (old >= count) return;
        uint size = BucketCount(count);
        if (old >= size) return;
        var buckets = new Entry?[size];
        for (uint i = 0; i < old; i++)
        {
            while (_buckets[i] is { } entry)
            {
                _buckets[i] = entry.Next;
                nuint to = entry.Key % size;
                entry.Next = buckets[to];
                buckets[to] = entry;
            }
        }
        _buckets = buckets;
    }

    /// <summary>SignalMapConnect 004F9740(key, functor) (thunk 004063BB): the callback at the end of the key's list. The
    /// same callback twice stands there twice.</summary>
    public void Connect<TEvent>(nuint key, object target, EnbSignalHandler<TEvent> handler) where TEvent : struct
    {
        var slot = new EnbSignalSlot<TEvent>(target, handler);
        var entry = FindOrAdd(key);
        slot.Next = entry.End;
        slot.Previous = entry.End.Previous;
        entry.End.Previous = slot;
        slot.Previous.Next = slot;
        entry.Count++;
    }

    /// <summary>004F98D0(key, functor) (thunk 00405F2E): no entry -&gt; false. The first equal callback of the list goes
    /// (<see cref="Remove"/>). An empty list: every running emit that stands at its end is stopped (its slot in +4 set to
    /// 0), and the entry goes out of its bucket. True when a callback went.</summary>
    public bool Disconnect<TEvent>(nuint key, object target, EnbSignalHandler<TEvent> handler) where TEvent : struct
    {
        var entry = Find(key);
        if (entry is null) return false;
        bool removed = Remove(entry, target, handler);
        if (entry.Count == 0)
        {
            for (int i = 0; i < _runningCount; i++)
                if (_running[i].Alive && _running[i].Next == entry.End) _running[i] = default;
            Erase(key);
        }
        return removed;
    }

    /// <summary>004F7B80(list, functor): from the front, the first callback with vt+0x10 true: every running emit that
    /// has it as its next goes on to the one after it; then the functor destroyed, the node unlinked and freed.</summary>
    private bool Remove<TEvent>(Entry entry, object target, EnbSignalHandler<TEvent> handler) where TEvent : struct
    {
        for (var slot = entry.End.Next; slot != entry.End; slot = slot.Next)
        {
            if (slot is not EnbSignalSlot<TEvent> same || !same.Is(target, handler)) continue;
            for (int i = 0; i < _runningCount; i++)
                if (_running[i].Alive && _running[i].Next == slot) _running[i].Next = slot.Next;
            slot.Previous.Next = slot.Next;
            slot.Next.Previous = slot.Previous;
            entry.Count--;
            return true;
        }
        return false;
    }

    /// <summary>004F98D0's tail: the bucket's entries of the key after the first, then the first.</summary>
    private void Erase(nuint key)
    {
        nuint bucket = key % (uint)_buckets.Length;
        var first = _buckets[bucket];
        if (first is null) return;
        var before = first;
        while (before.Next is { } entry)
        {
            if (entry.Key == key)
            {
                before.Next = entry.Next;
                Count--;
            }
            else before = entry;
        }
        if (first.Key == key)
        {
            _buckets[bucket] = first.Next;
            Count--;
        }
    }

    /// <summary>SignalMapEmitForObject 004F9AD0(key, event, sender class, event class) -&gt; 004F7A60: every callback of the
    /// key that takes this event class, in the order they were connected. Before a callback runs the emit's next is moved
    /// on and put on the running emits, so a callback may disconnect itself, the next or all of them, and may emit
    /// again; one connected meanwhile is reached unless the running one was the last. After it the last running emit comes off; one that was
    /// stopped ends this emit. A callback gets the key, as in retail, and <paramref name="sender"/>, the object of
    /// the key when the emit has it.</summary>
    public void Emit<TEvent>(nuint key, object? sender, ref TEvent e) where TEvent : struct
    {
        if (Find(key) is not { } entry) return;
        var next = entry.End.Next;
        while (next != entry.End)
        {
            if (next is not EnbSignalSlot<TEvent> slot)
            {
                next = next.Next;
                continue;
            }
            if (_runningCount == _running.Length) Array.Resize(ref _running, Math.Max(1, _runningCount * 2));
            _running[_runningCount++] = new RunningEmit { Next = slot.Next, Alive = true };
            slot.Handler(slot.Target!, ref e, key, sender);
            if (_runningCount == 0) return;
            var running = _running[--_runningCount];
            _running[_runningCount] = default;
            if (!running.Alive) return;
            next = running.Next!;
        }
    }

    /// <summary>The destructor 004F9530: each key's list cleared (004F79A0: every running emit whose next is one of its
    /// nodes stopped, the functors destroyed, the nodes freed), the entries, the buckets and the running emits
    /// freed.</summary>
    public void Destroy()
    {
        for (int b = 0; b < _buckets.Length; b++)
        {
            for (var entry = _buckets[b]; entry is not null; entry = entry.Next)
            {
                for (var slot = entry.End.Next; slot != entry.End; slot = slot.Next)
                    for (int i = 0; i < _runningCount; i++)
                        if (_running[i].Alive && _running[i].Next == slot) _running[i] = default;
                entry.End.Next = entry.End.Previous = entry.End;
                entry.Count = 0;
            }
            _buckets[b] = null;
        }
        Count = 0;
        _runningCount = 0;
        _running = [];
    }
}
