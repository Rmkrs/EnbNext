using System.Buffers.Binary;
using System.Numerics;

namespace EnbNext.RetailRender;

/// <summary>Line3DClass (vtable 00B115E8, 0x108 bytes) with the static-sort level of the one that derives from it (vtable 00AE8754, 0x10C bytes: +0x108): a line in space, drawn as a
/// thin box in one colour. Nothing makes the base alone (00942ED0 is called by 00466920 only), so the two are one in the port. The star map's axes (00B06D60) and what 007B99C0 makes
/// derive from it. 009431E0 (the assignment) and 00943990 (another colour) are reached by nothing; the loader and saver of its persist factory (00942B20, 00942CF0) belong to files
/// the client does not have.</summary>
public class EnbLine3DClass : EnbRenderObjClass
{
    /// <summary>00943320's 0x24 indices at 00B11588.</summary>
    private static ReadOnlySpan<ushort> Indices =>
    [
        3, 5, 1, 7, 5, 3, 1, 5, 0, 5, 4, 0, 4, 2, 0, 4, 6, 2,
        7, 3, 2, 6, 7, 2, 7, 6, 5, 5, 6, 4, 2, 3, 1, 2, 1, 0,
    ];

    /// <summary>00C0113C and 00C0118C as 0093B2F0 and 0093B310 set them.</summary>
    private const uint OpaqueShader = 0x8441B, BlendedShader = EnbBoxRenderObjClass.PresetShaderC0118C;

    /// <summary>+0x8C and +0x90.</summary>
    public float Length, Width;
    /// <summary>+0x94.</summary>
    public uint Shader;
    /// <summary>+0x98..+0xF4: the corners of the box, from 0 to the length along x.</summary>
    public readonly Vector3[] Corners = new Vector3[8];
    /// <summary>+0xF8..+0x104: red, green, blue and the opacity.</summary>
    public Vector4 Color;
    /// <summary>+0x108.</summary>
    public int SortLevel;

    /// <summary>ConstructDynamicLineSegmentRenderable 00466920 over 00942ED0(start, end, width, red, green, blue, opacity) (RET 0x1C; raw): the length is sqrt((dz * dz + dy * dy) + dx * dx),
    /// the corners lie half the width off the axis, the shader is the blended one below an opacity of 1 (or with no number), the transform BuildTransformBetweenPoints 008C29B0
    /// by the base's own 00941C20.</summary>
    public EnbLine3DClass(Vector3 start, Vector3 end, float width, float red, float green, float blue, float opacity)
    {
        float dx = end.X - start.X, dy = end.Y - start.Y, dz = end.Z - start.Z;
        float sum = dz * dz + dy * dy;
        sum += dx * dx;
        Length = MathF.Sqrt(sum);
        Width = width;
        float h = width * 0.5f, n = -h;
        Corners[0] = new Vector3(0f, n, n);
        Corners[1] = new Vector3(0f, h, n);
        Corners[2] = new Vector3(0f, n, h);
        Corners[3] = new Vector3(0f, h, h);
        Corners[4] = new Vector3(Length, n, n);
        Corners[5] = new Vector3(Length, h, n);
        Corners[6] = new Vector3(Length, n, h);
        Corners[7] = new Vector3(Length, h, h);
        Color = new Vector4(red, green, blue, opacity);
        Shader = opacity >= 1f ? OpaqueShader : BlendedShader;
        base.SetTransform(EnbMatrix3D.BuildTransformBetweenPoints(start, end, 0f));
    }

    /// <summary>00943130 with 00466A80's level: the base's copy and every field.</summary>
    protected EnbLine3DClass(EnbLine3DClass source) : base(source)
    {
        (Length, Width, Shader, Color, SortLevel) = (source.Length, source.Width, source.Shader, source.Color, source.SortLevel);
        source.Corners.CopyTo(Corners, 0);
    }

    /// <summary>vt+8 = 00466A80: a plain line, also from a derived one (they keep the slot).</summary>
    public override EnbRenderObjClass Clone() => new EnbLine3DClass(this);

    /// <summary>vt+0xC = 00466B80.</summary>
    public override int GetClassId() => 6;

    /// <summary>vt+0x20 = 00943B40.</summary>
    public override int GetNumPolys() => 0xC;

    /// <summary>vt+0x168 = 00466BA0, vt+0x16C = 00466BC0.</summary>
    public override int GetStaticSortLevel() => SortLevel;

    /// <inheritdoc cref="GetStaticSortLevel"/>
    public override void SetStaticSortLevel(int level) => SortLevel = level;

    /// <summary>vt+0xF8 = 00943810 (raw): half the length around the middle of the axis.</summary>
    public override void GetObjectSphere(ref EnbSphereClass sphere)
    {
        float half = Length * 0.5f;
        sphere.Center = new Vector3(half, 0f, 0f);
        sphere.Radius = half;
    }

    /// <summary>vt+0xFC = 00943840 (raw): the same, without a thickness.</summary>
    public override void GetObjectBox(ref EnbAABoxClass box)
    {
        float half = Length * 0.5f;
        box.Center = box.Extent = new Vector3(half, 0f, 0f);
    }

    /// <summary>vt+0x164 = 00943730(scale) (raw): the corners, the length and the width.</summary>
    public override void Scale(float scale) => Resize(scale, scale, scale);

    /// <summary>vt+0x160 = 009437A0(x, y, z) (raw): the corners; the length by x and the width by y.</summary>
    public override void Scale(float x, float y, float z) => Resize(x, y, z);

    private void Resize(float x, float y, float z)
    {
        foreach (ref var corner in Corners.AsSpan()) corner = new Vector3(x * corner.X, y * corner.Y, z * corner.Z);
        Bits &= ~EnbRenderObjBits.BoundsValid;
        Length = x * Length;
        Width = y * Width;
        GetContainer()?.UpdateObjSpaceBoundingVolumes();
    }

    /// <summary>LineSegmentRenderableSetEndpoints 00943870(start, end) (RET 8; raw): the length is sqrt((dz * dz + dx * dx) + dy * dy), 0.001 when that is 0 or no number; Scale (vt+0x160) by
    /// the new length over the old one, and the transform between the two points (vt+0x50).</summary>
    public void SetEndpoints(Vector3 start, Vector3 end)
    {
        float dx = end.X - start.X, dy = end.Y - start.Y, dz = end.Z - start.Z;
        float sum = dz * dz + dx * dx;
        sum += dy * dy;
        float length = MathF.Sqrt(sum);
        if (length == 0f || float.IsNaN(length)) length = 0.001f;
        Scale(length / Length, 1f, 1f);
        Length = length;
        SetTransform(EnbMatrix3D.BuildTransformBetweenPoints(start, end, 0f));
        Bits &= ~EnbRenderObjBits.BoundsValid;
        GetContainer()?.UpdateObjSpaceBoundingVolumes();
    }

    /// <summary>vt+0x24 = 00466B20 over 00943320 (raw): with static-sort admission (00BFAE50) and a level only into that list (00919000). Else, when it is visible (vt+0x174): the
    /// shader, no texture on stage 0, the material preset 0 (its reference released after), the world transform; a dynamic vertex buffer (type 2, FVF 0x252, 8 vertices) with
    /// the place and the colour alone (b | a &lt;&lt; 24 | r &lt;&lt; 16 | g &lt;&lt; 8, each times 255 chopped, nothing masked), the 0x24 indices, 0xC triangles.</summary>
    public override void Render(ref EnbRenderInfoClass rinfo)
    {
        if (EnbWW3D.StaticSortAdmissionEnabled && SortLevel != 0)
        {
            EnbWW3D.StaticSortList!.Add(this, (uint)SortLevel);
            return;
        }
        if (!IsNotHiddenAtAll()) return;
        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        dx8.SetShader(Shader);
        dx8.SetTexture(0, null);
        var material = EnbVertexMaterialPresets.Get(0);
        dx8.SetMaterial(material);
        material?.ReleaseRef();
        dx8.SetWorldTransform(EnbTextureCategory.ToD3D(Transform));
        var vb = new EnbDynamicVBAccess(dx8, 2, 0x252, 8);
        var vertices = vb.Lock();
        int a = (int)EnbX87.MulChop(Color.W, 255f), b = (int)EnbX87.MulChop(Color.Z, 255f), g = (int)EnbX87.MulChop(Color.Y, 255f), r = (int)EnbX87.MulChop(Color.X, 255f);
        uint colour = (uint)(b | a << 24 | r << 16 | g << 8);
        for (int i = 0; i < 8; i++)
        {
            var at = vertices.Slice(i * 0x2C, 0x2C);
            BinaryPrimitives.WriteSingleLittleEndian(at, Corners[i].X);
            BinaryPrimitives.WriteSingleLittleEndian(at[4..], Corners[i].Y);
            BinaryPrimitives.WriteSingleLittleEndian(at[8..], Corners[i].Z);
            BinaryPrimitives.WriteUInt32LittleEndian(at[0x18..], colour);
        }
        vb.Unlock();
        var ib = new EnbDynamicIBAccess(dx8, 2, 0x24);
        Indices.CopyTo(ib.Lock());
        ib.Unlock();
        dx8.SetDynamicVertexBuffer(vb);
        dx8.SetDynamicIndexBuffer(ib, 0);
        dx8.DrawTriangleList(0, 0xC, 0, 8);
        ib.Retire();
        vb.Retire();
    }
}
