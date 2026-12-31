using EnbNext.RetailMath;

namespace EnbNext.RetailRender;

/// <summary>The material info object at +0x80 of a mesh model and of a 2D core, on the retail heap: 0x38 bytes, vtable 00B11A60,
/// constructor 00951A90, vt+4 00951AE0; the two vectors are retail's own DynamicVectorClass (growth 10). This is the pointer to
/// one: an assignment copies the pointer and counts nothing, <c>default</c> is null.</summary>
public readonly unsafe struct EnbMaterialInfoClass : IEquatable<EnbMaterialInfoClass>
{
    private struct Block
    {
        /// <summary>+0x00, +0x04.</summary>
        public EnbHeapRefCountClass Counted;
        /// <summary>+0x08.</summary>
        public EnbHeapDynamicVector<EnbManagedRef> VertexMaterials;
        /// <summary>+0x20.</summary>
        public EnbHeapDynamicVector<EnbManagedRef> Textures;
    }

    private readonly Block* _block;

    private static readonly EnbHeapRefCountClassVt* s_table = MakeTable();

    private static EnbHeapRefCountClassVt* MakeTable()
    {
        var table = EnbRetailHeap.StaticTable<EnbHeapRefCountClassVt>(typeof(EnbMaterialInfoClass));
        table->DeleteThis = &EnbHeapRefCountClass.DeleteThis;
        table->ScalarDeletingDestructor = &Delete;
        return table;
    }

    private EnbMaterialInfoClass(Block* block) => _block = block;

    /// <summary>AllocateMemory(0x38) and 00951A90: RefCount 1; both vectors with no block, max 0, valid 1, not own, count 0,
    /// growth 10.</summary>
    public EnbMaterialInfoClass()
    {
        _block = EnbRetailHeap.AllocateMemory<Block>();
        _block->Counted.RefCount = 1;
        _block->VertexMaterials.Construct();
        _block->Textures.Construct();
        _block->Counted.Vt = s_table;
        EnbMaterialBlocks.Made();
    }

    /// <summary>Whether the pointer is null.</summary>
    public bool IsNull => _block == null;

    /// <summary>+0x04.</summary>
    public int RefCount => _block->Counted.RefCount;

    /// <summary>+0x08: the vertex material vector (vt 00B11A80: vt+8 Resize 00952C30, vt+0xC Clear 009529C0; data +0x0C,
    /// max +0x10, valid +0x14, own +0x15, count +0x18, growth +0x1C = 10); 009BD480 and 00976A60 append through 007B45D0.
    /// A spare-capacity slot reads what was stored there (0 when never written).</summary>
    public EnbCountedVector<EnbVertexMaterialClass> VertexMaterials => new(&_block->VertexMaterials);

    /// <summary>+0x20: the texture vector (vt 00B11A68: vt+8 Resize 00952E90, vt+0xC Clear 00952A10; data +0x24, max
    /// +0x28, valid +0x2C, own +0x2D, count +0x30, growth +0x34 = 10). 00495FD0 stores into a slot by index, also one of
    /// the spare capacity, without touching the count.</summary>
    public EnbCountedVector<EnbTextureClass> Textures => new(&_block->Textures);

    /// <summary>+4 + 1.</summary>
    public void AddRef() => _block->Counted.RefCount++;

    /// <summary>+4 - 1, and at 0 vt+0.</summary>
    public void ReleaseRef() => EnbHeapRefCountClass.ReleaseRef(&_block->Counted);

    /// <summary>00951B60 (the copy constructor): RefCount 1, both vectors empty; per source vertex material a new one
    /// (0092E8D0) assigned from it (0092EB90) and appended; then each source texture referenced and appended.</summary>
    public static EnbMaterialInfoClass CopyFrom(EnbMaterialInfoClass source)
    {
        var copy = new EnbMaterialInfoClass();
        for (int i = 0; i < source.VertexMaterials.Count; i++)
        {
            var vertexMaterial = new EnbVertexMaterialClass();
            vertexMaterial.Assign(source.VertexMaterials[i]);
            copy.VertexMaterials.Add(vertexMaterial);
        }
        for (int i = 0; i < source.Textures.Count; i++)
        {
            var texture = source.Textures[i];
            texture.AddRef();
            copy.Textures.Add(texture);
        }
        return copy;
    }

    /// <summary>00951D50: the texture referenced (+4 + 1) first, then the inline add on the +0x20 vector (full: an own
    /// block or none with growth above 0 grows by the growth through vt+8, else, or when that fails, the texture is not
    /// stored and keeps the reference); the count read before the add.</summary>
    public int AddTexture(EnbTextureClass texture)
    {
        texture.AddRef();
        int count = Textures.Count;
        Textures.Add(texture);
        return count;
    }

    /// <summary>00951E20, in its order: each vertex material released when set and its slot cleared; the max read, vt+0xC
    /// (Clear: count 0, the own block dropped, max 0) and vt+8(that max, 0) (a new block of the old capacity); the same for the
    /// textures.</summary>
    public void Reset()
    {
        Reset(VertexMaterials);
        Reset(Textures);
    }

    private static void Reset<T>(EnbCountedVector<T> vector) where T : EnbRefCountClass
    {
        for (int i = 0; i < vector.Count; i++) vector.ReleaseSlot(i);
        int max = vector.VectorMax;
        vector.Clear();
        vector.Resize(max);
    }

    /// <summary>vt+4 00951AE0: 00951E20, then both vectors' storage freed (+0x20 first, then +0x08), then the object.</summary>
    private static void* Delete(EnbHeapRefCountClass* counted, byte flags)
    {
        var self = new EnbMaterialInfoClass((Block*)counted);
        self.Reset();
        self.Textures.Free();
        self.VertexMaterials.Free();
        if ((flags & 1) != 0)
        {
            EnbRetailHeap.FreeMemory(counted);
            EnbMaterialBlocks.Freed();
        }
        return counted;
    }

    /// <summary>The same object (the pointers).</summary>
    public bool Equals(EnbMaterialInfoClass other) => _block == other._block;
    public override bool Equals(object? obj) => obj is EnbMaterialInfoClass other && Equals(other);
    public override int GetHashCode() => ((nint)_block).GetHashCode();
    public static bool operator ==(EnbMaterialInfoClass a, EnbMaterialInfoClass b) => a.Equals(b);
    public static bool operator !=(EnbMaterialInfoClass a, EnbMaterialInfoClass b) => !a.Equals(b);
}
