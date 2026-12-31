namespace EnbNext.RetailMath;

/// <summary>The MSVC 6 library's std::vector on the retail heap (0x10 bytes in retail), as the client's classes have it inline: the block
/// is allocated for exactly the entries it has room for, and doubles. An entry that holds blocks of its own needs its class's copy
/// constructor and destructor; without them the entries are moved as they are.</summary>
public unsafe struct EnbHeapVector<T> where T : unmanaged
{
    /// <summary>+0x00: the allocator, copied and never read.</summary>
    public byte Allocator;
    /// <summary>+0x04.</summary>
    public T* First;
    /// <summary>+0x08: behind the last entry.</summary>
    public T* Last;
    /// <summary>+0x0C: behind the room.</summary>
    public T* End;

    public void Construct()
    {
        First = null;
        Last = null;
        End = null;
    }

    public readonly int Count => (int)(Last - First);

    /// <summary>The entries there is room for (retail's capacity()).</summary>
    public readonly int Room => (int)(End - First);

    /// <summary>The entries.</summary>
    public readonly Span<T> Entries => new(First, Count);

    /// <summary>The entry at i, tested against the count (retail reads on).</summary>
    public readonly ref T this[int i] => ref Entries[i];

    /// <summary>insert(end, 1, value) for entries without blocks of their own (0047DE10, 0047E150, 0047D930).</summary>
    public void Append(T value) => Append(&value);

    /// <summary>insert(end, 1, value) (00875D90 for the entries of packet 0xB4): in the room there is, else in a new block for twice the
    /// entries: all are copied over, the old ones destructed, the old block freed.</summary>
    public void Append(T* value, delegate*<T*, T*, void> copy = null, delegate*<T*, void> destruct = null)
    {
        if (End != Last)
        {
            Put(Last, value, copy);
            Last++;
            return;
        }
        int count = Count, room = checked(count + Math.Max(count, 1));
        T* block = (T*)EnbRetailHeap.AllocateMemory(checked((uint)room * (uint)sizeof(T)));
        for (int i = 0; i < count; i++) Put(block + i, First + i, copy);
        Put(block + count, value, copy);
        Destruct(destruct);
        First = block;
        Last = block + count + 1;
        End = block + room;
    }

    /// <summary>insert(place, 1, value) for entries without blocks of their own (00617B70 for the servers of the front end): the ones behind the place go one on; the room grows as in
    /// <see cref="Append(T)"/>.</summary>
    public void Insert(int place, T* value)
    {
        T kept = *value;
        Append(&kept);
        for (T* at = Last - 1; at > First + place; at--) *at = at[-1];
        First[place] = kept;
    }

    /// <summary>insert(end, times, value) for entries without blocks of their own (00839E80 with no entries behind the place): in the room there is, else in a new block for
    /// the entries and as many again, or for the new ones when they are more.</summary>
    public void AppendCopies(T value, int times)
    {
        if (times <= 0) return;
        if (End - Last < times)
        {
            int count = Count, room = checked(count + Math.Max(count, times));
            T* block = (T*)EnbRetailHeap.AllocateMemory(checked((uint)room * (uint)sizeof(T)));
            for (int i = 0; i < count; i++) block[i] = First[i];
            EnbRetailHeap.FreeMemory(First);
            First = block;
            Last = block + count;
            End = block + room;
        }
        for (int i = 0; i < times; i++) *Last++ = value;
    }

    /// <summary>reserve (in the constructors of the packets 0x10 and 0x11, for entries without blocks of their own): room for exactly the
    /// count when there is less. The count is compared as unsigned, so a negative one makes a block, of no bytes, whose room ends before it
    /// begins; nothing is put in after that.</summary>
    public void Reserve(int count)
    {
        if ((uint)(End - First) >= (uint)count) return;
        int kept = Count;
        T* block = (T*)EnbRetailHeap.AllocateMemory((uint)(Math.Max(count, 0) * sizeof(T)));
        for (int i = 0; i < kept; i++) block[i] = First[i];
        EnbRetailHeap.FreeMemory(First);
        First = block;
        Last = block + kept;
        End = block + count;
    }

    /// <summary>erase(place) (in 006B0C80 and 006B35F0 for texts): the ones behind it go one down, the room stays. Retail copies each over the one before it and destructs the last; here they are moved as they are.</summary>
    public void Erase(int place, delegate*<T*, void> destruct = null)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)place, (uint)Count, nameof(place));
        if (destruct != null) destruct(First + place);
        Last--;
        for (T* at = First + place; at < Last; at++) *at = at[1];
    }

    /// <summary>erase(begin, end): the entries are destructed, the room stays.</summary>
    public void Clear(delegate*<T*, void> destruct = null)
    {
        if (destruct != null)
        {
            for (T* entry = First; entry != Last; entry++) destruct(entry);
        }
        Last = First;
    }

    /// <summary>The copy constructor (in 005293B0, for entries without blocks of their own): a block for exactly the entries, also for none.</summary>
    public void ConstructCopy(EnbHeapVector<T>* right)
    {
        int count = right->Count;
        First = (T*)EnbRetailHeap.AllocateMemory((uint)(count * sizeof(T)));
        for (int i = 0; i < count; i++) First[i] = right->First[i];
        Last = First + count;
        End = Last;
    }

    /// <summary>operator = (0073F770, for entries without blocks of their own): in the room there is, else in a new block for exactly the entries,
    /// the old one freed first. A vector given to itself stays as it is.</summary>
    public void Assign(EnbHeapVector<T>* right)
    {
        if (First == right->First && Last == right->Last) return;
        int count = right->Count;
        if (Room < count)
        {
            EnbRetailHeap.FreeMemory(First);
            Construct();        // nothing while the new block is made: without memory the old one is not freed again
            First = (T*)EnbRetailHeap.AllocateMemory((uint)(count * sizeof(T)));
            End = First + count;
        }
        for (int i = 0; i < count; i++) First[i] = right->First[i];
        Last = First + count;
    }

    /// <summary>The destructor for entries without blocks of their own.</summary>
    public void Destruct() => Destruct(null);

    /// <summary>The destructor: the entries, then the block.</summary>
    public void Destruct(delegate*<T*, void> destruct)
    {
        if (destruct != null)
        {
            for (T* entry = First; entry != Last; entry++) destruct(entry);
        }
        EnbRetailHeap.FreeMemory(First);
        Construct();
    }

    private static void Put(T* to, T* from, delegate*<T*, T*, void> copy)
    {
        if (copy != null) copy(to, from);
        else *to = *from;
    }
}
