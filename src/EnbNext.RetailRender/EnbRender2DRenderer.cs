using System.Buffers.Binary;
using System.Numerics;
using EnbNext.RetailMath;

namespace EnbNext.RetailRender;

/// <summary>WW3D RectClass as Render2DClass keeps it: +0x0 left, +0x4 top, +0x8 right, +0xC bottom.</summary>
public struct EnbRectClass
{
    public float Left, Top, Right, Bottom;

    public EnbRectClass(float left, float top, float right, float bottom)
    {
        Left = left;
        Top = top;
        Right = right;
        Bottom = bottom;
    }
}

/// <summary>WW3D Render2DClass (0x5B4 bytes, vtable 00B125A8: vt+0 the destructor 0096F920, vt+4 Reset 0096FB80): the 2D
/// quad renderer the sclient debug text object +0x13C4 derives from. +4 / +8 the coordinate scale, +0xC / +0x10 the
/// coordinate offset, +0x14 / +0x18 the biased offset (Update_Bias 0096FDF0), +0x1C the texture, +0x20 the shader, +0x24 the
/// index vector (60 pre-allocated ushorts at +0x3C), +0xB4 the vertex vector (60 Vector2 at +0xCC), +0x2AC the
/// texture-coordinate vector (60 at +0x2C4), +0x4A4 the colour vector (60 dwords at +0x4BC), +0x5AC the hidden byte, +0x5B0
/// the z value. The vectors are retail's DynamicVectorClass over their pre-allocated slots (not owned; vt+8 grows them by
/// 10); the slots are a block of the retail heap here, for the object itself is managed.</summary>
public unsafe class EnbRender2DRenderer
{
    /// <summary>00C07550..00C0755C: Render2DClass's screen rectangle (all 0 from the static initializer 0096F790);
    /// Set_Screen_Resolution 0096FB20 writes it: the DX8 init 009211C0 with (0, 0, 800, 600) at 00921265, the mode set
    /// 00923070 with (0, 0, width, height) at 009230E2.</summary>
    public static EnbRectClass ScreenResolution;

    /// <summary>DAT_00BFAE4F: the half-pixel bias flag Update_Bias reads; 0 in the image until RunClient sets it
    /// (00527125).</summary>
    public static bool BiasEnabled;

    /// <summary>Set_Screen_Resolution 0096FB20 (cdecl): the rectangle copied into 00C07550.</summary>
    public static void SetScreenResolution(in EnbRectClass rect) => ScreenResolution = rect;

    /// <summary>RunClient 00526DE0 at 00527125: `MOV byte ptr [00BFAE4F], 1`, unconditional at startup.</summary>
    public static void EnableBias() => BiasEnabled = true;

    /// <summary>Enable_Alpha 0096FC90(on) (RET 4) on the shader +0x20: on -&gt; (s &amp; ~0x40) | 0xA0 written, then (that &amp;
    /// ~0x4000) | 0x8000; off -&gt; (s &amp; ~0x8000) | 0x4000 written, then its low byte &amp; 0x1F.</summary>
    public void EnableAlpha(bool on)
    {
        uint s = Shader;
        if (on)
        {
            s = (s & ~0x40u) | 0xA0u;
            Shader = s;
            Shader = (s & ~0x4000u) | 0x8000u;
            return;
        }
        s = (s & ~0x8000u) | 0x4000u;
        Shader = s;
        Shader = s & 0xFFFFFF1Fu;
    }

    /// <summary>+4 / +8.</summary>
    public float ScaleX = 1f, ScaleY = 1f;
    /// <summary>+0xC / +0x10.</summary>
    public float OffsetX, OffsetY;
    /// <summary>+0x14 / +0x18 (written first by Update_Bias).</summary>
    public float BiasedOffsetX, BiasedOffsetY;
    /// <summary>+0x1C.</summary>
    public EnbTextureClass? Texture;
    /// <summary>+0x20.</summary>
    public uint Shader;
    /// <summary>+0x24 (vtable 00B125C8).</summary>
    public EnbHeapDynamicVector<ushort> Indices;
    /// <summary>+0xB4 (vtable 00B125B0).</summary>
    public EnbHeapDynamicVector<Vector2> Vertices;
    /// <summary>+0x2AC (vtable 00B125B0).</summary>
    public EnbHeapDynamicVector<Vector2> UVCoordinates;
    /// <summary>+0x4A4 (vtable 00B11D54).</summary>
    public EnbHeapDynamicVector<uint> Colors;
    /// <summary>+0x5AC.</summary>
    public bool IsHidden;
    /// <summary>+0x5B0.</summary>
    public float ZValue;

    /// <summary>The vector constructors 00974350 / 009743A0 (and the colour vector's inline one): the 60 pre-allocated
    /// slots as the block (not owned), VectorMax 60, ActiveCount 0, GrowthStep 10.</summary>
    private static void Preallocated<T>(ref EnbHeapDynamicVector<T> vector, void* slots) where T : unmanaged
    {
        vector.Construct();
        vector.Vector = (T*)slots;
        vector.VectorMax = 0x3C;
    }

    // The four times 60 slots inside the object.
    private struct Slots
    {
        public fixed ushort Indices[0x3C];       // +0x3C
        public fixed float Vertices[2 * 0x3C];   // +0xCC
        public fixed float UVs[2 * 0x3C];        // +0x2C4
        public fixed uint Colors[0x3C];          // +0x4BC
    }

    private Slots* _slots;

    /// <summary>The constructor 0096F7C0(this, texture): scale (1, 1), offset (0, 0), texture none, the shader from
    /// InitializeLineRenderableMaterial 0046C620, the four vectors, hidden 0, z 0, the vtable 00B125A8; then Set_Texture
    /// (the new one referenced, the old one released) and the shader (InitializeLineRenderableMaterial &amp; 0xFFFFA4B7)
    /// | 0x184A7.</summary>
    public EnbRender2DRenderer(EnbTextureClass? texture)
    {
        Shader = EnbLandClass.DefaultShader;
        _slots = EnbRetailHeap.AllocateMemory<Slots>();
        Preallocated(ref Indices, _slots->Indices);
        Preallocated(ref Vertices, _slots->Vertices);
        Preallocated(ref UVCoordinates, _slots->UVs);
        Preallocated(ref Colors, _slots->Colors);
        SetTexture(texture);
        Shader = (EnbLandClass.DefaultShader & 0xFFFFA4B7u) | 0x184A7u;
    }

    /// <summary>Set_Texture inline in 0096F7C0: the new texture's reference + 1, the old one's - 1 (vt+0 at 0), stored.</summary>
    public void SetTexture(EnbTextureClass? texture)
    {
        if (texture is not null) texture.RefCount++;
        Texture?.ReleaseRef();
        Texture = texture;
    }

    /// <summary>The destructor 0096F920 (vt+0): the texture's reference - 1 and none; each vector's block freed when it owns one,
    /// its owned flag and VectorMax 0 (the colours, the UVs, the vertices, then the indices).</summary>
    public virtual void Destruct()
    {
        Texture?.ReleaseRef();
        Texture = null;
        Colors.Destruct();
        UVCoordinates.Destruct();
        Vertices.Destruct();
        Indices.Destruct();
        EnbRetailHeap.FreeMemory(_slots);
        _slots = null;
    }

    /// <summary>Reset 0096FB80 (vt+4): the vertex, UV, colour and index counts 0, then Update_Bias.</summary>
    public virtual void Reset()
    {
        Vertices.ActiveCount = 0;
        UVCoordinates.ActiveCount = 0;
        Colors.ActiveCount = 0;
        Indices.ActiveCount = 0;
        UpdateBias();
    }

    /// <summary>Set_Coordinate_Range 0096FD40(rect) (RET 4): scale x = 2.0 / (r - l), y = -2.0 / (b - t), offset x =
    /// -(scale x * l) - 1.0, y = 1.0 - t * scale y, each stored as a float; then Update_Bias inline.</summary>
    public void SetCoordinateRange(in EnbRectClass range)
    {
        ScaleX = 2f / (range.Right - range.Left);
        ScaleY = -2f / (range.Bottom - range.Top);
        OffsetX = -(ScaleX * range.Left) - 1f;
        OffsetY = 1f - (range.Top * ScaleY);
        UpdateBias();
    }

    /// <summary>Update_Bias 0096FDF0: the biased offset = the offset; with DAT_00BFAE4F, x += -0.5 / ((screen r - l) *
    /// 0.5) and y += -0.5 / ((screen b - t) * -0.5) (the y term stored first, the x sum added first).</summary>
    public void UpdateBias()
    {
        BiasedOffsetX = OffsetX;
        BiasedOffsetY = OffsetY;
        if (!BiasEnabled) return;
        float x = -0.5f / ((ScreenResolution.Right - ScreenResolution.Left) * 0.5f);
        float y = -0.5f / ((ScreenResolution.Bottom - ScreenResolution.Top) * -0.5f);
        BiasedOffsetX = x + BiasedOffsetX;
        BiasedOffsetY = y + BiasedOffsetY;
    }

    /// <summary>Convert_Vert 0096FE80(out, x, y): (x * scale x + biased x, y * scale y + biased y).</summary>
    public Vector2 ConvertVert(float x, float y) =>
        new((x * ScaleX) + BiasedOffsetX, (y * ScaleY) + BiasedOffsetY);

    /// <summary>Internal_Add_Quad_Indices 00970650(start, backfaced): backfaced equal to (0.0 &lt; scale y * scale x)
    /// -&gt; s, s+1, s+2, s+2, s+1, s+3; else s+1, s, s+2, s+1, s+2, s+3, each through the index vector's add (a full
    /// vector that cannot grow gives retail's null, the write faults as retail's does).</summary>
    public void AddQuadIndices(ushort start, bool backfaced)
    {
        bool front = 0f < ScaleY * ScaleX;
        if (backfaced == front)
        {
            AddIndex(start);
            AddIndex((ushort)(start + 1));
            AddIndex((ushort)(start + 2));
            AddIndex((ushort)(start + 2));
            AddIndex((ushort)(start + 1));
            AddIndex((ushort)(start + 3));
            return;
        }
        AddIndex((ushort)(start + 1));
        AddIndex(start);
        AddIndex((ushort)(start + 2));
        AddIndex((ushort)(start + 1));
        AddIndex((ushort)(start + 2));
        AddIndex((ushort)(start + 3));
    }

    private void AddIndex(ushort value)
    {
        int slot = Indices.UninitializedAdd();
        Indices[slot] = value;
    }

    /// <summary>Render 009721E0 (fastcall): nothing with no indices (+0x34) or hidden
    /// (+0x5AC). The view (cache 00BFFE8C, or the identity on 0x80000) and the device projection (vt+0x98(3), call count +
    /// 1) saved; GetDisplayModeInfo 009178F0 and the viewport (0, 0, width, height, 0, 1.0) through 00924E00; the shader
    /// +0x20 (00BBB034 or a change marks 0x8000), stage 0's texture +0x1C (referenced, the old released, 0x40), the
    /// material preset 0 (00930F60(0), set then its reference released); the identity world (0x40001) and view
    /// (0x80002) and the identity projection (C00630 / C005B0 = 0, vt+0x94); a dynamic VB (type 2, FVF 0x252, the vertex
    /// count): per vertex (x, y, z +0x5B0), the colour, the UV; a dynamic IB (type 2, the index count) the indices;
    /// 00924F60(vb), 00924FF0(ib, 0); EnbDX8DrawTriangleList 00925460(0, indices / 3, 0, vertices); the saved view
    /// written back (dirty &amp; ~0x80000 | 2), the saved projection sent (vt+0x94); the IB access retired, then the
    /// VB access.</summary>
    public void Render()
    {
        if (Indices.ActiveCount == 0 || IsHidden) return;
        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        Matrix4x4 savedView = (dx8.Dirty & EnbDX8DirtyMask.ViewIdentity) != 0 ? Matrix4x4.Identity : dx8.View;
        Matrix4x4 savedProjection = dx8.GetDeviceTransform(3);
        dx8.Device.SetViewport(new EnbDX8Viewport
        {
            X = 0, Y = 0, Width = (uint)dx8.DisplayWidth, Height = (uint)dx8.DisplayHeight, MinZ = 0f, MaxZ = 1f,
        });
        dx8.CountDeviceCall();
        dx8.SetShader(Shader);
        dx8.SetTexture(0, Texture);
        var material = EnbVertexMaterialPresets.Get(0);
        dx8.SetMaterial(material);
        material.ReleaseRef();
        dx8.SetWorldIdentity();
        dx8.SetViewIdentity();
        dx8.SetTransformCached(3, Matrix4x4.Identity);
        int vertices = Vertices.ActiveCount;
        var vb = new EnbDynamicVBAccess(dx8, 2, 0x252, unchecked((ushort)vertices));
        var dest = vb.Lock();
        const int Stride = EnbDynamicVBAccess.StagingStride;
        for (int i = 0; i < vertices; i++)
        {
            var at = dest.Slice(i * Stride, Stride);
            var p = Vertices[i];
            BinaryPrimitives.WriteSingleLittleEndian(at, p.X);
            BinaryPrimitives.WriteSingleLittleEndian(at[4..], p.Y);
            BinaryPrimitives.WriteSingleLittleEndian(at[8..], ZValue);
            BinaryPrimitives.WriteUInt32LittleEndian(at[0x18..], Colors[i]);
            var uv = UVCoordinates[i];
            BinaryPrimitives.WriteSingleLittleEndian(at[0x1C..], uv.X);
            BinaryPrimitives.WriteSingleLittleEndian(at[0x20..], uv.Y);
        }
        vb.Unlock();
        int count = Indices.ActiveCount;
        var ib = new EnbDynamicIBAccess(dx8, 2, unchecked((ushort)count));
        Indices.All[..count].CopyTo(ib.Lock());
        ib.Unlock();
        dx8.SetDynamicVertexBuffer(vb);
        dx8.SetDynamicIndexBuffer(ib, 0);
        dx8.DrawTriangleList(0, count / 3, 0, vertices);
        dx8.SetViewTransform(savedView);
        dx8.SetTransformCached(3, Matrix4x4.Transpose(savedProjection));
        ib.Retire();
        vb.Retire();
    }
}
