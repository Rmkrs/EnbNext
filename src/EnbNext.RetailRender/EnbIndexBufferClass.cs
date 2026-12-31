namespace EnbNext.RetailRender;

/// <summary>IndexBufferClass: a device index buffer (mode 0, vtable 00B11A50) or a sorting one in CPU memory (mode 1,
/// vtable 00B11A58). The statistics counters (00C01494/00C01488/00C0148C) are not ported. vt+4: 009513C0 (mode 0),
/// 00951510 (mode 1).</summary>
public sealed class EnbIndexBufferClass : EnbRefCountClass
{
    /// <summary>+0x08: the engine references, the wrapper's index slot holding the buffer (00950E00 / 00950E10).</summary>
    public int EngineRefs;

    /// <summary>Add_Engine_Ref 00950E00: +8 + 1.</summary>
    public void AddEngineRef() => EngineRefs++;
    /// <summary>Release_Engine_Ref 00950E10: +8 - 1.</summary>
    public void ReleaseEngineRef() => EngineRefs--;

    /// <summary>+0x0C.</summary>
    public ushort IndexCount;
    /// <summary>+0x10: 0 device, 1 sorting.</summary>
    public int Mode;
    /// <summary>+0x14 in mode 0.</summary>
    public IEnbDX8IndexBuffer? DeviceBuffer;
    /// <summary>+0x14 in mode 1.</summary>
    public ushort[]? SystemIndices;

    private EnbIndexBufferClass(ushort count, int mode) { IndexCount = count; Mode = mode; }

    /// <summary>009512C0(count, mode): CreateIndexBuffer(count × 2, usage of the mode as 0094F800 computes it,
    /// D3DFMT_INDEX16 0x65, pool ~mode &amp; 1). A failed create (below 0): the age-out 0094B770(5000), 009179E0 (the mesh
    /// renderer 00C07630 invalidated), the call again; a failure then goes to 00921140, which only formats the error text,
    /// and +0x14 stays without a buffer.</summary>
    public static EnbIndexBufferClass CreateDevice(EnbDX8Wrapper dx8, ushort count, uint usage)
    {
        var buffer = new EnbIndexBufferClass(count, EnbDX8Wrapper.StaticMode);
        if (dx8.Device.CreateIndexBuffer(count * 2, EnbVertexBufferClass.Usage(dx8, usage), 0x65, (int)(~usage & 1), out buffer.DeviceBuffer) < 0)
        {
            EnbTextureLoader.AgeOut(5000);
            EnbWW3D.MeshRenderer!.Invalidate();
            dx8.Device.CreateIndexBuffer(count * 2, EnbVertexBufferClass.Usage(dx8, usage), 0x65, (int)(~usage & 1), out buffer.DeviceBuffer);
        }
        return buffer;
    }

    /// <summary>00951490: count indices in CPU memory; no device call.</summary>
    public static EnbIndexBufferClass CreateSorting(ushort count)
        => new(count, EnbDX8Wrapper.SortingMode) { SystemIndices = new ushort[count] };

    /// <summary>00951210: indices first .. first + count - 1 (mode 0: the device buffer's Lock(first × 2, count × 2, 0),
    /// whose failure goes to 00921140, which only formats the text, and leaves no bits).</summary>
    public Span<ushort> Lock(int first, int count)
    {
        if (Mode == EnbDX8Wrapper.SortingMode) return SystemIndices.AsSpan(first, count);
        DeviceBuffer!.Lock(first * 2, count * 2, out var bits, 0);
        return System.Runtime.InteropServices.MemoryMarshal.Cast<byte, ushort>(bits);
    }

    /// <summary>vt+4, in its order. Mode 0 (009513C0): the device buffer (+0x14) released (IUnknown +8, with no test for a
    /// missing one); the statistics (not ported). Mode 1 (00951510): the indices (+0x14) freed; the
    /// statistics.</summary>
    protected override void Destruct()
    {
        if (Mode == EnbDX8Wrapper.SortingMode) SystemIndices = null;
        else
        {
            DeviceBuffer!.Release();
            DeviceBuffer = null;
        }
    }

    /// <summary>00951280: mode 0 unlocks the device buffer (a failure goes to 00921140).</summary>
    public void Unlock()
    {
        if (Mode == EnbDX8Wrapper.StaticMode) DeviceBuffer!.Unlock();
    }
}
