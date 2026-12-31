using EnbNext.RetailMath;

namespace EnbNext.RetailRender;

/// <summary>PivotMapClass on the retail heap (0x20 bytes; vtable 00AE7F8C, its RefCountClass part at +0x18 with vtable 00AE7F80): a
/// DynamicVectorClass of one float weight per pivot (009320F0 / 0045CEA0) and +0x1C the reference count (1 when made). Its vt+0 is
/// 0045B1B0 (over 0045B160: the vector freed), the named map's 0045B130 (over 00931110: the names freed first). This is the pointer to
/// one: an assignment copies the pointer and counts nothing, <c>default</c> is null.</summary>
public readonly unsafe struct EnbPivotWeightMap : IEquatable<EnbPivotWeightMap>
{
    /// <summary>The object of 009314F0.</summary>
    internal struct Block
    {
        /// <summary>+0x00: whether it is the named map (its vtable 00AE7F40).</summary>
        public bool Named;
        /// <summary>+0x04..+0x14.</summary>
        public EnbHeapDynamicVector<float> Weights;
        /// <summary>+0x18, +0x1C.</summary>
        public EnbHeapRefCountClass Counted;
    }

    internal readonly Block* Map;

    private static readonly EnbHeapRefCountClassVt* s_table = MakeTable();
    // From the RefCountClass part back to the object, as the compiler's adjustor does.
    private static readonly nint s_countedOffset = CountedOffset();

    private static EnbHeapRefCountClassVt* MakeTable()
    {
        var table = EnbRetailHeap.StaticTable<EnbHeapRefCountClassVt>(typeof(EnbPivotWeightMap));
        table->DeleteThis = &EnbHeapRefCountClass.DeleteThis;
        table->ScalarDeletingDestructor = &Delete;
        return table;
    }

    private static nint CountedOffset()
    {
        Block block;
        return (nint)((byte*)&block.Counted - (byte*)&block);
    }

    internal EnbPivotWeightMap(Block* map) => Map = map;

    /// <summary>009314F0's map: AllocateMemory(0x20), 009320F0(0, 0), the growth step 10, the count 0, the reference count 1.</summary>
    public EnbPivotWeightMap() => Map = Construct(EnbRetailHeap.AllocateMemory<Block>(), false);

    internal static Block* Construct(Block* map, bool named)
    {
        map->Named = named;
        map->Weights.Construct();
        map->Counted.RefCount = 1;
        map->Counted.Vt = s_table;
        return map;
    }

    /// <summary>Whether the pointer is null.</summary>
    public bool IsNull => Map == null;
    /// <summary>+0x1C.</summary>
    public int RefCount => Map->Counted.RefCount;
    /// <summary>+0x1C + 1.</summary>
    public void AddRef() => Map->Counted.RefCount++;
    /// <summary>+0x1C - 1, and at 0 the vt+0 of the part at +0x18.</summary>
    public void ReleaseRef() => EnbHeapRefCountClass.ReleaseRef(&Map->Counted);

    /// <summary>+0x04 with the size +0x08: the weights, the unused places too.</summary>
    public Span<float> Weights => Map->Weights.All;
    /// <summary>+0x10.</summary>
    public ref int Count => ref Map->Weights.ActiveCount;

    /// <summary>vt+8 = 0045CF20(n, 0).</summary>
    public bool Resize(int n) => Map->Weights.Resize(n);
    /// <summary>The vector's add, inlined in 009314F0.</summary>
    public bool Add(float value) => Map->Weights.Add(value);

    /// <summary>vt+0x18: 0045D7E0 (0) here; the named map's 0045D800 returns itself.</summary>
    public EnbNamedPivotMap AsNamed() => Map->Named ? new((EnbNamedPivotMap.Block*)Map) : default;

    // vt+4 of the part at +0x18: 0045B1B0, or 0045B130 for a named map.
    private static void* Delete(EnbHeapRefCountClass* counted, byte flags)
    {
        var self = (Block*)((byte*)counted - s_countedOffset);
        if (self->Named) EnbNamedPivotMap.FreeNames((EnbNamedPivotMap.Block*)self);
        self->Weights.Destruct();
        if ((flags & 1) != 0) EnbRetailHeap.FreeMemory(self);
        return self;
    }

    /// <summary>The same object (the pointers).</summary>
    public bool Equals(EnbPivotWeightMap other) => Map == other.Map;
    public override bool Equals(object? obj) => obj is EnbPivotWeightMap other && Equals(other);
    public override int GetHashCode() => ((nint)Map).GetHashCode();
    public static bool operator ==(EnbPivotWeightMap a, EnbPivotWeightMap b) => a.Equals(b);
    public static bool operator !=(EnbPivotWeightMap a, EnbPivotWeightMap b) => !a.Equals(b);
}

/// <summary>The PIVOTMAP map of an RSL anim state (0x38 bytes, built inline by 0045AD90; vtables 00AE7F40 / 00AE7F34): the pivot map
/// with +0x20 a DynamicVectorClass of 8-byte (name, weight) entries (0045D5C0(0, 0), vtable 00AE7F64). The pointer to one, as the
/// map's.</summary>
public readonly unsafe struct EnbNamedPivotMap
{
    /// <summary>One entry of 00931200: +0 its own copy of the name, with a 0 behind it, +4 the weight.</summary>
    internal struct Entry
    {
        public byte* Name;
        public float Weight;
    }

    /// <summary>The object of 0045AD90.</summary>
    internal struct Block
    {
        /// <summary>+0x00..+0x1F.</summary>
        public EnbPivotWeightMap.Block Map;
        /// <summary>+0x20: its block +0x24, the size +0x28, the count +0x30, the step +0x34.</summary>
        public EnbHeapDynamicVector<Entry> Names;
    }

    private readonly Block* _map;

    internal EnbNamedPivotMap(Block* map) => _map = map;

    /// <summary>AllocateMemory(0x38), the pivot map's constructor, then the vector of names.</summary>
    public EnbNamedPivotMap()
    {
        _map = EnbRetailHeap.AllocateMemory<Block>();
        EnbPivotWeightMap.Construct(&_map->Map, true);
        _map->Names.Construct();
    }

    /// <summary>Whether the pointer is null.</summary>
    public bool IsNull => _map == null;
    /// <summary>The map it is.</summary>
    public EnbPivotWeightMap Map => new(&_map->Map);
    /// <summary>+0x30.</summary>
    public int NameCount => _map->Names.Count;
    /// <summary>+0x28.</summary>
    public int NameMax => _map->Names.VectorMax;

    /// <summary>+0x34.</summary>
    public ref int NameStep => ref _map->Names.GrowthStep;

    /// <summary>The entry's name.</summary>
    public ReadOnlySpan<byte> NameAt(int index)
        => System.Runtime.InteropServices.MemoryMarshal.CreateReadOnlySpanFromNullTerminated(_map->Names[index].Name);

    /// <summary>The entry's weight.</summary>
    public float WeightAt(int index) => _map->Names[index].Weight;

    // 00405DE9: a new entry is 0.
    private static void ConstructEntry(Entry* entry) => *entry = default;

    /// <summary>00931200(name, weight): full (+0x28 &lt;= +0x30) -> nothing when not allocated with a size, or with no growth
    /// step, or when the vector's vt+8(size + step, 0) fails; then entry +0x30++: its old name freed when it has one (a new entry
    /// is 0, 00405DE9), a copy of the name (009D05B0) and the weight.</summary>
    public void AddName(ReadOnlySpan<char> name, float weight)
    {
        if (!_map->Names.Next(out int index, &ConstructEntry)) return;
        ref var entry = ref _map->Names[index];
        if (entry.Name != null) EnbRetailHeap.FreeMemory(entry.Name);
        entry.Name = null;
        byte* copy = (byte*)EnbRetailHeap.AllocateMemory((uint)name.Length + 1);
        System.Text.Encoding.Latin1.GetBytes(name, new Span<byte>(copy, name.Length));
        copy[name.Length] = 0;
        entry.Name = copy;
        entry.Weight = weight;
    }

    /// <summary>00931270(tree): n = the tree's pivot count (+0x10); vt+8(n, 0); count = n; every weight 1.0f (from the last); then
    /// the names from the last: the tree's 0098A000(name) (0 when no pivot matches) not -1 -> that weight = the entry's.</summary>
    public void UpdateFromTree(EnbHTreeClass tree)
    {
        int n = tree.PivotCount;
        _map->Map.Weights.Resize(n);
        _map->Map.Weights.ActiveCount = n;
        for (int i = n; i != 0;)
        {
            i--;
            _map->Map.Weights[i] = 1f;
        }
        Span<char> text = stackalloc char[0x104]; // what the INI string of a bone holds at most
        for (int i = _map->Names.Count; i != 0;)
        {
            i--;
            var name = NameAt(i);
            if (name.Length > text.Length) text = new char[name.Length];
            int pivot = tree.GetBoneIndex(text[..System.Text.Encoding.Latin1.GetChars(name, text)]);
            if (pivot != -1) _map->Map.Weights[pivot] = _map->Names[i].Weight;
        }
    }

    // 00931110: every name of the block freed, from the last (the unused ones are 0), then the block.
    internal static void FreeNames(Block* map)
    {
        if (map->Names.Vector != null && map->Names.IsAllocated)
            for (int i = map->Names.VectorMax - 1; i >= 0; i--) EnbRetailHeap.FreeMemory(map->Names.Vector[i].Name);
        map->Names.Destruct();
    }
}
