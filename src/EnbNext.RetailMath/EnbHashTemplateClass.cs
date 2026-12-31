using System.Runtime.CompilerServices;

namespace EnbNext.RetailMath;

/// <summary>One entry (12 bytes in retail): the next one of its chain or of the free list, the key, the value.</summary>
public struct EnbHashTemplateEntry<T> where T : unmanaged
{
    public int Next;
    public EnbStringClass Key;
    public T Value;
}

/// <summary>Retail's HashTemplateClass with StringClass keys (0x10 bytes): chains of entry numbers in one block of entries, both blocks on
/// the retail heap, -1 for "none". The place of an entry follows from the order of the adds and decides the order of a walk. The functions
/// exist once per value type (009A7B60 = 0090A8A0 = 0048FA10 = 00964530); a look-up is inline at most of its users.</summary>
public unsafe struct EnbHashTemplateClass<T> where T : unmanaged
{
    /// <summary>+0x00: per bucket the first entry; null until the first add.</summary>
    public int* Buckets;
    /// <summary>+0x04: the entries, their count in front of them.</summary>
    public EnbHashTemplateEntry<T>* Entries;
    /// <summary>+0x08: the first unused entry.</summary>
    public int FreeHead;
    /// <summary>+0x0C: buckets and entries, a power of two.</summary>
    public int Capacity;

    public EnbHashTemplateClass() => FreeHead = -1;

    private static EnbHashTemplateEntry<T>* NewEntries(int count)
    {
        // The count takes 8 bytes here, so that the entries' pointers lie on 8.
        byte* block = (byte*)EnbRetailHeap.AllocateMemory(checked(8 + (uint)count * (uint)sizeof(EnbHashTemplateEntry<T>)));
        *(int*)block = count;
        var entries = (EnbHashTemplateEntry<T>*)(block + 8);
        for (int i = 0; i < count; i++) entries[i].Key = new EnbStringClass();
        return entries;
    }

    private static void FreeEntries(EnbHashTemplateEntry<T>* entries)
    {
        if (entries == null) return;
        for (int i = *(int*)((byte*)entries - 8) - 1; i >= 0; i--) entries[i].Key.Free();
        EnbRetailHeap.FreeMemory((byte*)entries - 8);
    }

    private readonly int BucketOf(in EnbStringClass key) => (int)(key.Hash() & (uint)(Capacity - 1));

    /// <summary>009A7B60: takes the first unused entry. Without one the table doubles first, to 4 at least: the old entries go bucket by
    /// bucket, each chain from its head, into entries 0, 1, 2 .., each at the head of its new bucket.</summary>
    public int TakeEntry()
    {
        if (FreeHead == -1) Grow();
        int taken = FreeHead;
        FreeHead = Entries[taken].Next;
        return taken;
    }

    private void Grow()
    {
        int capacity = Capacity * 2;
        if ((uint)capacity < 4) capacity = 4;
        var entries = NewEntries(capacity);
        int* buckets = (int*)EnbRetailHeap.AllocateMemory(checked((uint)capacity * 4));
        for (int i = 0; i < capacity; i++)
        {
            entries[i].Next = -1;
            buckets[i] = -1;
        }
        int used = 0;
        if (Capacity != 0)
        {
            for (int b = 0; b < Capacity; b++)
            {
                for (int i = Buckets[b]; i != -1; i = Entries[i].Next)
                {
                    int bucket = (int)(Entries[i].Key.Hash() & (uint)(capacity - 1));
                    entries[used].Key.Assign(in Entries[i].Key);
                    entries[used].Value = Entries[i].Value;
                    entries[used].Next = buckets[bucket];
                    buckets[bucket] = used++;
                }
            }
            EnbRetailHeap.FreeMemory(Buckets);
            FreeEntries(Entries);
        }
        for (int i = used; i < capacity; i++) entries[i].Next = i + 1;
        entries[capacity - 1].Next = -1;
        Capacity = capacity;
        FreeHead = used;
        Buckets = buckets;
        Entries = entries;
    }

    /// <summary>The look-up, 0090A340 where it is a function: the entry of the key, compared byte by byte, or -1.</summary>
    public readonly int Find(in EnbStringClass key)
    {
        if (Buckets == null) return -1;
        for (int i = Buckets[BucketOf(in key)]; i != -1; i = Entries[i].Next)
            if (Entries[i].Key.Text.SequenceEqual(key.Text)) return i;
        return -1;
    }

    /// <summary>The add of 009A6F10 and 00909540: a new entry at the head of its bucket; a key that is there already is not looked for.</summary>
    public void Add(in EnbStringClass key, T value)
    {
        int entry = TakeEntry();
        int bucket = BucketOf(in key);
        Entries[entry].Key.Assign(in key);
        Entries[entry].Value = value;
        Entries[entry].Next = Buckets[bucket];
        Buckets[bucket] = entry;
    }

    /// <summary>0048F720: the first entry of the key goes to the head of the free list; its key and value stay in it. The entry, or -1.</summary>
    public int Remove(in EnbStringClass key)
    {
        if (Buckets == null) return -1;
        int bucket = BucketOf(in key), previous = -1;
        for (int i = Buckets[bucket]; i != -1; previous = i, i = Entries[i].Next)
        {
            if (!Entries[i].Key.Text.SequenceEqual(key.Text)) continue;
            if (previous == -1) Buckets[bucket] = Entries[i].Next;
            else Entries[previous].Next = Entries[i].Next;
            Entries[i].Next = FreeHead;
            FreeHead = i;
            return i;
        }
        return -1;
    }

    /// <summary>The start of 00909C00 and of 00964090: every chain goes, as it is, in front of the free list. The keys stay in their entries.</summary>
    public void Clear()
    {
        for (int b = 0; b < Capacity; b++)
        {
            int first = Buckets[b];
            if (first == -1) continue;
            int last = first;
            while (Entries[last].Next != -1) last = Entries[last].Next;
            Entries[last].Next = FreeHead;
            FreeHead = first;
            Buckets[b] = -1;
        }
    }

    /// <summary>The destructor: both blocks and every key.</summary>
    public void Destruct()
    {
        EnbRetailHeap.FreeMemory(Buckets);
        FreeEntries(Entries);
        Buckets = null;
        Entries = null;
        FreeHead = -1;
        Capacity = 0;
    }
}
