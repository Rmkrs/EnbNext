using System.Buffers.Binary;
using System.Numerics;
using System.Text;

namespace EnbNext.RetailRender;

/// <summary>The hierarchy-model prototype loader (vtable 00B1114C; the retail global 00C011A8, second in the asset
/// manager's loader list). Functions: 0093E5B0, 0093E720, 009B5F50, 009B6000, 009B5F60, the prototype vtable
/// 00B11164 (the prototype slots 0093E7E0 / 0093E790 / 0093E7A0 / 0093E7B0, 009C64C0, the snap-point vector
/// 00B13730) and 0098C7A0, 0047E9A0, 00991EE0.</summary>
public sealed class EnbHModelPrototypeLoader : IEnbPrototypeLoader
{
    /// <summary>The global 00C011A8.</summary>
    public static readonly EnbHModelPrototypeLoader Instance = new();

    /// <summary>vt+0 Chunk_Type 0093E5B0: 0x300 (W3D_CHUNK_HMODEL).</summary>
    public uint ChunkType() => 0x300;

    /// <summary>vt+4 Load 0093E720: a new 0x4C definition (009B5F50: +0x40 / +0x44 / +0x48 = 0) loads (009B6000); 0 -&gt;
    /// a new 0xC prototype (vtable 00B11164, +4 0, +8 the definition); else 009B5F60 and the definition freed, null.</summary>
    public EnbPrototypeClass? Load(EnbChunkLoadClass loader)
    {
        var def = new EnbHModelDefinition();
        if (def.LoadW3D(loader) == 0) return new EnbHModelPrototype(def);
        def.Release();
        return null;
    }
}

/// <summary>One node of a hierarchy-model definition (0x24 bytes): +0 the render object name (0x20), +0x20 the pivot.</summary>
public sealed class EnbHModelNode
{
    /// <summary>+0: the container name, ".", then the node's render object name (strcpy, strcat, strcat).</summary>
    public string Name = "";
    /// <summary>+0x20.</summary>
    public int Pivot;
}

/// <summary>HModelDefClass (0x4C bytes): +0 the name (strcpy of +0x20), +0x20 the name (16), +0x30 the hierarchy tree
/// name (16), +0x40 the node count, +0x44 the nodes (0x24 each), +0x48 the snap points.</summary>
public sealed class EnbHModelDefinition
{
    /// <summary>+0 / +0x20.</summary>
    public string Name = "";
    /// <summary>+0x30.</summary>
    public string HTreeName = "";
    /// <summary>+0x40.</summary>
    public int NodeCount;
    /// <summary>+0x44.</summary>
    public EnbHModelNode[] Nodes = [];
    /// <summary>+0x48.</summary>
    public EnbSnapPointsClass? SnapPoints;

    /// <summary>009B5F60 (and the start of 009B6000): +0x44 freed, +0x40 = 0, the snap points released, +0x48 = 0.</summary>
    public void Release()
    {
        Nodes = [];
        NodeCount = 0;
        SnapPoints?.ReleaseRef();
        SnapPoints = null;
    }

    /// <summary>009B6000 Load_W3D: the old state released; no sub-chunk -&gt; 0; a sub-chunk other than 0x301 or a header
    /// read short of 0x28 -&gt; 1 (the chunk left open). The header (version +0, name +4, hierarchy name +0x14, the node
    /// count +0x24 as a word) closed; the names strncpy'd (16, byte 15 = 0), the name strcpy'd to +0; the nodes array
    /// (count * 0x24); no further sub-chunk -&gt; 0. Then each sub-chunk: 0x302..0x304 a node (0x12 bytes: name 16, pivot
    /// word; short -&gt; 1, the chunk left open): the name container + "." (00B6E6D8) + node name; the pivot for a version
    /// below 0x30000 is pivot + 1 (0xFFFF gives 0), else the pivot; 0x440 the snap points (0x20: vector 00B13730 of
    /// growth 10, ref part 00B13728 at +0x18 with count 1) loaded by 009C64C0; others skipped; each closed. Returns 0 when
    /// no sub-chunk is left. Nodes are not checked against the count (retail writes past its array).</summary>
    public int LoadW3D(EnbChunkLoadClass loader)
    {
        Release();
        if (!loader.OpenChunk()) return 0;
        if (loader.CurChunkId() != 0x301) return 1;
        Span<byte> header = stackalloc byte[0x28];
        if (loader.Read(header) != 0x28) return 1;
        loader.CloseChunk();
        uint version = BinaryPrimitives.ReadUInt32LittleEndian(header);
        Name = Field(header, 4, 15);
        HTreeName = Field(header, 0x14, 15);
        NodeCount = BinaryPrimitives.ReadUInt16LittleEndian(header[0x24..]);
        Nodes = new EnbHModelNode[NodeCount];
        int index = 0;
        if (!loader.OpenChunk()) return Counted(loader, index);
        Span<byte> node = stackalloc byte[0x12];
        while (true)
        {
            uint id = loader.CurChunkId();
            if (id > 0x301 && id < 0x305)
            {
                if (loader.Read(node) != 0x12) return 1;
                ushort pivot = BinaryPrimitives.ReadUInt16LittleEndian(node[0x10..]);
                var entry = new EnbHModelNode { Name = Name + "." + Field(node, 0, 0x12) };
                entry.Pivot = version < 0x30000 ? (pivot != 0xFFFF ? pivot + 1 : 0) : pivot;
                Nodes[index++] = entry;
            }
            else if (id == 0x440)
            {
                SnapPoints = new EnbSnapPointsClass();
                SnapPoints.Load(loader);
            }
            loader.CloseChunk();
            if (!loader.OpenChunk()) return Counted(loader, index);
        }
    }

    // Fewer nodes than the header says: the count is what came. Retail's HLOD then reads names nobody wrote. Not in retail.
    private int Counted(EnbChunkLoadClass loader, int read)
    {
        if (read < NodeCount)
        {
            loader.Report($"{read} of {NodeCount} nodes");
            NodeCount = read;
        }
        return 0;
    }

    // The bytes up to the first 0 within max bytes.
    private static string Field(ReadOnlySpan<byte> buffer, int offset, int max)
    {
        var field = buffer.Slice(offset, Math.Min(max, buffer.Length - offset));
        int end = field.IndexOf((byte)0);
        return Encoding.ASCII.GetString(end < 0 ? field : field[..end]);
    }
}

/// <summary>The hierarchy-model prototype (0xC bytes {vtable 00B11164, +4 chain, +8 the definition}).</summary>
public sealed class EnbHModelPrototype : EnbPrototypeClass
{
    public EnbHModelPrototype(EnbHModelDefinition definition) => Definition = definition;

    /// <summary>+8.</summary>
    public EnbHModelDefinition Definition { get; }

    /// <summary>vt+4 = 0093E790: the definition (its name at +0).</summary>
    public override string? GetName() => Definition.Name;
    /// <summary>vt+8 = 0093E7A0: 0x19.</summary>
    public override int GetClassId() => 0x19;
    /// <summary>vt+0xC = 0093E7B0: a new HLOD (0x130) built by 0098C7A0 from the definition.</summary>
    public override EnbRenderObjClass Create() => new EnbHLodClass(Definition, EnbW3DAssetManager.Instance!);
    /// <summary>vt+0 = 0093E7E0: 009B5F60 on the definition and the definition freed.</summary>
    public override void Destroy() => Definition.Release();
}
