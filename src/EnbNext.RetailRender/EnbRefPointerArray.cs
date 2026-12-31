using System.Runtime.CompilerServices;
using EnbNext.RetailMath;

namespace EnbNext.RetailRender;

/// <summary>The material description's reference-counted buffers of counted pointers on the retail heap (0x10 bytes: +0x04 the
/// reference count, +0x08 the data, +0x0C the length): vtable 00B119A0 (the per-vertex vertex materials, made by 00946D20 over
/// +0x04 entries) and 00B119B0 (the per-polygon textures, made by 00946EB0 / 009BCE00 over +0x08 entries), each derived from
/// the plain buffer 00B119A8 / 00B119B8 (vt+4 00948730 / 00948770). This is the pointer to one, as <see
/// cref="EnbShareBuffer{T}"/>; an entry is an <see cref="EnbManagedRef"/>. The entries start null. Peek 00945E90 / 00946090
/// returns an entry without a reference; Set 00946010 references the new entry, releases the old one and stores the new one.
/// vt+4 00945D20 / 00945F20: every entry below the length released (vt+0 at 0) and cleared, then the data freed. Retail's data
/// is an AllocateMemory(length * 4) block (0041066D -> 004E9CB0 -> MemoryAllocatorAllocate 009DAE10): the request plus a
/// 4-byte size header goes to bucket (n + 4) >> 4 of the global allocator, whose slots are (bucket + 1) * 16 bytes
/// (InitializeMemoryAllocator 009DAC40; requests above 0x7FF are _malloc'd at exactly n + 4), so the block holds <see
/// cref="EnbRefPointerArray.BlockEntryCapacity"/> entries, at least the length: entries in that slack store and read back as
/// any other. The port asks for that many entries, all null.</summary>
[CollectionBuilder(typeof(EnbRefPointerArray), nameof(EnbRefPointerArray.Create))]
public readonly unsafe struct EnbRefPointerArray<T> : IEquatable<EnbRefPointerArray<T>> where T : EnbRefCountClass
{
    private readonly EnbRefPointerArrayBlock* _block;

    /// <summary>The 00946D20 / 00946EB0 allocation: length null entries (zeroed by REP STOSD / STOSB over length * 4 bytes;
    /// the slack past it is a fresh slot, 0 here), reference count 1.</summary>
    public EnbRefPointerArray(int length) => _block = EnbRefPointerArrayBlock.Make(length);

    /// <summary>Whether the pointer is null.</summary>
    public bool IsNull => _block == null;

    /// <summary>+0x04.</summary>
    public int RefCount => _block->Counted.RefCount;

    /// <summary>+0x0C.</summary>
    public int Length => _block->Length;

    /// <summary>+0x0C.</summary>
    public int Count => _block->Length;

    private Span<EnbManagedRef> Entries => new(_block->Data, EnbRefPointerArray.BlockEntryCapacity(_block->Length));

    /// <summary>00945E90 / 00946090: the entry, no reference taken.</summary>
    public T? this[int index] => Entries[index].Get<T>();

    /// <summary>+4 + 1; nothing for a null pointer.</summary>
    public void AddRef()
    {
        if (_block != null) _block->Counted.RefCount++;
    }

    /// <summary>+4 - 1, and at 0 vt+0; nothing for a null pointer.</summary>
    public void ReleaseRef()
    {
        if (_block != null) EnbHeapRefCountClass.ReleaseRef(&_block->Counted);
    }

    /// <summary>00946010: the new entry referenced (+4 + 1), the old one released (vt+0 at 0), the new one stored.</summary>
    public void Set(int index, T? value) => Entries[index].Set(value);

    /// <summary>00946D20 / 00946EB0's inline entry store: the new entry referenced (+4 + 1); the old entry read and, when
    /// non-zero, released (vt+0 at 0); the new one stored. An index inside the block (below <see
    /// cref="EnbRefPointerArray.BlockEntryCapacity"/>, which may pass the length) stores as usual. An index past the block
    /// lies in the next allocator slot (00975230's copy makes its description with +4 / +8 = 0, so its arrays are
    /// AllocateMemory(0) blocks of 3 entries): the old entry read there is 0 and the store lands outside the block, so
    /// nothing is kept; the reference taken stays (retail never releases it). No throw: retail does not fail there.</summary>
    public void StoreInBlock(int index, T? value)
    {
        var entries = Entries;
        if ((uint)index >= (uint)entries.Length)
        {
            value?.AddRef();
            return;
        }
        entries[index].Set(value);
    }

    /// <summary>00947060 / 00947090's entry read: the entry, no reference; inside the block's slack what was stored
    /// there, past the block 0.</summary>
    public T? PeekInBlock(int index)
    {
        var entries = Entries;
        return (uint)index < (uint)entries.Length ? entries[index].Get<T>() : null;
    }

    /// <summary>009462D0's buffer copy: a new buffer of the source's length (+0x0C) with its entries, each referenced.</summary>
    public EnbRefPointerArray<T> Copy()
    {
        var copy = new EnbRefPointerArray<T>(Length);
        for (int i = 0; i < Length; i++) copy.Entries[i].Take(this[i]);
        return copy;
    }

    /// <summary>The same buffer (the pointers).</summary>
    public bool Equals(EnbRefPointerArray<T> other) => _block == other._block;
    public override bool Equals(object? obj) => obj is EnbRefPointerArray<T> other && Equals(other);
    public override int GetHashCode() => ((nint)_block).GetHashCode();
    public static bool operator ==(EnbRefPointerArray<T> a, EnbRefPointerArray<T> b) => a.Equals(b);
    public static bool operator !=(EnbRefPointerArray<T> a, EnbRefPointerArray<T> b) => !a.Equals(b);

    /// <summary>The entries below the length as a managed array.</summary>
    public T?[] ToArray()
    {
        var items = new T?[Length];
        for (int i = 0; i < items.Length; i++) items[i] = this[i];
        return items;
    }

    /// <summary>The entries below the length, in order, without an object.</summary>
    public Enumerator GetEnumerator() => new(this);

    /// <summary>Walks the entries below the length.</summary>
    public struct Enumerator
    {
        private readonly EnbRefPointerArray<T> _of;
        private int _index;
        internal Enumerator(EnbRefPointerArray<T> of) { _of = of; _index = -1; }
        public readonly T? Current => _of[_index];
        public bool MoveNext() => ++_index < _of.Length;
    }
}

/// <summary>Builds an <see cref="EnbRefPointerArray{T}"/> of the given entries, each stored through Set (00946010).</summary>
public static class EnbRefPointerArray
{
    /// <summary>The entries an AllocateMemory(length * 4) block holds (009DAE10 / 009DAC40): a request of n bytes takes n
    /// + 4 with the size header; up to 0x7FF it goes to bucket (n + 4) >> 4, whose slot is (bucket + 1) * 16 bytes, so
    /// (slot - 4) / 4 entries; above, _malloc(n + 4), exactly length entries.</summary>
    public static int BlockEntryCapacity(int length)
    {
        int size = checked(length * 4 + 4);
        if (size > 0x7FF) return length;
        return ((size >> 4) + 1) * 16 / 4 - 1;
    }

    public static EnbRefPointerArray<T> Create<T>(ReadOnlySpan<T?> items) where T : EnbRefCountClass
    {
        var array = new EnbRefPointerArray<T>(items.Length);
        for (int i = 0; i < items.Length; i++) array.Set(i, items[i]);
        return array;
    }
}

/// <summary>The block of an <see cref="EnbRefPointerArray{T}"/>.</summary>
internal unsafe struct EnbRefPointerArrayBlock
{
    /// <summary>+0x00, +0x04.</summary>
    public EnbHeapRefCountClass Counted;
    /// <summary>+0x08.</summary>
    public EnbManagedRef* Data;
    /// <summary>+0x0C.</summary>
    public int Length;

    /// <summary>One table for 00B119A0 and 00B119B0: their destructors take the same steps.</summary>
    private static readonly EnbHeapRefCountClassVt* s_table = MakeTable();

    private static EnbHeapRefCountClassVt* MakeTable()
    {
        var table = EnbRetailHeap.StaticTable<EnbHeapRefCountClassVt>(typeof(EnbRefPointerArrayBlock));
        table->DeleteThis = &EnbHeapRefCountClass.DeleteThis;
        table->ScalarDeletingDestructor = &Delete;
        return table;
    }

    public static EnbRefPointerArrayBlock* Make(int length)
    {
        int entries = EnbRefPointerArray.BlockEntryCapacity(length);
        var data = (EnbManagedRef*)EnbRetailHeap.AllocateMemory(checked((uint)entries * (uint)sizeof(EnbManagedRef)));
        var block = EnbRetailHeap.AllocateMemory<EnbRefPointerArrayBlock>();
        block->Length = length;
        block->Counted.RefCount = 1;
        block->Counted.Vt = s_table;
        block->Data = data;
        for (int i = 0; i < entries; i++) block->Data[i].Construct();
        EnbMaterialBlocks.Made();
        return block;
    }

    /// <summary>vt+4 00945D20 / 00945F20: each entry below the length released and cleared in index order, then the data freed.
    /// An entry in the slack is not looked at, so its object keeps the count it has for good; only the port's handle
    /// goes.</summary>
    private static void* Delete(EnbHeapRefCountClass* counted, byte flags)
    {
        var self = (EnbRefPointerArrayBlock*)counted;
        for (int i = 0; i < self->Length; i++) self->Data[i].Release();
        if (self->Data != null)
        {
            int entries = EnbRefPointerArray.BlockEntryCapacity(self->Length);
            for (int i = self->Length; i < entries; i++) EnbCountedSlot.Forget(ref self->Data[i]);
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
