namespace EnbNext.RetailRender;

/// <summary>VertexBufferClass (0x1C): a static buffer is a device vertex buffer (mode 0, vtable 00B11A40), a sorting buffer
/// is CPU memory (mode 1, vtable 00B11A38, layout 0x252, 0x2C bytes a vertex). The statistics counters
/// 00C01420/00C01428/00C0142C are not ported. vt+4: 0094F3E0 (mode 0), 0094F240 (mode 1).</summary>
public sealed class EnbVertexBufferClass : EnbRefCountClass
{
    /// <summary>+0x10: the engine references, the wrapper's stream slots that hold the buffer (0094F010 / 0094F020).</summary>
    public int EngineRefs;

    /// <summary>Add_Engine_Ref 0094F010: +0x10 + 1.</summary>
    public void AddEngineRef() => EngineRefs++;
    /// <summary>Release_Engine_Ref 0094F020: +0x10 - 1.</summary>
    public void ReleaseEngineRef() => EngineRefs--;

    /// <summary>+0x08: 0 device (static), 1 sorting (CPU).</summary>
    public int Mode;
    /// <summary>+0x0C.</summary>
    public ushort VertexCount;
    /// <summary>+0x14.</summary>
    public EnbFVFInfoClass Layout;
    /// <summary>+0x18 in mode 0: the device buffer.</summary>
    public IEnbDX8VertexBuffer? DeviceBuffer;
    /// <summary>+0x18 in mode 1: the vertices in CPU memory.</summary>
    public byte[]? SystemVertices;

    private EnbVertexBufferClass(int mode, ushort count, EnbFVFInfoClass layout)
    {
        Mode = mode; VertexCount = count; Layout = layout;
    }

    /// <summary>0094F330(fvf, count, mode, size) then 0094F800(mode): the device buffer of count × stride bytes, the stride
    /// the FVF's or, with an fvf of 0 (the shader meshes 00A082D0), the size given. As 0094F800
    /// computes them, usage = ((((mode&amp;1)&lt;&lt;3 | mode&amp;4)&lt;&lt;3 | mode&amp;2 | 1)&lt;&lt;3) (mode 0: WRITEONLY 8),
    /// and SOFTWAREPROCESSING 0x10 when the caps byte +0xDC (HWTRANSFORMANDLIGHT) is 0; pool = ~mode &amp; 1
    /// (MANAGED for a static buffer). A failed create (below 0): the age-out 0094B770(5000), 009179E0 (the mesh renderer
    /// 00C07630 invalidated), the call again; a failure then goes to 00921140, which only formats the error text, and
    /// +0x18 stays without a buffer.</summary>
    public static EnbVertexBufferClass CreateStatic(EnbDX8Wrapper dx8, uint fvf, ushort count, uint usage, int size = 0)
    {
        var buffer = new EnbVertexBufferClass(EnbDX8Wrapper.StaticMode, count, new EnbFVFInfoClass(fvf, size));
        if (dx8.Device.CreateVertexBuffer(count * buffer.Layout.Stride, Usage(dx8, usage), buffer.Layout.Fvf, (int)(~usage & 1), out buffer.DeviceBuffer) < 0)
        {
            EnbTextureLoader.AgeOut(5000);
            EnbWW3D.MeshRenderer!.Invalidate();
            dx8.Device.CreateVertexBuffer(count * buffer.Layout.Stride, Usage(dx8, usage), buffer.Layout.Fvf, (int)(~usage & 1), out buffer.DeviceBuffer);
        }
        return buffer;
    }

    /// <summary>0094F190: a sorting buffer, count × 0x2C bytes of CPU memory in the 0x252 layout; no device call.</summary>
    public static EnbVertexBufferClass CreateSorting(ushort count)
    {
        var buffer = new EnbVertexBufferClass(EnbDX8Wrapper.SortingMode, count, new EnbFVFInfoClass(0x252));
        buffer.SystemVertices = new byte[count * 0x2C];
        return buffer;
    }

    /// <summary>0094F0D0: the bytes of vertices firstVertex .. firstVertex + count - 1, at firstVertex × stride (mode 0
    /// through the device buffer's Lock, whose failure goes to 00921140 and leaves no bits; mode 1 the CPU array).</summary>
    public Span<byte> LockWrite(int firstVertex, int count)
    {
        int stride = Mode == EnbDX8Wrapper.SortingMode ? 0x2C : Layout.Stride;
        if (Mode == EnbDX8Wrapper.SortingMode) return SystemVertices.AsSpan(firstVertex * stride, count * stride);
        DeviceBuffer!.Lock(firstVertex * stride, count * stride, out var bits, 0);
        return bits;
    }

    /// <summary>0094F030 (the whole-buffer write lock): mode 0 the device buffer's Lock(0, 0, 0) (a failure goes to
    /// 00921140 and leaves no bits), mode 1 the CPU array; its release 0094F090 is UnlockWrite.</summary>
    public Span<byte> LockWriteAll()
    {
        if (Mode == EnbDX8Wrapper.SortingMode) return SystemVertices.AsSpan();
        DeviceBuffer!.Lock(0, 0, out var bits, 0);
        return bits;
    }

    /// <summary>0094F150 / 0094F090: mode 0 unlocks the device buffer (a failure goes to 00921140, which only formats the
    /// text).</summary>
    public void UnlockWrite()
    {
        if (Mode == EnbDX8Wrapper.StaticMode) DeviceBuffer!.Unlock();
    }

    /// <summary>vt+4, in its order. Mode 0 (0094F3E0): the device buffer (+0x18) released (IUnknown +8, with no test for a
    /// missing one); the statistics (not ported); the FVF info (+0x14) freed. Mode 1 (0094F240): the vertices
    /// (+0x18) freed; the statistics; the FVF info freed.</summary>
    protected override void Destruct()
    {
        if (Mode == EnbDX8Wrapper.SortingMode) SystemVertices = null;
        else
        {
            DeviceBuffer!.Release();
            DeviceBuffer = null;
        }
    }

    // 0094F800 / 009512C0: the D3D usage of a buffer mode.
    internal static uint Usage(EnbDX8Wrapper dx8, uint mode)
        => (((mode & 1) << 3 | mode & 4) << 3 | mode & 2 | 1) << 3 | (dx8.Caps!.HardwareTnL ? 0u : 0x10u);
}
