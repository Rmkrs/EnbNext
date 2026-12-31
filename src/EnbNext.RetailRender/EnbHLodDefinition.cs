using System.Buffers.Binary;
using System.Text;

namespace EnbNext.RetailRender;

/// <summary>HLodDefClass (0x24 bytes, built by the HLOD loader 0098AC20): +0 name, +4 HTree name, +8 LOD count, +0xC the
/// levels (stride 0x10, count dword at [-4]), +0x10 the additional models (a level-type entry, max screen size FLT_MAX),
/// +0x20 the proxy array (0x706, a counted object, ref part at its +0x10).</summary>
public sealed class EnbHLodDefinition
{
    /// <summary>+0.</summary>
    public string? Name;
    /// <summary>+4.</summary>
    public string? HTreeName;
    /// <summary>+8.</summary>
    public int LodCount;
    /// <summary>+0xC (stride 0x10).</summary>
    public EnbHLodDefinitionLevel[] Levels = [];
    /// <summary>+0x10..+0x1C: the additional models (0x705), read by the level reader 0098BAD0.</summary>
    public EnbHLodDefinitionLevel AdditionalModels = new();
    /// <summary>+0x20: a counted object (its reference-count part at +0x10, the count at +0x14) the HLOD references at +0x128.</summary>
    public EnbRefCountClass? Object20;

    /// <summary>0098B5D0 Load_W3D: the old state freed (names, levels by 0098BA70, +8 = 0, +0x20 released); the header
    /// (0098B700) false -> 2; then for each LOD a sub-chunk that must be 0x702 (else 2, the chunk left open) read by
    /// 0098BAD0 (its result unused) and closed; then every remaining sub-chunk: 0x705 -> 0098BAD0 into +0x10, 0x706 ->
    /// 0098B7D0, any other skipped; each closed. Returns 0.</summary>
    public int LoadW3D(EnbChunkLoadClass loader)
    {
        Name = null;
        HTreeName = null;
        Levels = [];
        LodCount = 0;
        Object20?.ReleaseRef();
        Object20 = null;
        if (!ReadHeader(loader)) return 2;
        for (int i = 0; i < LodCount; i++)
        {
            if (!loader.OpenChunk()) return 2;
            if (loader.CurChunkId() != 0x702) return 2;
            Levels[i].Load(loader);
            loader.CloseChunk();
        }
        while (loader.OpenChunk())
        {
            uint id = loader.CurChunkId();
            if (id == 0x705) AdditionalModels.Load(loader);
            else if (id == 0x706) LoadProxyArray(loader);
            loader.CloseChunk();
        }
        return 0;
    }

    /// <summary>0098B700: a 0x701 sub-chunk of 0x28 bytes (version +0, LOD count +4, name +8 [16], HTree name +0x18 [16]);
    /// closed, both names duplicated (strdup), +8 the count, +0xC count levels {FLT_MAX, 0, 0, 0}. Any other chunk or a
    /// short read -> false (the chunk left open).</summary>
    private bool ReadHeader(EnbChunkLoadClass loader)
    {
        if (!loader.OpenChunk()) return false;
        if (loader.CurChunkId() != 0x701) return false;
        Span<byte> header = stackalloc byte[0x28];
        if (loader.Read(header) != 0x28) return false;
        loader.CloseChunk();
        Name = CString(header, 8);
        HTreeName = CString(header, 0x18);
        int count = BinaryPrimitives.ReadInt32LittleEndian(header[4..]);
        if (!loader.CanHold(count, 8)) return false; // a level is a chunk; not in retail
        LodCount = count;
        Levels = new EnbHLodDefinitionLevel[LodCount];
        for (int i = 0; i < LodCount; i++) Levels[i] = new EnbHLodDefinitionLevel();
        return true;
    }

    /// <summary>0098B7D0 (0x706): +0x20 released and 0; a 0x703 sub-chunk of 8 bytes (count +0, the second dword unused),
    /// closed; a new proxy array (0x18: vtable 00B13234, +4 count entries of 0x24 bytes made by 0098B970, +8 count,
    /// +0xC 1, +0xD 1 when it owns entries, ref part 00B1322C at +0x10 with count 1) at +0x20; then per entry a 0x704
    /// sub-chunk of 0x24 bytes (+0 the pivot, +4 the name, strncpy 0x20), closed. A bad chunk stops it (false), what was
    /// read stays.</summary>
    private bool LoadProxyArray(EnbChunkLoadClass loader)
    {
        Object20?.ReleaseRef();
        Object20 = null;
        if (!loader.OpenChunk()) return false;
        if (loader.CurChunkId() != 0x703) return false;
        Span<byte> head = stackalloc byte[8];
        if (loader.Read(head) != 8) return false;
        if (!loader.CloseChunk()) return false;
        int count = BinaryPrimitives.ReadInt32LittleEndian(head);
        if (!loader.CanHold(count, 8)) return false; // an entry is a chunk; not in retail
        var proxies = new EnbHLodProxyArray(count);
        Object20 = proxies;
        Span<byte> entry = stackalloc byte[0x24];
        for (int i = 0; i < proxies.Count; i++)
        {
            if (!loader.OpenChunk()) return false;
            if (loader.CurChunkId() != 0x704) return false;
            if (loader.Read(entry) != 0x24) return false;
            if (!loader.CloseChunk()) return false;
            proxies.Entries[i].Pivot = BinaryPrimitives.ReadInt32LittleEndian(entry);
            proxies.Entries[i].Name = entry.Slice(4, 0x20).ToArray();
        }
        return true;
    }

    /// <summary>strdup of a NUL-terminated field (the bytes up to the first NUL, or to the buffer's end).</summary>
    internal static string CString(ReadOnlySpan<byte> buffer, int offset)
    {
        var field = buffer[offset..];
        int end = field.IndexOf((byte)0);
        return Encoding.ASCII.GetString(end < 0 ? field : field[..end]);
    }
}

/// <summary>One level of an HLOD definition (0x10): +0 max screen size, +4 member count, +8 member names, +0xC member
/// pivots.</summary>
public sealed class EnbHLodDefinitionLevel
{
    /// <summary>+0 (FLT_MAX until loaded).</summary>
    public float MaxScreenSize = float.MaxValue;
    /// <summary>+4.</summary>
    public int SubObjectCount;
    /// <summary>+8.</summary>
    public string[] SubObjectNames = [];
    /// <summary>+0xC.</summary>
    public int[] SubObjectPivots = [];

    /// <summary>0098BAD0: a 0x703 sub-chunk of 8 bytes (count +0, max screen size +4), closed; +4 the count, +0 the max
    /// screen size, +8 / +0xC count names / pivots; then per member a 0x704 sub-chunk of 0x24 bytes (+0 the pivot, +4 the
    /// name, strdup), closed. Any bad chunk or short read -> false, what was read stays.</summary>
    public bool Load(EnbChunkLoadClass loader)
    {
        if (!loader.OpenChunk()) return false;
        if (loader.CurChunkId() != 0x703) return false;
        Span<byte> head = stackalloc byte[8];
        if (loader.Read(head) != 8) return false;
        if (!loader.CloseChunk()) return false;
        int count = BinaryPrimitives.ReadInt32LittleEndian(head);
        if (!loader.CanHold(count, 8)) return false; // a member is a chunk; not in retail
        SubObjectCount = count;
        MaxScreenSize = BinaryPrimitives.ReadSingleLittleEndian(head[4..]);
        SubObjectNames = new string[SubObjectCount];
        SubObjectPivots = new int[SubObjectCount];
        Span<byte> entry = stackalloc byte[0x24];
        for (int i = 0; i < SubObjectCount; i++)
        {
            if (!loader.OpenChunk()) return false;
            if (loader.CurChunkId() != 0x704) return false;
            if (loader.Read(entry) != 0x24) return false;
            if (!loader.CloseChunk()) return false;
            SubObjectNames[i] = EnbHLodDefinition.CString(entry, 4);
            SubObjectPivots[i] = BinaryPrimitives.ReadInt32LittleEndian(entry);
        }
        return true;
    }
}

/// <summary>The HLOD proxy array (0x706; 0x18 bytes, vtable 00B13234, ref part 00B1322C at +0x10): +4 the entries
/// (0x24 each: +0 pivot, +4 name [32]), +8 the count.</summary>
public sealed class EnbHLodProxyArray : EnbRefCountClass
{
    /// <summary>One 0x24-byte entry.</summary>
    public struct Entry
    {
        /// <summary>+0.</summary>
        public int Pivot;
        /// <summary>+4: 32 bytes (strncpy, not always terminated).</summary>
        public byte[] Name;
    }

    /// <summary>+4.</summary>
    public Entry[] Entries;
    /// <summary>+8.</summary>
    public int Count;

    /// <summary>The constructor inlined in 0098B7D0.</summary>
    public EnbHLodProxyArray(int count)
    {
        Count = count;
        Entries = new Entry[count];
        for (int i = 0; i < count; i++) Entries[i].Name = new byte[0x20];
    }
}
