using System.Numerics;
using System.Runtime.CompilerServices;
using EnbNext.RetailMath;

namespace EnbNext.RetailRender;

/// <summary>ShareBufferClass&lt;T&gt; on the retail heap (0x10 bytes: vtable, +4 the reference count, +8 the data, +0xC the length):
/// the arrays that a mesh model, a 2D core and a material description share by count. This is the pointer to one, so an
/// assignment copies the pointer and counts nothing, as in retail; the count goes with <see cref="AddRef"/> and
/// <see cref="ReleaseRef"/>. The classes (00AEA668 the colours, 00B119C0 the polygon shaders, 00AED570 the UVs, 00B10D20
/// the indices, 00AEA218 the surface types, 00AEA230 the points) differ in the element only; the UV one has a word more,
/// +0x10, the CRC of its data. An index is tested against the length, which retail does not do.</summary>
[CollectionBuilder(typeof(EnbShareBuffer), nameof(EnbShareBuffer.Create))]
public readonly unsafe struct EnbShareBuffer<T> : IEquatable<EnbShareBuffer<T>> where T : unmanaged
{
    private readonly EnbShareBufferBlock* _block;

    private EnbShareBuffer(EnbShareBufferBlock* block) => _block = block;

    /// <summary>A new buffer of n elements with count 1. The elements are not written: they hold what the memory held.
    /// A length whose bytes do not fit in 32 bits stops here; retail would make the block of what is left of them.</summary>
    public static EnbShareBuffer<T> Make(int length)
        => new(EnbShareBufferBlock.Make((uint)sizeof(EnbShareBufferBlock), length, checked((uint)length * (uint)sizeof(T))));

    /// <summary>The same with every element 0 (where retail's maker clears it).</summary>
    public static EnbShareBuffer<T> MakeZeroed(int length)
    {
        var buffer = Make(length);
        buffer.Span.Clear();
        return buffer;
    }

    /// <summary>The UV class 00AED570 (0x14 bytes): the elements are not written, +0x10 is 0xFFFFFFFF.</summary>
    public static EnbShareBuffer<T> MakeHashed(int length)
    {
        var block = EnbShareBufferBlock.Make((uint)sizeof(EnbHashedShareBufferBlock), length, checked((uint)length * (uint)sizeof(T)));
        ((EnbHashedShareBufferBlock*)block)->Hash = 0xFFFFFFFF;
        return new(block);
    }

    /// <summary>The copy constructor: a new buffer of the same length with the elements copied, count 1.</summary>
    public EnbShareBuffer<T> Copy()
    {
        var copy = Make(Length);
        Span.CopyTo(copy.Span);
        return copy;
    }

    /// <summary>Whether the pointer is null.</summary>
    public bool IsNull => _block == null;

    /// <summary>+4.</summary>
    public int RefCount => _block->Counted.RefCount;

    /// <summary>+0xC.</summary>
    public int Length => _block->Length;

    /// <summary>+0x10 of the UV class: the CRC of its data, 0xFFFFFFFF from the constructor.</summary>
    public ref uint Hash => ref ((EnbHashedShareBufferBlock*)_block)->Hash;

    /// <summary>+8 with the length.</summary>
    public Span<T> Span => new(_block->Data, _block->Length);

    /// <summary>The element at i.</summary>
    public ref T this[int i] => ref Span[i];

    /// <summary>The element at i.</summary>
    public ref T this[uint i] => ref Span[checked((int)i)];

    /// <summary>+4 + 1; nothing for a null pointer, as at every place that shares one.</summary>
    public void AddRef()
    {
        if (_block != null) _block->Counted.RefCount++;
    }

    /// <summary>+4 - 1, and at 0 vt+0; nothing for a null pointer.</summary>
    public void ReleaseRef()
    {
        if (_block != null) EnbHeapRefCountClass.ReleaseRef(&_block->Counted);
    }

    /// <summary>A part of the elements.</summary>
    public Span<T> AsSpan(int start, int length) => Span.Slice(start, length);

    /// <summary>The elements as a managed array.</summary>
    public T[] ToArray() => Span.ToArray();

    public static implicit operator Span<T>(EnbShareBuffer<T> buffer) => buffer.IsNull ? default : buffer.Span;
    public static implicit operator ReadOnlySpan<T>(EnbShareBuffer<T> buffer) => buffer.IsNull ? default : buffer.Span;

    /// <summary>The same buffer (the pointers).</summary>
    public bool Equals(EnbShareBuffer<T> other) => _block == other._block;
    public override bool Equals(object? obj) => obj is EnbShareBuffer<T> other && Equals(other);
    public override int GetHashCode() => ((nint)_block).GetHashCode();
    public static bool operator ==(EnbShareBuffer<T> a, EnbShareBuffer<T> b) => a.Equals(b);
    public static bool operator !=(EnbShareBuffer<T> a, EnbShareBuffer<T> b) => !a.Equals(b);

    /// <summary>The elements in order, without an object.</summary>
    public Span<T>.Enumerator GetEnumerator() => Span.GetEnumerator();
}

/// <summary>Builds a buffer from its elements.</summary>
public static class EnbShareBuffer
{
    /// <summary>A new buffer with these elements, count 1.</summary>
    public static EnbShareBuffer<T> Create<T>(ReadOnlySpan<T> items) where T : unmanaged
    {
        var buffer = EnbShareBuffer<T>.Make(items.Length);
        items.CopyTo(buffer.Span);
        return buffer;
    }

    /// <summary>A slot of an object that shares buffers: the new one counted, the old one released, then the slot.</summary>
    public static void Assign<T>(ref EnbShareBuffer<T> slot, EnbShareBuffer<T> given) where T : unmanaged
    {
        given.AddRef();
        slot.ReleaseRef();
        slot = given;
    }

    /// <summary>What a slot shares released, and the slot cleared.</summary>
    public static void Release<T>(ref EnbShareBuffer<T> slot) where T : unmanaged
    {
        slot.ReleaseRef();
        slot = default;
    }

    /// <summary>A new UV buffer (+0x10 0xFFFFFFFF) with these elements, count 1.</summary>
    public static EnbShareBuffer<Vector2> CreateHashed(ReadOnlySpan<Vector2> items)
    {
        var buffer = EnbShareBuffer<Vector2>.MakeHashed(items.Length);
        items.CopyTo(buffer.Span);
        return buffer;
    }
}

/// <summary>The block of a <see cref="EnbShareBuffer{T}"/>.</summary>
internal unsafe struct EnbShareBufferBlock
{
    /// <summary>+0x00, +0x04.</summary>
    public EnbHeapRefCountClass Counted;
    /// <summary>+0x08.</summary>
    public void* Data;
    /// <summary>+0x0C.</summary>
    public int Length;

    /// <summary>One table for all of them: their destructors take the same steps.</summary>
    private static readonly EnbHeapRefCountClassVt* s_table = MakeTable();

    private static EnbHeapRefCountClassVt* MakeTable()
    {
        var table = EnbRetailHeap.StaticTable<EnbHeapRefCountClassVt>(typeof(EnbShareBufferBlock));
        table->DeleteThis = &EnbHeapRefCountClass.DeleteThis;
        table->ScalarDeletingDestructor = &Delete;
        return table;
    }

    public static EnbShareBufferBlock* Make(uint size, int length, uint bytes)
    {
        var block = (EnbShareBufferBlock*)EnbRetailHeap.AllocateMemory(size);
        block->Counted.RefCount = 1;
        block->Counted.Vt = s_table;
        block->Length = length;
        block->Data = EnbRetailHeap.AllocateMemory(bytes);
        EnbMaterialBlocks.Made();
        return block;
    }

    /// <summary>vt+4: the data freed and cleared, then the object.</summary>
    private static void* Delete(EnbHeapRefCountClass* counted, byte flags)
    {
        var self = (EnbShareBufferBlock*)counted;
        if (self->Data != null)
        {
            EnbRetailHeap.FreeMemory(self->Data);
            self->Data = null;
        }
        if ((flags & 1) != 0)
        {
            EnbRetailHeap.FreeMemory(self);
            EnbMaterialBlocks.Freed();
        }
        return self;
    }
}

/// <summary>The UV class's block (0x14 bytes).</summary>
internal struct EnbHashedShareBufferBlock()
{
    public EnbShareBufferBlock Buffer = default;
    /// <summary>+0x10.</summary>
    public uint Hash = 0xFFFFFFFF;
}

/// <summary>Counts the objects of this family (material infos, material descriptions, 2D cores and their arrays) that were made on
/// the retail heap and not freed yet, by the thread that made or freed them, so tests beside each other do not see one
/// another. Nothing reads it but the tests: a number that stays above where it was is a reference nobody gave back.</summary>
public static class EnbMaterialBlocks
{
    [ThreadStatic]
    private static int t_live;

    /// <summary>Made less freed, of this thread.</summary>
    public static int LiveOfThread => t_live;

    internal static void Made() => t_live++;
    internal static void Freed() => t_live--;
}
