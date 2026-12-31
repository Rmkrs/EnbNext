using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace EnbNext.RetailMath;

/// <summary>AllocateMemory 0041066D (body 004E9CB0; its twin 004E9CE0 has the same body) and FreeMemory 00412B7A (body
/// 004E9D10) over the one allocator of the process. What retail makes with them while the game runs lives here as an
/// unmanaged struct and is freed where retail frees it.</summary>
public static unsafe class EnbRetailHeap
{
    // 00C1ECB4. 009DAC10 makes the allocator at the first call, which in retail is a static constructor, before any second
    // thread exists; a static initialiser gives the same: once, before the first use.
    private static readonly EnbMemoryAllocator* s_allocator = EnbMemoryAllocator.Create();

    /// <summary>009DAC10: the allocator of the process.</summary>
    public static EnbMemoryAllocator* GetGlobalMemoryAllocator() => s_allocator;

    /// <summary>0041066D. The bytes are NOT zeroed: they hold what the last user of the block left. There is no failure answer:
    /// retail writes the header without a test, so without memory it stops there (here: the exception of the C runtime
    /// side).</summary>
    public static void* AllocateMemory(uint byteCount) => s_allocator->Allocate(byteCount);

    /// <summary>AllocateMemory for one <typeparamref name="T"/>, as the compiler's operator new does: not zeroed; the caller
    /// runs the constructor.</summary>
    public static T* AllocateMemory<T>() where T : unmanaged => (T*)s_allocator->Allocate((uint)sizeof(T));

    /// <summary>Not in the original client: how many windows want what they free to be cleared, for the player types there what nobody is to find; a block that is free keeps its bytes else.</summary>
    public static int ClearsFreed;

    /// <summary>00412B7A: nothing for a null pointer.</summary>
    public static void FreeMemory(void* pointer)
    {
        if (pointer != null) s_allocator->Free(pointer);
    }

    /// <summary>Room for the one static vtable of a class (in retail it lies in .rdata): made once per class, kept with the
    /// type, never on the heap above.</summary>
    public static TTable* StaticTable<TTable>(Type owner) where TTable : unmanaged
        => (TTable*)RuntimeHelpers.AllocateTypeAssociatedMemory(owner, sizeof(TTable));
}

/// <summary>The allocator object (0xE30 bytes of _malloc, 009DAC40): 128 size classes of 0x18 bytes at +0, their spin locks at
/// +0xC00, the lock +0xE00 of the large blocks and +0xE04 of the counters. A block is a 4-byte header (its total
/// size) and the caller's bytes. total >> 4 gives the class; its blocks have (class + 1) * 16 bytes, cut from pages of
/// 0x1FF4; a total of 0x800 and more goes to _malloc. A free block's header is the link of the class's free list, last
/// in, first out. Pages never go back.
/// <para>64-bit pointers: a link takes 8 bytes, so it covers the header and the first 4 bytes of the caller's part of a FREE
/// block; a page's own link is followed by 4 unused bytes and a large block has 12 before its header, so every block
/// the caller gets lies on 16. Classes, blocks per page, reuse and counters are retail's for the same byte count.</para></summary>
public unsafe struct EnbMemoryAllocator
{
    private const int BucketCount = 0x80;
    private const uint LargeTotal = 0x800, PageBlockBytes = 0x1FF0, PageBytes = 0x1FF4;
    // Retail's page link is 4 bytes, straight before the first block; its large block starts at _malloc's address.
    private const int PageHead = 12, LargeHead = 12;

    [StructLayout(LayoutKind.Sequential)]
    private struct Bucket
    {
        public byte* Pages;        // +0x00
        public uint BlockSize;     // +0x04
        public uint PageTotal;     // +0x08
        public uint UsedBytes;     // +0x0C
        public uint UsedBlocks;    // +0x10
        public byte* FreeBlocks;   // +0x14
    }

    [InlineArray(BucketCount)] private struct Buckets { private Bucket _first; }
    [InlineArray(BucketCount)] private struct Locks { private uint _first; }

    private Buckets _buckets;      // +0x000
    private Locks _bucketLocks;    // +0xC00
    private uint _largeLock;       // +0xE00
    private uint _counterLock;     // +0xE04
    // +0xE08: a byte 009DAC40 clears and nothing reads.
    private uint _largeBytes;      // +0xE0C
    private uint _largeBlocks;     // +0xE10

    /// <summary>+0xE14: the bytes in use, headers included.</summary>
    public uint UsedTotal;
    /// <summary>+0xE18: +0xE1C at the last 009DADA0.</summary>
    public uint LastFrameBytes;
    /// <summary>+0xE1C: the bytes asked for since 009DADA0; retail adds a small block twice (009DAE30 and 009DAE78).</summary>
    public uint FrameBytes;
    /// <summary>+0xE20: +0xE24 at the last 009DADA0.</summary>
    public uint LastFrameBlocks;
    /// <summary>+0xE24: the AllocateMemory calls since 009DADA0.</summary>
    public uint FrameBlocks;
    /// <summary>+0xE28: +0xE2C at the last 009DADA0.</summary>
    public uint LastE2C;
    /// <summary>+0xE2C: cleared by 009DADA0; nothing else writes it.</summary>
    public uint E2C;

    /// <summary>The creating half of 009DAC10: _malloc(0xE30), then 009DAC40. That leaves +0xE20 .. +0xE2C as _malloc gave
    /// them; 0 here.</summary>
    public static EnbMemoryAllocator* Create()
    {
        var self = (EnbMemoryAllocator*)NativeMemory.AllocZeroed((nuint)sizeof(EnbMemoryAllocator));
        self->Initialize();
        return self;
    }

    /// <summary>009DAC40.</summary>
    private void Initialize()
    {
        for (int i = 0; i < BucketCount; i++)
        {
            ref Bucket bucket = ref _buckets[i];
            bucket.PageTotal = 0;
            bucket.UsedBytes = 0;
            bucket.UsedBlocks = 0;
            bucket.FreeBlocks = null;
            bucket.Pages = null;
            bucket.BlockSize = 4;
        }
        for (int i = 0; i < BucketCount; i++) _bucketLocks[i] = 0;
        _largeLock = 0;
        _counterLock = 0;
        _largeBytes = 0;
        _largeBlocks = 0;
        UsedTotal = 0;
        LastFrameBytes = 0;
        FrameBytes = 0;
        uint size = 0x10;
        for (int i = 0; i < BucketCount; i++)
        {
            _buckets[i].BlockSize = size < 4 ? 4 : size;
            size += 0x10;
        }
    }

    /// <summary>009CEFF0: LOCK BTS bit 0; while it was set, 009DF050 (WaitForSingleObject, 1 ms, on the event 00C1ECC4 that
    /// nothing sets) and again. Each site releases with a plain store of 0.</summary>
    internal static void Acquire(ref uint spin)
    {
        while ((Interlocked.Or(ref spin, 1) & 1) != 0) Thread.Sleep(1);
    }

    /// <summary>Only the tests set it (EnbOutOfRoomTests looks that no file of src does): the system has no memory for this thread. Asked only where a new page or a large block is taken, and by EnbRuntimeHeap.Malloc.</summary>
    [ThreadStatic] internal static bool s_outOfRoom;

    // Memory of the system. Not as in retail, which goes on with a null pointer and ends: without memory the lock and the counts are given back before the exception, or the next one who wants a block of that class waits for good.
    private byte* Native(nuint size, uint total, int index)
    {
        try
        {
            if (s_outOfRoom) throw new OutOfMemoryException();
            return (byte*)NativeMemory.Alloc(size);
        }
        catch
        {
            if (index < 0)
            {
                _largeBytes -= total;
                _largeBlocks--;
                Volatile.Write(ref _largeLock, 0);
            }
            else
            {
                ref Bucket bucket = ref _buckets[index];
                bucket.UsedBlocks--;
                bucket.UsedBytes -= bucket.BlockSize;
                Volatile.Write(ref _bucketLocks[index], 0);
            }
            Acquire(ref _counterLock);
            UsedTotal -= total;
            Volatile.Write(ref _counterLock, 0);
            throw;
        }
    }

    /// <summary>009DAE10.</summary>
    public void* Allocate(uint byteCount)
    {
        uint total = byteCount + 4;
        Acquire(ref _counterLock);
        UsedTotal += total;
        FrameBytes += total;
        FrameBlocks++;
        Volatile.Write(ref _counterLock, 0);
        byte* block;
        if (total >= LargeTotal)
        {
            Acquire(ref _largeLock);
            _largeBytes += total;
            _largeBlocks++;
            block = Native((nuint)total + LargeHead, total, -1) + LargeHead;
            Volatile.Write(ref _largeLock, 0);
            *(uint*)block = total;
            return block + 4;
        }
        int index = (int)(total >> 4);
        ref uint spin = ref _bucketLocks[index];
        Acquire(ref spin);
        FrameBytes += total;       // under the class's lock, not the counters' (009DAE78)
        ref Bucket bucket = ref _buckets[index];
        bucket.UsedBlocks++;
        bucket.UsedBytes += bucket.BlockSize;
        if (bucket.FreeBlocks == null)
        {
            byte* page = Native(PageHead + PageBlockBytes, total, index);
            *(byte**)page = bucket.Pages;
            uint size = bucket.BlockSize;
            bucket.PageTotal += PageBytes;
            bucket.Pages = page;
            byte* first = page + PageHead;
            byte* last = first + (PageBlockBytes / size - 1) * size;
            for (byte* at = first; at < last; at += size) SetLink(at, at + size);
            SetLink(last, null);
            bucket.FreeBlocks = first;
        }
        block = bucket.FreeBlocks;
        bucket.FreeBlocks = Link(block);
        Volatile.Write(ref spin, 0);
        *(uint*)block = total;
        return block + 4;
    }

    /// <summary>009DAF60.</summary>
    public void Free(void* pointer)
    {
        if (pointer == null) return;
        byte* block = (byte*)pointer - 4;
        uint total = *(uint*)block;
        if (EnbRetailHeap.ClearsFreed != 0) new Span<byte>(pointer, (int)total - 4).Clear();
        if (total < LargeTotal)
        {
            int index = (int)(total >> 4);
            ref uint spin = ref _bucketLocks[index];
            Acquire(ref spin);
            ref Bucket bucket = ref _buckets[index];
            bucket.UsedBlocks--;
            bucket.UsedBytes -= bucket.BlockSize;
            SetLink(block, bucket.FreeBlocks);
            bucket.FreeBlocks = block;
            Volatile.Write(ref spin, 0);
        }
        else
        {
            Acquire(ref _largeLock);
            _largeBlocks--;
            _largeBytes -= total;
            NativeMemory.Free(block - LargeHead);
            Volatile.Write(ref _largeLock, 0);
        }
        Acquire(ref _counterLock);
        UsedTotal -= total;
        Volatile.Write(ref _counterLock, 0);
    }

    // The link of a free block starts at its header, which lies 4 before a multiple of 16.
    private static byte* Link(byte* block) => (byte*)Unsafe.ReadUnaligned<nint>(block);
    private static void SetLink(byte* block, byte* next) => Unsafe.WriteUnaligned(block, (nint)next);

    /// <summary>009DACE0: the bytes taken from the C runtime: the large blocks and every class's pages.</summary>
    public uint GetHeapSize()
    {
        uint sum = _largeBytes;
        for (int i = 0; i < BucketCount; i++)
        {
            Acquire(ref _bucketLocks[i]);
            sum += _buckets[i].PageTotal;
            Volatile.Write(ref _bucketLocks[i], 0);
        }
        return sum;
    }

    /// <summary>009DAD20: the bytes in use, a small block counted with the whole block of its class.</summary>
    public uint GetUsedBytes()
    {
        uint sum = _largeBytes;
        for (int i = 0; i < BucketCount; i++)
        {
            Acquire(ref _bucketLocks[i]);
            sum += _buckets[i].UsedBytes;
            Volatile.Write(ref _bucketLocks[i], 0);
        }
        return sum;
    }

    /// <summary>009DAD60: the blocks in use.</summary>
    public uint GetUsedBlocks()
    {
        uint sum = _largeBlocks;
        for (int i = 0; i < BucketCount; i++)
        {
            Acquire(ref _bucketLocks[i]);
            sum += _buckets[i].UsedBlocks;
            Volatile.Write(ref _bucketLocks[i], 0);
        }
        return sum;
    }

    /// <summary>009DADA0: this frame's counters become the last frame's, and start again at 0.</summary>
    public void ResetFrameCounters()
    {
        Acquire(ref _largeLock);
        uint e2c = E2C;
        E2C = 0;
        LastE2C = e2c;
        Volatile.Write(ref _largeLock, 0);
        Acquire(ref _counterLock);
        LastFrameBytes = FrameBytes;
        LastFrameBlocks = FrameBlocks;
        FrameBytes = 0;
        FrameBlocks = 0;
        Volatile.Write(ref _counterLock, 0);
    }
}

/// <summary>The slots of RefCountClass's vtable 00AE7FB0, in retail's order: the table type of an object on the heap whose
/// base (or whose base at an offset) is RefCountClass.</summary>
public unsafe struct EnbHeapRefCountClassVt
{
    /// <summary>vt+0, 0045CC10 in every class.</summary>
    public delegate*<EnbHeapRefCountClass*, void> DeleteThis;
    /// <summary>vt+4: the scalar deleting destructor; FreeMemory when the flag's bit 0 is set; answers the object.</summary>
    public delegate*<EnbHeapRefCountClass*, byte, void*> ScalarDeletingDestructor;
}

/// <summary>RefCountClass (vtable 00AE7FB0) as it lies on the retail heap: the table at +0, the count at +4 (+8 with 64-bit
/// pointers). It is the first field of an object derived from it, or a later field where retail has it as a second base
/// (the sound objects: +0x10).</summary>
public unsafe struct EnbHeapRefCountClass
{
    /// <summary>+0x00.</summary>
    public EnbHeapRefCountClassVt* Vt;
    /// <summary>+0x04: 1 after the constructor.</summary>
    public int RefCount;

    /// <summary>The inline add: count + 1. Retail's is a plain INC. Sounds and their buffers are also released by the thread of the delayed release
    /// (009FBA30); a count lost between two threads would keep an object for good or free it twice, so the port's is atomic.</summary>
    public static void AddRef(EnbHeapRefCountClass* self) => Interlocked.Increment(ref self->RefCount);

    /// <summary>The inline release: count - 1, and at 0 vt+0.</summary>
    public static void ReleaseRef(EnbHeapRefCountClass* self)
    {
        if (Interlocked.Decrement(ref self->RefCount) == 0) self->Vt->DeleteThis(self);
    }

    /// <summary>0045CC10: vt+4(1); nothing for a null object.</summary>
    public static void DeleteThis(EnbHeapRefCountClass* self)
    {
        if (self != null) self->Vt->ScalarDeletingDestructor(self, 1);
    }
}
