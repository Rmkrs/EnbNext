namespace EnbNext.RetailRender;

/// <summary>A dynamic vertex buffer access (0x10 bytes, EnbDynamicVBAccessConstruct 00950710): a range of one of the two
/// process-wide FVF 0x252 buffers, the GPU ring (type 2) or the CPU staging buffer (type 3, the sorting renderer's).
/// +0 = &amp;DAT_00C01430, +4 type, +8 vertex count, +0xA first vertex, +0xC the buffer. It is a local of the
/// drawing function in every retail caller, so the port keeps it off the heap too. Three callers have an exception frame that runs
/// the destructor (00474B30, 00477E20 and 00510D40, which holds the tint quad); the others call it at their end
/// only.</summary>
public ref struct EnbDynamicVBAccess
{
    /// <summary>The bytes of one 0x252 vertex (the staging lock's stride).</summary>
    public const int StagingStride = 0x2C;

    /// <summary>+4: 2 the GPU ring buffer, otherwise the staging buffer (3).</summary>
    public int Type;
    /// <summary>+8: the vertex count.</summary>
    public ushort Count;
    /// <summary>+0xA: the first vertex in the buffer.</summary>
    public ushort Offset;
    /// <summary>+0xC: the buffer, holding a reference.</summary>
    public EnbVertexBufferClass? Buffer;

    /// <summary>EnbDynamicVBGpuBuffer: the GPU ring buffer.</summary>
    public static EnbVertexBufferClass? GpuBuffer;
    /// <summary>BBB140 (low word): the GPU ring's capacity in vertices, 5000 in the image.</summary>
    public static ushort GpuCapacity = 5000;
    /// <summary>EnbDynamicVBGpuCursor (low word): the next free vertex of the GPU ring.</summary>
    public static ushort GpuCursor;
    /// <summary>C01478: a GPU access is open.</summary>
    public static bool GpuInUse;
    /// <summary>EnbDynamicVBStagingBuffer: the staging buffer.</summary>
    public static EnbVertexBufferClass? StagingBuffer;
    /// <summary>C01474 (low word): the staging capacity in vertices.</summary>
    public static ushort StagingCapacity;
    /// <summary>C01474 (high word, C01476): the next free staging vertex.</summary>
    public static ushort StagingCursor;
    /// <summary>C0146C: a staging access is open.</summary>
    public static bool StagingInUse;

    /// <summary>00950710(type, fvf, count): +0 the access marker, +4 type, +8 count, +0xC none; the fvf argument is not
    /// read. Type 2 takes its range from the GPU ring (00950820), any other type from the staging buffer (009509F0).</summary>
    public EnbDynamicVBAccess(EnbDX8Wrapper dx8, int type, uint fvf, ushort count)
    {
        Count = count;
        Type = type;
        Buffer = null;
        if (type == 2) TakeGpuRange(dx8);
        else TakeStagingRange();
    }

    /// <summary>00950820: C01478 = 1. A count above the capacity drops the ring (its reference released) and raises the
    /// capacity to the count, at least 5000; with no ring a new one is made: a device VertexBufferClass of capacity 0x252
    /// vertices (0094F800 with mode 5 when caps +0xDF is set, else 1: DYNAMIC | WRITEONLY), cursor 0. A range that would
    /// pass the capacity starts at 0. The ring gains a reference, the access's old buffer loses one, and the access takes
    /// the ring at the cursor.</summary>
    private void TakeGpuRange(EnbDX8Wrapper dx8)
    {
        GpuInUse = true;
        bool make = false;
        if (GpuCapacity < Count)
        {
            if (GpuBuffer is { } old) old.ReleaseRef();
            GpuBuffer = null;
            GpuCapacity = Count < 5000 ? (ushort)5000 : Count;
            make = true;
        }
        else if (GpuBuffer is null) make = true;
        if (make)
        {
            uint mode = dx8.Caps!.NPatches ? 5u : 1u;
            GpuBuffer = EnbVertexBufferClass.CreateStatic(dx8, 0x252, GpuCapacity, mode);
            GpuCursor = 0;
        }
        if (GpuCapacity < (uint)GpuCursor + Count) GpuCursor = 0;
        if (GpuBuffer is { } ring) ring.RefCount++;
        Buffer?.ReleaseRef();
        Buffer = GpuBuffer;
        Offset = GpuCursor;
    }

    /// <summary>009509F0: C0146C = 1. When cursor + count passes the capacity the staging buffer is dropped and the
    /// capacity becomes cursor + count (16-bit), at least 5000; with none a new one is made (a sorting VertexBufferClass
    /// of that many 0x252 vertices), cursor 0. The staging buffer gains a reference, the access's old buffer loses one,
    /// and the access takes the staging buffer at the cursor.</summary>
    private void TakeStagingRange()
    {
        StagingInUse = true;
        uint need = (uint)Count + StagingCursor;
        bool make = false;
        if (StagingCapacity < need)
        {
            StagingBuffer?.ReleaseRef();
            StagingBuffer = null;
            StagingCapacity = (ushort)need < 5000 ? (ushort)5000 : (ushort)need;
            make = true;
        }
        else if (StagingBuffer is null) make = true;
        if (make)
        {
            StagingBuffer = EnbVertexBufferClass.CreateSorting(StagingCapacity);
            StagingCursor = 0;
        }
        if (StagingBuffer is { } staging) staging.RefCount++;
        Buffer?.ReleaseRef();
        Buffer = StagingBuffer;
        Offset = StagingCursor;
    }

    /// <summary>EnbDynamicVBLock 00950BB0: type 2 locks the ring's device buffer at first vertex * stride for count *
    /// stride bytes with DISCARD | NOSYSLOCK (0x2800) when the range starts at 0, else NOOVERWRITE | NOSYSLOCK (0x1800);
    /// a failure goes to 00921140, which only formats the error text, and leaves no bits; type 3 gives the staging
    /// vertices from first vertex * 0x2C. Other types lock nothing.</summary>
    public readonly Span<byte> Lock()
    {
        if (Type == 2)
        {
            var buffer = Buffer!;
            uint flags = Offset != 0 ? 0x1800u : 0x2800u;
            buffer.DeviceBuffer!.Lock(Offset * GpuBuffer!.Layout.Stride, Count * buffer.Layout.Stride, out var bits, flags);
            return bits;
        }
        if (Type == 3) return Buffer!.SystemVertices.AsSpan(Offset * StagingStride);
        return [];
    }

    /// <summary>EnbDynamicVBUnlock 00950C70: type 2 unlocks the device buffer (a failure goes to 00921140).</summary>
    public readonly void Unlock()
    {
        if (Type == 2) Buffer!.DeviceBuffer!.Unlock();
    }

    /// <summary>EnbDynamicVBAccessRetire 00950750: type 2: C01478 = 0 and the GPU cursor moves past the range; otherwise
    /// C0146C = 0 and the staging cursor moves past it; the buffer's reference released and +0xC cleared.</summary>
    public void Retire()
    {
        if (Type == 2)
        {
            GpuInUse = false;
            GpuCursor += Count;
        }
        else
        {
            StagingInUse = false;
            StagingCursor += Count;
        }
        Buffer?.ReleaseRef();
        Buffer = null;
    }

    /// <summary>00950750 again, for the callers whose exception frame runs it.</summary>
    public void Dispose() => Retire();

    /// <summary>EnbDynamicVBResetCursors 00950CA0(all): the staging cursor to 0, and the GPU cursor too with all.</summary>
    public static void ResetCursors(bool all)
    {
        StagingCursor = 0;
        if (all) GpuCursor = 0;
    }

    /// <summary>EnbDynamicVBReleaseGlobalBuffers 009507A0: the ring released, C01478 = 0, capacity 5000, cursor 0; the
    /// staging buffer released, C0146C = 0, its capacity and cursor 0.</summary>
    public static void ReleaseGlobalBuffers()
    {
        GpuBuffer?.ReleaseRef();
        GpuBuffer = null;
        GpuInUse = false;
        GpuCapacity = 5000;
        GpuCursor = 0;
        StagingBuffer?.ReleaseRef();
        StagingBuffer = null;
        StagingInUse = false;
        StagingCapacity = 0;
        StagingCursor = 0;
    }
}
