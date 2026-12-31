using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>A node of a value map (AllocateMemory(0xC) in 007A1700): +0 next, +4 the key, +8 the value.</summary>
public unsafe struct EnbUInt32PointerMapNode
{
    /// <summary>+0</summary>
    public EnbUInt32PointerMapNode* Next;
    /// <summary>+4: the client object (<see cref="EnbClientGameObject.Address"/>).</summary>
    public uint Key;
    /// <summary>+8</summary>
    public void* Value;
}

/// <summary>The SGI hash_map from an object pointer to its data (0x18 bytes on the heap, ObjectMetadataUInt32MapConstructor
/// 007A27A0): +0..+2 the empty functors, +4 the allocator byte, +8 / +0xC / +0x10 the bucket vector, +0x14 the count. A
/// bucket is a chain, newest first; the bucket is key % bucket count. The bucket counts are the prime list 00B056D8..00B05748, the
/// same 28 values as 00AE7270 (compared in client.exe).</summary>
public unsafe struct EnbUInt32PointerMap
{
    /// <summary>+8 / +0xC / +0x10</summary>
    public EnbUInt32PointerMapNode** Begin, End, EndOfStorage;
    /// <summary>+0x14</summary>
    public int Count;

    /// <summary>007A27A0: the vector empty, then a reserve of the first prime not below 100 (AllocateMemory(n * 4),
    /// FreeMemory of the null start) and n null buckets inserted (007A3610); the count 0.</summary>
    public static EnbUInt32PointerMap* Construct(EnbUInt32PointerMap* self)
    {
        self->Begin = self->End = self->EndOfStorage = null;
        self->Count = 0;
        uint n = EnbStlHashPrimes.Installed.NextPrime(100);
        var buckets = AllocateBuckets(n);
        EnbRetailHeap.FreeMemory(self->Begin);
        self->Begin = buckets;
        self->End = self->EndOfStorage = buckets + n;
        self->Count = 0;
        return self;
    }

    private static EnbUInt32PointerMapNode** AllocateBuckets(uint n)
    {
        var buckets = (EnbUInt32PointerMapNode**)EnbRetailHeap.AllocateMemory(n * (uint)sizeof(void*));
        for (uint i = 0; i < n; i++) buckets[i] = null;
        return buckets;
    }

    /// <summary>(+0xC - +8) &gt;&gt; 2, 0 without storage.</summary>
    public readonly uint BucketCount => Begin == null ? 0 : (uint)(End - Begin);

    /// <summary>UInt32MapFind 007A0BF0: the node of the key, or null.</summary>
    public readonly EnbUInt32PointerMapNode* Find(uint key)
    {
        var node = Begin[key % BucketCount];
        while (node != null && node->Key != key) node = node->Next;
        return node;
    }

    /// <summary>0083A290 (the client's galaxy, one more map of this form): the first node of the first bucket that has one.</summary>
    public readonly EnbUInt32PointerMapNode* First => From(0);

    /// <summary>00839220, 008394B0, 00839740: the node behind this one, in its bucket or in one of the next.</summary>
    public readonly EnbUInt32PointerMapNode* After(EnbUInt32PointerMapNode* node) => node->Next != null ? node->Next : From(node->Key % BucketCount + 1);

    private readonly EnbUInt32PointerMapNode* From(uint bucket)
    {
        for (uint n = BucketCount; bucket < n; bucket++)
            if (Begin[bucket] != null) return Begin[bucket];
        return null;
    }

    /// <summary>007A40C0: with fewer buckets than <paramref name="needed"/>, the first prime not below it; when that is
    /// more than there are, a new vector of null buckets, every chain moved node by node from its head onto the head of
    /// its new bucket, and the old vector freed.</summary>
    private void Resize(uint needed)
    {
        uint old = BucketCount;
        if (old >= needed) return;
        uint n = EnbStlHashPrimes.Installed.NextPrime(needed);
        if (old >= n) return;
        var buckets = AllocateBuckets(n);
        for (uint b = 0; b < old; b++)
        {
            for (var node = Begin[b]; node != null; node = Begin[b])
            {
                uint index = node->Key % n;
                Begin[b] = node->Next;
                node->Next = buckets[index];
                buckets[index] = node;
            }
        }
        var before = Begin;
        Begin = buckets;
        End = EndOfStorage = buckets + n;
        EnbRetailHeap.FreeMemory(before);
    }

    /// <summary>UInt32PointerMapInsert 007A1700: grows for count + 1 first; the node that holds the key keeps its value,
    /// else a new node (key, <paramref name="value"/>) goes to the head of its bucket. Returns the node.</summary>
    public EnbUInt32PointerMapNode* Insert(uint key, void* value)
    {
        Resize((uint)(Count + 1));
        uint index = key % BucketCount;
        var first = Begin[index];
        for (var node = first; node != null; node = node->Next)
            if (node->Key == key) return node;
        var created = EnbRetailHeap.AllocateMemory<EnbUInt32PointerMapNode>();
        created->Next = null;
        created->Key = key;
        created->Value = value;
        created->Next = first;
        Begin[index] = created;
        Count++;
        return created;
    }

    /// <summary>007A17C0 (erase by key): the nodes behind the bucket's first are unlinked and freed where the key is the
    /// same, then the first one itself. Returns how many.</summary>
    public int Erase(uint key)
    {
        uint index = key % BucketCount;
        var first = Begin[index];
        int erased = 0;
        if (first == null) return 0;
        var previous = first;
        var node = first->Next;
        while (node != null)
        {
            if (node->Key == key)
            {
                previous->Next = node->Next;
                EnbRetailHeap.FreeMemory(node);
                node = previous->Next;
                erased++;
                Count--;
            }
            else
            {
                previous = node;
                node = node->Next;
            }
        }
        if (first->Key == key)
        {
            Begin[index] = first->Next;
            EnbRetailHeap.FreeMemory(first);
            erased++;
            Count--;
        }
        return erased;
    }

    /// <summary>Clear 0071AEF0 has inline (a map of the same form): every node freed, the count 0; the buckets stay.</summary>
    public void Clear()
    {
        uint n = BucketCount;
        for (uint b = 0; b < n; b++)
        {
            var node = Begin[b];
            while (node != null)
            {
                var next = node->Next;
                EnbRetailHeap.FreeMemory(node);
                node = next;
            }
            Begin[b] = null;
        }
        Count = 0;
    }

    /// <summary>The destructor 007A0370 has inline: every node freed, the count 0, the buckets freed, the vector empty.</summary>
    public void Destruct()
    {
        Clear();
        EnbRetailHeap.FreeMemory(Begin);
        Begin = End = EndOfStorage = null;
    }
}

/// <summary>A node of the registry (AllocateMemory(0x18) in 007A4550): +0 next, +4 the type name, +0x14 the value map.
/// Retail's name is a shared string with its own copy of the bytes; the port points at the bytes of the name itself, which
/// live as long as the program, as retail's cached name does.</summary>
public unsafe struct EnbSharedDataRegistryNode
{
    /// <summary>+0</summary>
    public EnbSharedDataRegistryNode* Next;
    /// <summary>+4 (its text +8 and length +0xC)</summary>
    public byte* Name;
    public int NameLength;
    /// <summary>+0x14</summary>
    public EnbUInt32PointerMap* Values;

    public readonly ReadOnlySpan<byte> NameBytes => new(Name, NameLength);
}

/// <summary>The data the client binds to its objects (shared/data_binder.h): the registry 00BE86E0 maps the name of a data type to a map from the object's address to the data of that type. The object holds
/// nothing; its destructor asks the registry to delete what is bound to it (0079D390). Five types use it, one template instantiation each. The navigation data and the emotes (<see cref="EnbEmoteData"/>) are
/// plain. The radar and star map data are managed objects and have maps of their own (<see cref="EnbObjectDataMap{T}"/>); the gutter type comes with its file.</summary>
public unsafe struct EnbSharedDataRegistry
{
    private const uint ValueMapText = 0x00B9E750, EndText = 0x00B9E734, File = 0x00B9E75C;

    /// <summary>00BE86E0.</summary>
    private static EnbSharedDataRegistry s_registry;
    /// <summary>00BE86D8, bit 0: the registry is constructed.</summary>
    private static uint s_registryGuard;

    /// <summary>+8 / +0xC / +0x10</summary>
    private EnbSharedDataRegistryNode** _begin, _end;
    /// <summary>+0x14</summary>
    private int _count;

    /// <summary>The type names in the registry (+0x14).</summary>
    public readonly int Count => _count;

    /// <summary>0079D250: the registry, constructed on its first use (0079DE00; ObjectMetadataBinderRegistryConstructor
    /// 0079E6E0 with 100 in 0079F070): the first prime not below 100 as null buckets.</summary>
    public static ref EnbSharedDataRegistry Instance
    {
        get
        {
            if ((s_registryGuard & 1) == 0)
            {
                uint n = EnbStlHashPrimes.Installed.NextPrime(100); // read before anything is marked: without client.exe the next one who asks is told so too
                s_registryGuard |= 1;
                s_registry._begin = s_registry._end = null;
                s_registry._count = 0;
                s_registry._begin = AllocateBuckets(n);
                s_registry._end = s_registry._begin + n;
            }
            return ref s_registry;
        }
    }

    private static EnbSharedDataRegistryNode** AllocateBuckets(uint n)
    {
        var buckets = (EnbSharedDataRegistryNode**)EnbRetailHeap.AllocateMemory(n * (uint)sizeof(void*));
        for (uint i = 0; i < n; i++) buckets[i] = null;
        return buckets;
    }

    private readonly uint BucketCount => _begin == null ? 0 : (uint)(_end - _begin);

    /// <summary>007A2CB0 / 007A4740: HashSharedStringTimesFive of the name % the bucket count.</summary>
    private static uint Bucket(ReadOnlySpan<byte> name, uint count) => EnbLegoHashMap<object>.Hash(name) % count;

    /// <summary>StringMapFind 007A1E60: the node whose name has the same bytes and length, or null.</summary>
    private readonly EnbSharedDataRegistryNode* Find(ReadOnlySpan<byte> name)
    {
        var node = _begin[Bucket(name, BucketCount)];
        while (node != null && !node->NameBytes.SequenceEqual(name)) node = node->Next;
        return node;
    }

    /// <summary>007A1890 (one per type): the value map of the type, null when there is none.</summary>
    public readonly EnbUInt32PointerMap* FindValues(ReadOnlySpan<byte> name)
    {
        var node = Find(name);
        return node == null ? null : node->Values;
    }

    /// <summary>StringMapGetOrAddValueSlot 007A1F30: grows for count + 1 first (004334D0), then the node of the name, else a new
    /// one with a null value at the head of its bucket.</summary>
    private EnbSharedDataRegistryNode* GetOrAdd(ReadOnlySpan<byte> name)
    {
        uint old = BucketCount, needed = (uint)(_count + 1);
        if (old < needed)
        {
            uint n = EnbStlHashPrimes.Installed.NextPrime(needed);
            if (old < n)
            {
                var buckets = AllocateBuckets(n);
                for (uint b = 0; b < old; b++)
                {
                    for (var moved = _begin[b]; moved != null; moved = _begin[b])
                    {
                        uint to = Bucket(moved->NameBytes, n);
                        _begin[b] = moved->Next;
                        moved->Next = buckets[to];
                        buckets[to] = moved;
                    }
                }
                var before = _begin;
                _begin = buckets;
                _end = buckets + n;
                EnbRetailHeap.FreeMemory(before);
            }
        }
        uint index = Bucket(name, BucketCount);
        var first = _begin[index];
        for (var node = first; node != null; node = node->Next)
            if (node->NameBytes.SequenceEqual(name)) return node;
        var created = EnbRetailHeap.AllocateMemory<EnbSharedDataRegistryNode>();
        // The names are constant data of the program (u8 literals), so their address stays.
        created->Name = (byte*)System.Runtime.CompilerServices.Unsafe.AsPointer(ref System.Runtime.InteropServices.MemoryMarshal.GetReference(name));
        created->NameLength = name.Length;
        created->Values = null;
        created->Next = first;
        _begin[index] = created;
        _count++;
        return created;
    }

    /// <summary>007A1C80 (erase by name): the nodes behind the bucket's first, then the first.</summary>
    private void Erase(ReadOnlySpan<byte> name)
    {
        uint index = Bucket(name, BucketCount);
        var first = _begin[index];
        if (first == null) return;
        var previous = first;
        var node = first->Next;
        while (node != null)
        {
            if (node->NameBytes.SequenceEqual(name))
            {
                previous->Next = node->Next;
                EnbRetailHeap.FreeMemory(node);
                node = previous->Next;
                _count--;
            }
            else
            {
                previous = node;
                node = node->Next;
            }
        }
        if (!first->NameBytes.SequenceEqual(name)) return;
        _begin[index] = first->Next;
        EnbRetailHeap.FreeMemory(first);
        _count--;
    }

    /// <summary>The look-up half of 0079F070: false when the type has no value map or the object has no data; else the data,
    /// read after a second search that reports (lines 99 and 0x65) and goes on.</summary>
    public static bool TryGet(ReadOnlySpan<byte> name, uint obj, out void* data)
    {
        data = null;
        ref var registry = ref Instance;
        var values = registry.FindValues(name);
        if (values == null || values->Find(obj) == null) return false;
        data = Get(name, obj);
        return true;
    }

    /// <summary>007A02D0 (one per type; inline in 0079F070): the data of the object. No value map: ReportAssertionFailure
    /// ("value_map", line 99); no data: ReportAssertionFailure ("it != value_map-&gt;end()", line 0x65). Both go on and read
    /// through null.</summary>
    public static void* Get(ReadOnlySpan<byte> name, uint obj)
    {
        var values = Instance.FindValues(name);
        if (values == null) EnbRetailReport.ReportAssertionFailure(ValueMapText, File, 99);
        var node = values->Find(obj);
        if (node == null) EnbRetailReport.ReportAssertionFailure(EndText, File, 0x65);
        return node->Value;
    }

    /// <summary>The binding half of 0079F070, after the data is made: the type's value map, made (AllocateMemory(0x18),
    /// 007A27A0) and stored under the name when there is none; then the object's node with the data as its value.</summary>
    public static void Bind(ReadOnlySpan<byte> name, uint obj, void* data)
    {
        ref var registry = ref Instance;
        var values = registry.GetOrAdd(name)->Values;
        if (values == null)
        {
            values = EnbUInt32PointerMap.Construct(EnbRetailHeap.AllocateMemory<EnbUInt32PointerMap>());
            registry.GetOrAdd(name)->Values = values;
        }
        values->Insert(obj, null)->Value = data;
    }

    /// <summary>007A0370 (one per type): the object's node erased; a value map that is empty after it leaves the registry and
    /// is destructed and freed.</summary>
    public static void Unbind(ReadOnlySpan<byte> name, uint obj)
    {
        ref var registry = ref Instance;
        var node = registry.Find(name);
        if (node == null) return;
        var values = node->Values;
        if (values == null) return;
        values->Erase(obj);
        if (values->Count != 0) return;
        registry.Erase(name);
        values->Destruct();
        EnbRetailHeap.FreeMemory(values);
    }

    /// <summary>0079D390 (thunked; the first call of the game object's destructor 006F2FE0): per type, in the order 0079F860,
    /// 0079FBB0, 0079FF00, 007A0250, 007A05A0, the object's data taken out of the registry and deleted (its vt+4(1)). The first
    /// is the radar's, the second the gutter's, the third the star map's, the fourth the navigation data, the last the emotes.</summary>
    public static void DeleteAllOf(EnbClientGameObject of)
    {
        uint obj = of.Address;
        EnbRadarData.Delete(obj);
        EnbGutterData.Delete(obj);
        EnbStarMapObjectPresentation.Delete(obj);
        EnbNavigationData.Delete(obj);
        EnbEmoteData.Delete(of);
    }
}
