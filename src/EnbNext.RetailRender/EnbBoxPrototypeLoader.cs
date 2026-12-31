namespace EnbNext.RetailRender;

/// <summary>The box prototype loader (vtable 00B13F44; the retail global 00C0BB44, fourth in the asset manager's loader
/// list). Functions: 0099A830, 0099AAF0, the loader vtable (the prototype slots).</summary>
public sealed class EnbBoxPrototypeLoader : IEnbPrototypeLoader
{
    /// <summary>The global 00C0BB44.</summary>
    public static readonly EnbBoxPrototypeLoader Instance = new();

    /// <summary>vt+0 Chunk_Type 0099AAF0: 0x740 (W3D_CHUNK_BOX).</summary>
    public uint ChunkType() => 0x740;

    /// <summary>vt+4 Load 0099A830: the chunk's first 0x44 bytes read (009D4540) into a stack buffer, copied twice and
    /// into a new 0x4C prototype (vtable 00B13F34, +4 chain 0, +8 the 0x44 bytes). The read count is not tested: a short
    /// chunk leaves the rest of retail's stack buffer as it was; here the rest is 0.</summary>
    public EnbPrototypeClass? Load(EnbChunkLoadClass loader)
    {
        var bytes = new byte[0x44];
        loader.Read(bytes);
        return new EnbBoxPrototype(new EnbW3dBox(bytes));
    }
}

/// <summary>The 0x44 bytes of a W3D box chunk as 0099A830 reads them: +0 version, +4 attributes (bit 0 oriented, bits
/// 4..0xB the collision types), +8 the name (0x20 bytes), +0x28 the colour (r, g, b bytes), +0x2C the centre, +0x38 the
/// extent.</summary>
public sealed class EnbW3dBox
{
    /// <summary>The raw 0x44 bytes.</summary>
    public readonly byte[] Bytes;

    public EnbW3dBox(byte[] bytes) => Bytes = bytes;

    /// <summary>+4.</summary>
    public uint Attributes => BitConverter.ToUInt32(Bytes, 4);

    /// <summary>+8: the bytes up to the first 0 (strcpy). Retail's copy runs on past +0x28 when the name has no 0 there;
    /// here it stops at the end of the 0x44 bytes.</summary>
    public string Name
    {
        get
        {
            int end = Array.IndexOf(Bytes, (byte)0, 8);
            return System.Text.Encoding.Latin1.GetString(Bytes, 8, (end < 0 ? Bytes.Length : end) - 8);
        }
    }

    /// <summary>+0x28..+0x2A.</summary>
    public byte R => Bytes[0x28];
    public byte G => Bytes[0x29];
    public byte B => Bytes[0x2A];

    /// <summary>+0x2C.</summary>
    public System.Numerics.Vector3 Center => Vec(0x2C);
    /// <summary>+0x38.</summary>
    public System.Numerics.Vector3 Extent => Vec(0x38);

    private System.Numerics.Vector3 Vec(int at)
        => new(BitConverter.ToSingle(Bytes, at), BitConverter.ToSingle(Bytes, at + 4), BitConverter.ToSingle(Bytes, at + 8));
}

/// <summary>The box prototype (0x4C bytes {vtable 00B13F34, +4 chain, +8 the 0x44 box bytes: +0xC the attributes,
/// +0x10 the name}).</summary>
public sealed class EnbBoxPrototype : EnbPrototypeClass
{
    /// <summary>+8.</summary>
    public readonly EnbW3dBox Box;

    public EnbBoxPrototype(EnbW3dBox box) => Box = box;

    /// <summary>vt+4 = 0099A8F0: this + 0x10, the box name.</summary>
    public override string? GetName() => Box.Name;

    /// <summary>vt+8 = 0099A900: (attributes &amp; 1) | 0x1A.</summary>
    public override int GetClassId() => (int)(Box.Attributes & 1) | 0x1A;

    /// <summary>vt+0xC = 0099A910: attribute bit 0 clear -&gt; a 0xEC AABox (00998640, vtables 00B13B8C / 00B13B78 /
    /// 00B13B74, then its world box inline); set -&gt; a 0x110 OBBox (00998640, vtables 00B13D6C / 00B13D58 / 00B13D54,
    /// then its world box inline and 008C3B20).</summary>
    public override EnbRenderObjClass Create()
        => (Box.Attributes & 1) == 0 ? new EnbAABoxRenderObjClass(Box) : new EnbOBBoxRenderObjClass(Box);

    /// <summary>vt+0 = 0099A8D0: the base vtable 00AEA5B4 written back and the memory freed with flag 1; nothing else
    /// to release.</summary>
    public override void Destroy() { }
}
