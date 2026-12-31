using System.Numerics;

namespace EnbNext.RetailRender;

/// <summary>Retail's DX8 wrapper state: the shadow slots its setters write and the dirty mask EnbDX8ApplyDirtyState
/// 009254A0 sends from. One per device; retail's globals are its fields. A setter writes its slot and sets its bit
/// only: nothing here reaches the device.</summary>
public sealed partial class EnbDX8Wrapper(IEnbDX8Device device)
{
    /// <summary>Buffer modes, the buffer's own type (VB +8, IB +0x10, dynamic access +4): 0 static DX8, 1 static sorting
    /// (CPU; VB 0094F190, IB 00951490), 2 dynamic DX8, 3 dynamic sorting. 009254A0 binds 0/2; 009252A0 draws 0/2 and stages
    /// 1/3.</summary>
    public const int StaticMode = 0, SortingMode = 1, DynamicMode = 2, DynamicSortingMode = 3;
    /// <summary>The mode of a null vertex stream or index buffer (00924E20 / 00924EC0).</summary>
    public const int NoBufferMode = 4;
    /// <summary>Kept for the index-buffer spelling used before.</summary>
    public const int NoIndexBufferMode = NoBufferMode;

    /// <summary>DAT_00C00660: the device; the device create 00921EF0 replaces it with the one CreateDevice made.</summary>
    public IEnbDX8Device Device { get; private set; } = device;
    /// <summary>The bits still to apply.</summary>
    public EnbDX8DirtyMask Dirty { get; set; }

    // 00BFFEE0[n] stream buffers, 00BFFECC[n] their modes; the FVF layout and vertex count of stream 0 (VertexBufferClass
    // +0x14 [0] FVF / [1] stride, +0xC vertex count).
    private readonly IEnbDX8VertexBuffer?[] _streamBuffers = new IEnbDX8VertexBuffer?[2];
    private readonly int[] _streamModes = [NoBufferMode, NoBufferMode];
    private readonly int[] _streamStrides = new int[2];
    private readonly uint[] _streamFvfs = new uint[2];
    public IEnbDX8VertexBuffer? StreamBuffer(int stream) => _streamBuffers[stream];
    public int StreamMode(int stream) => _streamModes[stream];
    public int StreamStride(int stream) => _streamStrides[stream];
    public uint VertexFvf { get; private set; }
    public int VertexCount { get; private set; }
    /// <summary>00BFFED8: the dynamic range's base vertex (low 16) and length (high 16).</summary>
    public ushort DynamicBaseVertex { get; private set; }
    public ushort DynamicLength { get; private set; }
    /// <summary>00BFFEE8 index buffer, 00BFFED4 its mode, 00BFFEEC base vertex (low 16), 00BFFEDC start index.</summary>
    public IEnbDX8IndexBuffer? IndexBuffer { get; private set; }
    public int IndexMode { get; private set; } = NoBufferMode;
    public ushort IndexBaseVertex { get; private set; }
    public int IndexStart { get; private set; }
    /// <summary>00BFFE4C world, 00BFFE8C view (full D3DMATRIX, translation in row 4).</summary>
    public Matrix4x4 World { get; private set; } = Matrix4x4.Identity;
    public Matrix4x4 View { get; private set; } = Matrix4x4.Identity;
    // 00BFFCA8 + 0x68*i lights, 00BFFE48[i] their enables.
    private readonly EnbDX8Light[] _lights = new EnbDX8Light[4];
    private readonly bool[] _lightEnabled = new bool[4];
    public EnbDX8Light Light(int index) => _lights[index];
    public bool LightEnabled(int index) => _lightEnabled[index];

    /// <summary>00924E20's slot writes for a bare device buffer (no VertexBufferClass: the slot's object, if any, loses
    /// its engine reference and its reference): the buffer in its mode on a stream; a null one has mode 4; base 00BFFED8
    /// = 0.</summary>
    public void SetVertexBuffer(IEnbDX8VertexBuffer? buffer, int stream, int stride, uint fvf, int vertexCount = 0, int mode = StaticMode)
    {
        DropStreamClass(stream);
        _streamBuffers[stream] = buffer; _streamModes[stream] = buffer is null ? NoBufferMode : mode; _streamStrides[stream] = stride;
        _streamFvfs[stream] = fvf;
        if (stream == 0) { VertexFvf = fvf; VertexCount = vertexCount; }
        DynamicBaseVertex = 0; DynamicLength = 0;
        Dirty |= EnbDX8DirtyMask.VertexBuffer;
    }

    /// <summary>00924F60's slot writes for a bare device buffer (no access object; the slots' objects are dropped): a
    /// range of a dynamic vertex buffer in its mode (2 DX8, 3 sorting; base vertex low 16, length high 16 of 00BFFED8);
    /// stream 1 is cleared as 00924E20(0, 1) does; vertex and index buffer bits.</summary>
    public void SetDynamicVertexBuffer(IEnbDX8VertexBuffer buffer, int stride, uint fvf, int baseVertex, int length, int mode = DynamicMode)
    {
        DropStreamClass(0);
        DropStreamClass(1);
        _streamBuffers[0] = buffer; _streamModes[0] = mode; _streamStrides[0] = stride; _streamFvfs[0] = fvf; VertexFvf = fvf; VertexCount = length;
        DynamicBaseVertex = checked((ushort)baseVertex); DynamicLength = checked((ushort)length);
        _streamBuffers[1] = null; _streamModes[1] = NoBufferMode; _streamStrides[1] = 0; _streamFvfs[1] = 0;
        Dirty |= EnbDX8DirtyMask.VertexBuffer | EnbDX8DirtyMask.IndexBuffer;
    }

    /// <summary>00924EC0's slot writes for a bare device buffer (the slot's object, if any, is dropped): an index buffer in
    /// its mode (a null one has mode 4); start 00BFFEDC = 0.</summary>
    public void SetIndexBuffer(IEnbDX8IndexBuffer? buffer, ushort baseVertex, int mode = StaticMode)
    {
        DropIndexClass();
        IndexBuffer = buffer; IndexMode = buffer is null ? NoBufferMode : mode; IndexBaseVertex = baseVertex; IndexStart = 0;
        Dirty |= EnbDX8DirtyMask.IndexBuffer;
    }

    /// <summary>00924FF0's slot writes for a bare device buffer (the slot's object, if any, is dropped): a range of a
    /// dynamic index buffer in its mode, the start index as the access's +6.</summary>
    public void SetDynamicIndexBuffer(IEnbDX8IndexBuffer buffer, ushort baseVertex, int startIndex, int mode = DynamicMode)
    {
        DropIndexClass();
        IndexBuffer = buffer; IndexMode = mode; IndexBaseVertex = baseVertex; IndexStart = startIndex;
        Dirty |= EnbDX8DirtyMask.IndexBuffer;
    }

    /// <summary>0097A230 (task +0x98): the base vertex of the next draw.</summary>
    public void SetBaseVertex(ushort baseVertex)
    {
        IndexBaseVertex = baseVertex;
        Dirty |= EnbDX8DirtyMask.IndexBuffer;
    }

    /// <summary>A non-identity world (0097A230): bit 1, identity bit cleared.</summary>
    public void SetWorldTransform(in Matrix4x4 world)
    {
        World = world;
        Dirty = (Dirty | EnbDX8DirtyMask.World) & ~EnbDX8DirtyMask.WorldIdentity;
    }

    /// <summary>The identity world (0097A230 flag 0x400): nothing when the world is already identity (0x40000 set);
    /// otherwise the identity and 0x40001.</summary>
    public void SetWorldIdentity()
    {
        if ((Dirty & EnbDX8DirtyMask.WorldIdentity) != 0) return;
        World = Matrix4x4.Identity;
        Dirty |= EnbDX8DirtyMask.World | EnbDX8DirtyMask.WorldIdentity;
    }

    /// <summary>The identity view written inline (0096C890): nothing when the view is already identity (0x80000 set);
    /// otherwise the identity and 0x80002.</summary>
    public void SetViewIdentity()
    {
        if ((Dirty & EnbDX8DirtyMask.ViewIdentity) != 0) return;
        View = Matrix4x4.Identity;
        Dirty |= EnbDX8DirtyMask.View | EnbDX8DirtyMask.ViewIdentity;
    }

    /// <summary>0096C890's restore: the world cache 00BFFE4C and the view cache 00BFFE8C written back, then dirty =
    /// (dirty &amp; 0xFFF3FFFF) | 3 (both identity bits cleared, both matrices to send).</summary>
    public void RestoreWorldAndView(in Matrix4x4 world, in Matrix4x4 view)
    {
        View = view;
        World = world;
        Dirty = (Dirty & ~(EnbDX8DirtyMask.WorldIdentity | EnbDX8DirtyMask.ViewIdentity)) | EnbDX8DirtyMask.World | EnbDX8DirtyMask.View;
    }

    /// <summary>009322F0: the view; identity bit cleared.</summary>
    public void SetViewTransform(in Matrix4x4 view)
    {
        View = view;
        Dirty = (Dirty | EnbDX8DirtyMask.View) & ~EnbDX8DirtyMask.ViewIdentity;
    }

    /// <summary>A light slot (written by Set_Light_Environment 00926460): a light enables it, none disables it.</summary>
    public void SetLight(int index, in EnbDX8Light? light)
    {
        if (light is { } value) _lights[index] = value;
        _lightEnabled[index] = light is not null;
        Dirty |= (EnbDX8DirtyMask)(4u << index);
    }

    // What the device last took: the world 00BFEFB8, the view 00BFB038 and each light's enable 00BFAEF8[i].
    private Matrix4x4? _appliedWorld, _appliedView;
    private readonly bool[] _appliedLightEnabled = new bool[4];

    /// <summary>EnbDX8CachedTextureStage0[s]: the texture each stage is to use (written inline by 0097A230).</summary>
    public object?[] CachedTextures = new object?[8];
    /// <summary>EnbDX8CachedMaterial: the vertex material to use (written inline by 0097A230).</summary>
    public object? CachedMaterial;
    /// <summary>00BFAEFC[s]: the texture each stage last applied (written by the texture apply, TextureClass vt+0x10 /
    /// 0094CA30; 0094C040 clears it).</summary>
    public IEnbDX8BaseTexture?[] AppliedTextures = new IEnbDX8BaseTexture?[8];
    /// <summary>DAT_00C006A0: the caps object (made by the device create 00921EF0). Its readers use it without a null test
    /// as retail does, except where retail tests that it exists.</summary>
    public EnbDX8Caps? Caps;

    /// <summary>0097A230 (inline): a changed texture is referenced (+4 + 1), the stage's old one released (vt+0 at 0),
    /// the new one stored and its stage's bit 0x40 &lt;&lt; stage set.</summary>
    public void SetTexture(int stage, object? texture)
    {
        if (ReferenceEquals(CachedTextures[stage], texture)) return;
        (texture as EnbRefCountClass)?.AddRef();
        (CachedTextures[stage] as EnbRefCountClass)?.ReleaseRef();
        CachedTextures[stage] = texture;
        Dirty |= (EnbDX8DirtyMask)(0x40u << stage);
    }

    /// <summary>0097A230 (inline): a changed vertex material is referenced, the old one released, the new one stored and
    /// bit 0x4000 set.</summary>
    public void SetMaterial(object? material)
    {
        if (ReferenceEquals(CachedMaterial, material)) return;
        (material as EnbRefCountClass)?.AddRef();
        (CachedMaterial as EnbRefCountClass)?.ReleaseRef();
        CachedMaterial = material;
        Dirty |= EnbDX8DirtyMask.Material;
    }

    /// <summary>00BBAF00: the default material 00930C10 sends (Diffuse and Ambient 1.0, Specular and Emissive 0.0, Power 1.0).</summary>
    private static readonly EnbDX8Material DefaultMaterial = new() { Diffuse = Vector4.One, Ambient = Vector4.One, Power = 1f };

    /// <summary>0094C040: a stage with no texture: when it has an applied one, that one is released and the stage set to
    /// none on the device, the call count and C0068C + 1.</summary>
    private void ApplyNullTexture(int stage)
    {
        if (AppliedTextures[stage] is not { } applied) return;
        applied.Release(); // 0094C053
        AppliedTextures[stage] = null;
        Device.SetTexture(stage, null);
        CountSetTexture(); // 0094C072..0094C085
    }

    /// <summary>EnbVertexMaterialApply 00930910: C0067C + 1, the D3DMATERIAL8 at vm+0x08 (device vt+0xA8, every call) and the call
    /// count + 1, then through the render-state cache 0x89 = the lighting byte (+0x60), 0x93 = emissive source (+0x10), 0x91 =
    /// diffuse source (+0x18), 0x94 = ambient source (+0x14); 0x92 is not set. Per stage 0..7 with no mapper (+0x20[i]): 0x0B = the
    /// UV source (+0x40[i]) through the stage cache and 0x18 = 0 (009217E0); with one, the mapper's vt+0x14
    /// Apply(+0x40[i]).</summary>
    public void ApplyVertexMaterial(EnbVertexMaterialClass vm)
    {
        C0067C++; // 00930917..00930926, before the device call
        Device.SetMaterial(vm.Material);
        CallCount++;
        SetRenderState(0x89, vm.Lighting ? 1u : 0u);
        SetRenderState(0x93, (uint)vm.EmissiveSource);
        SetRenderState(0x91, (uint)vm.DiffuseSource);
        SetRenderState(0x94, (uint)vm.AmbientSource);
        for (int stage = 0; stage < 8; stage++)
        {
            if (vm.Mappers[stage] is { } mapper)
            {
                mapper.Apply(this, vm.UVSources[stage]);
                continue;
            }
            SetStageStateCached(stage, 0x0B, (uint)vm.UVSources[stage]);
            SetTextureStageState(stage, 0x18, 0);
        }
    }

    /// <summary>00930C10: no vertex material: render state 0x89 to 0, C0067C + 1, the default material 00BBAF00 (call count +
    /// 1), render states 0x93,
    /// 0x91 and 0x94 to 0 (all through the render-state cache), then for stages 0..7 state 0x0B to the stage index through
    /// the stage cache 00BFF024 + stage*0x80 and state 0x18 to 0 (009217E0).</summary>
    private void ApplyNullMaterial()
    {
        SetRenderState(0x89, 0);
        C0067C++; // 00930C96..00930CA1
        Device.SetMaterial(DefaultMaterial);
        CallCount++;
        SetRenderState(0x93, 0);
        SetRenderState(0x91, 0);
        SetRenderState(0x94, 0);
        for (int stage = 0; stage < 8; stage++)
        {
            SetStageStateCached(stage, 0x0B, (uint)stage);
            SetTextureStageState(stage, 0x18, 0);
        }
    }

    /// <summary>009254A0: sends the dirty slots to the device in retail's order (shader, textures, material, lights,
    /// world, view, vertex buffer, index buffer), then keeps only the identity bits. A set texture applies itself
    /// (TextureClass vt+0x10 0094BC80).</summary>
    public void ApplyDirtyState()
    {
        var dirty = Dirty;
        if (dirty == 0) return;
        if ((dirty & EnbDX8DirtyMask.Shader) != 0) ApplyShader();
        for (int stage = 0; stage < 8; stage++)
        {
            if (((uint)dirty & (0x40u << stage)) == 0 || stage >= Caps!.MaxTextureStages) continue;
            if (CachedTextures[stage] is { } texture) ((EnbTextureClass)texture).Apply(stage);
            else ApplyNullTexture(stage);
        }
        if ((dirty & EnbDX8DirtyMask.Material) != 0)
        {
            if (CachedMaterial is null) ApplyNullMaterial();
            else ApplyVertexMaterial((EnbVertexMaterialClass)CachedMaterial);
        }
        for (int i = 0; i < 4; i++)
        {
            if (((uint)dirty & (4u << i)) == 0) continue;
            // The light slots: C00688 + 1 before each device call, the call count + 1 after each.
            if (!_lightEnabled[i])
            {
                if (_appliedLightEnabled[i])
                {
                    C00688++;
                    _appliedLightEnabled[i] = false;
                    Device.LightEnable(i, false);
                    CallCount++;
                }
                continue;
            }
            C00688++;
            Device.SetLight(i, _lights[i]);
            CallCount++;
            Device.LightEnable(i, true);
            _appliedLightEnabled[i] = true;
            CallCount++;
        }
        // 008DEEC0: all 16 floats compared exactly; a changed matrix: C00678 + 1, SetTransform (+0x94), the call count + 1.
        if ((dirty & EnbDX8DirtyMask.World) != 0 && _appliedWorld != World)
        {
            var world = World;
            _appliedWorld = world;
            C00678++;
            Device.SetTransform(0x100, world);
            CallCount++;
        }
        if ((dirty & EnbDX8DirtyMask.View) != 0 && _appliedView != View)
        {
            var view = View;
            _appliedView = view;
            C00678++;
            Device.SetTransform(2, view);
            CallCount++;
        }
        if ((dirty & EnbDX8DirtyMask.VertexBuffer) != 0)
            for (int stream = 0; stream < 2; stream++)
            {
                if (_streamBuffers[stream] is not { } buffer)
                {
                    Device.SetStreamSource(stream, null, 0);
                    CallCount++;
                    C00680++;
                    continue;
                }
                if (_streamModes[stream] is not (StaticMode or DynamicMode)) continue;
                Device.SetStreamSource(stream, buffer, _streamStrides[stream]);
                CallCount++;
                C00680++;
                if (_streamFvfs[stream] != 0)
                {
                    Device.SetVertexShader(_streamFvfs[stream]);
                    CallCount++;
                }
            }
        if ((dirty & EnbDX8DirtyMask.IndexBuffer) != 0)
        {
            if (IndexBuffer is null) { Device.SetIndices(null, 0); CallCount++; C00684++; }
            else if (IndexMode is StaticMode or DynamicMode)
            {
                Device.SetIndices(IndexBuffer, DynamicBaseVertex + IndexBaseVertex);
                CallCount++;
                C00684++;
            }
        }
        Dirty = dirty & (EnbDX8DirtyMask.WorldIdentity | EnbDX8DirtyMask.ViewIdentity);
    }

    /// <summary>00BB9C40: the device is present (009252A0 draws only then).</summary>
    public bool DevicePresent { get; set; } = true;
    /// <summary>00BFAE75: the debug flag that validates the device before each draw.</summary>
    public bool ValidateBeforeDraw { get; set; }

    /// <summary>009252A0: applies the dirty state, then (device present) draws the indexed range. Vertex and index buffers
    /// both DX8 (modes 0/2) draw; both sorting (1/3) draw through the staging path 00925070 (DrawStaged); any other pair
    /// draws nothing. A vertex count below 3 is taken from the bound buffer (minimum vertex 0). The DX8 draw: 00993260(the
    /// low 16 of the primitive and vertex counts), C00698 + 1, DrawIndexedPrimitive (+0x11C), the call count +
    /// 1.</summary>
    public void DrawIndexed(int type, int startIndex, int primitiveCount, int minVertex, int numVertices)
    {
        ApplyDirtyState();
        if (!DevicePresent) return;
        if (ValidateBeforeDraw) Device.ValidateDevice();
        int vertexMode = _streamModes[0], indexMode = IndexMode;
        bool dx8Vertex = vertexMode is StaticMode or DynamicMode, dx8Index = indexMode is StaticMode or DynamicMode;
        bool sortingVertex = vertexMode is SortingMode or DynamicSortingMode, sortingIndex = indexMode is SortingMode or DynamicSortingMode;
        if (!(dx8Vertex && dx8Index) && !(sortingVertex && sortingIndex)) return;
        if ((ushort)numVertices < 3)
        {
            minVertex = 0;
            numVertices = vertexMode is StaticMode or SortingMode
                ? (ushort)VertexCount - DynamicBaseVertex - IndexBaseVertex
                : DynamicLength;
        }
        if (sortingVertex) { DrawStaged(startIndex, primitiveCount, minVertex, numVertices, type); return; }
        RecordDrawStatistics((ushort)primitiveCount, (ushort)numVertices);
        C00698++;
        // 009252A0 adds the two index-start terms as 16-bit values, each truncated on its own.
        Device.DrawIndexedPrimitive(type, minVertex, numVertices, (ushort)IndexStart + (ushort)startIndex, primitiveCount);
        CallCount++;
    }

    /// <summary>00925070, called by 009252A0 as (type, startIndex, primitiveCount, minVertex, numVertices): a dynamic VB
    /// access (00950710: type 2, FVF 0x252, the low 16 of the vertex count) locked (00950BB0) and filled with count * 0x2C
    /// bytes of the stream-0 buffer's CPU vertices (00BFFEE0 +0x18) from vertex 00BFFEEC + 00BFFED8 + minVertex (each low 16),
    /// unlocked (00950C70); device vt+0x14C SetStreamSource(0, the access buffer's device buffer, 0x2C), and vt+0x130
    /// SetVertexShader with the FVF word of 00C01430 (0x252, never 0). A dynamic IB access (009515E0: type 2, 3 * primitives
    /// for type 4, primitives + 2 for types 5 / 6, else 0; low 16) locked (009516F0) and filled from the bound IB's CPU
    /// indices (00BFFEE8 +0x14) at 00BFFEDC + startIndex (each low 16), each index less minVertex, the 16-bit counter compared
    /// with the 32-bit count; unlocked (00951790); vt+0x154 SetIndices(its device buffer, the VB access's first vertex);
    /// vt+0x11C DrawIndexedPrimitive(4 whatever the type, 0, the vertex count, the IB access's first index, the low 16 of the
    /// primitive count); the IB access retired (00951620), then the VB access (00950750). EnbDX8CallCount + 1 after each
    /// device call; C00680 + 1 after the vertex shader, C00684 and C00698 + 1 after SetIndices, and after the draw
    /// 00993260(the low 16 of the primitive count, the vertex count).</summary>
    private void DrawStaged(int startIndex, int primitiveCount, int minVertex, int numVertices, int type)
    {
        ushort vertexCount = (ushort)numVertices;
        var vb = new EnbDynamicVBAccess(this, 2, 0x252, vertexCount);
        var dest = vb.Lock();
        var source = StreamClass(0)!.SystemVertices!;
        int first = IndexBaseVertex + DynamicBaseVertex + (ushort)minVertex;
        int bytes = vertexCount * EnbDynamicVBAccess.StagingStride;
        source.AsSpan(first * EnbDynamicVBAccess.StagingStride, bytes).CopyTo(dest);
        vb.Unlock();
        Device.SetStreamSource(0, vb.Buffer!.DeviceBuffer, EnbDynamicVBAccess.StagingStride);
        CallCount++;
        Device.SetVertexShader(0x252);
        CallCount++;
        C00680++;
        ushort primitives = (ushort)primitiveCount;
        uint count = type switch { 4 => primitives * 3u, 5 or 6 => primitives + 2u, _ => 0u };
        var ib = new EnbDynamicIBAccess(this, 2, (ushort)count);
        var target = ib.Lock();
        var indices = IndexClass!.SystemIndices!;
        int at = (ushort)IndexStart + (ushort)startIndex, to = 0;
        for (ushort i = 0; i < count; i++) target[to++] = (ushort)(indices[at++] - minVertex);
        ib.Unlock();
        Device.SetIndices(ib.Buffer!.DeviceBuffer, vb.Offset);
        CallCount++;
        C00684++;
        C00698++;
        Device.DrawIndexedPrimitive(4, 0, vertexCount, ib.Offset, primitives);
        CallCount++;
        RecordDrawStatistics(primitives, vertexCount);
        ib.Retire();
        vb.Retire();
    }

    /// <summary>00925460: a triangle list (D3DPT_TRIANGLELIST 4).</summary>
    public void DrawTriangleList(int startIndex, int primitiveCount, int minVertex, int numVertices)
        => DrawIndexed(4, startIndex, primitiveCount, minVertex, numVertices);

    /// <summary>00925480: a triangle strip (D3DPT_TRIANGLESTRIP 5).</summary>
    public void DrawTriangleStrip(int startIndex, int primitiveCount, int minVertex, int numVertices)
        => DrawIndexed(5, startIndex, primitiveCount, minVertex, numVertices);
}
