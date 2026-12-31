using System.Buffers.Binary;
using System.Numerics;

namespace EnbNext.RetailRender;

/// <summary>The ring prototype loader (vtable 00B10910; the retail global 00BFA960, which the game registers after the
/// asset manager is made, 00442AC0). (the vtable, 009134E0), 00912850, 009128A0, 00912F50 (the prototype table
/// 00B10900 and the channel table 00B108C8), 00913180, 00912F30, 00912F40, raw 00913DE0.</summary>
public sealed class EnbRingPrototypeLoader : IEnbPrototypeLoader
{
    /// <summary>The global 00BFA960.</summary>
    public static readonly EnbRingPrototypeLoader Instance = new();

    /// <summary>vt+0 Chunk_Type 009134E0: 0x742.</summary>
    public uint ChunkType() => 0x742;

    /// <summary>vt+4 Load 00912850: a new 0x110 prototype (009128A0) loads the chunk (00912F50, which always returns 1)
    /// and is returned.</summary>
    public EnbPrototypeClass? Load(EnbChunkLoadClass loader)
    {
        var prototype = new EnbRingPrototype();
        prototype.LoadW3D(loader);
        return prototype;
    }
}

/// <summary>The ring prototype (0x110 bytes: vtable 00B10900, +4 chain, +8 the 0xA8-byte W3D ring header, +0xB0 the colour
/// channel (00B10640), +0xC8 the alpha channel (00B10630), +0xE0 / +0xF8 the inner / outer scale channels (00B108C8 over
/// 00B108E4)). The header (offsets from +8): +4 the flags, +8 the name, +0x28 the centre, +0x34 the extent, +0x40 the
/// duration, +0x44 the colour, +0x50 the alpha, +0x54 / +0x5C the inner / outer scale, +0x64 / +0x6C the inner / outer
/// radius, +0x74 the texture name, +0x94 the shader struct, +0xA4 the texture tiling.</summary>
public sealed class EnbRingPrototype : EnbPrototypeClass
{
    /// <summary>+8..+0xAF, zeroed by 009128A0.</summary>
    public readonly byte[] Header = new byte[0xA8];
    public readonly EnbPrimitiveChannel<EnbPrimitiveVec3Key> ColorChannel = new();
    public readonly EnbPrimitiveChannel<EnbPrimitiveFloatKey> AlphaChannel = new();
    public readonly EnbPrimitiveChannel<EnbPrimitiveVec2Key> InnerScaleChannel = new();
    public readonly EnbPrimitiveChannel<EnbPrimitiveVec2Key> OuterScaleChannel = new();

    /// <summary>00912F50(loader) (thiscall, RET 4): the four channels emptied; then per sub-chunk: 1 -&gt; Read(+8, 0xA8)
    /// (unchecked), 2 the colour channel's Load (vt+0xC), 3 the alpha's, 4 the inner scale's, 5 the outer scale's, others
    /// skipped; CloseChunk. Returns 1.</summary>
    public int LoadW3D(EnbChunkLoadClass loader)
    {
        ColorChannel.Clear();
        AlphaChannel.Clear();
        InnerScaleChannel.Clear();
        OuterScaleChannel.Clear();
        while (loader.OpenChunk())
        {
            switch (loader.CurChunkId())
            {
                case 1: loader.Read(Header); break;
                case 2: EnbPrimitiveChannelLoader.LoadVec3(ColorChannel, loader); break;
                case 3: EnbPrimitiveChannelLoader.LoadFloat(AlphaChannel, loader); break;
                case 4: EnbPrimitiveChannelLoader.LoadVec2(InnerScaleChannel, loader); break;
                case 5: EnbPrimitiveChannelLoader.LoadVec2(OuterScaleChannel, loader); break;
            }
            loader.CloseChunk();
        }
        return 1;
    }

    private float F(int at) => BinaryPrimitives.ReadSingleLittleEndian(Header.AsSpan(at));
    private Vector2 V2(int at) => new(F(at), F(at + 4));
    private Vector3 V3(int at) => new(F(at), F(at + 4), F(at + 8));

    /// <summary>vt+4 = 00912F30: the header's name (+0x10).</summary>
    public override string? GetName() => EnbPrimitiveChannelLoader.CString(Header, 8);
    /// <summary>vt+8 = 00912F40: 0x1E.</summary>
    public override int GetClassId() => 0x1E;

    /// <summary>vt+0xC = 00913180: a new 0x1EC ring 00910B20(+8); the shader (+0x1CC) converted by 009957E0 from +0x9C,
    /// and when the manager's +0x4075 is set 0093B3C0 then bit 0x80000 cleared; the colour +0x4C to +0x1A4 (00995610);
    /// +0x1B4..+0x1C0 = +0x5C..+0x68 (the scales); +0x90 = +0x48; +0x8C = 0; +0x1B0 = +0x58; +0x1C4 = +0xC; +0x190..+0x19C =
    /// +0x6C..+0x78 (the radii); the object extent +0x184 / +0x188 = +0x74 / +0x78 (the outer radius), +0x18C = 0; vt+0x1C4;
    /// +0x1A0 = +0xAC; the four channels' keys appended in order and their last indices copied.</summary>
    public override EnbRenderObjClass Create()
    {
        var ring = new EnbRingRenderObjClass(new EnbW3dRingHeader
        {
            Name = EnbPrimitiveChannelLoader.CString(Header, 8),
            Center = V3(0x28),
            Extent = V3(0x34),
            TextureName = EnbPrimitiveChannelLoader.CString(Header, 0x74),
        });
        ring.Shader = EnbW3DUtil.ConvertShader(Header.AsSpan(0x94, 0x10), ring.Shader);
        if (EnbMeshModelClass.AssetManagerCollapse)
            ring.Shader = EnbMeshModelClass.FogShader(ring.Shader) & 0xFFF7FFFF;
        ring.Color = V3(0x44);
        ring.InnerScale = V2(0x54);
        ring.OuterScale = V2(0x5C);
        ring.Duration = F(0x40);
        ring.Time = 0f;
        ring.Alpha = F(0x50);
        ring.Flags = BinaryPrimitives.ReadUInt32LittleEndian(Header.AsSpan(4));
        ring.InnerRadius = V2(0x64);
        ring.OuterRadius = V2(0x6C);
        ring.ObjExtent = new Vector3(F(0x6C), F(0x70), 0f);
        ring.UpdateCachedBox();
        ring.TextureTiling = BinaryPrimitives.ReadInt32LittleEndian(Header.AsSpan(0xA4));
        ring.ColorChannel.CopyFrom(ColorChannel);
        ring.AlphaChannel.CopyFrom(AlphaChannel);
        ring.InnerScaleChannel.CopyFrom(InnerScaleChannel);
        ring.OuterScaleChannel.CopyFrom(OuterScaleChannel);
        return ring;
    }

    /// <summary>The destructor 00912970: the four channels destructed, the last one first.</summary>
    public override void Destroy()
    {
        OuterScaleChannel.Destruct();
        InnerScaleChannel.Destruct();
        AlphaChannel.Destruct();
        ColorChannel.Destruct();
    }
}
