using System.Numerics;

namespace EnbNext.RetailRender;

/// <summary>BoxRenderObjClass (vtables 00B139AC / 00B13998 at +8 / 00B13994 at +0x10; constructor 00998640 over the
/// 0x44 box bytes, destructor 009985D0): +0x8C the name (0x20 bytes), +0xAC the colour (3 floats), +0xB8 the object
/// centre, +0xC4 the object extent, +0xD0 the opacity (0.25). The AABox (0xEC) and OBBox (0x110) derive from it.
/// Functions: 00998640 (the AABox slots, 00995690, 00995610, 00B139AC) (the OBBox slots, 009996F0, 0099A4F0,
/// 009989D0, 00998CC0) (the asm) and 00941A60.</summary>
public abstract class EnbBoxRenderObjClass : EnbRenderObjClass
{
    /// <summary>00AE8BB4 (0x3B808081, 1 / 255).</summary>
    private static readonly float ByteToFloat = BitConverter.UInt32BitsToSingle(0x3B808081);

    /// <summary>C0BCB8: set by the box draw setup 009988E0, cleared by its release 00998980.</summary>
    public static bool DrawInitialized;
    /// <summary>C0BCBC: the collision types 009989D0 draws.</summary>
    public static uint DisplayMask;
    /// <summary>C0BCC0: the box vertex material 009988E0 makes.</summary>
    public static EnbVertexMaterialClass? BoxMaterial;
    /// <summary>C0BCB4: the box shader, 009988E0 copies it from the preset C0118C (0x884B3, set by 0093B310).</summary>
    public static uint BoxShader;
    /// <summary>C0118C as 0093B310 sets it.</summary>
    public const uint PresetShaderC0118C = 0x884B3;

    /// <summary>C0BBF0 as 00998340 fills it: the eight unit corners.</summary>
    private static readonly float[] UnitCorners =
    [
        1f, 1f, 1f, -1f, 1f, 1f, -1f, -1f, 1f, 1f, -1f, 1f,
        1f, 1f, -1f, -1f, 1f, -1f, -1f, -1f, -1f, 1f, -1f, -1f,
    ];

    /// <summary>C0BC50 as 00998440 fills it: the corners' normals, each component +-0x3F13CD3A.</summary>
    private static readonly uint[] CornerNormalBits =
    [
        0x3F13CD3A, 0x3F13CD3A, 0x3F13CD3A, 0xBF13CD3A, 0x3F13CD3A, 0x3F13CD3A,
        0xBF13CD3A, 0xBF13CD3A, 0x3F13CD3A, 0x3F13CD3A, 0xBF13CD3A, 0x3F13CD3A,
        0x3F13CD3A, 0x3F13CD3A, 0xBF13CD3A, 0xBF13CD3A, 0x3F13CD3A, 0xBF13CD3A,
        0xBF13CD3A, 0xBF13CD3A, 0xBF13CD3A, 0x3F13CD3A, 0xBF13CD3A, 0xBF13CD3A,
    ];

    /// <summary>C0BBA8 as 00998210 fills it: the twelve triangles.</summary>
    public static readonly ushort[] BoxIndices =
    [
        0, 1, 2, 0, 2, 3, 4, 7, 6, 4, 6, 5, 0, 3, 7, 0, 7, 4,
        1, 5, 6, 1, 6, 2, 4, 5, 1, 4, 1, 0, 3, 2, 6, 3, 6, 7,
    ];

    /// <summary>009988E0 (from the device create 00921EF0): a new vertex material (0092E8D0; C0BCC0 = 0 when the
    /// allocation fails), ambient 0 (0092EDF0), diffuse 0 (0092EE80), specular 0 (0092EF10), emissive 1 (0092EFA0),
    /// opacity 1.0 (0092F010), shininess 0 (0092EFE0); C0BCB8 = 1; C0BCB4 = C0118C.</summary>
    public static void InitDraw()
    {
        BoxMaterial = new EnbVertexMaterialClass();
        BoxMaterial.SetAmbient(new Vector3(0f, 0f, 0f));
        BoxMaterial.SetDiffuse(new Vector3(0f, 0f, 0f));
        BoxMaterial.SetSpecular(new Vector3(0f, 0f, 0f));
        BoxMaterial.SetEmissive(new Vector3(1f, 1f, 1f));
        BoxMaterial.SetOpacity(1f);
        BoxMaterial.SetShininess(0f);
        DrawInitialized = true;
        BoxShader = PresetShaderC0118C;
    }

    /// <summary>00998980 (from the shutdown 00921DA0): the material loses its reference (vt+0 at 0); C0BCC0 = 0, C0BCB8 =
    /// 0.</summary>
    public static void ReleaseDraw()
    {
        BoxMaterial?.ReleaseRef();
        BoxMaterial = null;
        DrawInitialized = false;
    }

    /// <summary>+0x8C.</summary>
    public string Name = "";
    /// <summary>+0xAC..+0xB4.</summary>
    public Vector3 Color = new(1f, 1f, 1f);
    /// <summary>+0xB8..+0xC0.</summary>
    public Vector3 ObjCenter;
    /// <summary>+0xC4..+0xCC.</summary>
    public Vector3 ObjExtent = new(1f, 1f, 1f);
    /// <summary>+0xD0 (0x3E800000).</summary>
    public float Opacity = 0.25f;

    /// <summary>00998640(box): the render object base (00941880); the name strcpy'd from box +8; the colour by 00995690
    /// (each byte as a float times 00AE8BB4); the centre and extent by 00995610; the low byte of Bits = (Bits &amp; 1) |
    /// ((attributes &gt;&gt; 4) &amp; 0x7F) &lt;&lt; 1 | 1, the bits above it kept; +0xD0 = 0.25.</summary>
    protected EnbBoxRenderObjClass(EnbW3dBox box)
    {
        Name = box.Name;
        Color = new Vector3(box.R * ByteToFloat, box.G * ByteToFloat, box.B * ByteToFloat);
        ObjCenter = box.Center;
        ObjExtent = box.Extent;
        uint bits = (uint)Bits & 0xFFFFFF01u;
        Bits = (EnbRenderObjBits)(bits | (((box.Attributes >> 4) & 0x7F) << 1) | 1);
        Opacity = 0.25f;
    }

    /// <summary>The clone constructors 00999310 / 0099A100: the base 00941880 with the name zeroed, colour (1, 1, 1),
    /// centre 0, extent (1, 1, 1), +0xD0 = 0.25; then 00941A60 (hidden vt+0x184(vt+0x180), animation hidden
    /// vt+0x18C(vt+0x188), force visible vt+0x194(vt+0x190), collision type vt+0x1A4(vt+0x1A0), +0x74 by vt+0x1B4(vt+0x1B0),
    /// +0x78 = 0), the name (vt+0x14 of the source's vt+0x10), the colour, centre and extent. +0xD0 is not copied, nor the
    /// transform.</summary>
    protected EnbBoxRenderObjClass(EnbBoxRenderObjClass source)
    {
        SetHidden(source.IsHidden());
        SetAnimationHidden(source.IsAnimationHidden());
        SetForceVisible(source.IsForceVisible());
        SetCollisionType(source.GetCollisionType());
        NativeScreenSize = source.NativeScreenSize;
        TransformIsIdentity = false;
        SetName(source.GetName());
        Color = source.Color;
        ObjCenter = source.ObjCenter;
        ObjExtent = source.ObjExtent;
    }

    /// <summary>vt+0x10 = 00998870: this + 0x8C.</summary>
    public override string? GetName() => Name;

    /// <summary>vt+0x14 = 00998880: strcpy into +0x8C (no length limit). A null name is read by the strlen loop, which
    /// faults in retail; the port stops there.</summary>
    public override void SetName(string? name)
    {
        _ = name!.Length; // the strcpy's strlen reads the name (a null one faults there)
        Name = name;
    }

    /// <summary>vt+0x20 = 00998860: 0xC.</summary>
    public override int GetNumPolys() => 0xC;

    /// <summary>vt+0xF8 = 00999910 / 0099A760: centre +0xB8; radius = sqrt((ex * ex + ey * ey) + ez * ez), the sum
    /// stored as a float before FSQRT.</summary>
    public override void GetObjectSphere(ref EnbSphereClass sphere)
    {
        var e = ObjExtent;
        float sum = e.X * e.X + e.Y * e.Y + e.Z * e.Z;
        float radius = MathF.Sqrt(sum);
        sphere.Center = ObjCenter;
        sphere.Radius = radius;
    }

    /// <summary>vt+0xFC = 00999980 / 0099A7D0: centre +0xB8, extent +0xC4.</summary>
    public override void GetObjectBox(ref EnbAABoxClass box)
    {
        box.Center = ObjCenter;
        box.Extent = ObjExtent;
    }

    /// <summary>vt+0x50 = 009996B0 / 0099A4B0: TransformSetMatrix3x4, then vt+0x1C4.</summary>
    public override void SetTransform(in EnbMatrix3D m)
    {
        base.SetTransform(m);
        UpdateCachedBox();
    }

    /// <summary>vt+0x54 = 009996D0 / 0099A4D0: 00941CF0, then vt+0x1C4.</summary>
    public override void SetPosition(Vector3 p)
    {
        base.SetPosition(p);
        UpdateCachedBox();
    }

    /// <summary>vt+0x1C4: the world box from the transform (pure in the base vtable 00B139AC).</summary>
    protected abstract void UpdateCachedBox();

    /// <summary>The world cache 00BFFE4C written and dirty = (dirty &amp; ~0x40000) | 1, then 009989D0(this, rinfo, +0xB8,
    /// +0xC4).</summary>
    protected void RenderBox(in Matrix4x4 world)
    {
        if (EnbW3DAssetManager.Instance?.Dx8 is { } dx8) dx8.SetWorldTransform(world);
        DrawBox();
    }

    /// <summary>The colour 009989D0 packs under FLDCW 0xC00 (chop): B | G &lt;&lt; 8 | R &lt;&lt; 16 | opacity &lt;&lt; 24, each the
    /// float times 255.0 (0x437F0000) through FISTP.</summary>
    public static uint PackColour(Vector3 color, float opacity)
    {
        const float Scale = 255f;
        int a = (int)EnbX87.MulChop(opacity, Scale), b = (int)EnbX87.MulChop(color.Z, Scale), g = (int)EnbX87.MulChop(color.Y, Scale),
            r = (int)EnbX87.MulChop(color.X, Scale);
        return (uint)(b | a << 24 | r << 16 | g << 8);
    }

    /// <summary>009989D0's vertices (FVF 0x252, stride 0x2C): corner i = C0BBF0[i] * extent + centre (into the static
    /// C0BB48), the normal C0BC50[i] at +0x0C, the colour at +0x18; the texture coordinates are not written.</summary>
    public static void WriteBoxVertices(Span<byte> dest, Vector3 center, Vector3 extent, uint colour)
    {
        Span<float> corners = stackalloc float[24];
        for (int i = 0; i < 8; i++)
        {
            corners[3 * i] = UnitCorners[3 * i] * extent.X + center.X;
            corners[3 * i + 1] = UnitCorners[3 * i + 1] * extent.Y + center.Y;
            corners[3 * i + 2] = UnitCorners[3 * i + 2] * extent.Z + center.Z;
        }
        for (int i = 0; i < 8; i++)
        {
            var at = dest.Slice(i * 0x2C, 0x2C);
            System.Buffers.Binary.BinaryPrimitives.WriteSingleLittleEndian(at, corners[3 * i]);
            System.Buffers.Binary.BinaryPrimitives.WriteSingleLittleEndian(at[4..], corners[3 * i + 1]);
            System.Buffers.Binary.BinaryPrimitives.WriteSingleLittleEndian(at[8..], corners[3 * i + 2]);
            System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(at[0xC..], CornerNormalBits[3 * i]);
            System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(at[0x10..], CornerNormalBits[3 * i + 1]);
            System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(at[0x14..], CornerNormalBits[3 * i + 2]);
            System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(at[0x18..], colour);
        }
    }

    /// <summary>009989D0(this, rinfo, +0xB8, +0xC4): only with C0BCB8 set and C0BCBC sharing a bit with the collision type
    /// (vt+0x1A0). The colour (+0xAC.., +0xD0); a dynamic VB (type 2, 0x252, 8) of the corners; a dynamic IB (type 2,
    /// 0x24) of C0BBA8; the material C0BCC0 (0x4000), the shader C0BCB4 (0x8000, or with 00BBB034), stage 0's texture
    /// released (0x40); the IB at base 0 (00924FF0), the VB (00924F60); the object sphere (vt+0xF8, not read after);
    /// 00925410(2, 0, 12, 0, 8), which for a type other than 1 / 3 is the triangle list; the IB and VB retired.</summary>
    public void DrawBox()
    {
        if (!DrawInitialized || (DisplayMask & (uint)GetCollisionType()) == 0) return;
        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        uint colour = PackColour(Color, Opacity);
        var vb = new EnbDynamicVBAccess(dx8, 2, 0x252, 8);
        WriteBoxVertices(vb.Lock(), ObjCenter, ObjExtent, colour);
        vb.Unlock();
        var ib = new EnbDynamicIBAccess(dx8, 2, 0x24);
        BoxIndices.CopyTo(ib.Lock());
        ib.Unlock();
        dx8.SetMaterial(BoxMaterial);
        dx8.SetShader(BoxShader);
        dx8.SetTexture(0, null);
        dx8.SetDynamicIndexBuffer(ib, 0);
        dx8.SetDynamicVertexBuffer(vb);
        var sphere = new EnbSphereClass();
        GetObjectSphere(ref sphere);
        dx8.DrawTriangleList(0, 0xC, 0, 8);
        ib.Retire();
        vb.Retire();
    }
}

/// <summary>AABoxRenderObjClass (0xEC bytes; Class_ID 0x1A; vtables 00B13B8C / 00B13B78 at +8 / 00B13B74 at +0x10):
/// +0xD4 the world box (centre, extent).</summary>
public sealed class EnbAABoxRenderObjClass : EnbBoxRenderObjClass
{
    /// <summary>+0xD4..+0xE8.</summary>
    public EnbAABoxClass WorldBox;

    /// <summary>0099A910's AABox: 00998640, then the world box as 009996F0 computes it.</summary>
    public EnbAABoxRenderObjClass(EnbW3dBox box) : base(box) => UpdateCachedBox();

    // 00999310: the clone constructor, then +0xD4..+0xE8 copied.
    private EnbAABoxRenderObjClass(EnbAABoxRenderObjClass source) : base(source) => WorldBox = source.WorldBox;

    /// <summary>vt+8 = 00999310.</summary>
    public override EnbRenderObjClass Clone() => new EnbAABoxRenderObjClass(this);

    /// <summary>vt+0xC = 00999490: 0x1A.</summary>
    public override int GetClassId() => 0x1A;

    /// <summary>vt+0x1C4 = 009996F0: +0xD8 = M24 + c.y, +0xD4 = M14 + c.x, +0xDC = M34 + c.z (each one FADD); the
    /// extent copied.</summary>
    protected override void UpdateCachedBox()
    {
        float y = Transform.M24 + ObjCenter.Y;
        float x = Transform.M14 + ObjCenter.X;
        float z = Transform.M34 + ObjCenter.Z;
        WorldBox.Center = new Vector3(x, y, z);
        WorldBox.Extent = ObjExtent;
    }

    /// <summary>vt+0xD0 Cast_Ray = 00999770: false when the test's type (+4) and Get_Collision_Type (vt+0x1A0) share no
    /// bit, when Is_Animation_Hidden (vt+0x188), or when the result's StartBad is set; else 008C9500(the ray +0xC, the
    /// world box +0xD4, the result), and on a hit the collided object (+8) is this.</summary>
    public override bool CastRay(ref EnbRayCollisionTest test)
    {
        if ((test.CollisionType & GetCollisionType()) == 0) return false;
        if (IsAnimationHidden()) return false;
        if (test.Result.StartBad) return false;
        if (!EnbCollisionMath.CastLineAABox(test.Ray, WorldBox.Center, WorldBox.Extent, ref test.Result)) return false;
        test.CollidedRenderObj = this;
        return true;
    }

    /// <summary>vt+0xD4 Cast_AABox = 009997D0: false when the test's type (+4) and Get_Collision_Type (vt+0x1A0) share no
    /// bit or the result's StartBad is set; else 008E2B60(the test box +0xC, the move +0x24, the world box +0xD4, the
    /// result), and on a hit the collided object (+8) is this.</summary>
    public override bool CastAABox(ref EnbAABoxCollisionTest test)
    {
        if ((test.CollisionType & GetCollisionType()) == 0) return false;
        if (test.Result.StartBad) return false;
        if (!EnbCollisionMath.CastAABoxAABox(test.Box, test.Move, WorldBox, ref test.Result)) return false;
        test.CollidedRenderObj = this;
        return true;
    }

    /// <summary>vt+0xD8 Cast_OBBox = 00999820: the same tests, then 008C89B0(the test box +0xC, the move +0x48, the world
    /// box +0xD4, a zero velocity, the result), and on a hit the collided object (+8) is this.</summary>
    public override bool CastOBBox(ref EnbOBBoxCollisionTest test)
    {
        if ((test.CollisionType & GetCollisionType()) == 0) return false;
        if (test.Result.StartBad) return false;
        if (!EnbCollisionMath.CastOBBoxAABox(test.Box, test.Move, WorldBox, ref test.Result)) return false;
        test.CollidedRenderObj = this;
        return true;
    }

    /// <summary>vt+0xDC Intersect_AABox = 00999890: false when the test's type (+0) shares no bit with vt+0x1A0; else
    /// 008E22D0(the world box +0xD4, the test box +4).</summary>
    public override bool IntersectAABox(in EnbAABoxIntersectionTest test)
    {
        if ((test.CollisionType & GetCollisionType()) == 0) return false;
        return EnbCollisionMath.IntersectAABoxes(WorldBox, test.Box);
    }

    /// <summary>vt+0xE0 Intersect_OBBox = 009998D0: the type test, then 008C5300(the world box +0xD4, the test box +4).</summary>
    public override bool IntersectOBBox(in EnbOBBoxIntersectionTest test)
    {
        if ((test.CollisionType & GetCollisionType()) == 0) return false;
        return EnbOBBoxIntersection.Intersects(WorldBox, test.Box);
    }

    /// <summary>vt+0x24 = 009994A0: the world cache = the identity with the translation (M14 + 0.0, (0.0 + 0.0) + M24,
    /// (0.0 + 0.0) + M34), dirty = (dirty &amp; ~0x40000) | 1, then 009989D0.</summary>
    public override void Render(ref EnbRenderInfoClass rinfo)
    {
        float zero = 0f + 0f;
        var world = Matrix4x4.Identity;
        world.M41 = Transform.M14 + 0f;
        world.M42 = zero + Transform.M24;
        world.M43 = zero + Transform.M34;
        RenderBox(world);
    }
}

/// <summary>OBBoxRenderObjClass (0x110 bytes; Class_ID 0x1B; vtables 00B13D6C / 00B13D58 at +8 / 00B13D54 at +0x10):
/// +0xD4 the world box (basis, centre +0xF8, extent +0x104).</summary>
public sealed class EnbOBBoxRenderObjClass : EnbBoxRenderObjClass
{
    /// <summary>+0xD4..+0x10C.</summary>
    public EnbOBBoxClass WorldBox;

    /// <summary>0099A910's OBBox (asm 0099A94F..0099AA0A): 00998640; +0xF8 = the transform times the centre, each row
    /// ((m[r,2] * c.z + m[r,1] * c.y) + m[r,0] * c.x) + m[r,3]; +0x104 the extent; 008C3B20 the basis.</summary>
    public EnbOBBoxRenderObjClass(EnbW3dBox box) : base(box)
    {
        ref readonly var m = ref Transform;
        var c = ObjCenter;
        float x = m.M13 * c.Z + m.M12 * c.Y + m.M11 * c.X + m.M14;
        float y = m.M23 * c.Z + m.M22 * c.Y + m.M21 * c.X + m.M24;
        float z = m.M33 * c.Z + m.M32 * c.Y + m.M31 * c.X + m.M34;
        WorldBox.Center = new Vector3(x, y, z);
        WorldBox.Extent = ObjExtent;
        SetBasis();
    }

    // 0099A100: the clone constructor, then +0xD4..+0x10C copied.
    private EnbOBBoxRenderObjClass(EnbOBBoxRenderObjClass source) : base(source) => WorldBox = source.WorldBox;

    /// <summary>vt+8 = 0099A100.</summary>
    public override EnbRenderObjClass Clone() => new EnbOBBoxRenderObjClass(this);

    /// <summary>vt+0xC = 0099A2F0: 0x1B.</summary>
    public override int GetClassId() => 0x1B;

    /// <summary>vt+0x1C4 = 0099A4F0 (asm 0099A521..0099A589): +0xF8 = ((m01 * c.y + m02 * c.z) + c.x * m00) + m03;
    /// +0xFC and +0x100 = ((m[r,0] * c.x + m[r,1] * c.y) + m[r,2] * c.z) + m[r,3]; +0x104 the extent; 008C3B20 the
    /// basis.</summary>
    protected override void UpdateCachedBox()
    {
        ref readonly var m = ref Transform;
        var c = ObjCenter;
        float x = m.M12 * c.Y + m.M13 * c.Z + c.X * m.M11 + m.M14;
        float y = m.M21 * c.X + m.M22 * c.Y + m.M23 * c.Z + m.M24;
        float z = m.M31 * c.X + m.M32 * c.Y + m.M33 * c.Z + m.M34;
        WorldBox.Center = new Vector3(x, y, z);
        WorldBox.Extent = ObjExtent;
        SetBasis();
    }

    // 008C3B20(+0xD4, +0x1C): the transform's 3x3 rows copied.
    private void SetBasis()
    {
        ref readonly var m = ref Transform;
        WorldBox.M11 = m.M11; WorldBox.M12 = m.M12; WorldBox.M13 = m.M13;
        WorldBox.M21 = m.M21; WorldBox.M22 = m.M22; WorldBox.M23 = m.M23;
        WorldBox.M31 = m.M31; WorldBox.M32 = m.M32; WorldBox.M33 = m.M33;
    }

    /// <summary>vt+0xD0 Cast_Ray = 0099A5A0: false when the test's type (+4) and Get_Collision_Type (vt+0x1A0) share no
    /// bit, when Is_Animation_Hidden (vt+0x188), or when the result's StartBad is set; else 008C9770(the ray +0xC, the
    /// world box +0xD4, the result), and on a hit the collided object (+8) is this.</summary>
    public override bool CastRay(ref EnbRayCollisionTest test)
    {
        if ((test.CollisionType & GetCollisionType()) == 0) return false;
        if (IsAnimationHidden()) return false;
        if (test.Result.StartBad) return false;
        if (!EnbCollisionMath.CastLineOBBox(test.Ray, WorldBox, ref test.Result)) return false;
        test.CollidedRenderObj = this;
        return true;
    }

    /// <summary>vt+0xD4 Cast_AABox = 0099A600: false when the test's type (+4) and vt+0x1A0 share no bit or StartBad is
    /// set; else 008C8B90(the test box +0xC, the move +0x24, the world box +0xD4, a zero velocity, the result), and on a
    /// hit the collided object (+8) is this.</summary>
    public override bool CastAABox(ref EnbAABoxCollisionTest test)
    {
        if ((test.CollisionType & GetCollisionType()) == 0) return false;
        if (test.Result.StartBad) return false;
        if (!EnbCollisionMath.CastAABoxOBBox(test.Box, test.Move, WorldBox, ref test.Result)) return false;
        test.CollidedRenderObj = this;
        return true;
    }

    /// <summary>vt+0xD8 Cast_OBBox = 0099A670: the same tests, then 008C8880(the test box +0xC, the move +0x48, the world
    /// box +0xD4, a zero velocity, the result), and on a hit the collided object (+8) is this.</summary>
    public override bool CastOBBox(ref EnbOBBoxCollisionTest test)
    {
        if ((test.CollisionType & GetCollisionType()) == 0) return false;
        if (test.Result.StartBad) return false;
        if (!EnbCollisionMath.CastOBBoxOBBox(test.Box, test.Move, WorldBox, ref test.Result)) return false;
        test.CollidedRenderObj = this;
        return true;
    }

    /// <summary>vt+0xDC Intersect_AABox = 0099A6E0: the type test (+0), then 008C51A0(the world box +0xD4, the test box
    /// +4).</summary>
    public override bool IntersectAABox(in EnbAABoxIntersectionTest test)
    {
        if ((test.CollisionType & GetCollisionType()) == 0) return false;
        return EnbOBBoxIntersection.Intersects(WorldBox, test.Box);
    }

    /// <summary>vt+0xE0 Intersect_OBBox = 0099A720: the type test, then 008C50D0(the world box +0xD4, the test box +4).</summary>
    public override bool IntersectOBBox(in EnbOBBoxIntersectionTest test)
    {
        if ((test.CollisionType & GetCollisionType()) == 0) return false;
        return EnbOBBoxIntersection.Intersects(WorldBox, test.Box);
    }

    /// <summary>vt+0x24 = 0099A300: the world cache = the transform transposed (row 4 its translation, column 4
    /// (0, 0, 0, 1)), dirty = (dirty &amp; ~0x40000) | 1, then 009989D0.</summary>
    public override void Render(ref EnbRenderInfoClass rinfo)
    {
        ref readonly var t = ref Transform;
        var world = new Matrix4x4(
            t.M11, t.M21, t.M31, 0f,
            t.M12, t.M22, t.M32, 0f,
            t.M13, t.M23, t.M33, 0f,
            t.M14, t.M24, t.M34, 1f);
        RenderBox(world);
    }
}
