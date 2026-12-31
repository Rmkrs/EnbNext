using System.Buffers.Binary;
using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>MainView's full-screen tinted quad 00510D40 (00930F60 / 0093B300 /, 00930ED0).</summary>
public sealed partial class EnbMainView
{
    /// <summary>DAT_00C01134: the shader 0093B300 initializes (0x84433); nothing else writes it.</summary>
    public const uint ShaderC01134 = 0x84433;
    /// <summary>The quad's y values: 00AE7240 (1.0) and 00AE784C (-1.0), client.exe values.</summary>
    public static readonly float YAE7240 = Bits(0x3F800000), YAE784C = Bits(0xBF800000);

    /// <summary>00510D40(colour) (RET 4; colour = three floats r, g, b). In the asm order: the view saved (the cache
    /// 00BFFE8C, the identity while dirty 0x80000); the device projection read (vt+0x98(3), call count + 1); the shader
    /// C01134 | 7 (dirty 0x8000 when it differs or 00BBB034); the vertex material 00930F60(0) as the cached material
    /// (dirty 0x4000 when it differs) and its handed-out reference released; world = identity (dirty &amp; ~0x40000 | 1),
    /// view = identity (dirty &amp; ~0x80000 | 2), projection identity through the cached SetTransform(3) (C00630 = C005B0
    /// = 0, device vt+0x94, call count + 1). The colour under FLDCW chop: a = 0.0 * 255.0, b, g, r each * 255.0 (float
    /// products) stored by FISTP and packed b | a &lt;&lt; 24 | r &lt;&lt; 16 | g &lt;&lt; 8, unmasked. A dynamic VB
    /// (00950710: type 2, FVF 0x252, 4 vertices), through the buffer's FVF info (+8 position, +4 stride, +0x34 diffuse)
    /// only the position and the diffuse written: (1, 00AE7240, 1), (1, 00AE784C, 1), (-1, 00AE784C, 1), (-1, 00AE7240,
    /// 1); a dynamic IB (009515E0: type 2, 6) 0, 2, 1, 0, 3, 2; 00924F60(vb), 00924FF0(ib, 0), 00925460(0, 2, 0, 4);
    /// the saved view written back (dirty &amp; ~0x80000 | 2); the projection restored through 00511E00(3, the read
    /// matrix transposed); the IB access retired, then the VB access. The world is not restored.</summary>
    public static void RenderTintQuad(Vector3 colour)
    {
        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        Matrix4x4 savedView = (dx8.Dirty & EnbDX8DirtyMask.ViewIdentity) != 0 ? Matrix4x4.Identity : dx8.View;
        Matrix4x4 projection = dx8.GetDeviceTransform(3);
        dx8.SetShader(ShaderC01134 | 7);
        var material = EnbVertexMaterialPresets.Get(0);
        dx8.SetCachedMaterial(material);
        material.ReleaseRef();
        dx8.SetWorldTransform(Matrix4x4.Identity);
        dx8.SetViewTransform(Matrix4x4.Identity);
        dx8.SetTransformCached(3, Matrix4x4.Identity);

        // asm 005116A1..005116EC: FLD 255.0, r, g, b, 0.0; FLD ST4; FMUL ST4 / ST3 / ST2 (ST(i) = ST(i) * ST0)
        // and FMULP; FISTP a, b, g, r.
        const float Scale = 255f;
        int a = Fistp(0f * Scale);
        int bb = Fistp(colour.Z * Scale);
        int gg = Fistp(colour.Y * Scale);
        int rr = Fistp(colour.X * Scale);
        uint packed = (uint)(bb | a << 24 | rr << 16 | gg << 8);

        // The exception frame of 00510D40 destructs both accesses, the index one first, as its end does.
        using var vb = new EnbDynamicVBAccess(dx8, 2, 0x252, 4);
        var dest = vb.Lock();
        var layout = vb.Buffer!.Layout;
        WriteTintVertex(dest, layout, 0, 1f, YAE7240, packed);
        WriteTintVertex(dest, layout, 1, 1f, YAE784C, packed);
        WriteTintVertex(dest, layout, 2, -1f, YAE784C, packed);
        WriteTintVertex(dest, layout, 3, -1f, YAE7240, packed);
        vb.Unlock();
        using var ib = new EnbDynamicIBAccess(dx8, 2, 6);
        var indices = ib.Lock();
        indices[0] = 0;
        indices[1] = 2;
        indices[2] = 1;
        indices[3] = 0;
        indices[4] = 3;
        indices[5] = 2;
        ib.Unlock();
        dx8.SetDynamicVertexBuffer(vb);
        dx8.SetDynamicIndexBuffer(ib, 0);
        dx8.DrawTriangleList(0, 2, 0, 4);
        dx8.SetViewTransform(savedView);
        dx8.SetTransformCached(3, Matrix4x4.Transpose(projection));
    }

    // FISTP to a dword: the integer indefinite (0x80000000) for NaN and out-of-range values; the caller has chopped.
    private static int Fistp(float x)
        => float.IsNaN(x) || x >= 2147483648f || x < -2147483648f ? int.MinValue : (int)MathF.Truncate(x);

    private static void WriteTintVertex(Span<byte> dest, EnbFVFInfoClass layout, int index, float x, float y, uint colour)
    {
        var at = dest[(index * layout.Stride)..];
        BinaryPrimitives.WriteSingleLittleEndian(at[layout.PositionOffset..], x);
        BinaryPrimitives.WriteSingleLittleEndian(at[(layout.PositionOffset + 4)..], y);
        BinaryPrimitives.WriteSingleLittleEndian(at[(layout.PositionOffset + 8)..], 1f);
        BinaryPrimitives.WriteUInt32LittleEndian(at[layout.DiffuseOffset..], colour);
    }
}
