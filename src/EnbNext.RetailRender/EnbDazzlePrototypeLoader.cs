using System.Text;

namespace EnbNext.RetailRender;

/// <summary>The dazzle prototype loader (vtable 00B12380; the retail global 00C07520, last in the asset manager's
/// loader list). Functions: 0096EE60, the vtable, 0096ED30, 00969F20, the prototype vtable 00B12598 (the prototype's
/// slots).</summary>
public sealed class EnbDazzlePrototypeLoader : IEnbPrototypeLoader
{
    /// <summary>The global 00C07520.</summary>
    public static readonly EnbDazzlePrototypeLoader Instance = new();

    /// <summary>vt+0 Chunk_Type 00969F20: 0x900 (W3D_CHUNK_DAZZLE).</summary>
    public uint ChunkType() => 0x900;

    /// <summary>vt+4 Load 0096EE60: a new prototype (0x10: vtable 00B12598, +4 chain 0, +8 the name \"\", +0xC 0) loads
    /// the chunk (0096ED30, whose result is not tested) and is returned.</summary>
    public EnbPrototypeClass? Load(EnbChunkLoadClass loader)
    {
        var prototype = new EnbDazzlePrototype();
        prototype.LoadW3D(loader);
        return prototype;
    }
}

/// <summary>The dazzle prototype (0x10 bytes {vtable 00B12598, +4 chain, +8 the name, +0xC the dazzle type index}).</summary>
public sealed class EnbDazzlePrototype : EnbPrototypeClass
{
    /// <summary>+8 (StringClass): the 0x901 chunk's text.</summary>
    public string Name = "";
    /// <summary>+0xC: the index into the dazzle type table C07504 the 0x902 chunk names, 0 when none matches.</summary>
    public uint Type;

    /// <summary>0096ED30(loader) (thiscall): a local type name \"\"; for every sub-chunk (009D4310 OpenChunk): 0x901 -&gt;
    /// the name +8 sized to the chunk length (EnsureCapacity) and the chunk read into it; 0x902 -&gt; the local sized and
    /// read the same way; any other id is skipped; CloseChunk (009D4370). Then the first i below C07510 whose table entry
    /// is set and whose name (+0xA0) equals the local (byte compare to the terminator) goes to +0xC; none -&gt; 0xFFFFFFFF,
    /// then 0. The local is freed (009CF4B0). Returns 0. A chunk's text is its bytes up to the first 0.</summary>
    public int LoadW3D(EnbChunkLoadClass loader)
    {
        string typeName = "";
        while (loader.OpenChunk())
        {
            uint id = loader.CurChunkId();
            if (id == 0x901) Name = ReadText(loader);
            else if (id == 0x902) typeName = ReadText(loader);
            loader.CloseChunk();
        }
        uint index = 0;
        var types = EnbDazzleTables.Types;
        for (; index < EnbDazzleTables.TypeCount; index++)
        {
            var type = types[index];
            if (type is not null && string.Equals(type.Name, typeName, StringComparison.Ordinal)) break;
        }
        if (index >= EnbDazzleTables.TypeCount) index = 0xFFFFFFFF;
        Type = index;
        if (index == 0xFFFFFFFF) Type = 0;
        return 0;
    }

    private static string ReadText(EnbChunkLoadClass loader)
    {
        if (!loader.CanHold(loader.CurChunkLength())) return ""; // not in retail
        var bytes = new byte[loader.CurChunkLength()];
        loader.Read(bytes);
        int end = Array.IndexOf(bytes, (byte)0);
        return Encoding.Latin1.GetString(bytes, 0, end < 0 ? bytes.Length : end);
    }

    /// <summary>vt+4 = 0096EEE0: the name +8.</summary>
    public override string? GetName() => Name;
    /// <summary>vt+8 = 0096EEF0: 0x20.</summary>
    public override int GetClassId() => 0x20;
    /// <summary>vt+0xC = 0096ED00: a new 0xFC dazzle (0096B9D0) of the type +0xC.</summary>
    public override EnbRenderObjClass Create() => new EnbDazzleRenderObjClass(Type);

    /// <summary>The destructor 0096EF00: the name freed (009CF4B0), the base vtable 00AEA5B4 written back, the memory
    /// freed with flag 1; managed memory here, nothing else to release.</summary>
    public override void Destroy() { }
}
