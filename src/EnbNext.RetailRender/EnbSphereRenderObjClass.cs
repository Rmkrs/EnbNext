using System.Buffers.Binary;
using System.Numerics;

namespace EnbNext.RetailRender;

/// <summary>A colour or scale key of the primitive channels (0x10 bytes): the value, then the time.</summary>
public struct EnbPrimitiveVec3Key : IEnbPrimitiveKey<EnbPrimitiveVec3Key>
{
    /// <summary>The time 0, the value left as it is (0090F7B0).</summary>
    public static unsafe void Construct(EnbPrimitiveVec3Key* slot) => slot->Time = 0f;
    public static float TimeOf(in EnbPrimitiveVec3Key key) => key.Time;

    public Vector3 Value;
    public float Time;
    public EnbPrimitiveVec3Key(Vector3 value, float time) { Value = value; Time = time; }
}

/// <summary>An alpha key (8 bytes): the value, then the time.</summary>
public struct EnbPrimitiveFloatKey : IEnbPrimitiveKey<EnbPrimitiveFloatKey>
{
    /// <summary>The time 0, the value left as it is (0090FD50).</summary>
    public static unsafe void Construct(EnbPrimitiveFloatKey* slot) => slot->Time = 0f;
    public static float TimeOf(in EnbPrimitiveFloatKey key) => key.Time;

    public float Value;
    public float Time;
    public EnbPrimitiveFloatKey(float value, float time) { Value = value; Time = time; }
}

/// <summary>A direction key (0x18 bytes): rotation, intensity, then the time.</summary>
public struct EnbPrimitiveVectorKey : IEnbPrimitiveKey<EnbPrimitiveVectorKey>
{
    /// <summary>The rotation (0, 0, 0, 1), the intensity 1, the time 0 (0090F240).</summary>
    public static unsafe void Construct(EnbPrimitiveVectorKey* slot)
        => *slot = new EnbPrimitiveVectorKey(new EnbSphereVector(new Quaternion(0f, 0f, 0f, 1f), 1f), 0f);
    public static float TimeOf(in EnbPrimitiveVectorKey key) => key.Time;

    public EnbSphereVector Value;
    public float Time;
    public EnbPrimitiveVectorKey(EnbSphereVector value, float time) { Value = value; Time = time; }
}

/// <summary>What the channels need of a key: its slot constructor and its time.</summary>
public interface IEnbPrimitiveKey<TKey> : IEnbConstructedSlot<TKey> where TKey : unmanaged
{
    /// <summary>The key's time.</summary>
    static abstract float TimeOf(in TKey key);
}

/// <summary>A primitive animation channel (0x18 bytes: vtable, the key vector +4 (vtable, data +8, capacity +0xC, count
/// +0x10), +0x14 the last key index). The vectors: 00B1066C (0x10-byte keys), 00B10650 (8), 00B106BC (0x18), 00B108E4 (0xC).
/// Their blocks are on the retail heap: a sphere or ring is cloned while the game runs.</summary>
public sealed unsafe class EnbPrimitiveChannel<TKey> where TKey : unmanaged, IEnbPrimitiveKey<TKey>
{
    /// <summary>+4.</summary>
    public EnbHeapSimpleDynVec<TKey> Keys;
    /// <summary>+0x14.</summary>
    public int LastIndex;

    /// <summary>The key vector's add.</summary>
    public bool Add(in TKey key) => Keys.Add(key, &TKey.Construct);

    /// <summary>The start of the channel readers and of 0090DFE0 / 00912F50: the count 0, the block freed when capacity / 4 is
    /// above 0, the last index 0.</summary>
    public void Clear()
    {
        Keys.Reset(true);
        LastIndex = 0;
    }

    /// <summary>00910400 / 00910430 / 00910360(1), the last index 0, then the source's keys added one by one (00910390 /
    /// 00910460) and its last index copied, as the copy assignment 0090BB00 does.</summary>
    public void CopyFrom(EnbPrimitiveChannel<TKey> source)
    {
        Clear();
        for (int i = 0; i < source.Keys.Count; i++) Add(source.Keys[i]);
        LastIndex = source.LastIndex;
    }

    /// <summary>The channel's destructor, inline in 0090B160, 00910FE0 and 00912970: the count 0, the block cut to it
    /// (00910530 / 009104E0 / 00910580 / 00914290: vt+4(0) when capacity / 4 is above 0), the last index 0, what is left of the
    /// block freed.</summary>
    public void Destruct()
    {
        Keys.Count = 0;
        if (Keys.Count < Keys.Capacity / 4) Keys.Resize(Keys.Count);
        LastIndex = 0;
        Keys.Free();
    }

    /// <summary>The bracket 00910020 / 0090FAC0 / 0090ADF0 share, in their compare order: none when t is not below the last
    /// key's time; +0x14 reset to 0 when its key's time is above t; from +0x14 the first i below count - 1 with key i + 1's
    /// time above t gives (i, i + 1) and +0x14 = i; none found keeps (+0x14, count - 1).</summary>
    internal bool Bracket(float t, out int a, out int b)
    {
        int n = Keys.Count;
        a = b = n - 1;
        if (!(TKey.TimeOf(Keys[n - 1]) > t)) return false;
        if (TKey.TimeOf(Keys[LastIndex]) > t) LastIndex = 0;
        a = LastIndex;
        for (int i = LastIndex; i < n - 1; i++)
        {
            if (TKey.TimeOf(Keys[i + 1]) > t)
            {
                a = i;
                b = i + 1;
                LastIndex = i;
                break;
            }
        }
        return true;
    }
}

/// <summary>The W3D sphere definition the constructor 0090B470 reads: +8 the name, +0x28 the centre, +0x34 the extent,
/// +0x74 the texture name.</summary>
public struct EnbW3dSphereHeader
{
    public string Name;
    public Vector3 Center;
    public Vector3 Extent;
    public string TextureName;
}

/// <summary>SphereRenderObjClass (0x1D0 bytes, Class_ID 0x1D; vtables 00B10458 / 00B10444 at +8 / 00B10440 at +0x10).
/// +0x8C the animation time, +0x90 the duration, +0x94 the animating byte, +0x98 the LOD bias, +0x9C the LOD level,
/// +0xA0..+0xCC the LOD values, +0xD0 the colour channel (00B10640), +0xE8 the alpha channel (00B10630), +0x100 the
/// scale channel (00B10640), +0x118 the direction channel (00B10620), +0x130 the name, +0x150 / +0x15C the object box,
/// +0x168 the colour, +0x174 the alpha, +0x178 the scale, +0x184 the direction, +0x198..+0x1A4 four floats copied and
/// never read here, +0x1A8 the flags, +0x1AC the vertex material, +0x1B0 the shader, +0x1B4 the texture, +0x1B8 the
/// world box. 0090BB00, the channel helpers, the vtables (the LOD slots, 00B10620's table), 00910020, 0090FAC0, the asm,
/// 0092EF70, 0093CE90, 0090C4D0's asm, 0093CE00, 0090B470's asm, 0093B270.</summary>
public sealed class EnbSphereRenderObjClass : EnbRenderObjClass
{
    /// <summary>DAT_00C01190 as 0093B270 sets it.</summary>
    public const uint PresetShaderC01190 = 0x984B3;
    /// <summary>00AE7930.</summary>
    private const float Half = 0.5f;
    /// <summary>00AE7E14 (0x3A83126F).</summary>
    private static readonly float Milliseconds = BitConverter.UInt32BitsToSingle(0x3A83126F);

    /// <summary>BFA560: the LOD meshes, built once (BFA958) by the first constructor; level 0 stays empty.</summary>
    public static readonly EnbSphereMeshClass[] LodMeshes = NewLodMeshes();
    private static EnbSphereMeshClass[] NewLodMeshes()
    {
        var meshes = new EnbSphereMeshClass[11];
        for (int i = 0; i < meshes.Length; i++) meshes[i] = new EnbSphereMeshClass();
        return meshes;
    }

    /// <summary>BFA928: the LOD costs, [0] = 1e-6 (0x358637BD), [k] the face count of level k.</summary>
    public static readonly float[] LodCosts = new float[11];
    /// <summary>BFA958.</summary>
    public static bool LodTablesBuilt;

    public float Time;
    public float Duration;
    public bool Animating = true;
    public float LodBias = 1f;
    public int LodLevel = 10;
    /// <summary>+0xA0..+0xCC.</summary>
    public readonly float[] Values = new float[12];
    public readonly EnbPrimitiveChannel<EnbPrimitiveVec3Key> ColorChannel = new();
    public readonly EnbPrimitiveChannel<EnbPrimitiveFloatKey> AlphaChannel = new();
    public readonly EnbPrimitiveChannel<EnbPrimitiveVec3Key> ScaleChannel = new();
    public readonly EnbPrimitiveChannel<EnbPrimitiveVectorKey> VectorChannel = new();
    public string Name = "";
    public Vector3 ObjCenter;
    public Vector3 ObjExtent = new(1f, 1f, 1f);
    public Vector3 Color = new(0.75f, 0.75f, 0.75f);
    public float Alpha = 1f;
    public Vector3 ScaleFactor = new(1f, 1f, 1f);
    public EnbSphereVector Vector = new(Quaternion.Identity, 1f);
    /// <summary>+0x198..+0x1A4 (0, 0, 0, 1).</summary>
    public Vector4 Reserved198 = new(0f, 0f, 0f, 1f);
    /// <summary>+0x1A8: bit 0 the per-vertex direction colours, bit 1 camera aligned, bit 2 inverse, bit 3 looping.</summary>
    public uint Flags = 1;
    public EnbVertexMaterialClass? Material;
    public uint Shader;
    public EnbTextureClass? Texture;
    /// <summary>+0x1B8..+0x1CC.</summary>
    public EnbAABoxClass CachedBox;

    /// <summary>The members 0090B470 and 0090B740 share up to the LOD tables and 0090BF80.</summary>
    private void InitCommon()
    {
        if (!LodTablesBuilt)
        {
            LodCosts[0] = BitConverter.UInt32BitsToSingle(0x358637BD);
            float n = 7f;
            for (int k = 1; k <= 10; k++)
            {
                int s = (int)n;
                LodMeshes[k].Generate(1f, s, s);
                LodCosts[k] = LodMeshes[k].FaceCount;
                LodMeshes[k].UpdateColors(Vector, false, false, false);
                n = n + 1f;
            }
            LodTablesBuilt = true;
        }
        InitMaterial();
        Reserved198 = new Vector4(0f, 0f, 0f, 1f);
    }

    /// <summary>0090B470(definition): the members, the LOD tables, the material, the name strcpy'd, the object box, vt+0x1C4,
    /// the texture (asset manager vt+0x30(name, 0, 0, 1)) when the name is not empty, the LOD values, +0xCC = -1.</summary>
    public EnbSphereRenderObjClass(EnbW3dSphereHeader def)
    {
        try
        {
            InitCommon();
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

    /// <summary>0090B740(source): the members, the LOD tables, the material, then 0090BB00 (the base assignment 00941A60, the
    /// name through vt+0x14(vt+0x10), +0x168..+0x194, the flags, +0x198..+0x1A4, the shader, the world box, the time and
    /// duration, the object box, the four channels' keys and last indices, the texture referenced), the LOD values.</summary>
    private EnbSphereRenderObjClass(EnbSphereRenderObjClass source)
    {
        try
        {
            InitCommon();
            AssignBase(source);
            SetName(source.GetName());
            Color = source.Color;
            Alpha = source.Alpha;
            ScaleFactor = source.ScaleFactor;
            Vector = source.Vector;
            Flags = source.Flags;
            Reserved198 = source.Reserved198;
            Shader = source.Shader;
            CachedBox = source.CachedBox;
            Time = source.Time;
            Duration = source.Duration;
            ObjCenter = source.ObjCenter;
            ObjExtent = source.ObjExtent;
            ColorChannel.CopyFrom(source.ColorChannel);
            AlphaChannel.CopyFrom(source.AlphaChannel);
            ScaleChannel.CopyFrom(source.ScaleChannel);
            VectorChannel.CopyFrom(source.VectorChannel);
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

    /// <summary>0090BF80: the old material released; a new one (0092E8D0) with ambient, diffuse and specular 0, emissive 1,
    /// opacity 0.25, shininess 0; its +0x6C and +0x60 (lighting) bytes = 1; the shader = C01190.</summary>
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
        Material.Dirty = true;
        Material.Lighting = true;
        Shader = PresetShaderC01190;
    }

    /// <summary>One LOD value as the constructors write it: ((1 - 0.5 / (c * c)) * bias) / c.</summary>
    private void ComputeValues()
    {
        Values[0] = EnbPredictiveLodOptimizer.AtMinLod;
        for (int k = 1; k <= 10; k++)
        {
            float c = LodCosts[k];
            Values[k] = (1f - Half / (c * c)) * LodBias / c;
        }
        Values[11] = EnbPredictiveLodOptimizer.AtMaxLod;
    }

    /// <summary>vt+4 = 0090B160: the material released, the channels destructed, the last one first. Retail does not
    /// release the texture (the ring does, 00910FE0); it is released here.</summary>
    protected override void Destruct()
    {
        Material?.ReleaseRef();
        Material = null;
        VectorChannel.Destruct();
        ScaleChannel.Destruct();
        AlphaChannel.Destruct();
        ColorChannel.Destruct();
        Texture?.ReleaseRef();
        Texture = null;
        base.Destruct();
    }

    /// <summary>vt+8 = 0090C490: a new 0x1D0 object through 0090B740.</summary>
    public override EnbRenderObjClass Clone() => new EnbSphereRenderObjClass(this);

    /// <summary>vt+0xC = 0090C4C0: 0x1D.</summary>
    public override int GetClassId() => 0x1D;

    /// <summary>vt+0x10 = 0090C0B0: +0x130.</summary>
    public override string? GetName() => Name;

    /// <summary>vt+0x14 = 0090C0C0: strcpy into +0x130; a null name faults in retail's strlen.</summary>
    public override void SetName(string? name)
        { _ = name!.Length; Name = name; } // 0090C0C0's strlen reads the name: a null one faults there, as retail

    /// <summary>vt+0x20 = 0090C050: __ftol(BFA928[LOD]).</summary>
    public override int GetNumPolys() => (int)LodCosts[LodLevel];

    /// <summary>vt+0x50 = 0090D010: TransformSetMatrix3x4, then vt+0x1C4.</summary>
    public override void SetTransform(in EnbMatrix3D m)
    {
        base.SetTransform(m);
        UpdateCachedBox();
    }

    /// <summary>vt+0x54 = 0090D030: 00941CF0, then vt+0x1C4.</summary>
    public override void SetPosition(Vector3 p)
    {
        base.SetPosition(p);
        UpdateCachedBox();
    }

    /// <summary>vt+0x1C4 = 0090D050: +0x1BC = M24 + c.y, +0x1B8 = M14 + c.x, +0x1C0 = M34 + c.z; the extent copied.</summary>
    public void UpdateCachedBox()
    {
        float y = Transform.M24 + ObjCenter.Y;
        float x = Transform.M14 + ObjCenter.X;
        float z = Transform.M34 + ObjCenter.Z;
        CachedBox.Center = new Vector3(x, y, z);
        CachedBox.Extent = ObjExtent;
    }

    /// <summary>0090C070: the new texture referenced, the old one (+0x1B4) released, +0x1B4 = it.</summary>
    public void SetTexture(EnbTextureClass? texture)
    {
        texture?.AddRef();
        Texture?.ReleaseRef();
        Texture = texture;
    }

    /// <summary>vt+0xF8 = 0090D0D0: the object centre; radius sqrt((x * x + y * y) + z * z) of the extent, the sum stored as a
    /// float before FSQRT.</summary>
    public override void GetObjectSphere(ref EnbSphereClass sphere)
    {
        var e = ObjExtent;
        float sum = e.X * e.X + e.Y * e.Y + e.Z * e.Z;
        sphere.Center = ObjCenter;
        sphere.Radius = MathF.Sqrt(sum);
    }

    /// <summary>vt+0xFC = 0090D140: the object box.</summary>
    public override void GetObjectBox(ref EnbAABoxClass box)
    {
        box.Center = ObjCenter;
        box.Extent = ObjExtent;
    }

    /// <summary>vt+0x1BC = 0090D480: the box extent = scale * object extent per axis; the centre = the translation (00941E60)
    /// + the object centre, to the box and the sphere; the radius sqrt((x * x + y * y) + z * z) of the box extent;
    /// Bits |= 0x2000.</summary>
    public override void UpdateCachedBoundingVolumes()
    {
        var ext = new Vector3(ScaleFactor.X * ObjExtent.X, ScaleFactor.Y * ObjExtent.Y, ScaleFactor.Z * ObjExtent.Z);
        Box.Extent = ext;
        float cx = Transform.M14 + ObjCenter.X;
        float cy = Transform.M24 + ObjCenter.Y;
        float cz = Transform.M34 + ObjCenter.Z;
        var c = new Vector3(cx, cy, cz);
        Box.Center = c;
        Sphere.Center = c;
        float sum = ext.X * ext.X + ext.Y * ext.Y + ext.Z * ext.Z;
        Sphere.Radius = MathF.Sqrt(sum);
        Bits |= EnbRenderObjBits.BoundsValid;
    }

    /// <summary>vt+0x164 = 0090D340: nothing for 1.0; else the scale and every scale key's value multiplied by s.</summary>
    public override void Scale(float scale)
    {
        if (scale == 1f) return;
        ScaleFactor = new Vector3(scale * ScaleFactor.X, scale * ScaleFactor.Y, scale * ScaleFactor.Z);
        ref var keys = ref ScaleChannel.Keys;
        for (int i = 0; i < keys.Count; i++)
        {
            var k = keys[i];
            k.Value = new Vector3(scale * k.Value.X, scale * k.Value.Y, scale * k.Value.Z);
            keys[i] = k;
        }
    }

    /// <summary>vt+0x160 = 0090D3E0: the scale and every scale key's value multiplied per axis (no 1.0 test).</summary>
    public override void Scale(float x, float y, float z)
    {
        ScaleFactor = new Vector3(x * ScaleFactor.X, y * ScaleFactor.Y, z * ScaleFactor.Z);
        ref var keys = ref ScaleChannel.Keys;
        for (int i = 0; i < keys.Count; i++)
        {
            var k = keys[i];
            k.Value = new Vector3(k.Value.X * x, k.Value.Y * y, k.Value.Z * z);
            keys[i] = k;
        }
    }

    // 0090AFE0 / 0090AF60 / 0090B060 / 0090B0E0's tail: visible (vt+0x174) and not animating -> animating, time 0; not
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

    /// <summary>vt+0x17C = 0090AFE0: 0x100 set or cleared, then the animating state.</summary>
    public override void SetVisible(bool visible)
    {
        base.SetVisible(visible);
        SyncAnimating();
    }

    /// <summary>vt+0x184 = 0090AF60: 0x200 cleared when hidden, else set, then the animating state.</summary>
    public override void SetHidden(bool hidden)
    {
        base.SetHidden(hidden);
        SyncAnimating();
    }

    /// <summary>vt+0x18C = 0090B060: 0x400 the same way, then the animating state.</summary>
    public override void SetAnimationHidden(bool hidden)
    {
        base.SetAnimationHidden(hidden);
        SyncAnimating();
    }

    /// <summary>vt+0x194 = 0090B0E0: 0x800 set or cleared, then the animating state.</summary>
    public override void SetForceVisible(bool forceVisible)
    {
        base.SetForceVisible(forceVisible);
        SyncAnimating();
    }

    /// <summary>vt+0x104 = 0090D180: when visible (vt+0x174): s = vt+0x15C(camera); values[0] = FLT_MAX, values[k] = (((1 -
    /// 0.5 / (c * c)) * bias) * s) / c, values[11] = -1; then 0096F0C0.</summary>
    public override void PrepareLod(EnbCameraClass camera)
    {
        if (!IsNotHiddenAtAll()) return;
        float s = GetScreenSize(camera);
        Values[0] = EnbPredictiveLodOptimizer.AtMinLod;
        for (int k = 1; k <= 10; k++)
        {
            float c = LodCosts[k];
            Values[k] = (1f - Half / (c * c)) * LodBias * s / c;
        }
        Values[11] = EnbPredictiveLodOptimizer.AtMaxLod;
        EnbPredictiveLodOptimizer.Add(this);
    }

    /// <summary>vt+0x10C = 0090D200: up to 10.</summary>
    public override void IncrementLod()
    {
        if (LodLevel < 10) LodLevel++;
    }

    /// <summary>vt+0x110 = 0090D220: down to 0.</summary>
    public override void DecrementLod()
    {
        if (LodLevel > 0) LodLevel--;
    }

    /// <summary>vt+0x114 = 0090D240: vt+0x20 through FILD.</summary>
    public override float GetCost() => GetNumPolys();

    /// <summary>vt+0x118 = 0090D250: values[LOD].</summary>
    public override float GetValue() => Values[LodLevel];

    /// <summary>vt+0x11C = 0090D260: values[LOD + 1].</summary>
    public override float GetPostIncrementValue() => Values[LodLevel + 1];

    /// <summary>vt+0x120 = 0090D270: clamped to 0..10.</summary>
    public override void SetLodLevel(int level) => LodLevel = level < 0 ? 0 : level > 10 ? 10 : level;

    /// <summary>vt+0x124 = 0090D2A0.</summary>
    public override int GetLodLevel() => LodLevel;

    /// <summary>vt+0x128 = 0090D2B0: 0xB.</summary>
    public override int GetLodCount() => 0xB;

    /// <summary>vt+0x12C = 0090AF30: the bias when above 0.0, else 0.</summary>
    public override void SetLodBias(float bias) => LodBias = bias > 0f ? bias : 0f;

    /// <summary>vt+0x130 = 0090D2C0(screen, values, costs): values[0] = FLT_MAX, values[k] = (((1 - 0.5 / (c * c)) * screen) *
    /// bias) / c, values[11] = -1; costs[0..10] = BFA928; 0.</summary>
    public override int CalculateCostValueArrays(float screenSize, Span<float> values, Span<float> costs)
    {
        values[0] = EnbPredictiveLodOptimizer.AtMinLod;
        for (int k = 1; k <= 10; k++)
        {
            float c = LodCosts[k];
            values[k] = (1f - Half / (c * c)) * screenSize * LodBias / c;
        }
        values[11] = EnbPredictiveLodOptimizer.AtMaxLod;
        for (int k = 0; k < 11; k++) costs[k] = LodCosts[k];
        return 0;
    }

    /// <summary>00910020 (asm): the last value, or (b - a) * ((t - a.t) / (b.t - a.t)) + a.</summary>
    public static float Evaluate(EnbPrimitiveChannel<EnbPrimitiveFloatKey> channel, float t)
    {
        ref var keys = ref channel.Keys;
        if (!channel.Bracket(t, out int ai, out int bi)) return keys[keys.Count - 1].Value;
        var a = keys[ai];
        var b = keys[bi];
        return (b.Value - a.Value) * ((t - a.Time) / (b.Time - a.Time)) + a.Value;
    }

    /// <summary>0090FAC0 (asm): s = (t - a.t) / (b.t - a.t); x = (b.x - a.x) * s + a.x, y likewise, z = s * (b.z - a.z) + a.z.</summary>
    public static Vector3 Evaluate(EnbPrimitiveChannel<EnbPrimitiveVec3Key> channel, float t)
    {
        ref var keys = ref channel.Keys;
        if (!channel.Bracket(t, out int ai, out int bi)) return keys[keys.Count - 1].Value;
        var a = keys[ai];
        var b = keys[bi];
        float s = (t - a.Time) / (b.Time - a.Time);
        float x = (b.Value.X - a.Value.X) * s + a.Value.X;
        float y = (b.Value.Y - a.Value.Y) * s + a.Value.Y;
        float z = s * (b.Value.Z - a.Value.Z) + a.Value.Z;
        return new Vector3(x, y, z);
    }

    /// <summary>0090ADF0: s = (t - a.t) / (b.t - a.t); the intensity (b - a) * s + a; the rotation 008D2030(a, b, s).</summary>
    public static EnbSphereVector Evaluate(EnbPrimitiveChannel<EnbPrimitiveVectorKey> channel, float t)
    {
        ref var keys = ref channel.Keys;
        if (!channel.Bracket(t, out int ai, out int bi)) return keys[keys.Count - 1].Value;
        var a = keys[ai];
        var b = keys[bi];
        float s = (t - a.Time) / (b.Time - a.Time);
        float intensity = (b.Value.Intensity - a.Value.Intensity) * s + a.Value.Intensity;
        var q = EnbQuaternionSlerp.Slerp(a.Value.Rotation, b.Value.Rotation, s);
        return new EnbSphereVector(q, intensity);
    }

    /// <summary>0090D6E0: only while animating with a key in any channel. Time = 1.0 when the duration is not above 0.0,
    /// else ((float)(BFAE3C - BFAE40) * 0.001) / duration + time; looping (flag 8) and above 1.0 -> time - 1.0. Then the
    /// colour, alpha, scale (and vt+0x1BC) and direction from their channels.</summary>
    public void Animate()
    {
        if (!Animating) return;
        if (ColorChannel.Keys.Count <= 0 && AlphaChannel.Keys.Count <= 0 && ScaleChannel.Keys.Count <= 0 && VectorChannel.Keys.Count <= 0)
            return;
        if (Duration <= 0f) Time = 1f;
        else
        {
            var dx8 = EnbW3DAssetManager.Instance?.Dx8;
            uint elapsed = (dx8?.TextureClock ?? 0) - (dx8?.PreviousTextureClock ?? 0);
            Time = EnbX87.MulU32(elapsed, Milliseconds) / Duration + Time;
        }
        if ((Flags & 8) != 0 && 1f < Time) Time = Time - 1f;
        if (ColorChannel.Keys.Count > 0) Color = Evaluate(ColorChannel, Time);
        if (AlphaChannel.Keys.Count > 0) Alpha = Evaluate(AlphaChannel, Time);
        if (ScaleChannel.Keys.Count > 0)
        {
            ScaleFactor = Evaluate(ScaleChannel, Time);
            UpdateCachedBoundingVolumes();
        }
        if (VectorChannel.Keys.Count > 0) Vector = Evaluate(VectorChannel, Time);
    }

    /// <summary>0093CE90(shader) over 0093CE00: categories 0 / 1 -> 0, 2 -> 10, 3 -> 15, else 20. 0093CE00: 0 without
    /// 0x40000 and without 0xE0; with 0x40000: 1 without 0xE0, or with (0xC000) == 0x8000 and (0xE0) == 0xA0; then with
    /// (0xC000) == 0x4000: 2 for (0xE0) == 0x20, 3 for 0x60; else 4.</summary>
    public static int StaticSortLevel(uint shader)
    {
        int category;
        uint e0 = shader & 0xE0;
        if ((shader & 0x40000) == 0 && e0 == 0) category = 0;
        else if ((shader & 0x40000) != 0 && (e0 == 0 || ((shader & 0xC000) == 0x8000 && e0 == 0xA0))) category = 1;
        else if ((shader & 0xC000) == 0x4000 && e0 == 0x20) category = 2;
        else if ((shader & 0xC000) == 0x4000 && e0 == 0x60) category = 3;
        else category = 4;
        return category switch { 0 or 1 => 0, 2 => 10, 3 => 15, _ => 20 };
    }

    /// <summary>0090C4D0's world: the 3x4 transform with column 0 times sx, 1 times sy, 2 times sz, as a D3D matrix
    /// (transposed, the translation unscaled in row 4).</summary>
    public static Matrix4x4 ScaledWorld(in EnbMatrix3D t, float sx, float sy, float sz)
        => new(
            t.M11 * sx, t.M21 * sx, t.M31 * sx, 0f,
            t.M12 * sy, t.M22 * sy, t.M32 * sy, 0f,
            t.M13 * sz, t.M23 * sz, t.M33 * sz, 0f,
            t.M14, t.M24, t.M34, 1f);

    /// <summary>0090C4D0's camera-aligned view (asm 0090C921..0090CCA0): the translation through the view, x = ((T.x * V11 +
    /// T.z * V31) + T.y * V21) + V41, y = ((V12 * T.x + T.y * V22) + T.z * V32) + V42, z = ((V13 * T.x + T.y * V23) + T.z *
    /// V33) + V43; the rows (0, 0, sx, 0), (sy, 0, 0, 0), (0, sz, 0, 0), (x, y, z, 1).</summary>
    public static Matrix4x4 CameraAlignedView(in Matrix4x4 v, Vector3 t, float sx, float sy, float sz)
    {
        float x = t.X * v.M11 + t.Z * v.M31 + t.Y * v.M21 + v.M41;
        float y = v.M12 * t.X + t.Y * v.M22 + t.Z * v.M32 + v.M42;
        float z = v.M13 * t.X + t.Y * v.M23 + t.Z * v.M33 + v.M43;
        return new Matrix4x4(0f, 0f, sx, 0f, sy, 0f, 0f, 0f, 0f, sz, 0f, 0f, x, y, z, 1f);
    }

    /// <summary>vt+0x24 = 0090C4D0: nothing at LOD 0 or unless visible (vt+0x174). With triangle sorting (00BB9644) off the
    /// static-sort level 0093CE90(shader); admission on (00BFAE50) and a level -> 00919000 and return. The transform
    /// copied, 0090D6E0, the per-axis scale (+0x178..) * (+0x15C..); additive ((shader &amp; 0xE0) == 0x20) -> emissive (0092EF70)
    /// = alpha * colour, else opacity (0092F010) = alpha and emissive = the colour; flag 1 -> 0090E640(the LOD mesh, the
    /// direction, flag 4, additive, 0). Flag 2: the view (or the identity on 0x80000) saved, world = identity (dirty 1,
    /// 0x40000 off), view = the camera-aligned one (2, 0x80000 off), 0090C0F0, the saved view written back. Else world =
    /// the scaled matrix and 0090C0F0.</summary>
    public override void Render(ref EnbRenderInfoClass rinfo)
    {
        if (LodLevel == 0) return;
        if (!IsNotHiddenAtAll()) return;
        bool triangleSorting = EnbWW3D.MeshRenderer?.TriangleSorting ?? false;
        int level = 0;
        if (!triangleSorting) level = StaticSortLevel(Shader);
        if (EnbWW3D.StaticSortAdmissionEnabled && level != 0)
        {
            EnbWW3D.StaticSortList!
                .Add(this, (uint)level);
            return;
        }
        var t = Transform;
        Animate();
        float sx = ScaleFactor.X * ObjExtent.X;
        bool additive = (Shader & 0xE0) == 0x20;
        float sy = ScaleFactor.Y * ObjExtent.Y;
        float sz = ScaleFactor.Z * ObjExtent.Z;
        var material = Material!;
        if (additive) material.SetEmissive(new Vector3(Alpha * Color.X, Alpha * Color.Y, Alpha * Color.Z));
        else
        {
            material.SetOpacity(Alpha);
            material.SetEmissive(Color);
        }
        if ((Flags & 1) != 0) LodMeshes[LodLevel].UpdateColors(Vector, (Flags & 4) != 0, additive, false);
        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        if ((Flags & 2) != 0)
        {
            var saved = (dx8.Dirty & EnbDX8DirtyMask.ViewIdentity) != 0 ? Matrix4x4.Identity : dx8.View;
            var view = CameraAlignedView(saved, new Vector3(t.M14, t.M24, t.M34), sx, sy, sz);
            dx8.SetWorldTransform(Matrix4x4.Identity);
            dx8.SetViewTransform(view);
            Draw(dx8, triangleSorting);
            dx8.SetViewTransform(saved);
            return;
        }
        dx8.SetWorldTransform(ScaledWorld(t, sx, sy, sz));
        Draw(dx8, triangleSorting);
    }

    /// <summary>0090C0F0's vertices (FVF 0x252, stride 0x2C): the position, the normal, the colour 0xFFFFFFFF or (flag 1)
    /// chop-packed b | a &lt;&lt; 24 | r &lt;&lt; 16 | g &lt;&lt; 8 of the mesh colour times 255.0, the texture coordinates only
    /// when textured.</summary>
    public static void WriteVertices(Span<byte> dest, EnbSphereMeshClass mesh, bool colored, bool textured)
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
            uint colour = 0xFFFFFFFF;
            if (colored)
            {
                var c = mesh.Colors[i];
                int b = (int)EnbX87.MulChop(c.Z, 255f), a = (int)EnbX87.MulChop(c.W, 255f),
                    r = (int)EnbX87.MulChop(c.X, 255f), g = (int)EnbX87.MulChop(c.Y, 255f);
                colour = (uint)(b | a << 24 | r << 16 | g << 8);
            }
            BinaryPrimitives.WriteUInt32LittleEndian(at[0x18..], colour);
            if (textured)
            {
                BinaryPrimitives.WriteSingleLittleEndian(at[0x1C..], mesh.UVs[i].X);
                BinaryPrimitives.WriteSingleLittleEndian(at[0x20..], mesh.UVs[i].Y);
            }
        }
    }

    /// <summary>0090C0F0: nothing at LOD 0. The shader gains 0x10000 with a texture and loses it without; the shader (0x8000),
    /// stage 0's texture (0x40) and the material (0x4000) set; sorting when (shader &amp; 0xE0) and not 0x40000 and triangle
    /// sorting; a dynamic VB (type sorting + 2, 0x252, the vertex count), a dynamic IB of the faces, 00924F60 / 00924FF0(0);
    /// DrawTriangleList(0, faces, 0, vertices), or with sorting InsertTriangles with the bounding sphere (vt+0xF0); the IB
    /// and VB retired.</summary>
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
        WriteVertices(vb.Lock(), mesh, (Flags & 1) != 0, Texture is not null);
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
