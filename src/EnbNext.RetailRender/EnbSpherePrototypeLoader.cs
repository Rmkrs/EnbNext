using System.Buffers.Binary;
using System.Numerics;
using System.Text;

namespace EnbNext.RetailRender;

/// <summary>The sphere prototype loader (vtable 00B106D8; the retail global 00BFA954, which the game registers after the
/// asset manager is made, 00442AC0). (the vtable, 0090E560), 0090D8B0, 0090D900, 0090DFE0 (the prototype table 00B106C8
/// and the channel tables), 0090E230, 0090D9F0, 0090E210, 0090E220, raw 0090F9A0 / 0090FF20 / 0090F470, 00995610,
/// 0090AF00.</summary>
public sealed class EnbSpherePrototypeLoader : IEnbPrototypeLoader
{
    /// <summary>The global 00BFA954.</summary>
    public static readonly EnbSpherePrototypeLoader Instance = new();

    /// <summary>vt+0 Chunk_Type 0090E560: 0x741.</summary>
    public uint ChunkType() => 0x741;

    /// <summary>vt+4 Load 0090D8B0: a new 0x10C prototype (0090D900) loads the chunk (0090DFE0, which always returns 1)
    /// and is returned.</summary>
    public EnbPrototypeClass? Load(EnbChunkLoadClass loader)
    {
        var prototype = new EnbSpherePrototype();
        prototype.LoadW3D(loader);
        return prototype;
    }
}

/// <summary>The sphere prototype (0x10C bytes: vtable 00B106C8, +4 chain, +8 the 0xA4-byte W3D sphere header, +0xAC the
/// colour channel (00B10640 over 00B1066C), +0xC4 the alpha channel (00B10630 over 00B10650), +0xDC the scale channel
/// (00B10640), +0xF4 the direction channel (00B10620 over 00B106BC)). The header (offsets from +8): +0 the version, +4
/// the flags, +8 the name, +0x28 the centre, +0x34 the extent, +0x40 the duration, +0x44 the colour, +0x50 the alpha,
/// +0x54 the scale, +0x60 the direction (rotation, intensity), +0x74 the texture name, +0x94 the shader struct.</summary>
public sealed class EnbSpherePrototype : EnbPrototypeClass
{
    /// <summary>+8..+0xAB, zeroed by 0090D900.</summary>
    public readonly byte[] Header = new byte[0xA4];
    public readonly EnbPrimitiveChannel<EnbPrimitiveVec3Key> ColorChannel = new();
    public readonly EnbPrimitiveChannel<EnbPrimitiveFloatKey> AlphaChannel = new();
    public readonly EnbPrimitiveChannel<EnbPrimitiveVec3Key> ScaleChannel = new();
    public readonly EnbPrimitiveChannel<EnbPrimitiveVectorKey> VectorChannel = new();

    /// <summary>0090DFE0(loader) (thiscall, RET 4): the four channels emptied (count 0, the vector freed when its capacity
    /// / 4 is above 0, last index 0); then per sub-chunk: 1 -&gt; Read(+8, 0xA4) (its result not tested), 2 -&gt; the colour
    /// channel's Load (vt+0xC), 3 the alpha's, 4 the scale's, 5 the direction's, others skipped; CloseChunk. Returns 1.</summary>
    public int LoadW3D(EnbChunkLoadClass loader)
    {
        ColorChannel.Clear();
        AlphaChannel.Clear();
        ScaleChannel.Clear();
        VectorChannel.Clear();
        while (loader.OpenChunk())
        {
            switch (loader.CurChunkId())
            {
                case 1: loader.Read(Header); break;
                case 2: EnbPrimitiveChannelLoader.LoadVec3(ColorChannel, loader); break;
                case 3: EnbPrimitiveChannelLoader.LoadFloat(AlphaChannel, loader); break;
                case 4: EnbPrimitiveChannelLoader.LoadVec3(ScaleChannel, loader); break;
                case 5: EnbPrimitiveChannelLoader.LoadVector(VectorChannel, loader); break;
            }
            loader.CloseChunk();
        }
        return 1;
    }

    private float F(int at) => BinaryPrimitives.ReadSingleLittleEndian(Header.AsSpan(at));
    private Vector3 V(int at) => new(F(at), F(at + 4), F(at + 8));

    /// <summary>vt+4 = 0090E210: the header's name (+0x10).</summary>
    public override string? GetName() => EnbPrimitiveChannelLoader.CString(Header, 8);
    /// <summary>vt+8 = 0090E220: 0x1D.</summary>
    public override int GetClassId() => 0x1D;

    /// <summary>vt+0xC = 0090E230: a new 0x1D0 sphere 0090B470(+8); the shader (+0x1B0) converted by 009957E0 from +0x9C,
    /// then 0093B3C0 when the manager's +0x4075 is set; 00995610 copies of the colour +0x4C to +0x168 and the scale +0x5C
    /// to +0x178; +0x184..+0x194 = +0x68..+0x78; +0x90 = +0x48; +0x8C = 0; +0x174 = +0x58; +0x1A8 = +0xC; each channel's
    /// vector emptied (with its free) and the keys appended in order (the direction keys through 0090AF00), its last index
    /// copied. The allocation is not tested.</summary>
    public override EnbRenderObjClass Create()
    {
        var sphere = new EnbSphereRenderObjClass(new EnbW3dSphereHeader
        {
            Name = EnbPrimitiveChannelLoader.CString(Header, 8),
            Center = V(0x28),
            Extent = V(0x34),
            TextureName = EnbPrimitiveChannelLoader.CString(Header, 0x74),
        });
        sphere.Shader = EnbW3DUtil.ConvertShader(Header.AsSpan(0x94, 0x10), sphere.Shader);
        if (EnbMeshModelClass.AssetManagerCollapse) sphere.Shader = EnbMeshModelClass.FogShader(sphere.Shader);
        sphere.Color = V(0x44);
        sphere.ScaleFactor = V(0x54);
        sphere.Vector = new EnbSphereVector(new Quaternion(F(0x60), F(0x64), F(0x68), F(0x6C)), F(0x70));
        sphere.Duration = F(0x40);
        sphere.Time = 0f;
        sphere.Alpha = F(0x50);
        sphere.Flags = BinaryPrimitives.ReadUInt32LittleEndian(Header.AsSpan(4));
        sphere.ColorChannel.CopyFrom(ColorChannel);
        sphere.AlphaChannel.CopyFrom(AlphaChannel);
        sphere.ScaleChannel.CopyFrom(ScaleChannel);
        sphere.VectorChannel.CopyFrom(VectorChannel);
        return sphere;
    }

    /// <summary>The destructor 0090D9F0: the four channels destructed, the last one first.</summary>
    public override void Destroy()
    {
        VectorChannel.Destruct();
        ScaleChannel.Destruct();
        AlphaChannel.Destruct();
        ColorChannel.Destruct();
    }
}

/// <summary>The W3D readers of the primitive channels (vt+0xC): 0090F9A0 (colour / scale, 0x10-byte keys), 0090FF20
/// (alpha, 8-byte keys), 0090F470 (direction, 0x18-byte keys), 00913DE0 (the ring scales, 0xC-byte keys).</summary>
public static class EnbPrimitiveChannelLoader
{
    /// <summary>The W3D key chunk the readers take.</summary>
    public const uint KeysChunk = 0x3150809;

    /// <summary>The bytes from the offset to the first 0 (or the end), as a char array field holds a C string.</summary>
    public static string CString(byte[] bytes, int at)
    {
        int end = Array.IndexOf(bytes, (byte)0, at);
        return Encoding.Latin1.GetString(bytes, at, (end < 0 ? bytes.Length : end) - at);
    }

    /// <summary>The body the three readers share: count +0x10 = 0, the vector freed when its capacity / 4 is above 0,
    /// +0x14 = 0; per sub-chunk with id 0x3150809, per micro chunk with id 1: the stack words of the key preset as the
    /// reader does, Read(key, size) with its result not tested, and the key appended (a failed growth would skip it; the
    /// heap's never fails); CloseMicroChunk; CloseChunk. The key words a reader does not preset keep what the last read
    /// left (the same stack slots each pass); never written before, they hold 0 (nothing in the call wrote
    /// them).</summary>
    private static void Load<TKey>(EnbPrimitiveChannel<TKey> channel, EnbChunkLoadClass loader, uint?[] preset,
        Func<byte[], TKey> make, string where) where TKey : unmanaged, IEnbPrimitiveKey<TKey>
    {
        channel.Clear();
        var key = new byte[preset.Length * 4];
        while (loader.OpenChunk())
        {
            if (loader.CurChunkId() == KeysChunk)
            {
                while (loader.OpenMicroChunk())
                {
                    if (loader.CurMicroChunkId() == 1)
                    {
                        for (int i = 0; i < preset.Length; i++)
                            if (preset[i] is uint v)
                                BinaryPrimitives.WriteUInt32LittleEndian(key.AsSpan(i * 4), v);
                        loader.Read(key); // result not tested: a short read leaves the rest as it was
                        channel.Add(make(key));
                    }
                    loader.CloseMicroChunk();
                }
            }
            loader.CloseChunk();
        }
    }

    private static float F(byte[] k, int at) => BinaryPrimitives.ReadSingleLittleEndian(k.AsSpan(at));

    /// <summary>0090F9A0: 0x10-byte keys (the value, then the time), only the fourth word preset to 0.</summary>
    public static void LoadVec3(EnbPrimitiveChannel<EnbPrimitiveVec3Key> channel, EnbChunkLoadClass loader) =>
        Load(channel, loader, [null, null, null, 0u],
            k => new EnbPrimitiveVec3Key(new Vector3(F(k, 0), F(k, 4), F(k, 8)), F(k, 12)), "0090F9A0");

    /// <summary>0090FF20: 8-byte keys (the value, then the time), the time preset to 0.</summary>
    public static void LoadFloat(EnbPrimitiveChannel<EnbPrimitiveFloatKey> channel, EnbChunkLoadClass loader) =>
        Load(channel, loader, [null, 0u], k => new EnbPrimitiveFloatKey(F(k, 0), F(k, 4)), "0090FF20");

    /// <summary>00913DE0 (the ring scale channels 00B108C8): 0xC-byte keys (x, y, then the time), the time preset to 0.</summary>
    public static void LoadVec2(EnbPrimitiveChannel<EnbPrimitiveVec2Key> channel, EnbChunkLoadClass loader) =>
        Load(channel, loader, [null, null, 0u], k => new EnbPrimitiveVec2Key(new Vector2(F(k, 0), F(k, 4)), F(k, 8)), "00913DE0");

    /// <summary>0090F470: 0x18-byte keys (rotation x / y / z / w, intensity, time), all preset to (0, 0, 0, 1.0f, 1.0f,
    /// 0).</summary>
    public static void LoadVector(EnbPrimitiveChannel<EnbPrimitiveVectorKey> channel, EnbChunkLoadClass loader) =>
        Load(channel, loader, [0u, 0u, 0u, 0x3F800000u, 0x3F800000u, 0u],
            k => new EnbPrimitiveVectorKey(new EnbSphereVector(new Quaternion(F(k, 0), F(k, 4), F(k, 8), F(k, 12)),
                F(k, 16)), F(k, 20)), "0090F470");
}
