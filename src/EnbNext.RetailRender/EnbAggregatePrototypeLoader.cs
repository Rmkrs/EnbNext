using System.Buffers.Binary;
using System.Text;

namespace EnbNext.RetailRender;

/// <summary>The aggregate prototype loader (vtable 00B13F50; the retail global 00C0BCC4, seventh in the asset manager's
/// loader list). Functions: 009A4470, tables 00B13F58 / 00B13FD4, 009A4010, 009A4540, 009A4520, 009A4530, 009A35A0,
/// 009A4290, 009A4120, 009A40B0, 009A4180, 009A4250, 009A3AB0, 009A3A50, 009A3960, 009A38B0, 009A3B00, 009A3C50, 009A41E0,
/// the HLOD vtable 00B1327C and 009861B0, 00986A50.</summary>
public sealed class EnbAggregatePrototypeLoader : IEnbPrototypeLoader
{
    /// <summary>The global 00C0BCC4.</summary>
    public static readonly EnbAggregatePrototypeLoader Instance = new();

    /// <summary>vt+0 Chunk_Type: 0x600 (W3D_CHUNK_AGGREGATE).</summary>
    public uint ChunkType() => 0x600;

    /// <summary>vt+4 Load 009A4470: a new 0x5C definition (vtable 00B13F58; the sub-object vector 00B13FA4 at +8 with
    /// growth 10; +0x20..+0x40 and +0x44..+0x58 0, then +0x44 = 0x19) loads through its vt+4 (009A4010); 0 -&gt; a new
    /// 0xC prototype (vtable 00B13FD4, +4 0, +8 the definition); else the definition destroyed (vt+0(1)), null.</summary>
    public EnbPrototypeClass? Load(EnbChunkLoadClass loader)
    {
        var def = new EnbAggregateDefinition();
        return def.Load(loader) == 0 ? new EnbAggregatePrototype(def) : null;
    }
}

/// <summary>One sub-object of an aggregate definition (0x40 bytes, 009A41E0): +0 the render object name, +0x20 the bone
/// name, each lstrcpy'd.</summary>
public sealed class EnbAggregateSubobject
{
    /// <summary>+0.</summary>
    public string Name = "";
    /// <summary>+0x20.</summary>
    public string BoneName = "";
}

/// <summary>AggregateDefClass (0x5C bytes, vtable 00B13F58): +4 the version, +8..+0x1C the sub-objects (vector 00B13FA4:
/// +0xC array, +0x18 count), +0x20 the base model name (0x20), +0x40 the sub-object count, +0x44 the class id (0x19),
/// +0x48 the flags, +0x4C..+0x54 reserved, +0x58 the name (strdup).</summary>
public sealed class EnbAggregateDefinition
{
    /// <summary>+4.</summary>
    public uint Version;
    /// <summary>+8..+0x1C.</summary>
    public readonly EnbDynamicVectorClass<EnbAggregateSubobject> Subobjects = new();
    /// <summary>+0x20.</summary>
    public string BaseModelName = "";
    /// <summary>+0x40.</summary>
    public uint SubobjectCount;
    /// <summary>+0x44.</summary>
    public int ClassId = 0x19;
    /// <summary>+0x48.</summary>
    public uint Flags;
    /// <summary>+0x58.</summary>
    public string? Name;

    /// <summary>vt+4 = 009A4010: each sub-chunk: 0x601 vt+0xC (009A40B0), 0x602 vt+0x10 (009A4120), 0x603 four bytes read
    /// into a local and dropped, 0x604 vt+0x18 (009A4250), others nothing; each closed; a non-zero result ends it and is
    /// returned; no sub-chunk left -&gt; 0.</summary>
    public int Load(EnbChunkLoadClass loader)
    {
        Span<byte> four = stackalloc byte[4];
        while (loader.OpenChunk())
        {
            int result = 0;
            switch (loader.CurChunkId())
            {
                case 0x601: result = ReadHeader(loader); break;
                case 0x602: result = ReadInfo(loader); break;
                case 0x603: loader.Read(four); break;
                case 0x604: result = ReadMiscInfo(loader); break;
            }
            loader.CloseChunk();
            if (result != 0) return result;
        }
        return 0;
    }

    /// <summary>009A40B0: 0x14 bytes (version +0, the name +4 [16]); short -&gt; 2; +0x58 = strdup(name), +4 = version.</summary>
    private int ReadHeader(EnbChunkLoadClass loader)
    {
        Span<byte> b = stackalloc byte[0x14];
        if (loader.Read(b) != 0x14) return 2;
        Name = Field(b, 4, 0x10);
        Version = BinaryPrimitives.ReadUInt32LittleEndian(b);
        return 0;
    }

    /// <summary>009A4120: +0x20..+0x40 zeroed; 0x24 bytes into +0x20 (the base model name [32], the count); short -&gt; 2;
    /// then while the result is 0, count times vt+0x14 (009A4180: 0x40 bytes, short -&gt; 2, else vt+0x38 = 009A41E0 makes
    /// a 0x40 block of the name and bone and adds it; a vector that cannot grow loses the block).</summary>
    private int ReadInfo(EnbChunkLoadClass loader)
    {
        BaseModelName = "";
        SubobjectCount = 0;
        Span<byte> b = stackalloc byte[0x24];
        if (loader.Read(b) != 0x24) return 2;
        BaseModelName = Field(b, 0, 0x20);
        SubobjectCount = BinaryPrimitives.ReadUInt32LittleEndian(b[0x20..]);
        Span<byte> entry = stackalloc byte[0x40];
        for (uint i = 0; i < SubobjectCount; i++)
        {
            if (loader.Read(entry) != 0x40) return 2;
            Subobjects.Add(new EnbAggregateSubobject { Name = Field(entry, 0, 0x20), BoneName = Field(entry, 0x20, 0x20) });
        }
        return 0;
    }

    /// <summary>009A4250: +0x44..+0x54 zeroed; 0x14 bytes into +0x44 (class id, flags, reserved); short -&gt; 2.</summary>
    private int ReadMiscInfo(EnbChunkLoadClass loader)
    {
        ClassId = 0;
        Flags = 0;
        Span<byte> b = stackalloc byte[0x14];
        int read = loader.Read(b);
        ClassId = BinaryPrimitives.ReadInt32LittleEndian(b);
        Flags = BinaryPrimitives.ReadUInt32LittleEndian(b[4..]);
        return read == 0x14 ? 0 : 2;
    }

    /// <summary>vt+0x40 = 009A3AB0(name): Create_Render_Obj (DAT_00BFAEE0 vt+0x14); none -&gt; vt+0x3C (009A3B00) and, when
    /// that loads, Create_Render_Obj again.</summary>
    public EnbRenderObjClass? CreateModel(EnbW3DAssetManager assets, string name)
    {
        var obj = assets.CreateRenderObj(name);
        if (obj is null && LoadFromCurrentDirectory(assets, name)) obj = assets.CreateRenderObj(name);
        return obj;
    }

    /// <summary>vt+0x3C = 009A3B00(name): the current directory (GetCurrentDirectoryA), "\" (00B6E914) when it does not end
    /// in one, the name and ".w3d" (00BB9B08); when GetFileAttributesA finds it, Load_3D_Assets (DAT_00BFAEE0 vt+8) of that
    /// path; else false.</summary>
    private static bool LoadFromCurrentDirectory(EnbW3DAssetManager assets, string name)
    {
        string dir = Directory.GetCurrentDirectory();
        if (!dir.EndsWith('\\')) dir += "\\";
        string path = dir + name + ".w3d";
        return File.Exists(path) && assets.Load3DAssets(path);
    }

    /// <summary>vt+0x2C = 009A3A50(model): per sub-object, the object vt+0x40 makes goes to its bone (model vt+0x80,
    /// 00941F60) and loses the creator's reference.</summary>
    public void AttachSubobjects(EnbW3DAssetManager assets, EnbRenderObjClass model)
    {
        foreach (var sub in Subobjects)
        {
            if (CreateModel(assets, sub.Name) is not { } obj) continue;
            model.AddSubObjectToBone(obj, sub.BoneName);
            obj.ReleaseRef();
        }
    }

    private static string Field(ReadOnlySpan<byte> buffer, int offset, int max)
    {
        var field = buffer.Slice(offset, max);
        int end = field.IndexOf((byte)0);
        return Encoding.ASCII.GetString(end < 0 ? field : field[..end]);
    }
}

/// <summary>The aggregate prototype (0xC bytes {vtable 00B13FD4, +4 chain, +8 the definition}).</summary>
public sealed class EnbAggregatePrototype : EnbPrototypeClass
{
    public EnbAggregatePrototype(EnbAggregateDefinition definition) => Definition = definition;

    /// <summary>+8.</summary>
    public EnbAggregateDefinition Definition { get; }

    /// <summary>vt+4 = 009A4520: the definition's +0x58.</summary>
    public override string? GetName() => Definition.Name;
    /// <summary>vt+8 = 009A4530: the definition's +0x44.</summary>
    public override int GetClassId() => Definition.ClassId;

    /// <summary>vt+0xC = 009A4540: the base model by the definition's vt+0x40 (+0x20); then its sub-objects (vt+0x2C), its
    /// name (vt+0x14, +0x58), its base model name (vt+0x1C, the definition's +0x20 name), and Bits 0x10000 set when flags
    /// bit 0 is set, else cleared. Both name slots go through the model's own vtable: a composite or HLOD keeps them
    /// (00986150 / 009861B0), a mesh renames its model (0093ED40 -> 0092A710), a box strcpy's (00998880), and the base
    /// slots (004628F0 / 00462930, also the dazzle's) set nothing.</summary>
    public override EnbRenderObjClass Create()
    {
        var assets = EnbW3DAssetManager.Instance!;
        var def = Definition;
        var model = def.CreateModel(assets, def.BaseModelName);
        if (model is null) return null!;
        try { def.AttachSubobjects(assets, model); }
        catch // not in retail: nothing of a damaged one stays
        {
            model.ReleaseRef();
            throw;
        }
        model.SetName(def.Name);
        model.SetBaseModelName(def.BaseModelName);
        if ((def.Flags & 1) == 1) model.Bits |= (EnbRenderObjBits)0x10000;
        else model.Bits &= ~(EnbRenderObjBits)0x10000;
        return model;
    }

    /// <summary>vt+0 = 009A45C0: the definition's destructor 009A35A0 (the name and sub-objects freed).</summary>
    public override void Destroy() => Definition.Subobjects.Clear();
}
