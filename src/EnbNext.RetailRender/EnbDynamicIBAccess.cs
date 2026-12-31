namespace EnbNext.RetailRender;

/// <summary>A dynamic index buffer access (0xC bytes, EnbDynamicIBAccessConstruct 009515E0): a range of one of the two
/// process-wide 16-bit index buffers, the GPU ring (type 2) or the CPU staging buffer (type 3). +0 type, +4 index count,
/// +6 first index, +8 the buffer. It is a local of the
/// drawing function in every retail caller, so the port keeps it off the heap too. Three callers have an exception frame that runs
/// the destructor (00474B30, 00477E20 and 00510D40, which holds the tint quad); the others call it at their end
/// only.</summary>
public ref struct EnbDynamicIBAccess
{
    /// <summary>+0: 2 the GPU ring buffer, otherwise the staging buffer (3).</summary>
    public int Type;
    /// <summary>+4: the index count.</summary>
    public ushort Count;
    /// <summary>+6: the first index in the buffer.</summary>
    public ushort Offset;
    /// <summary>+8: the buffer, holding a reference.</summary>
    public EnbIndexBufferClass? Buffer;

    /// <summary>EnbDynamicIBGpuBuffer: the GPU ring buffer.</summary>
    public static EnbIndexBufferClass? GpuBuffer;
    /// <summary>BBB144 (low word): the GPU ring's capacity in indices, 5000 in the image.</summary>
    public static ushort GpuCapacity = 5000;
    /// <summary>EnbDynamicIBGpuCursor (low word): the next free index of the GPU ring.</summary>
    public static ushort GpuCursor;
    /// <summary>C0149E: a GPU access is open.</summary>
    public static bool GpuInUse;
    /// <summary>EnbDynamicIBStagingBuffer: the staging buffer.</summary>
    public static EnbIndexBufferClass? StagingBuffer;
    /// <summary>C0149A: the staging capacity in indices.</summary>
    public static ushort StagingCapacity;
    /// <summary>C0149C: the next free staging index.</summary>
    public static ushort StagingCursor;
    /// <summary>C01498: a staging access is open.</summary>
    public static bool StagingInUse;

    /// <summary>009515E0(type, count): +0 = type (16 bits), +4 count, +8 none; type 2 takes its range from the GPU ring
    /// (009517D0), any other from the staging buffer (00951900).</summary>
    public EnbDynamicIBAccess(EnbDX8Wrapper dx8, int type, ushort count)
    {
        Count = count;
        Type = type & 0xFFFF;
        Buffer = null;
        if (Type == 2) TakeGpuRange(dx8);
        else TakeStagingRange();
    }

    /// <summary>009517D0: C0149E = 1. A count above the capacity drops the ring and raises the capacity to the count, at
    /// least 5000; with no ring a new device IndexBufferClass of the capacity is made (009512C0 with mode 5 when caps
    /// +0xDF is set, else 1), cursor 0. A range that would pass the capacity starts at 0. The ring gains a reference,
    /// the access's old buffer loses one, and the access takes the ring at the cursor.</summary>
    private void TakeGpuRange(EnbDX8Wrapper dx8)
    {
        GpuInUse = true;
        bool make = false;
        if (GpuCapacity < Count)
        {
            GpuBuffer?.ReleaseRef();
            GpuBuffer = null;
            GpuCapacity = Count < 5000 ? (ushort)5000 : Count;
            make = true;
        }
        else if (GpuBuffer is null) make = true;
        if (make)
        {
            uint mode = dx8.Caps!.NPatches ? 5u : 1u;
            GpuBuffer = EnbIndexBufferClass.CreateDevice(dx8, GpuCapacity, mode);
            GpuCursor = 0;
        }
        if (GpuCapacity < (uint)GpuCursor + Count) GpuCursor = 0;
        if (GpuBuffer is { } ring) ring.RefCount++;
        Buffer?.ReleaseRef();
        Buffer = GpuBuffer;
        Offset = GpuCursor;
    }

    /// <summary>00951900: C01498 = 1. When cursor + count passes the capacity the staging buffer is dropped and the
    /// capacity becomes cursor + count (16-bit), at least 5000; with none a new sorting IndexBufferClass of the capacity is
    /// made, cursor 0. The staging buffer gains a reference, the access's old buffer loses one, and the access takes
    /// the staging buffer at the cursor.</summary>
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
            StagingBuffer = EnbIndexBufferClass.CreateSorting(StagingCapacity);
            StagingCursor = 0;
        }
        if (StagingBuffer is { } staging) staging.RefCount++;
        Buffer?.ReleaseRef();
        Buffer = StagingBuffer;
        Offset = StagingCursor;
    }

    /// <summary>EnbDynamicIBLock 009516F0: the buffer gains a reference; type 2 locks its device buffer at first index * 2
    /// for count * 2 bytes with DISCARD (0x2000) when the range starts at 0, else NOOVERWRITE (0x1000), a failure going to
    /// 00921140, which only formats the error text, and leaving no bits; type 3 gives the staging indices from the first index. Other types lock nothing.</summary>
    public readonly Span<ushort> Lock()
    {
        var buffer = Buffer!;
        buffer.RefCount++;
        if (Type == 2)
        {
            uint flags = Offset != 0 ? 0x1000u : 0x2000u;
            buffer.DeviceBuffer!.Lock(Offset * 2, Count * 2, out var bits, flags);
            return System.Runtime.InteropServices.MemoryMarshal.Cast<byte, ushort>(bits);
        }
        if (Type == 3) return buffer.SystemIndices.AsSpan(Offset);
        return [];
    }

    /// <summary>EnbDynamicIBUnlock 00951790: type 2 unlocks the device buffer (a failure goes to 00921140); the buffer loses the reference the lock
    /// took.</summary>
    public readonly void Unlock()
    {
        var buffer = Buffer!;
        if (Type == 2) buffer.DeviceBuffer!.Unlock();
        buffer.ReleaseRef();
    }

    /// <summary>EnbDynamicIBAccessRetire 00951620: the buffer's reference released and +8 cleared; then type 2: C0149E =
    /// 0 and the GPU cursor moves past the range; otherwise C01498 = 0 and the staging cursor moves past it.</summary>
    public void Retire()
    {
        Buffer?.ReleaseRef();
        Buffer = null;
        if (Type == 2)
        {
            GpuInUse = false;
            GpuCursor += Count;
            return;
        }
        StagingInUse = false;
        StagingCursor += Count;
    }

    /// <summary>00951620 again, for the callers whose exception frame runs it.</summary>
    public void Dispose() => Retire();

    /// <summary>EnbDynamicIBReleaseGlobalBuffers 00951670: the ring released, C0149E = 0, capacity 5000, cursor 0;
    /// the staging buffer released, C01498 = 0, its capacity and cursor 0.</summary>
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

    /// <summary>EnbDynamicIBResetCursors 00951A70(all): the staging cursor to 0, and the GPU cursor too with all.</summary>
    public static void ResetCursors(bool all)
    {
        StagingCursor = 0;
        if (all) GpuCursor = 0;
    }
}
