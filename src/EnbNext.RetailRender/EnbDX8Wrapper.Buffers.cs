namespace EnbNext.RetailRender;

/// <summary>The buffer slots as retail holds them: 00BFFEE0[2] the stream VertexBufferClass objects and 00BFFEE8 the
/// IndexBufferClass, each with a reference and an engine reference while bound. The wrapper keeps each object's device
/// buffer, stride and FVF beside it for the device calls (ApplyDirtyState), as before.</summary>
public sealed partial class EnbDX8Wrapper
{
    private readonly EnbVertexBufferClass?[] _streamClasses = new EnbVertexBufferClass?[2];

    /// <summary>00BFFEE0[stream]: the VertexBufferClass bound on the stream, or none (also none after a bind of a bare
    /// device buffer).</summary>
    public EnbVertexBufferClass? StreamClass(int stream) => _streamClasses[stream];
    /// <summary>00BFFEE8: the IndexBufferClass bound, or none (also none after a bind of a bare device buffer).</summary>
    public EnbIndexBufferClass? IndexClass { get; private set; }

    /// <summary>00924E20(vb, stream): 00BFFED8 (both words) = 0; the old stream object's engine reference released
    /// (0094F020); vb gains a reference, the old one loses one; 00BFFEE0[stream] = vb; vb: its engine reference
    /// (0094F010) and the mode 00BFFECC[stream] = vb +8; none: mode 4; dirty |= 0x10000.</summary>
    public void SetVertexBuffer(EnbVertexBufferClass? vb, int stream)
    {
        DynamicBaseVertex = 0;
        DynamicLength = 0;
        var old = _streamClasses[stream];
        old?.ReleaseEngineRef();
        if (vb is not null) vb.RefCount++;
        old?.ReleaseRef();
        _streamClasses[stream] = vb;
        if (vb is not null)
        {
            vb.AddEngineRef();
            _streamModes[stream] = vb.Mode;
            BindStreamDevice(stream, vb, vb.VertexCount);
        }
        else
        {
            _streamModes[stream] = NoBufferMode;
            BindStreamDevice(stream, null, 0);
        }
        Dirty |= EnbDX8DirtyMask.VertexBuffer;
    }

    /// <summary>00924EC0(ib, base): 00BFFEDC = 0; the old object's engine reference released (00950E10); ib gains a
    /// reference, the old one loses one; 00BFFEE8 = ib; 00BFFEEC = base; ib: its engine reference (00950E00) and the mode
    /// 00BFFED4 = ib +0x10; none: mode 4; dirty |= 0x20000.</summary>
    public void SetIndexBuffer(EnbIndexBufferClass? ib, ushort baseIndex)
    {
        IndexStart = 0;
        var old = IndexClass;
        old?.ReleaseEngineRef();
        if (ib is not null) ib.RefCount++;
        old?.ReleaseRef();
        IndexClass = ib;
        IndexBaseVertex = baseIndex;
        if (ib is not null)
        {
            ib.AddEngineRef();
            IndexMode = ib.Mode;
            IndexBuffer = ib.DeviceBuffer;
        }
        else
        {
            IndexMode = NoBufferMode;
            IndexBuffer = null;
        }
        Dirty |= EnbDX8DirtyMask.IndexBuffer;
    }

    /// <summary>00924F60(access): stream 1 cleared through 00924E20(0, 1); stream 0's engine reference released; the mode
    /// 00BFFECC = access +4 (its type); 00BFFED8 = (access +0xA first vertex, access +8 count); the access's buffer gains a
    /// reference, the old one loses one; 00BFFEE0 = it, with its engine reference; dirty |= 0x30000. The values are copied:
    /// the address of the access is not kept.</summary>
    public void SetDynamicVertexBuffer(in EnbDynamicVBAccess access)
    {
        SetVertexBuffer((EnbVertexBufferClass?)null, 1);
        var old = _streamClasses[0];
        old?.ReleaseEngineRef();
        _streamModes[0] = access.Type;
        DynamicBaseVertex = access.Offset;
        DynamicLength = access.Count;
        var vb = access.Buffer;
        if (vb is not null) vb.RefCount++;
        old?.ReleaseRef();
        _streamClasses[0] = vb;
        vb!.AddEngineRef();
        BindStreamDevice(0, vb, access.Count);
        Dirty |= EnbDX8DirtyMask.VertexBuffer | EnbDX8DirtyMask.IndexBuffer;
    }

    /// <summary>00924FF0(access, base): the old index object's engine reference released; 00BFFEEC = base; the mode
    /// 00BFFED4 = access +0 (its type); 00BFFEDC = access +6 (first index); the access's buffer gains a reference, the old
    /// one loses one; 00BFFEE8 = it, with its engine reference; dirty |= 0x20000. The values are copied: the address of the
    /// access is not kept.</summary>
    public void SetDynamicIndexBuffer(in EnbDynamicIBAccess access, ushort baseIndex)
    {
        var old = IndexClass;
        old?.ReleaseEngineRef();
        IndexBaseVertex = baseIndex;
        IndexMode = access.Type;
        IndexStart = access.Offset;
        var ib = access.Buffer;
        if (ib is not null) ib.RefCount++;
        old?.ReleaseRef();
        IndexClass = ib;
        ib!.AddEngineRef();
        IndexBuffer = ib.DeviceBuffer;
        Dirty |= EnbDX8DirtyMask.IndexBuffer;
    }

    // The device-side copy of a stream object: its device buffer, stride and FVF (VertexBufferClass +0x18 / +0x14), and
    // for stream 0 the FVF and vertex count the draw reads.
    private void BindStreamDevice(int stream, EnbVertexBufferClass? vb, int vertexCount)
    {
        _streamBuffers[stream] = vb?.DeviceBuffer;
        _streamStrides[stream] = vb?.Layout.Stride ?? 0;
        _streamFvfs[stream] = vb?.Layout.Fvf ?? 0;
        if (stream == 0)
        {
            VertexFvf = _streamFvfs[0];
            VertexCount = vertexCount;
        }
    }

    // A bind of a bare device buffer: the slot's object (if any) loses its engine reference and its reference.
    private void DropStreamClass(int stream)
    {
        if (_streamClasses[stream] is not { } old) return;
        old.ReleaseEngineRef();
        old.ReleaseRef();
        _streamClasses[stream] = null;
    }

    private void DropIndexClass()
    {
        if (IndexClass is not { } old) return;
        old.ReleaseEngineRef();
        old.ReleaseRef();
        IndexClass = null;
    }
}
