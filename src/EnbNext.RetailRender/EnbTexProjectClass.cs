using System.Numerics;

namespace EnbNext.RetailRender;

/// <summary>TexProjectClass (0x13C; constructor 0093CEE0, destructor body 0093D060; vtable 00B11120, the cullable's
/// 00B11118 at +0xCC, the multi-list object's 00B11114 at +0xF4) over ProjectorClass (00964E20, vtable 00B1207C;
/// destructor body 00964F80). The projector part: +0x04..+0x30 the transform, +0x34..+0x70 the projection (4x4), +0x74
/// the local box, +0x8C the world box (oriented), +0xC8 its matrix mapper. The TexProject part: +0xCC the CullableClass
/// (its reference count +0xD0 is the object's: every holder adds and releases there), +0xF4 the multi-list object, +0xFC
/// the flags (0x02 additive, 0x10 perspective, 0x80 the gradient on stage 1, bits 20..31 the texture size), +0x100 the
/// intensity, +0x104 the desired intensity, +0x108 1.0, +0x10C the material pass, +0x110 the stage-1 mapper, +0x114 the
/// render target, +0x118 the depth-stencil, +0x11C / +0x120 the fields of view (90), +0x124..+0x130 the orthographic
/// extents (-10, 10, -10, 10), +0x134 the near and +0x138 the far plane (1, 1000).</summary>
public class EnbTexProjectClass : EnbCullableClass, IEnbMultiListObject
{
    /// <summary>MultiListObjectClass +4: the head of this object's multi-list node chain.</summary>
    public EnbMultiListNode? MultiListHead { get; set; }

    /// <summary>+0x04..+0x30 (00964E20: identity).</summary>
    public EnbMatrix3D Transform = EnbMatrix3D.Identity;
    /// <summary>+0x34..+0x70 (00964E20: identity).</summary>
    public Matrix4x4 Projection = Matrix4x4.Identity;
    /// <summary>+0x74 centre (0) / +0x80 extent (1).</summary>
    public EnbAABoxClass LocalBox = new() { Center = Vector3.Zero, Extent = Vector3.One };
    /// <summary>+0x8C..+0xC4: basis identity, centre 0, extent 1. Its address is the material pass's +0x34.</summary>
    public readonly EnbOBBoxSlot ProjectionBox = new() { Box = new() { M11 = 1f, M22 = 1f, M33 = 1f, Center = Vector3.Zero, Extent = Vector3.One } };
    /// <summary>+0x8C..+0xC4 (<see cref="ProjectionBox"/>).</summary>
    public ref EnbOBBoxClass WorldBox => ref ProjectionBox.Box;
    /// <summary>+0xC8: the 0xA4 matrix mapper 00964E20 makes (stage 0).</summary>
    public EnbMatrixMapperClass? Mapper;
    /// <summary>+0xFC (0x70 from the constructor).</summary>
    public uint Flags;
    /// <summary>+0x100.</summary>
    public float Intensity;
    /// <summary>+0x104.</summary>
    public float DesiredIntensity;
    /// <summary>+0x108.</summary>
    public float Float108;
    /// <summary>+0x10C.</summary>
    public EnbMaterialPassClass? MaterialPass;
    /// <summary>+0x110: the stage-1 matrix mapper 0093D2E0 / 0093D4D0 make on the first need.</summary>
    public EnbMatrixMapperClass? GradientMapper;
    /// <summary>+0x114.</summary>
    public EnbTextureClass? RenderTarget;
    /// <summary>+0x118 (counted; 0093E020 stores it).</summary>
    public EnbTextureClass? DepthStencil;
    /// <summary>+0x11C / +0x120.</summary>
    public float HFov, VFov;
    /// <summary>+0x124 / +0x128 / +0x12C / +0x130.</summary>
    public float XMin, XMax, YMin, YMax;
    /// <summary>+0x134 / +0x138.</summary>
    public float ZNear, ZFar;

    /// <summary>DAT_00C01198 (0x90853 on the first use, exit handler 0093D4C0): the shader 0093D2E0 edits and sets.</summary>
    public static uint MultiplicativeShader;
    /// <summary>DAT_00C0119C bit 0.</summary>
    public static bool MultiplicativeShaderInitialized;
    /// <summary>DAT_00C011A0 (0x94433 on the first use, exit handler 0093D660): the shader 0093D4D0 edits and sets.</summary>
    public static uint AdditiveShader;
    /// <summary>DAT_00C0119D bit 0.</summary>
    public static bool AdditiveShaderInitialized;

    /// <summary>0093CEE0, in its order: 00964E20 (the projector's fields, then +0xC8 = a new matrix mapper of stage 0
    /// 0097F5E0); the cullable 008C8D70; +0xF8 = 0; the fields of view 90; +0xFC = 0x70; +0x100 / +0x104 / +0x108 = 1;
    /// +0x10C..+0x118 = 0; the orthographic extents; near 1, far 1000; +0x10C = a new material pass (0092E620) whose +0x34
    /// is this object's +0x8C; a new vertex material (0092E8D0) gets +0x6C = 1 and the projector's mapper at +0x20 (it
    /// referenced, the old one released), goes to the pass (0092E860) and is released; then 0093D2E0.</summary>
    public EnbTexProjectClass()
    {
        Mapper = new EnbMatrixMapperClass(0);
        HFov = 90f;
        VFov = 90f;
        Flags = 0x70;
        Intensity = 1f;
        DesiredIntensity = 1f;
        Float108 = 1f;
        MaterialPass = null;
        GradientMapper = null;
        RenderTarget = null;
        DepthStencil = null;
        XMin = -10f;
        XMax = 10f;
        YMin = -10f;
        YMax = 10f;
        ZNear = 1f;
        ZFar = 1000f;
        var pass = new EnbMaterialPassClass();
        MaterialPass = pass;
        pass.Projector = ProjectionBox;
        var material = new EnbVertexMaterialClass();
        var mapper = Mapper;
        material.Dirty = true;
        mapper?.AddRef();
        material.Mappers[0]?.ReleaseRef();
        material.Mappers[0] = mapper;
        pass.SetMaterial(material);
        material.ReleaseRef();
        ConfigureMultiplicative();
    }

    /// <summary>0093D1B0(intensity, immediate): +0x100 = intensity; with immediate also +0x104.</summary>
    public void SetIntensity(float intensity, bool immediate)
    {
        Intensity = intensity;
        if (immediate) DesiredIntensity = intensity;
    }

    /// <summary>0093D230(on): flags bit 0x10 set or cleared.</summary>
    public void SetPerspective(bool on)
    {
        if (on)
        {
            Flags |= 0x10;
            return;
        }
        Flags &= 0xFFFFFFEF;
    }

    /// <summary>0093D280(on): flags bit 0x80 set or cleared; then 0093D4D0 when bit 0x02 is set, else 0093D2E0.</summary>
    public void SetGradient(bool on)
    {
        var flags = on ? Flags | 0x80 : Flags & 0xFFFFFF7F;
        Flags = flags;
        if ((flags & 2) == 2)
        {
            ConfigureAdditive();
            return;
        }
        ConfigureMultiplicative();
    }

    /// <summary>0093D120(size): flags = size &lt;&lt; 20 | flags &amp; 0xFFFFF.</summary>
    public void SetTextureSize(int size) => Flags = (uint)size << 20 | Flags & 0xFFFFF;

    /// <summary>0093D2E0: flags bit 0x02 cleared; DAT_00C01198 set up once; with the asset manager's +0x4075 0093B3C0 on
    /// it; with flags bit 0x80: its bits 20..23 = 4, stage 1 gets "MultProjectorGradient.tga" (Get_Texture vt+0x30(name,
    /// 0, 0, 1); +0x64 / +0x68 = 1; 0092E800(texture, 1); released); without: bits 20..23 = 0 and stage 1 cleared. Then
    /// 0092E840(shader); the pass's vertex material: ambient, diffuse, specular and emissive 0, opacity 1, +0x6C = 1, +0x60
    /// = 1; with bit 0x80 its stage-1 mapper (+0x24) is +0x110 (made on the first need, 0097F5E0(1)) with type +0x10 = 2,
    /// else cleared (+0x6C = 1 and the old one released either way).</summary>
    public void ConfigureMultiplicative()
    {
        Flags &= 0xFFFFFFFD;
        if (!MultiplicativeShaderInitialized)
        {
            MultiplicativeShaderInitialized = true;
            MultiplicativeShader = 0x90853;
        }
        if (EnbMeshModelClass.AssetManagerCollapse) MultiplicativeShader = EnbMeshModelClass.FogShader(MultiplicativeShader);
        var pass = MaterialPass!;
        if ((Flags & 0x80) == 0x80)
        {
            MultiplicativeShader = MultiplicativeShader & 0xFF4FFFFF | 0x400000;
            var gradient = GetTexture("MultProjectorGradient.tga");
            if (gradient is not null)
            {
                gradient.AddressU = 1;
                gradient.AddressV = 1;
                pass.SetTexture(gradient, 1);
                gradient.ReleaseRef();
            }
        }
        else
        {
            MultiplicativeShader &= 0xFF0FFFFF;
            pass.SetTexture(null, 1);
        }
        pass.SetShader(MultiplicativeShader);
        var material = pass.Material!;
        material.SetAmbient(Vector3.Zero);
        material.SetDiffuse(Vector3.Zero);
        material.SetSpecular(Vector3.Zero);
        material.SetEmissive(Vector3.Zero);
        material.SetOpacity(1f);
        material.Dirty = true;
        material.Lighting = true;
        if ((Flags & 0x80) == 0x80)
        {
            GradientMapper ??= new EnbMatrixMapperClass(1);
            GradientMapper.Type = 2;
            SetStage1Mapper(material, GradientMapper);
            return;
        }
        SetStage1Mapper(material, null);
    }

    /// <summary>0093D4D0: flags bit 0x02 set; DAT_00C011A0 set up once; with the asset manager's +0x4075 0093B3C0 on it;
    /// its bits 20..23 = 2; stage 1 gets "AddProjectorGradient.tga" (as 0093D2E0); 0092E840(shader); the vertex material:
    /// ambient, diffuse and specular 0, emissive 1, opacity 1, +0x6C = 1, +0x60 = 1; its stage-1 mapper is +0x110 (made on
    /// the first need) with type 3.</summary>
    public void ConfigureAdditive()
    {
        Flags |= 2;
        if (!AdditiveShaderInitialized)
        {
            AdditiveShaderInitialized = true;
            AdditiveShader = 0x94433;
        }
        if (EnbMeshModelClass.AssetManagerCollapse) AdditiveShader = EnbMeshModelClass.FogShader(AdditiveShader);
        AdditiveShader = AdditiveShader & 0xFF2FFFFF | 0x200000;
        var pass = MaterialPass!;
        var gradient = GetTexture("AddProjectorGradient.tga");
        if (gradient is not null)
        {
            gradient.AddressU = 1;
            gradient.AddressV = 1;
            pass.SetTexture(gradient, 1);
            gradient.ReleaseRef();
        }
        pass.SetShader(AdditiveShader);
        var material = pass.Material!;
        material.SetAmbient(Vector3.Zero);
        material.SetDiffuse(Vector3.Zero);
        material.SetSpecular(Vector3.Zero);
        material.SetEmissive(Vector3.One);
        material.SetOpacity(1f);
        material.Dirty = true;
        material.Lighting = true;
        GradientMapper ??= new EnbMatrixMapperClass(1);
        GradientMapper.Type = 3;
        SetStage1Mapper(material, GradientMapper);
    }

    // The tail both share: +0x6C = 1, the new mapper referenced, the old one (+0x24) released, then stored.
    private static void SetStage1Mapper(EnbVertexMaterialClass material, EnbMatrixMapperClass? mapper)
    {
        material.Dirty = true;
        mapper?.AddRef();
        material.Mappers[1]?.ReleaseRef();
        material.Mappers[1] = mapper;
    }

    /// <summary>0093D1E0: +0x104 and +0x100 both equal DAT_00AE7244 (0).</summary>
    public bool IsZeroIntensity() => DesiredIntensity == 0f && Intensity == 0f;

    /// <summary>0093D190(mask): (flags &amp; mask) == mask.</summary>
    public bool HasFlags(uint mask) => (Flags & mask) == mask;

    /// <summary>0093D6C0: +0x10C.</summary>
    public EnbMaterialPassClass? PeekMaterialPass() => MaterialPass;

    /// <summary>DAT_00AE8728 (0.5 as a double; the product is exact under the 24-bit precision).</summary>
    private const double ProjHalfD = 0.5;
    /// <summary>DAT_00AE9AA0 (1.0 as a double).</summary>
    private const double ProjOneD = 1.0;
    /// <summary>DAT_00AE74F8 (0.1f, 0x3DCCCCCD).</summary>
    private const float ProjNearOffset = 0.1f;
    /// <summary>DAT_00B12098 (the double 0x3FC99999A0000000 = (double)0.2f): zfar times it rounded to 24 bits is the
    /// float product zfar * 0.2f.</summary>
    private const float ProjPerspectiveK = 0.2f;
    /// <summary>DAT_00AF3F1C (-0.5f).</summary>
    private const float ProjMinusHalf = -0.5f;
    /// <summary>DAT_00AE7930 (0.5f).</summary>
    private const float ProjHalf = 0.5f;
    /// <summary>DAT_00AE7964 (2.0f).</summary>
    private const float ProjTwo = 2.0f;
    /// <summary>DAT_00AF9B7C (-2.0f).</summary>
    private const float ProjMinusTwo = -2.0f;

    /// <summary>0093D6D0(hfov, vfov, znear, zfar): +0x11C = hfov, +0x120 = vfov, +0x138 = zfar, +0x134 = znear; 00965020
    /// with the same four; then flags (+0xFC) bit 0 set.</summary>
    public void SetPerspectiveProjection(float hfov, float vfov, float znear, float zfar)
    {
        HFov = hfov;
        VFov = vfov;
        ZFar = zfar;
        ZNear = znear;
        ProjectorSetPerspective(hfov, vfov, znear, zfar);
        Flags |= 1;
    }

    /// <summary>0093D730(xmin, xmax, ymin, ymax, znear, zfar): +0x124 / +0x12C / +0x130 / +0x128 / +0x138 / +0x134
    /// stored; 00965130 with the same six; then flags (+0xFC) bit 0 cleared.</summary>
    public void SetOrthoProjection(float xmin, float xmax, float ymin, float ymax, float znear, float zfar)
    {
        XMin = xmin;
        YMin = ymin;
        YMax = ymax;
        XMax = xmax;
        ZFar = zfar;
        ZNear = znear;
        ProjectorSetOrtho(xmin, xmax, ymin, ymax, znear, zfar);
        Flags &= 0xFFFFFFFE;
    }

    /// <summary>ProjectorClass 00965020(hfov, vfov, znear, zfar): FPTAN((float)(hfov * 0.5 double))
    /// (FPTAN is not narrowed by the precision control: Math.Tan stands for its extended result); the mapper (+0xC8) type
    /// = 1; +0x34..+0x70 identity; M11 = 1.0 double / that tangent (FDIVR, one rounding to float); M22 the same with vfov;
    /// dn = zfar - 0.1f; M33 = -((zfar + 0.1f) / dn); M34 = -((zfar * 0.2f) / dn); M43 = -1, M44 = 0; the local box
    /// centre (0, 0, (znear + zfar) * -0.5f), extent ((float)(FPTAN(hfov) * 0.5 double) * zfar, the same with vfov,
    /// (zfar - znear) * 0.5f); then vt+0x14 (<see cref="UpdateWorldBox"/>).</summary>
    protected void ProjectorSetPerspective(float hfov, float vfov, float znear, float zfar)
    {
        float halfH = (float)(hfov * ProjHalfD);
        double tanH = Math.Tan(halfH);
        Mapper!.Type = 1;
        Projection = Matrix4x4.Identity;
        Projection.M11 = (float)(ProjOneD / tanH);
        float halfV = (float)(vfov * ProjHalfD);
        double tanV = Math.Tan(halfV);
        Projection.M22 = (float)(ProjOneD / tanV);
        float dn = zfar - ProjNearOffset;
        float sum = zfar + ProjNearOffset;
        Projection.M33 = -(sum / dn);
        float k = zfar * ProjPerspectiveK;
        Projection.M34 = -(k / dn);
        Projection.M43 = -1f;
        Projection.M44 = 0f;
        float cz = znear + zfar;
        cz *= ProjMinusHalf;
        float ex = (float)(Math.Tan(hfov) * ProjHalfD);
        ex *= zfar;
        float ey = (float)(Math.Tan(vfov) * ProjHalfD);
        ey *= zfar;
        float ez = zfar - znear;
        ez *= ProjHalf;
        LocalBox.Center = new Vector3(0f, 0f, cz);
        LocalBox.Extent = new Vector3(ex, ey, ez);
        UpdateWorldBox();
    }

    /// <summary>ProjectorClass 00965130(xmin, xmax, ymin, ymax, znear, zfar): w = xmax - xmin; the
    /// mapper type = 0; +0x34..+0x70 identity; M11 = 2.0f / w; s = xmin + xmax, M14 = -(s / w); h = ymax - ymin (stored
    /// as a float), M22 = 2.0f / h; sy = ymin + ymax (stored), M24 = -(sy / h); dn = zfar - 0.1f, M33 = -2.0f / dn, M34 =
    /// -((zfar + 0.1f) / dn); the local box centre (s * 0.5f, sy * 0.5f, (znear + zfar) * -0.5f), extent (w * 0.5f,
    /// h * 0.5f, (zfar - znear) * 0.5f); then vt+0x14.</summary>
    protected void ProjectorSetOrtho(float xmin, float xmax, float ymin, float ymax, float znear, float zfar)
    {
        ProjectorSetOrtho(xmin, xmax, ymin, ymax, znear, zfar, Mapper!, ref Projection, ref LocalBox);
        UpdateWorldBox();
    }

    // EnbDecalGeneratorClass has a projector too.
    internal static void ProjectorSetOrtho(float xmin, float xmax, float ymin, float ymax, float znear, float zfar, EnbMatrixMapperClass mapper, ref Matrix4x4 projection,
        ref EnbAABoxClass localBox)
    {
        float w = xmax - xmin;
        float m11 = ProjTwo / w;
        mapper.Type = 0;
        projection = Matrix4x4.Identity;
        projection.M11 = m11;
        float s = xmin + xmax;
        projection.M14 = -(s / w);
        float h = ymax - ymin;
        projection.M22 = ProjTwo / h;
        float sy = ymin + ymax;
        projection.M24 = -(sy / h);
        float dn = zfar - ProjNearOffset;
        projection.M33 = ProjMinusTwo / dn;
        float sz = zfar + ProjNearOffset;
        projection.M34 = -(sz / dn);
        float cx = s * ProjHalf;
        float cy = sy * ProjHalf;
        float cz = znear + zfar;
        cz *= ProjMinusHalf;
        float ex = w * ProjHalf;
        float ey = h * ProjHalf;
        float ez = zfar - znear;
        ez *= ProjHalf;
        localBox.Center = new Vector3(cx, cy, cz);
        localBox.Extent = new Vector3(ex, ey, ez);
    }

    /// <summary>ProjectorClass Set_Transform 00964FB0(m): the twelve floats to +0x04..+0x30, then vt+0x14.</summary>
    public void SetTransform(in EnbMatrix3D m)
    {
        Transform = m;
        UpdateWorldBox();
    }

    /// <summary>ProjectorClass Get_Transform 00965010: the address of +0x04.</summary>
    public ref EnbMatrix3D GetTransform() => ref Transform;

    /// <summary>vt+0x14 of 00B11120 = 0093E3A0: 00965270; then the world box (+0x8C) as an axis box:
    /// per row r, (|b[r,2] * e.z| + |b[r,1] * e.y|) + |b[r,0] * e.x| (each product a float, AND 0x7FFFFFFF), centre
    /// +0xB0; the cullable (+0xCC) Set_Cull_Box 008C8DD0(that box, false).</summary>
    public virtual void UpdateWorldBox()
    {
        ProjectorUpdateWorldBox();
        ref var b = ref WorldBox;
        var e = b.Extent;
        float x0 = MathF.Abs(b.M11 * e.X), x1 = MathF.Abs(b.M12 * e.Y), x2 = MathF.Abs(b.M13 * e.Z);
        float y0 = MathF.Abs(b.M21 * e.X), y1 = MathF.Abs(b.M22 * e.Y), y2 = MathF.Abs(b.M23 * e.Z);
        float y = y2 + y1;
        y += y0;
        float z0 = MathF.Abs(b.M31 * e.X), z1 = MathF.Abs(b.M32 * e.Y), z2 = MathF.Abs(b.M33 * e.Z);
        float z = z2 + z1;
        z += z0;
        float x = x2 + x1;
        x += x0;
        SetCullBox(new EnbAABoxClass { Center = b.Center, Extent = new Vector3(x, y, z) }, false);
    }

    /// <summary>ProjectorClass's vt+0x14 = 00965270: the world box extent (+0xBC) = the local
    /// extent; its centre (+0xB0) = the transform times the local centre, x = ((M12 * c.y + M13 * c.z) + M11 * c.x) +
    /// M14, y = ((M22 * c.y + M21 * c.x) + M23 * c.z) + M24, z = ((M32 * c.y + M31 * c.x) + M33 * c.z) + M34; its basis
    /// 008C3CF0(transform, identity).</summary>
    protected void ProjectorUpdateWorldBox() => ProjectorUpdateWorldBox(Transform, LocalBox, ref WorldBox);

    internal static void ProjectorUpdateWorldBox(in EnbMatrix3D t, in EnbAABoxClass localBox, ref EnbOBBoxClass b)
    {
        var c = localBox.Center;
        b.Extent = localBox.Extent;
        float x = t.M12 * c.Y + t.M13 * c.Z;
        x += t.M11 * c.X;
        x += t.M14;
        float y = t.M22 * c.Y + t.M21 * c.X;
        y += t.M23 * c.Z;
        y += t.M24;
        float z = t.M32 * c.Y + t.M31 * c.X;
        z += t.M33 * c.Z;
        z += t.M34;
        b.Center = new Vector3(x, y, z);
        var identity = new EnbOBBoxClass { M11 = 1f, M22 = 1f, M33 = 1f };
        EnbMeshClass.MultiplyBasis(t, identity, ref b);
    }

    /// <summary>vt+0x1C: the render object the projector belongs to (Apply_Projectors 00492C70 skips it); 0093D030 returns
    /// 0.</summary>
    public virtual EnbRenderObjClass? GetOwnerObject() => null;

    /// <summary>vt+0x18 Pre_Render(camera transform) = 0093E1E0.</summary>
    public virtual void PreRender(in EnbMatrix3D cameraTransform) => PreRenderBase(cameraTransform);

    /// <summary>DAT_00AEDC40 (0.001f): milliseconds to seconds.</summary>
    private const float MillisecondsToSeconds = 0.001f;
    /// <summary>DAT_00B11110 (1.0f): the intensity change per second.</summary>
    private const float IntensityRate = 1.0f;
    /// <summary>DAT_00AE7240 (1.0f).</summary>
    private const float One = 1.0f;

    /// <summary>0093E1E0 (asm 0093E1E0..0093E39B), in its order: the projector's transform inverted (008C2BD0), times the
    /// camera transform (008C2CD0), the projection +0x34 times that (008DECC0) into a 4x4. step = (float)(BFAE3C - BFAE40)
    /// (an unsigned FILD) * 0.001f * 1.0f, stored as a float; d = +0x100 - +0x104 (on the stack): d &gt; step (FCOM, TEST
    /// AH,0x41: unordered goes on) -&gt; +0x104 = step + +0x104; else d &lt; -step (FCOMPP, TEST AH,0x01: unordered counts as
    /// below) -&gt; +0x104 = +0x104 - step; else +0x104 = +0x100. v = +0x108 * +0x104 (a float), 1.0f - v unless flags bit
    /// 0x02; the pass's (+0x10C) vertex material (+0x2C) gets the emissive (v, v, v) (0092EFA0). The mapper +0xC8 type
    /// (+0x10) = flags bit 0. With flags bits 20..31 zero they take the pass's stage-0 texture's +0x2C (the width). Then
    /// 0097F7A0(+0xC8, the 4x4, (float)(flags &gt;&gt; 20)) and, with one, the same on +0x110.</summary>
    protected void PreRenderBase(in EnbMatrix3D cameraTransform)
    {
        var inverse = Transform.OrthonormalInverse();
        var view = EnbMatrix3D.MultiplyTransform(inverse, cameraTransform);
        var projection = MultiplyProjection(Projection, view);
        var dx8 = EnbW3DAssetManager.Instance?.Dx8;
        uint elapsed = (dx8?.TextureClock ?? 0) - (dx8?.PreviousTextureClock ?? 0);
        float d = Intensity - DesiredIntensity;
        float step = (float)elapsed * MillisecondsToSeconds;
        step *= IntensityRate;
        if (d > step) DesiredIntensity = step + DesiredIntensity;
        else if (!(d >= -step)) DesiredIntensity -= step;
        else DesiredIntensity = Intensity;
        float v = Float108 * DesiredIntensity;
        if ((Flags & 2) != 2) v = One - v;
        var pass = MaterialPass!;
        pass.Material!.SetEmissive(new Vector3(v, v, v));
        Mapper!.Type = (Flags & 1) == 1 ? 1 : 0;
        if ((Flags & 0xFFF00000) == 0)
            Flags = Flags & 0xFFFFF | (uint)pass.Textures[0]!.Width << 20;
        Mapper.SetProjection(projection, (float)(int)(Flags >> 20));
        GradientMapper?.SetProjection(projection, (float)(int)(Flags >> 20));
    }

    /// <summary>008DECC0(a, b, out): a 4x4 (retail row-major, M11 = a[0]) times a 3x4 (b's fourth row 0, 0, 0, 1), each
    /// element in the asm's order (asm 008DECC0..008DEE5F), every step a float.</summary>
    public static Matrix4x4 MultiplyProjection(in Matrix4x4 a, in EnbMatrix3D b) => new()
    {
        M11 = (a.M11 * b.M11 + a.M12 * b.M21) + a.M13 * b.M31,
        M12 = (a.M12 * b.M22 + b.M12 * a.M11) + b.M32 * a.M13,
        M13 = (a.M12 * b.M23 + b.M13 * a.M11) + b.M33 * a.M13,
        M14 = ((a.M12 * b.M24 + b.M14 * a.M11) + b.M34 * a.M13) + a.M14,
        M21 = (a.M23 * b.M31 + a.M22 * b.M21) + a.M21 * b.M11,
        M22 = (a.M23 * b.M32 + a.M22 * b.M22) + a.M21 * b.M12,
        M23 = (a.M23 * b.M33 + a.M22 * b.M23) + a.M21 * b.M13,
        M24 = ((b.M34 * a.M23 + a.M22 * b.M24) + a.M21 * b.M14) + a.M24,
        M31 = (a.M33 * b.M31 + a.M32 * b.M21) + b.M11 * a.M31,
        M32 = (a.M33 * b.M32 + a.M32 * b.M22) + b.M12 * a.M31,
        M33 = (a.M33 * b.M33 + a.M32 * b.M23) + b.M13 * a.M31,
        M34 = ((a.M33 * b.M34 + a.M32 * b.M24) + b.M14 * a.M31) + a.M34,
        M41 = (a.M41 * b.M11 + a.M43 * b.M31) + a.M42 * b.M21,
        M42 = (b.M32 * a.M43 + b.M22 * a.M42) + b.M12 * a.M41,
        M43 = (b.M33 * a.M43 + b.M23 * a.M42) + b.M13 * a.M41,
        M44 = ((b.M34 * a.M43 + b.M24 * a.M42) + b.M14 * a.M41) + a.M44,
    };

    /// <summary>0093D6B0: the material pass's (+0x10C) stage-0 texture (its +8), not referenced.</summary>
    public EnbTextureClass? PeekTexture()
        => MaterialPass!.Textures[0];

    /// <summary>DAT_00AE784C (-1.0f): the "not given" value of 0093DBF0's near / far arguments.</summary>
    private const float OrthoUnset = -1f;
    /// <summary>DAT_00AE7A38 (0.25f).</summary>
    private const float OrthoQuarter = 0.25f;
    /// <summary>DAT_00B11140 (0.34375f).</summary>
    private const float OrthoMid = 0.34375f;

    /// <summary>0093DB90(object, direction, znear, zfar) (thiscall, RET 0x10): a null object gives false; else the
    /// object's box vt+0xFC into a stack box, vt+0x4C (Validate_Transform), and 0093DBF0(that box, the object's
    /// transform +0x1C, direction, znear, zfar). The base vt+0xFC (00462910) writes nothing: the stack box holds 0 then
    /// (nothing in the call wrote it).</summary>
    public bool ComputeOrthoProjection(EnbRenderObjClass? obj, in Vector3 direction, float znear, float zfar)
    {
        if (obj is null) return false;
        var box = default(EnbAABoxClass); // the stack box: 0 unless vt+0xFC writes it
        obj.GetObjectBox(ref box);
        obj.ValidateTransform();
        return ComputeOrthoProjection(box, obj.Transform, direction, znear, zfar);
    }

    /// <summary>0093DBF0(box, transform, direction, znear, zfar) (thiscall, RET 0x14), in its order: the box through TransformBoundingBox
    /// 008C2F30 with the transform (world centre c, extent e); s = sqrt((e.z * e.z + e.y * e.y) + e.x * e.x); d = s + s; the eye c - d * direction (per
    /// axis); Obj_Look_At 008C2780(eye, c, 0) = L; L's orthonormal inverse (008C2BD0) times the transform (008C2CD0) = M; the box through 008C2F30 with
    /// M (centre c2, extent e2). From the box's own extent (a, b, c) = (|x|, |y|, |z|): hi = a, lo = b, swapped unless a &gt;= b (FCOMP C0: NaN swaps
    /// too); unless hi &gt;= c: k = hi, hi = c, else k = c; lo = k when lo &lt; k. znear = -c2.z, zfar = (c2.z - ((k * 0.25f + lo * 0.34375f) + hi)) *
    /// -2.0f; a given znear (not -1.0f) makes znear = znear - c2.z, a given zfar zfar - c2.z. Then vt+0x10 (0093D730)(c2.x - e2.x, e2.x + c2.x, c2.y -
    /// e2.y, e2.y + c2.y, znear, zfar) and vt+4 (00964FB0)(L); true.</summary>
    public bool ComputeOrthoProjection(in EnbAABoxClass box, in EnbMatrix3D transform, in Vector3 direction, float znear, float zfar)
    {
        var world = EnbAABoxClass.TransformBoundingBox(transform, box);
        var e = world.Extent;
        float s = MathF.Sqrt(e.Z * e.Z + e.Y * e.Y + e.X * e.X);
        var eye = new Vector3(world.Center.X - (s + s) * direction.X, world.Center.Y - (s + s) * direction.Y,
            world.Center.Z - (s + s) * direction.Z);
        var look = EnbRingRenderObjClass.ObjLookAt(eye, world.Center);
        var m = EnbMatrix3D.MultiplyTransform(look.OrthonormalInverse(), transform);
        var view = EnbAABoxClass.TransformBoundingBox(m, box);
        float hi = MathF.Abs(box.Extent.X), lo = MathF.Abs(box.Extent.Y), z = MathF.Abs(box.Extent.Z);
        if (!(hi >= lo)) (hi, lo) = (lo, hi);
        float k;
        if (!(hi >= z)) { k = hi; hi = z; }
        else k = z;
        if (!(lo >= k)) lo = k;
        float cz = view.Center.Z;
        float near = -cz;
        float far = (cz - ((k * OrthoQuarter + lo * OrthoMid) + hi)) * -2.0f;
        if (!(znear == OrthoUnset || float.IsNaN(znear))) near = znear - cz;
        if (!(zfar == OrthoUnset || float.IsNaN(zfar))) far = zfar - cz;
        SetOrthoProjection(view.Center.X - view.Extent.X, view.Extent.X + view.Center.X,
            view.Center.Y - view.Extent.Y, view.Extent.Y + view.Center.Y, near, far);
        SetTransform(look);
        return true;
    }

    /// <summary>0093D670(texture): with a texture, +0x64 / +0x68 = 1 and 0092E800(texture, 0).</summary>
    public void SetTexture(EnbTextureClass? texture)
    {
        if (texture is null) return;
        texture.AddressU = 1;
        texture.AddressV = 1;
        MaterialPass!.SetTexture(texture, 0);
    }

    /// <summary>0093E0D0(camera) (thiscall, RET 4): the camera's vt+0x50 Set_Transform with this object's transform (+4);
    /// CameraSetClipPlanes 00945930(0.01f (0x3C23D70A), +0x138); +0xC4 = 0; flags (+0xFC) bit 0: +0x8C = 0 and
    /// CameraSetFieldOfView 009447A0(+0x11C, +0x120); else +0x8C = 1 and CameraSetProjectionBounds 00944750(min (+0x124,
    /// +0x12C), max (+0x128, +0x130)). Then n = (float)(flags &gt;&gt; 20) (FILD, FSTP float), the viewport min +0x90 /
    /// +0x94 = 1.0f / n and max +0x98 / +0x9C = (n - 1.0f) * (1.0f / n) (FDIV, FSUB, FMUL ST1, each rounded to float);
    /// +0xC4 = 0.</summary>
    public void ConfigureCaptureCamera(EnbCameraClass camera)
    {
        camera.SetTransform(Transform);
        camera.SetClipPlanes(BitConverter.UInt32BitsToSingle(0x3C23D70Au), ZFar);
        camera.ProjectionValid = false;
        if ((Flags & 1) == 1)
        {
            camera.ProjectionType = 0;
            camera.SetFieldOfView(HFov, VFov);
        }
        else
        {
            camera.ProjectionType = 1;
            camera.SetProjectionBounds(new Vector2(XMin, YMin), new Vector2(XMax, YMax));
        }
        float n = (int)(Flags >> 20);
        float inverse = 1f / n;
        float far = (n - 1f) * inverse;
        camera.ViewportMin = new Vector2(inverse, inverse);
        camera.ViewportMax = new Vector2(far, far);
        camera.ProjectionValid = false;
    }

    /// <summary>0093DF00(render object, render info) (thiscall, RET 8): a null object (or info) gives false. Without a
    /// render target (+0x114) true and nothing else. Else: the info's +0x14 = this; the render-target set 00926A20(target,
    /// depth +0x118); the capture camera 0093E0D0 on the info's camera; the clear colour (0, 0, 0) when flags (+0xFC) bit
    /// 1 is set, else (1, 1, 1); the device-check byte 00BFAE75 kept; WW3DBeginRender 00917AC0(1, depth set, colour, 0);
    /// the single-object render 00917F70(object, info); WW3DEndRender 00918120(0); 00BFAE75 restored; the target reset
    /// 00926AD0(0, 0); true. The port's info is a ref and never null.</summary>
    public bool RenderToTarget(EnbRenderObjClass? obj, ref EnbRenderInfoClass rinfo)
    {
        if (obj is null) return false;
        var target = RenderTarget;
        var depth = DepthStencil;
        if (target is null) return true;
        rinfo.OffscreenTarget = this;
        var dx8 = EnbWW3D.MeshRenderer!.Dx8;
        dx8.SetRenderTarget(target, depth);
        ConfigureCaptureCamera(rinfo.Camera);
        var colour = (Flags & 2) == 2 ? Vector3.Zero : new Vector3(1f, 1f, 1f);
        bool validate = dx8.ValidateBeforeDraw;
        EnbWW3D.BeginRender(true, depth is not null, colour, null);
        EnbWW3D.RenderObject(obj, ref rinfo);
        EnbWW3D.EndRender(false);
        dx8.ValidateBeforeDraw = validate;
        dx8.SetRenderTargetSurface(null, false);
        return true;
    }

    /// <summary>0093E020(target, depth): the target referenced, the old +0x114 released, stored; with a target 0093D670's
    /// body on it; the depth-stencil referenced, the old +0x118 released, stored.</summary>
    public void SetRenderTarget(EnbTextureClass? target, EnbTextureClass? depth)
    {
        target?.AddRef();
        RenderTarget?.ReleaseRef();
        RenderTarget = target;
        if (target is not null)
        {
            target.AddressU = 1;
            target.AddressV = 1;
            MaterialPass!.SetTexture(target, 0);
        }
        depth?.AddRef();
        DepthStencil?.ReleaseRef();
        DepthStencil = depth;
    }

    /// <summary>0093D060 then 00964F80, in their order: +0x110 released and cleared, +0x10C, +0x114 and +0x118 the same;
    /// the multi-list object unlinked (009D0F50); the cullable's 008C8DC0 (nothing); the projector's mapper +0xC8 released
    /// and cleared.</summary>
    protected override void Destruct()
    {
        GradientMapper?.ReleaseRef();
        GradientMapper = null;
        MaterialPass?.ReleaseRef();
        MaterialPass = null;
        RenderTarget?.ReleaseRef();
        RenderTarget = null;
        DepthStencil?.ReleaseRef();
        DepthStencil = null;
        EnbMultiListObject.UnlinkAll(this);
        Mapper?.ReleaseRef();
        Mapper = null;
    }

    /// <summary>Get_Texture (DAT_00BFAEE0 vt+0x30 = 0091DE00(name, 0, 0, 1)).</summary>
    internal static EnbTextureClass? GetTexture(string name)
        => EnbW3DAssetManager.Instance!
            .GetTexture(name, 0, 0, true);
}

/// <summary>MatrixMapperClass (0xA4, vtable 00B12EAC; constructor 0097F5E0 over 00932150(stage)): +0x0C the flags (0),
/// +0x10 the type (0), +0x14 and +0x54 two 4x4 matrices (identity), +0x94 a vector (0), +0xA0 0.5.</summary>
public class EnbMatrixMapperClass : EnbTextureMapperClass
{
    /// <summary>+0x0C.</summary>
    public uint MapperFlags;
    /// <summary>+0x10.</summary>
    public int Type;
    /// <summary>+0x14..+0x50.</summary>
    public Matrix4x4 ViewToTexture = Matrix4x4.Identity;
    /// <summary>+0x54..+0x90.</summary>
    public Matrix4x4 ViewSpaceProjection = Matrix4x4.Identity;
    /// <summary>+0x94..+0x9C.</summary>
    public Vector3 ViewSpaceDirection = Vector3.Zero;
    /// <summary>+0xA0.</summary>
    public float GradientUCoord = 0.5f;

    /// <summary>0097F5E0(stage).</summary>
    public EnbMatrixMapperClass(uint stage) : base(stage)
    {
        MapperFlags = 0;
        Type = 0;
    }

    /// <summary>The copy part of a derived clone (00980AB0): reference 1, the stage as it is, +0x0C..+0xA0 copied.</summary>
    protected EnbMatrixMapperClass(EnbMatrixMapperClass source) : base(source)
    {
        MapperFlags = source.MapperFlags;
        Type = source.Type;
        ViewToTexture = source.ViewToTexture;
        ViewSpaceProjection = source.ViewSpaceProjection;
        ViewSpaceDirection = source.ViewSpaceDirection;
        GradientUCoord = source.GradientUCoord;
    }

    /// <summary>vt+0x0C of 00B12EAC = 0097F6A0: returns 0, no copy; the port returns null as retail.</summary>
    public override EnbTextureMapperClass Clone() => null!;

    /// <summary>DAT_00AE7964 (2.0f).</summary>
    private const float Two = 2.0f;
    /// <summary>DAT_00AE8728 (0.5 as a double; exact under the 24-bit precision).</summary>
    private const float HalfD = 0.5f;
    /// <summary>DAT_00AE7930 (0.5f).</summary>
    private const float Half = 0.5f;

    /// <summary>0097F7A0(matrix, size): +0x14..+0x50 = the matrix, then 0097F810(size).</summary>
    public void SetProjection(in Matrix4x4 matrix, float size)
    {
        ViewToTexture = matrix;
        UpdateViewSpace(size);
    }

    /// <summary>0097F810(size) (asm 0097F810..0097F9D3): f = ((size - 2.0f) * 0.5) / size (kept on the stack); with m =
    /// +0x14: row 0 of +0x54 = (m row 0 + m row 3) * f, row 1 = (m row 3 - m row 1) * f; row 2 with +0x0C bit 0 = m row 3
    /// * 0.5f - m row 2 * 0.5f, else (m row 3 + m row 2) * 0.5f; row 3 = m row 3. +0x94 = -(m row 2 x, y, z); its length
    /// sum (x*x + y*y) + z*z, unless 0.0f, gives 00447C40's factor, each component times it stored.</summary>
    public void UpdateViewSpace(float size)
    {
        float f = (size - Two) * HalfD;
        f /= size;
        var m = ViewToTexture;
        var p = new Matrix4x4
        {
            M11 = (m.M11 + m.M41) * f, M12 = (m.M12 + m.M42) * f, M13 = (m.M13 + m.M43) * f, M14 = (m.M14 + m.M44) * f,
            M21 = (m.M41 - m.M21) * f, M22 = (m.M42 - m.M22) * f, M23 = (m.M43 - m.M23) * f, M24 = (m.M44 - m.M24) * f,
        };
        if ((MapperFlags & 1) == 1)
        {
            p.M31 = m.M41 * Half - m.M31 * Half;
            p.M32 = m.M42 * Half - m.M32 * Half;
            p.M33 = m.M43 * Half - m.M33 * Half;
            p.M34 = m.M44 * Half - m.M34 * Half;
        }
        else
        {
            p.M31 = (m.M41 + m.M31) * Half;
            p.M32 = (m.M42 + m.M32) * Half;
            p.M33 = (m.M43 + m.M33) * Half;
            p.M34 = (m.M34 + m.M44) * Half;
        }
        p.M41 = m.M41;
        p.M42 = m.M42;
        p.M43 = m.M43;
        p.M44 = m.M44;
        ViewSpaceProjection = p;
        var dir = new Vector3(-m.M31, -m.M32, -m.M33);
        float sum = dir.X * dir.X + dir.Y * dir.Y;
        sum += dir.Z * dir.Z;
        if (sum != 0f)
        {
            float scale = EnbCollisionMath.InvSqrt(sum);
            dir = new Vector3(scale * dir.X, scale * dir.Y, scale * dir.Z);
        }
        ViewSpaceDirection = dir;
    }

    /// <summary>0097F9E0(point): per output row r of +0x54 (rows 0, 1 and 3) ((m[r,0] * p.x + m[r,2] *
    /// p.z) + m[r,1] * p.y) + m[r,3].</summary>
    public Vector3 ComputeTextureCoordinate(Vector3 p)
    {
        var m = ViewSpaceProjection;
        float u = m.M11 * p.X + m.M13 * p.Z;
        u += m.M12 * p.Y;
        u += m.M14;
        float v = m.M21 * p.X + m.M23 * p.Z;
        v += m.M22 * p.Y;
        v += m.M24;
        float w = m.M41 * p.X + m.M43 * p.Z;
        w += m.M42 * p.Y;
        w += m.M44;
        return new Vector3(u, v, w);
    }

    /// <summary>vt+0x20 of 00B12EAC = 00980960: the sixteen floats of +0x54 (<see cref="ViewSpaceProjection"/>) as they are.</summary>
    public override Matrix4x4 ComputeTextureMatrix(EnbDX8Wrapper dx8) => ViewSpaceProjection;

    /// <summary>vt+0x14 of 00B12EAC = 0097FA50(texCoordIndex) (the argument is not read), by the type (+0x10): 0
    /// the +0x54 matrix through the transform its stage selects (transposed, as 00511E00 does), then TSS 0x0B = 0x20000 (camera-space
    /// position) and 0x18 = 2 through the stage cache; 1 the 4x4 {+0x54 row 0, row 1, row 3, row 3 unset} the same way, then 0x0B = 0x20000
    /// and 0x18 = 0x103 (count 3, projected); 2 {(0, 0, 0, +0xA0), +0x54 row 2, rows 2..3 unset} through 00511E00(stage + 0x10), then
    /// 009217E0 0x0B = 0x20000 and 0x18 = 2; 3 {(0, 0, 0, +0xA0), (+0x94, +0x98, +0x9C, 0), rows 2..3 unset}, 0x0B = 0x10000 (camera-space
    /// normal), 0x18 = 2; any other type nothing. The 4x4 at ESP+0x50 is built by 00410528 with 004012CB (= 00468E70, which writes
    /// nothing), so its unset rows are stack nothing in the call writes: 0f. 00511E00 (and the case 1 inline transpose) turns input row r
    /// into output column r, so type 1's row 3 reaches only output column 4 and types 2 / 3's rows 2..3 only output columns 3..4; TSS 0x18
    /// = 0x103 (COUNT3 | PROJECTED) reads columns 1..3 with column 3 as the divisor (type 1) and 0x18 = 2 (COUNT2) reads columns 1..2
    /// (types 2, 3), so the value never reaches the screen and 0f is exact for every used output.</summary>
    public override void Apply(EnbDX8Wrapper dx8, int texCoordIndex)
    {
        var m = ViewSpaceProjection;
        switch (Type)
        {
            case 0:
                SetTextureTransform(dx8, Stage, m);
                dx8.SetStageStateCached((int)Stage, 0x0B, 0x20000);
                dx8.SetStageStateCached((int)Stage, 0x18, 2);
                return;
            case 1:
            {
                var t = new Matrix4x4(m.M11, m.M12, m.M13, m.M14, m.M21, m.M22, m.M23, m.M24, m.M41, m.M42, m.M43, m.M44,
                    0f, 0f, 0f, 0f); // row 3 unwritten in the call: 0f (reaches output column 4 only)
                SetTextureTransform(dx8, Stage, t);
                dx8.SetStageStateCached((int)Stage, 0x0B, 0x20000);
                dx8.SetStageStateCached((int)Stage, 0x18, 0x103);
                return;
            }
            case 2:
            {
                var t = new Matrix4x4(0f, 0f, 0f, GradientUCoord, m.M31, m.M32, m.M33, m.M34, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f); // rows 2..3 unwritten in the call: 0f (output columns 3..4 only)
                SetTextureTransform(dx8, Stage, t);
                dx8.SetStageStateCached((int)Stage, 0x0B, 0x20000);
                dx8.SetStageStateCached((int)Stage, 0x18, 2);
                return;
            }
            case 3:
            {
                var d = ViewSpaceDirection;
                var t = new Matrix4x4(0f, 0f, 0f, GradientUCoord, d.X, d.Y, d.Z, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f); // rows 2..3 unwritten in the call: 0f (output columns 3..4 only)
                SetTextureTransform(dx8, Stage, t);
                dx8.SetStageStateCached((int)Stage, 0x0B, 0x10000);
                dx8.SetStageStateCached((int)Stage, 0x18, 2);
                return;
            }
        }
    }
}
