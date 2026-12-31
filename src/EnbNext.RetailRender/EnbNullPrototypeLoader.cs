namespace EnbNext.RetailRender;

/// <summary>The null-object prototype loader (vtable 00B11368; the retail global 00C011DC, set by the static initializer
/// at 009412F0, eighth in the asset manager's loader list). Functions: 009416A0 (the loader vtable 00B11368 and the
/// prototype vtable 00B1154C) and 009415C0, 009415D0, 009415E0, 00941650. No installed file holds a 0x750
/// chunk.</summary>
public sealed class EnbNullPrototypeLoader : IEnbPrototypeLoader
{
    /// <summary>The global 00C011DC.</summary>
    public static readonly EnbNullPrototypeLoader Instance = new();

    /// <summary>vt+0 Chunk_Type 00941310: 0x750 (W3D_CHUNK_NULL_OBJECT).</summary>
    public uint ChunkType() => 0x750;

    /// <summary>vt+4 Load 009416A0: the chunk's first 0x30 bytes read (009D4540) into a stack buffer and copied into a new
    /// 0x38 prototype (vtable 00B1154C, +4 chain 0, +8 the 0x30 bytes). The read count is not tested: a short chunk leaves
    /// the rest of retail's stack buffer as it was; here the rest is 0.</summary>
    public EnbPrototypeClass? Load(EnbChunkLoadClass loader)
    {
        var bytes = new byte[0x30];
        loader.Read(bytes);
        return new EnbNullPrototype(bytes);
    }
}

/// <summary>The null-object prototype (0x38 bytes {vtable 00B1154C, +4 chain, +8 the 0x30 chunk bytes: +8 the version,
/// +0xC the attributes, +0x18 the name (0x20 bytes)}).</summary>
public sealed class EnbNullPrototype : EnbPrototypeClass
{
    /// <summary>+8: the raw 0x30 bytes.</summary>
    public readonly byte[] Bytes;

    public EnbNullPrototype(byte[] bytes) => Bytes = bytes;

    /// <summary>vt+4 = 009415C0: this + 0x18, the chunk's +0x10 name: the bytes up to the first 0. Retail's readers run on
    /// past the 0x38 bytes when the name has no 0; here it stops at the end of the chunk bytes.</summary>
    public override string? GetName()
    {
        int end = Array.IndexOf(Bytes, (byte)0, 0x10);
        return System.Text.Encoding.Latin1.GetString(Bytes, 0x10, (end < 0 ? Bytes.Length : end) - 0x10);
    }

    /// <summary>vt+8 = 009415D0: 0x16.</summary>
    public override int GetClassId() => 0x16;

    /// <summary>vt+0xC = 009415E0: a new 0xAC null render object (RenderTransformBaseCtor 00941880, vtables 00B11388 /
    /// 00B11374 / 00B11370) with the name strcpy'd from this + 0x18 into +0x8C.</summary>
    public override EnbRenderObjClass Create() => new EnbNullRenderObjClass(GetName()!);

    /// <summary>vt+0 = 00941650: the base vtable 00AEA5B4 written back and the memory freed with flag 1; nothing else to
    /// release.</summary>
    public override void Destroy() { }
}
