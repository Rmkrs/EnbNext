using System.Buffers.Binary;
using System.Numerics;

namespace EnbNext.RetailRender;

/// <summary>A ring scale key (0xC bytes): x, y, then the time (the 00B108C8 channels).</summary>
public struct EnbPrimitiveVec2Key : IEnbPrimitiveKey<EnbPrimitiveVec2Key>
{
    /// <summary>The time 0, the value left as it is (00913BE0).</summary>
    public static unsafe void Construct(EnbPrimitiveVec2Key* slot) => slot->Time = 0f;
    public static float TimeOf(in EnbPrimitiveVec2Key key) => key.Time;

    public Vector2 Value;
    public float Time;
    public EnbPrimitiveVec2Key(Vector2 value, float time) { Value = value; Time = time; }
}

/// <summary>The W3D ring definition the constructor 00910B20 reads: +8 the name, +0x28 the centre, +0x34 the extent,
/// +0x74 the texture name.</summary>
public struct EnbW3dRingHeader
{
    public string Name;
    public Vector3 Center;
    public Vector3 Extent;
    public string TextureName;
}

/// <summary>RingRenderObjClass (0x1EC bytes, Class_ID 0x1E; vtables 00B10700 / 00B106EC at +8 / 00B106E8 at +0x10). +0x8C
/// the animation time, +0x90 the duration, +0x94 the animating byte, +0x98 the LOD bias, +0x9C the LOD level (0..20),
/// +0xA0..+0xF4 the LOD values, +0xF8 the colour channel (00B10640), +0x110 the alpha channel (00B10630), +0x128 the
/// inner scale channel and +0x140 the outer scale channel (00B108C8: vt+0 00910AA0, vt+4 00913F00, vt+8 / vt+0xC the
/// chunk save / load 00913D70 / 00913DE0), +0x158 the name, +0x178 / +0x184 the object box, +0x190 the inner radius,
/// +0x198 the outer radius, +0x1A0 the texture tiling, +0x1A4 the colour, +0x1B0 the alpha, +0x1B4 the inner scale,
/// +0x1BC the outer scale, +0x1C4 the flags, +0x1C8 the vertex material, +0x1CC the shader, +0x1D0 the texture, +0x1D4
/// the world box. 00B10700's slots end at vt+0x1C4 (009121A0); 00B108C8 follows it. Functions: 00912680, 00913610,
/// 009116C0, 00910DD0, 00910FE0, 008C2780, the LOD slots and 00913F00 with the asm, raw 00911B30, 00913730 with the asm,
/// 00911560, 00911190, 00910B20, 009139F0, 00913980, 00AE9B28 (raw 00912220 / 00912550).</summary>
public sealed class EnbRingRenderObjClass : EnbRenderObjClass
{
    /// <summary>00AE7930.</summary>
    private const float Half = 0.5f;
    /// <summary>00AE7E14 (0x3A83126F).</summary>
    private static readonly float Milliseconds = BitConverter.UInt32BitsToSingle(0x3A83126F);

    /// <summary>BFA980: the LOD meshes, built once (BFAE18) by the first constructor; level 0 stays empty.</summary>
    public static readonly EnbRingMeshClass[] LodMeshes = NewLodMeshes();
    private static EnbRingMeshClass[] NewLodMeshes()
    {
        var meshes = new EnbRingMeshClass[21];
        for (int i = 0; i < meshes.Length; i++) meshes[i] = new EnbRingMeshClass();
        return meshes;
    }

    /// <summary>BFA964: the LOD costs, [0] = 1e-6 (0x358637BD), [k] the face count of level k.</summary>
    public static readonly float[] LodCosts = new float[21];
    /// <summary>BFAE18.</summary>
    public static bool LodTablesBuilt;

    public float Time;
    public float Duration;
    public bool Animating;
    public float LodBias = 1f;
    public int LodLevel = 0x14;
    /// <summary>+0xA0..+0xF4.</summary>
    public readonly float[] Values = new float[22];
    public readonly EnbPrimitiveChannel<EnbPrimitiveVec3Key> ColorChannel = new();
    public readonly EnbPrimitiveChannel<EnbPrimitiveFloatKey> AlphaChannel = new();
    public readonly EnbPrimitiveChannel<EnbPrimitiveVec2Key> InnerScaleChannel = new();
    public readonly EnbPrimitiveChannel<EnbPrimitiveVec2Key> OuterScaleChannel = new();
    public string Name = "";
    public Vector3 ObjCenter;
    public Vector3 ObjExtent = new(1f, 1f, 1f);
    public Vector2 InnerRadius = new(0.5f, 0.5f);
    public Vector2 OuterRadius = new(1f, 1f);
    public int TextureTiling = 5;
    public Vector3 Color = new(0.75f, 0.75f, 0.75f);
    public float Alpha = 1f;
    public Vector2 InnerScale = new(1f, 1f);
    public Vector2 OuterScale = new(1f, 1f);
    /// <summary>+0x1C4: bit 0 camera aligned, bit 1 looping.</summary>
    public uint Flags;
    public EnbVertexMaterialClass? Material;
    public uint Shader;
    public EnbTextureClass? Texture;
    /// <summary>+0x1D4..+0x1E8.</summary>
    public EnbAABoxClass CachedBox;

    /// <summary>The LOD tables both constructors build once (asm 00910F16..00910F66): n from 10.0, level k = 00913730(1.0,
    /// ftol(n)), its face count (FILD) the cost, n + 2.0 (00AE7964).</summary>
    private static void BuildLodTables()
    {
        if (LodTablesBuilt) return;
        LodCosts[0] = BitConverter.UInt32BitsToSingle(0x358637BD);
        float n = 10f;
        for (int k = 1; k <= 20; k++)
        {
            LodMeshes[k].Generate(1f, (int)n);
            LodCosts[k] = LodMeshes[k].FaceCount;
            n = n + 2f;
        }
        LodTablesBuilt = true;
    }

    /// <summary>00910B20(definition): the members, the LOD tables, 00911560, the name strcpy'd into +0x158, the object box,
    /// vt+0x1C4, the texture (asset manager vt+0x30(name, 0, 0, 1)) when the name is not empty, the LOD values.</summary>
    public EnbRingRenderObjClass(EnbW3dRingHeader def)
    {
        try
        {
            BuildLodTables();
            InitMaterial();
            Name = def.Name;
            ObjCenter = def.Center;
            ObjExtent = def.Extent;
            UpdateCachedBox();
            if (!string.IsNullOrEmpty(def.TextureName))
                Texture = EnbW3DAssetManager.Instance!
                    .GetTexture(def.TextureName, 0, 0, true);
            ComputeValues();
        }
        catch
        {
            // Not in retail: nobody has the object yet, so it goes with what it has.
            ReleaseRef();
            throw;
        }
    }

    /// <summary>00910DD0(source): the members, the LOD tables, 00911560, then 00911190 (the base assignment 00941A60, the
    /// name through vt+0x14(vt+0x10), +0x1A4..+0x1C4, the shader, the world box, the time and duration, the object box, the
    /// four channels' keys and last indices, the radii and tiling, the texture referenced; the bias, LOD level and
    /// material are not copied), the LOD values.</summary>
    private EnbRingRenderObjClass(EnbRingRenderObjClass source)
    {
        try
        {
            BuildLodTables();
            InitMaterial();
            AssignBase(source);
            SetName(source.GetName());
            Color = source.Color;
            Alpha = source.Alpha;
            InnerScale = source.InnerScale;
            OuterScale = source.OuterScale;
            Flags = source.Flags;
            Shader = source.Shader;
            CachedBox = source.CachedBox;
            Time = source.Time;
            Duration = source.Duration;
            ObjCenter = source.ObjCenter;
            ObjExtent = source.ObjExtent;
            ColorChannel.CopyFrom(source.ColorChannel);
            AlphaChannel.CopyFrom(source.AlphaChannel);
            InnerScaleChannel.CopyFrom(source.InnerScaleChannel);
            OuterScaleChannel.CopyFrom(source.OuterScaleChannel);
            InnerRadius = source.InnerRadius;
            OuterRadius = source.OuterRadius;
            TextureTiling = source.TextureTiling;
            source.Texture?.AddRef();
            Texture?.ReleaseRef();
            Texture = source.Texture;
            ComputeValues();
        }
        catch
        {
            // Not in retail: nobody has the object yet, so it goes with what it has.
            ReleaseRef();
            throw;
        }
    }

    /// <summary>00911560: the old material released; a new one (0092E8D0) with ambient, diffuse and specular 0, emissive 1,
    /// opacity 0.25, shininess 0; the shader = C01190.</summary>
    private void InitMaterial()
    {
        Material?.ReleaseRef();
        Material = null;
        Material = new EnbVertexMaterialClass();
        Material.SetAmbient(new Vector3(0f, 0f, 0f));
        Material.SetDiffuse(new Vector3(0f, 0f, 0f));
        Material.SetSpecular(new Vector3(0f, 0f, 0f));
        Material.SetEmissive(new Vector3(1f, 1f, 1f));
        Material.SetOpacity(0.25f);
        Material.SetShininess(0f);
        Shader = EnbSphereRenderObjClass.PresetShaderC01190;
    }

    /// <summary>The constructors' values: FLT_MAX, ((1 - 0.5 / (c * c)) * bias) / c for levels 1..20, -1.</summary>
    private void ComputeValues()
    {
        Values[0] = EnbPredictiveLodOptimizer.AtMinLod;
        for (int k = 1; k <= 20; k++)
        {
            float c = LodCosts[k];
            Values[k] = (1f - Half / (c * c)) * LodBias / c;
        }
        Values[21] = EnbPredictiveLodOptimizer.AtMaxLod;
    }

    /// <summary>vt+4 = 00910A80 / 00910FE0: the material and the texture released, the channels freed.</summary>
    protected override void Destruct()
    {
        Material?.ReleaseRef();
        Material = null;
        Texture?.ReleaseRef();
        Texture = null;
        OuterScaleChannel.Destruct();
        InnerScaleChannel.Destruct();
        AlphaChannel.Destruct();
        ColorChannel.Destruct();
        base.Destruct();
    }

    /// <summary>vt+8 = 00911AF0: a new 0x1EC object through 00910DD0.</summary>
    public override EnbRenderObjClass Clone() => new EnbRingRenderObjClass(this);

    /// <summary>vt+0xC = 00911B20: 0x1E.</summary>
    public override int GetClassId() => 0x1E;

    /// <summary>vt+0x10 = 00911680: +0x158.</summary>
    public override string? GetName() => Name;

    /// <summary>vt+0x14 = 00911690: strcpy into +0x158; a null name faults in retail's strlen.</summary>
    public override void SetName(string? name)
        { _ = name!.Length; Name = name; } // 00911690's strlen reads the name: a null one faults there, as retail

    /// <summary>vt+0x20 = 00911620: __ftol(BFA964[LOD]).</summary>
    public override int GetNumPolys() => (int)LodCosts[LodLevel];

    /// <summary>00911640: the new texture referenced, the old one released, +0x1D0 = it.</summary>
    public void SetTexture(EnbTextureClass? texture)
    {
        texture?.AddRef();
        Texture?.ReleaseRef();
        Texture = texture;
    }

    /// <summary>vt+0x50 = 00912160: TransformSetMatrix3x4, then vt+0x1C4.</summary>
    public override void SetTransform(in EnbMatrix3D m)
    {
        base.SetTransform(m);
        UpdateCachedBox();
    }

    /// <summary>vt+0x54 = 00912180: 00941CF0, then vt+0x1C4.</summary>
    public override void SetPosition(Vector3 p)
    {
        base.SetPosition(p);
        UpdateCachedBox();
    }

    /// <summary>vt+0x1C4 = 009121A0: +0x1D8 = M24 + c.y, +0x1D4 = M14 + c.x, +0x1DC = M34 + c.z; the extent copied.</summary>
    public void UpdateCachedBox()
    {
        float y = Transform.M24 + ObjCenter.Y;
        float x = Transform.M14 + ObjCenter.X;
        float z = Transform.M34 + ObjCenter.Z;
        CachedBox.Center = new Vector3(x, y, z);
        CachedBox.Extent = ObjExtent;
    }

    /// <summary>vt+0xF8 = 00912220 (asm): the object centre; radius sqrt((x * x + y * y) + z * z) of the extent.</summary>
    public override void GetObjectSphere(ref EnbSphereClass sphere)
    {
        var e = ObjExtent;
        float sum = e.X * e.X + e.Y * e.Y + e.Z * e.Z;
        sphere.Center = ObjCenter;
        sphere.Radius = MathF.Sqrt(sum);
    }

    /// <summary>vt+0xFC = 00912280: the object box.</summary>
    public override void GetObjectBox(ref EnbAABoxClass box)
    {
        box.Center = ObjCenter;
        box.Extent = ObjExtent;
    }

    /// <summary>vt+0x164 = 00912480: nothing for 1.0; else both scales and every key of both scale channels times s.</summary>
    public override void Scale(float scale)
    {
        if (scale == 1f) return;
        InnerScale = new Vector2(scale * InnerScale.X, scale * InnerScale.Y);
        OuterScale = new Vector2(scale * OuterScale.X, scale * OuterScale.Y);
        ScaleKeys(InnerScaleChannel, scale, scale);
        ScaleKeys(OuterScaleChannel, scale, scale);
    }

    /// <summary>vt+0x160 = 00912550 (RET 0xC): x and y as for 00912480, z unused, no 1.0 test.</summary>
    public override void Scale(float x, float y, float z)
    {
        InnerScale = new Vector2(x * InnerScale.X, y * InnerScale.Y);
        OuterScale = new Vector2(x * OuterScale.X, y * OuterScale.Y);
        ScaleKeys(InnerScaleChannel, x, y);
        ScaleKeys(OuterScaleChannel, x, y);
    }

    private static void ScaleKeys(EnbPrimitiveChannel<EnbPrimitiveVec2Key> channel, float x, float y)
    {
        ref var keys = ref channel.Keys;
        for (int i = 0; i < keys.Count; i++)
        {
            var k = keys[i];
            k.Value = new Vector2(x * k.Value.X, y * k.Value.Y);
            keys[i] = k;
        }
    }

    // 00910900 / 00910880 / 00910980 / 00910A00's tail: visible (vt+0x174) and not animating -> animating, time 0; not
    // visible and animating -> not animating, time 0.
    private void SyncAnimating()
    {
        if (IsNotHiddenAtAll() && !Animating)
        {
            Animating = true;
            Time = 0f;
            return;
        }
        if (!IsNotHiddenAtAll() && Animating)
        {
            Animating = false;
            Time = 0f;
        }
    }

    /// <summary>vt+0x17C = 00910900: 0x100 set or cleared, then the animating state.</summary>
    public override void SetVisible(bool visible)
    {
        base.SetVisible(visible);
        SyncAnimating();
    }

    /// <summary>vt+0x184 = 00910880: 0x200 cleared when hidden, else set, then the animating state.</summary>
    public override void SetHidden(bool hidden)
    {
        base.SetHidden(hidden);
        SyncAnimating();
    }

    /// <summary>vt+0x18C = 00910980: 0x400 the same way, then the animating state.</summary>
    public override void SetAnimationHidden(bool hidden)
    {
        base.SetAnimationHidden(hidden);
        SyncAnimating();
    }

    /// <summary>vt+0x194 = 00910A00: 0x800 set or cleared, then the animating state.</summary>
    public override void SetForceVisible(bool forceVisible)
    {
        base.SetForceVisible(forceVisible);
        SyncAnimating();
    }

    /// <summary>vt+0x104 = 009122C0 (asm): when visible (vt+0x174): s = vt+0x15C(camera); values[0] = FLT_MAX, values[k] =
    /// (((1 - 0.5 / (c * c)) * bias) * s) / c, values[21] = -1; then 0096F0C0.</summary>
    public override void PrepareLod(EnbCameraClass camera)
    {
        if (!IsNotHiddenAtAll()) return;
        float s = GetScreenSize(camera);
        Values[0] = EnbPredictiveLodOptimizer.AtMinLod;
        for (int k = 1; k <= 20; k++)
        {
            float c = LodCosts[k];
            Values[k] = (1f - Half / (c * c)) * LodBias * s / c;
        }
        Values[21] = EnbPredictiveLodOptimizer.AtMaxLod;
        EnbPredictiveLodOptimizer.Add(this);
    }

    /// <summary>vt+0x10C = 00912340: up to 20.</summary>
    public override void IncrementLod()
    {
        if (LodLevel < 0x14) LodLevel++;
    }

    /// <summary>vt+0x110 = 00912360: down to 0.</summary>
    public override void DecrementLod()
    {
        if (LodLevel > 0) LodLevel--;
    }

    /// <summary>vt+0x114 = 00912380: vt+0x20 through FILD.</summary>
    public override float GetCost() => GetNumPolys();

    /// <summary>vt+0x118 = 00912390: values[LOD].</summary>
    public override float GetValue() => Values[LodLevel];

    /// <summary>vt+0x11C = 009123A0: values[LOD + 1].</summary>
    public override float GetPostIncrementValue() => Values[LodLevel + 1];

    /// <summary>vt+0x120 = 009123B0: clamped to 0..20.</summary>
    public override void SetLodLevel(int level) => LodLevel = level < 0 ? 0 : level > 0x14 ? 0x14 : level;

    /// <summary>vt+0x124 = 009123E0.</summary>
    public override int GetLodLevel() => LodLevel;

    /// <summary>vt+0x128 = 009123F0: 0x15.</summary>
    public override int GetLodCount() => 0x15;

    /// <summary>vt+0x12C = 00910850: the bias when above 0.0, else 0.</summary>
    public override void SetLodBias(float bias) => LodBias = bias > 0f ? bias : 0f;

    /// <summary>vt+0x130 = 00912400 (asm): values[0] = FLT_MAX, values[k] = (((1 - 0.5 / (c * c)) * screen) * bias) / c,
    /// values[21] = -1; costs[0..20] = BFA964; 0.</summary>
    public override int CalculateCostValueArrays(float screenSize, Span<float> values, Span<float> costs)
    {
        values[0] = EnbPredictiveLodOptimizer.AtMinLod;
        for (int k = 1; k <= 20; k++)
        {
            float c = LodCosts[k];
            values[k] = (1f - Half / (c * c)) * screenSize * LodBias / c;
        }
        values[21] = EnbPredictiveLodOptimizer.AtMaxLod;
        for (int k = 0; k < 21; k++) costs[k] = LodCosts[k];
        return 0;
    }

    /// <summary>00913F00 (asm): the last value when its time is not above t; the bracket as 00910020; s = (t - a.t) / (b.t -
    /// a.t); x = (b.x - a.x) * s + a.x, y = s * (b.y - a.y) + a.y.</summary>
    public static Vector2 Evaluate(EnbPrimitiveChannel<EnbPrimitiveVec2Key> channel, float t)
    {
        ref var keys = ref channel.Keys;
        if (!channel.Bracket(t, out int ai, out int bi)) return keys[keys.Count - 1].Value;
        var a = keys[ai];
        var b = keys[bi];
        float s = (t - a.Time) / (b.Time - a.Time);
        float x = (b.Value.X - a.Value.X) * s + a.Value.X;
        float y = s * (b.Value.Y - a.Value.Y) + a.Value.Y;
        return new Vector2(x, y);
    }

    /// <summary>00912680: only while animating with a key in any channel. Time = 1.0 when the duration is not above 0.0,
    /// else ((float)(BFAE3C - BFAE40) * 0.001) / duration + time; looping (flag 2) and above 1.0 -> time - 1.0. Then the
    /// colour, alpha and inner scale from their channels; the outer scale, then the object extent = (+0x198 * outer.x,
    /// outer.y * +0x19C, 0) and vt+0x1BC.</summary>
    public void Animate()
    {
        if (!Animating) return;
        if (ColorChannel.Keys.Count <= 0 && AlphaChannel.Keys.Count <= 0 && InnerScaleChannel.Keys.Count <= 0
            && OuterScaleChannel.Keys.Count <= 0)
            return;
        if (Duration <= 0f) Time = 1f;
        else
        {
            var dx8 = EnbW3DAssetManager.Instance?.Dx8;
            uint elapsed = (dx8?.TextureClock ?? 0) - (dx8?.PreviousTextureClock ?? 0);
            Time = EnbX87.MulU32(elapsed, Milliseconds) / Duration + Time;
        }
        if ((Flags & 2) != 0 && 1f < Time) Time = Time - 1f;
        if (ColorChannel.Keys.Count > 0) Color = EnbSphereRenderObjClass.Evaluate(ColorChannel, Time);
        if (AlphaChannel.Keys.Count > 0) Alpha = EnbSphereRenderObjClass.Evaluate(AlphaChannel, Time);
        if (InnerScaleChannel.Keys.Count > 0) InnerScale = Evaluate(InnerScaleChannel, Time);
        if (OuterScaleChannel.Keys.Count > 0)
        {
            OuterScale = Evaluate(OuterScaleChannel, Time);
            ObjExtent = new Vector3(OuterRadius.X * OuterScale.X, OuterScale.Y * OuterRadius.Y, 0f);
            UpdateCachedBoundingVolumes();
        }
    }

    /// <summary>008C2780 Obj_Look_At(p, t, 0) (asm on): d = t - p; l2 = dy * dy + dx * dx, l = sqrt(l2); yaw (sin,
    /// cos) = (dy / l, dx / l) as (1 / l) * dy, (1 / l) * dx, or (0, 1) when l2 is 0 or unordered; L2 = dz * dz + l2; pitch
    /// (sin, cos) = (r * dz, l * r) with r = 00405F1A(L2) (the reciprocal square root), or (0, 1); the rows (0, 0, -1, p.x),
    /// (-1, 0, 0, p.y), (0, 1, 0, p.z); per row the yaw m0 = m0 * cos - m2 * sin, m2 = m2 * cos + m0 * sin, the pitch m1 = m1
    /// * cos + m2 * sin, m2 = m2 * cos - m1 * sin, the roll FSIN / FCOS of -0.0: m0 = m1 * s + m0 * c, m1 = m1 * c - m0 * s
    /// (each from the row's old values).</summary>
    public static EnbMatrix3D ObjLookAt(Vector3 p, Vector3 t)
    {
        float dx = t.X - p.X;
        float dy = t.Y - p.Y;
        float dz = t.Z - p.Z;
        float l2 = dy * dy + dx * dx;
        float l = MathF.Sqrt(l2);
        float sinY = 0f, cosY = 1f;
        if (!(l2 == 0f || float.IsNaN(l2)))
        {
            float inv = 1f / l;
            sinY = inv * dy;
            cosY = inv * dx;
        }
        float len2 = dz * dz + l2;
        float sinP = 0f, cosP = 1f;
        if (!(len2 == 0f || float.IsNaN(len2)))
        {
            float r = EnbCollisionMath.InvSqrt(len2);
            sinP = r * dz;
            cosP = l * r;
        }
        const float sinR = -0f;
        const float cosR = 1f;
        var look = new EnbMatrix3D { M13 = -1f, M14 = p.X, M21 = -1f, M24 = p.Y, M32 = 1f, M34 = p.Z };
        Turn(ref look.M11, ref look.M12, ref look.M13);
        Turn(ref look.M21, ref look.M22, ref look.M23);
        Turn(ref look.M31, ref look.M32, ref look.M33);
        return look;

        // The yaw, the pitch and the roll on one row; no row reads another.
        void Turn(ref float r0, ref float r1, ref float r2)
        {
            float m0 = r0, m2 = r2;
            r0 = m0 * cosY - m2 * sinY;
            r2 = m2 * cosY + m0 * sinY;
            float m1 = r1;
            m2 = r2;
            r1 = m1 * cosP + m2 * sinP;
            r2 = m2 * cosP - m1 * sinP;
            m0 = r0;
            m1 = r1;
            r0 = m1 * sinR + m0 * cosR;
            r1 = m1 * cosR - m0 * sinR;
        }
    }

    /// <summary>00911B30's world (BFFE4C..BFFE88): the 3x4 matrix as a D3D matrix (transposed, the translation in row 4).</summary>
    public static Matrix4x4 World(in EnbMatrix3D t)
        => new(t.M11, t.M21, t.M31, 0f, t.M12, t.M22, t.M32, 0f, t.M13, t.M23, t.M33, 0f, t.M14, t.M24, t.M34, 1f);

    /// <summary>vt+0x24 = 00911B30: nothing at LOD 0 or unless visible (vt+0x174). With triangle sorting (00BB9644) off the
    /// static-sort level 0093CE90(+0x1CC); admission on (00BFAE50) and a level -> 00919000 and return. 00912680; the LOD
    /// mesh scaled (00913610) to (inner scale * inner radius, outer scale * outer radius) per axis; with a texture and a
    /// mesh tiling other than +0x1A0 the UVs rewritten. Flag 1: camera vt+0x4C, the world = Obj_Look_At(the translation,
    /// the translation + the camera's z axis (M13, M23, M33), 0); else the transform. World set (dirty 1, 0x40000 off),
    /// then 009116C0.</summary>
    public override void Render(ref EnbRenderInfoClass rinfo)
    {
        if (LodLevel == 0) return;
        if (!IsNotHiddenAtAll()) return;
        bool triangleSorting = EnbWW3D.MeshRenderer?.TriangleSorting ?? false;
        int level = 0;
        if (!triangleSorting) level = EnbSphereRenderObjClass.StaticSortLevel(Shader);
        if (EnbWW3D.StaticSortAdmissionEnabled && level != 0)
        {
            EnbWW3D.StaticSortList!
                .Add(this, (uint)level);
            return;
        }
        Animate();
        var mesh = LodMeshes[LodLevel];
        var inner = new Vector2(InnerScale.X * InnerRadius.X, InnerScale.Y * InnerRadius.Y);
        var outer = new Vector2(OuterScale.X * OuterRadius.X, OuterScale.Y * OuterRadius.Y);
        mesh.ScaleTo(inner, outer);
        if (Texture is not null && mesh.TextureTiling != TextureTiling) mesh.ApplyTiling(TextureTiling);
        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        EnbMatrix3D world;
        if ((Flags & 1) == 0) world = Transform;
        else
        {
            var camera = rinfo.Camera;
            camera.ValidateTransform();
            var c = camera.Transform;
            var from = new Vector3(Transform.M14, Transform.M24, Transform.M34);
            var to = new Vector3(from.X + c.M13, from.Y + c.M23, from.Z + c.M33);
            world = ObjLookAt(from, to);
        }
        dx8.SetWorldTransform(World(world));
        Draw(dx8, triangleSorting);
    }

    /// <summary>009116C0's vertex colour (asm 0091181B..009119xx, FLDCW 0xC00 chop): additive ((shader &amp; 0xE0) == 0x20)
    /// -> alpha * colour per channel stored as floats, alpha byte from 1.0; else the colour and the alpha. Packed b | a
    /// &lt;&lt; 24 | r &lt;&lt; 16 | g &lt;&lt; 8 of each times 255.0.</summary>
    public static uint PackColor(Vector3 color, float alpha, bool additive)
    {
        float r = color.X, g = color.Y, b = color.Z, a = alpha;
        if (additive)
        {
            r = alpha * color.X;
            g = alpha * color.Y;
            b = alpha * color.Z;
            a = 1f;
        }
        int bi = (int)EnbX87.MulChop(b, 255f), ai = (int)EnbX87.MulChop(a, 255f),
            ri = (int)EnbX87.MulChop(r, 255f), gi = (int)EnbX87.MulChop(g, 255f);
        return (uint)(bi | ai << 24 | ri << 16 | gi << 8);
    }

    /// <summary>009116C0's vertices (FVF 0x252, stride 0x2C): the position, the normal, the one packed colour, the texture
    /// coordinates only when textured.</summary>
    public static void WriteVertices(Span<byte> dest, EnbRingMeshClass mesh, uint colour, bool textured)
    {
        for (int i = 0; i < mesh.VertexCount; i++)
        {
            var at = dest.Slice(i * 0x2C, 0x2C);
            var p = mesh.Positions[i];
            var n = mesh.Normals[i];
            BinaryPrimitives.WriteSingleLittleEndian(at, p.X);
            BinaryPrimitives.WriteSingleLittleEndian(at[4..], p.Y);
            BinaryPrimitives.WriteSingleLittleEndian(at[8..], p.Z);
            BinaryPrimitives.WriteSingleLittleEndian(at[0xC..], n.X);
            BinaryPrimitives.WriteSingleLittleEndian(at[0x10..], n.Y);
            BinaryPrimitives.WriteSingleLittleEndian(at[0x14..], n.Z);
            BinaryPrimitives.WriteUInt32LittleEndian(at[0x18..], colour);
            if (textured)
            {
                BinaryPrimitives.WriteSingleLittleEndian(at[0x1C..], mesh.UVs[i].X);
                BinaryPrimitives.WriteSingleLittleEndian(at[0x20..], mesh.UVs[i].Y);
            }
        }
    }

    /// <summary>009116C0: nothing at LOD 0. The shader gains 0x10000 with a texture and loses it without; the shader
    /// (0x8000), stage 0's texture (0x40) and the material (0x4000) set; sorting when (shader &amp; 0xE0) and not 0x40000
    /// and triangle sorting; a dynamic VB (type sorting + 2, 0x252, the vertex count) with one packed colour, a dynamic IB
    /// of the faces, 00924F60 / 00924FF0(0); DrawTriangleList(0, faces, 0, vertices), or with sorting InsertTriangles with
    /// the bounding sphere (vt+0xF0); the IB and VB retired.</summary>
    public void Draw(EnbDX8Wrapper dx8, bool triangleSorting)
    {
        if (LodLevel == 0) return;
        var mesh = LodMeshes[LodLevel];
        Shader = Texture is not null ? Shader | 0x10000u : Shader & 0xFFFEFFFFu;
        dx8.SetShader(Shader);
        dx8.SetTexture(0, Texture);
        dx8.SetMaterial(Material);
        bool sorting = (Shader & 0xE0) != 0 && (Shader & 0x40000) == 0 && triangleSorting;
        int type = sorting ? 3 : 2;
        var vb = new EnbDynamicVBAccess(dx8, type, 0x252, (ushort)mesh.VertexCount);
        uint colour = PackColor(Color, Alpha, (Shader & 0xE0) == 0x20);
        WriteVertices(vb.Lock(), mesh, colour, Texture is not null);
        vb.Unlock();
        var ib = new EnbDynamicIBAccess(dx8, type, (ushort)(mesh.FaceCount * 3));
        mesh.Faces.AsSpan(0, mesh.FaceCount * 3).CopyTo(ib.Lock());
        ib.Unlock();
        dx8.SetDynamicVertexBuffer(vb);
        dx8.SetDynamicIndexBuffer(ib, 0);
        if (!sorting) dx8.DrawTriangleList(0, mesh.FaceCount, 0, mesh.VertexCount);
        else
        {
            var sphere = GetBoundingSphere();
            EnbWW3D.SortingRenderer!
                .InsertTriangles(dx8, true, sphere, 0, mesh.FaceCount, 0, mesh.VertexCount);
        }
        ib.Retire();
        vb.Retire();
    }
}
