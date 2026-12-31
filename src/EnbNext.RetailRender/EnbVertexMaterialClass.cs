using System.Buffers.Binary;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using EnbNext.RetailMath;

namespace EnbNext.RetailRender;

/// <summary>VertexMaterialClass, 0x70 bytes, vtable 00B10DB4 (base vtable 00AE7FB0 written first by the constructor
/// 0092E8D0). vt+4 0092E990.</summary>
public sealed unsafe class EnbVertexMaterialClass : EnbRefCountClass
{
    /// <summary>What of the object holds no reference, with the 0x44-byte D3DMATERIAL8 the constructor allocates for +0x08: one block of the retail heap from the constructor to the destructor. The
    /// names below lead there; after the destructor there is none, and a look at one is a fault.</summary>
    private struct State
    {
        /// <summary>*(+0x08): diffuse +0x00, opacity +0x0C, ambient +0x10, specular +0x20, emissive +0x30, power +0x40.</summary>
        public EnbDX8Material Material;
        /// <summary>+0x0C</summary>
        public uint Flags;
        /// <summary>+0x10: 0 / 1 / 2 as 0092F030 maps it.</summary>
        public int EmissiveSource;
        /// <summary>+0x14: 0 / 1 / 2 as 0092F060 maps it.</summary>
        public int AmbientSource;
        /// <summary>+0x18: 0 / 1 / 2 as 0092F090 maps it.</summary>
        public int DiffuseSource;
        /// <summary>+0x40..+0x5C: the UV source of each of the 8 stages, i after the constructor.</summary>
        public fixed int UVSources[8];
        /// <summary>byte +0x60</summary>
        public bool Lighting;
        /// <summary>+0x64: 0 from the constructor; MarkRenderMaterialInstanceLocal 0092EB20 writes the next DAT_00BBAEF8.</summary>
        public uint Reserved64;
        /// <summary>+0x68: the checksum 0092ED00 last stored (callers recompute it when Dirty and clear Dirty).</summary>
        public uint Checksum;
        /// <summary>byte +0x6C: set by the constructor and every setter; cleared when +0x68 is refreshed.</summary>
        public bool Dirty;
    }

    /// <summary>+0x20..+0x3C as they lie in the object.</summary>
    [System.Runtime.CompilerServices.InlineArray(8)]
    public struct Stages
    {
        private EnbTextureMapperClass? _first;
    }

    private State* _state = EnbRetailHeap.AllocateMemory<State>();

    public ref EnbDX8Material Material => ref _state->Material;
    public ref uint Flags => ref _state->Flags;
    public ref int EmissiveSource => ref _state->EmissiveSource;
    public ref int AmbientSource => ref _state->AmbientSource;
    public ref int DiffuseSource => ref _state->DiffuseSource;
    public Span<int> UVSources => _state == null ? throw new NullReferenceException() : new(_state->UVSources, 8);
    public ref bool Lighting => ref _state->Lighting;
    public ref uint Reserved64 => ref _state->Reserved64;
    public ref uint Checksum => ref _state->Checksum;
    public ref bool Dirty => ref _state->Dirty;
    /// <summary>+0x1C: the StringBuffer's text, "" after the constructor.</summary>
    public string Name;
    /// <summary>+0x20..+0x3C: the texture mapper of each of the 8 stages, each holding a reference (0092F2A0 sets +0x20 /
    /// +0x24 from the attr bytes).</summary>
    public Stages Mappers;

    /// <summary>0092E8D0, in its order.</summary>
    public EnbVertexMaterialClass()
    {
        *_state = default;
        Flags = 0;
        EmissiveSource = 0;
        AmbientSource = 0;
        DiffuseSource = 0;
        Name = "";
        Lighting = false;
        Reserved64 = 0;
        Dirty = true;
        for (var i = 0; i < 8; i++)
        {
            Mappers[i] = null;
            UVSources[i] = i;
        }
        Material = default;
        Material.Ambient = new Vector4(1f, 1f, 1f, Material.Ambient.W);
        Material.Diffuse = new Vector4(1f, 1f, 1f, Material.Diffuse.W);
        Dirty = true;
        Material.Diffuse.W = 1f;
    }

    /// <summary>0092E9B0 (the copy constructor): ref 1; +0x0C flags and the +0x10 / +0x14 / +0x18 sources; the name
    /// +0x1C; byte +0x60 and +0x64; +0x6C = 1; per stage the mapper (the source's vt+0x0C clone, its reference count 1
    /// after retail's +1 / -1) and the UV source +0x40; then a new 0x44 block copied from the source's +0x08.</summary>
    public static EnbVertexMaterialClass CopyFrom(EnbVertexMaterialClass source)
    {
        var copy = new EnbVertexMaterialClass
        {
            RefCount = 1,
            Flags = source.Flags,
            EmissiveSource = source.EmissiveSource,
            AmbientSource = source.AmbientSource,
            DiffuseSource = source.DiffuseSource,
            Name = source.Name,
            Lighting = source.Lighting,
            Reserved64 = source.Reserved64,
            Dirty = true,
        };
        for (int i = 0; i < 8; i++)
        {
            copy.Mappers[i] = null;
            if (source.Mappers[i] is { } mapper)
            {
                copy.Dirty = true;
                copy.Mappers[i] = mapper.Clone();
            }
            copy.UVSources[i] = source.UVSources[i];
        }
        copy.Material = source.Material;
        return copy;
    }

    /// <summary>EnbVertexMaterialAssign 0092EB90 (the assignment), in its order: the same object -> nothing; the name
    /// (+0x1C); the +0x0C flags and the +0x10 / +0x14 / +0x18 sources; byte +0x60, +0x64 and byte +0x6C from the source;
    /// the eight mappers (+0x20..+0x3C) that are set released and cleared; per stage, a set source mapper cloned (its
    /// vt+0x0C), +0x6C = 1, the clone referenced, the old slot released, the clone stored and released again (its count 1),
    /// and the UV source (+0x40) copied; then the source's 0x44 block (+0x08) copied.</summary>
    public void Assign(EnbVertexMaterialClass source)
    {
        if (ReferenceEquals(this, source)) return;
        Name = source.Name;
        Flags = source.Flags;
        EmissiveSource = source.EmissiveSource;
        AmbientSource = source.AmbientSource;
        DiffuseSource = source.DiffuseSource;
        Lighting = source.Lighting;
        Reserved64 = source.Reserved64;
        Dirty = source.Dirty;
        for (int i = 0; i < 8; i++)
        {
            if (Mappers[i] is { } old)
            {
                old.ReleaseRef();
                Mappers[i] = null;
            }
        }
        for (int i = 0; i < 8; i++)
        {
            if (source.Mappers[i] is { } mapper)
            {
                var clone = mapper.Clone();
                Dirty = true;
                clone.AddRef();
                Mappers[i]?.ReleaseRef();
                Mappers[i] = clone;
                clone.ReleaseRef();
            }
            UVSources[i] = source.UVSources[i];
        }
        Material = source.Material;
    }

    /// <summary>vt+4 0092E990 over 0092EB40, in its order: each of the eight mappers (+0x20..+0x3C) that is set released
    /// and cleared; the 0x44 block (+0x08) freed and the name's StringBuffer (+0x1C) destroyed (managed memory here).</summary>
    protected override void Destruct()
    {
        for (int i = 0; i < 8; i++)
        {
            if (Mappers[i] is { } mapper)
            {
                mapper.ReleaseRef();
                Mappers[i] = null;
            }
        }
        EnbRetailHeap.FreeMemory(_state);
        _state = null;
    }

    private static int MapSource(int source) => source == 1 ? 1 : source == 2 ? 2 : 0;

    /// <summary>0092F030: +0x6C = 1; +0x10 = 1 for 1, 2 for 2, else 0.</summary>
    public void SetEmissiveSource(int source)
    {
        Dirty = true;
        EmissiveSource = MapSource(source);
    }

    /// <summary>0092F060: +0x6C = 1; +0x14 = 1 for 1, 2 for 2, else 0.</summary>
    public void SetAmbientSource(int source)
    {
        Dirty = true;
        AmbientSource = MapSource(source);
    }

    /// <summary>0092F090: +0x6C = 1; +0x18 = 1 for 1, 2 for 2, else 0.</summary>
    public void SetDiffuseSource(int source)
    {
        Dirty = true;
        DiffuseSource = MapSource(source);
    }

    /// <summary>0092EDC0: block +0x10 (ambient rgb); +0x6C = 1.</summary>
    public void SetAmbient(Vector3 rgb)
    {
        Material.Ambient = new Vector4(rgb, Material.Ambient.W);
        Dirty = true;
    }

    /// <summary>0092EF10: block +0x20 (specular rgb); +0x6C = 1.</summary>
    public void SetSpecular(Vector3 rgb)
    {
        Dirty = true;
        Material.Specular = new Vector4(rgb, Material.Specular.W);
    }

    /// <summary>0092EFA0: block +0x30 (emissive rgb); +0x6C = 1.</summary>
    public void SetEmissive(Vector3 rgb)
    {
        Dirty = true;
        Material.Emissive = new Vector4(rgb, Material.Emissive.W);
    }

    /// <summary>0092F010: block +0x0C (the opacity); +0x6C = 1.</summary>
    public void SetOpacity(float opacity)
    {
        Dirty = true;
        Material.Diffuse.W = opacity;
    }

    /// <summary>0092EFE0: block +0x40 (the shininess, D3D's power); +0x6C = 1.</summary>
    public void SetShininess(float shininess)
    {
        Dirty = true;
        Material.Power = shininess;
    }

    /// <summary>0092EE50: block +0x00 (diffuse rgb); +0x6C = 1.</summary>
    public void SetDiffuse(Vector3 rgb)
    {
        Material.Diffuse = new Vector4(rgb, Material.Diffuse.W);
        Dirty = true;
    }

    /// <summary>0092F150 on the 0x2C-byte old-format W3D material info, colours through 00995690: diffuse = info+0x04 x
    /// info+0x14, specular = info+0x08 x info+0x18 (componentwise, in float), emissive = info+0x0C, ambient = info+0x10,
    /// power = the float at +0x1C, opacity (block +0x0C) = the float at +0x20; +0x6C = 1.</summary>
    public void LoadLegacyInfo(ReadOnlySpan<byte> info)
    {
        Material.Diffuse = new Vector4(C(info, 0x04) * C(info, 0x14), BinaryPrimitives.ReadSingleLittleEndian(info[0x20..]));
        Material.Specular = new Vector4(C(info, 0x08) * C(info, 0x18), Material.Specular.W);
        Material.Emissive = new Vector4(C(info, 0x0C), Material.Emissive.W);
        Material.Ambient = new Vector4(C(info, 0x10), Material.Ambient.W);
        Material.Power = BinaryPrimitives.ReadSingleLittleEndian(info[0x1C..]);
        Dirty = true;

        static Vector3 C(ReadOnlySpan<byte> bytes, int at) => ConvertColor(bytes.Slice(at, 3));
    }

    /// <summary>0092F120: +0x6C = 1; +0x40 + stage*4 = index, no range check.</summary>
    public void SetUVSource(int stage, int index)
    {
        Dirty = true;
        UVSources[stage] = index;
    }

    /// <summary>DAT_00AE8BB4 (float bits 0x3B808081): 1/255.</summary>
    private const float ColorScale = 0.003921569f;

    /// <summary>00995690: three colour bytes times 1/255 (DAT_00AE8BB4), in float.</summary>
    public static Vector3 ConvertColor(ReadOnlySpan<byte> rgb)
        => new(rgb[0] * ColorScale, rgb[1] * ColorScale, rgb[2] * ColorScale);

    /// <summary>0092F2A0 on the 0x2B chunk the caller opened: sub-chunks 0x2C (name, a 256-byte stack buffer, assigned to
    /// +0x1C by 0048CA70), 0x2D (the 0x20-byte W3dVertexMaterialStruct), 0x2E / 0x2F (the stage-0 / stage-1 mapper
    /// argument bytes, each made into its own INI document "[Args]\n%s" 00BBAF4C, 009C8380); then attr &amp; 1 / &amp; 4
    /// into +0x0C, the stage-0 mapper from attr &amp; 0xFF0000 into +0x20 and the stage-1 mapper from attr &amp; 0xFF00
    /// into +0x24 (each constructed with its document, "Args" and its stage, given a reference, assigned with +0x6C = 1),
    /// the four colours through 00995690 and the shininess (+0x40) and opacity (+0x0C) as raw float bits. 2 on a short
    /// read, else 0.</summary>
    public unsafe int Load(EnbChunkLoadClass loader)
    {
        // local_100 (the 0x2C name, 256 bytes at the top of the frame) and local_120 (the 0x2D info): kept across the
        // chunks; a short or missing read leaves what an earlier chunk of the call read there, else 0.
        Span<byte> local100 = stackalloc byte[256];
        local100.Clear();
        Span<byte> info = stackalloc byte[0x20];
        info.Clear();
        byte* stage0 = null, stage1 = null;
        try
        {
            return Load(loader, local100, info, ref stage0, ref stage1);
        }
        finally
        {
            if (stage0 != null) EnbRetailHeap.FreeMemory(stage0);
            if (stage1 != null) EnbRetailHeap.FreeMemory(stage1);
        }
    }

    private unsafe int Load(EnbChunkLoadClass loader, Span<byte> local100, Span<byte> info, ref byte* stage0, ref byte* stage1)
    {
        bool haveName = false;
        var stage0Args = EnbMapperArgs.Empty;
        var stage1Args = EnbMapperArgs.Empty;
        while (loader.OpenChunk())
        {
            switch (loader.CurChunkId())
            {
                case 0x2C:
                {
                    if (!loader.FitsInto(256)) return 2; // not in retail
                    loader.Read(local100[..(int)loader.CurChunkLength()]);
                    haveName = true;
                    break;
                }
                case 0x2D:
                    if (loader.Read(info) != 0x20) return 2;
                    break;
                case 0x2E:
                case 0x2F:
                {
                    uint id = loader.CurChunkId();
                    int n = (int)loader.CurChunkLength();
                    if (!loader.CanHold(n)) return 2; // not in retail
                    ref byte* block = ref id == 0x2E ? ref stage0 : ref stage1;
                    if (block != null) EnbRetailHeap.FreeMemory(block); // a second chunk of the stage
                    block = null;
                    block = (byte*)EnbRetailHeap.AllocateMemory((uint)n + 1);
                    var bytes = new Span<byte>(block, n);
                    if (loader.Read(bytes) != n) return 2;
                    if (id == 0x2E) stage0Args = EnbMapperArgs.FromChunk(bytes);
                    else stage1Args = EnbMapperArgs.FromChunk(bytes);
                    break;
                }
            }
            loader.CloseChunk();
        }
        if (haveName) Name = Encoding.ASCII.GetString(local100[..(local100.IndexOf((byte)0) is >= 0 and var end ? end : 256)]);

        uint attr = BinaryPrimitives.ReadUInt32LittleEndian(info);
        if ((attr & 1) != 0) { Dirty = true; Flags |= 1; }
        if ((attr & 4) != 0) { Dirty = true; Flags |= 4; }
        if (MakeMapper(attr & 0xFF0000, stage0Args, 0) is { } mapper0) { Dirty = true; Mappers[0] = mapper0; }
        if (MakeMapper((attr & 0xFF00) << 8, stage1Args, 1) is { } mapper1) { Dirty = true; Mappers[1] = mapper1; }

        Dirty = true;
        var ambient = ConvertColor(info.Slice(4, 3));
        Material.Ambient = new Vector4(ambient, Material.Ambient.W);
        Dirty = true;
        var diffuse = ConvertColor(info.Slice(8, 3));
        Material.Diffuse = new Vector4(diffuse, Material.Diffuse.W);
        Dirty = true;
        var specular = ConvertColor(info.Slice(0x0C, 3));
        Material.Specular = new Vector4(specular, Material.Specular.W);
        Dirty = true;
        var emissive = ConvertColor(info.Slice(0x10, 3));
        Material.Emissive = new Vector4(emissive, Material.Emissive.W);
        Dirty = true;
        Material.Power = BinaryPrimitives.ReadSingleLittleEndian(info.Slice(0x14));
        Dirty = true;
        Material.Diffuse.W = BinaryPrimitives.ReadSingleLittleEndian(info.Slice(0x18));
        return 0;
    }

    // 0092F2A0's mapper switch for one stage; v is the stage-0 value (stage 1's byte shifted up 8). An id it does not
    // know makes no mapper.
    private static EnbTextureMapperClass? MakeMapper(uint v, EnbMapperArgs args, uint stage)
    {
        switch (v)
        {
            case 0x10000: return new EnbEnvironmentMapperClass(stage);
            case 0x20000: return new EnbClassicEnvironmentMapperClass(stage);
            case 0x30000: return new EnbScreenMapperClass(args, stage, EnbTextureMapperClass.ConstructionTime());
            case 0x40000: return new EnbLinearOffsetMapperClass(args, stage, EnbTextureMapperClass.ConstructionTime());
            case 0x60000: return new EnbScaleTextureMapperClass(args, stage);
            case 0x70000: return new EnbGridMapperClass(args, stage, EnbTextureMapperClass.ConstructionTime());
            case 0x80000: return new EnbRotateMapperClass(args, stage, EnbTextureMapperClass.ConstructionTime());
            case 0x90000: return new EnbSineMapperClass(args, stage, EnbTextureMapperClass.ConstructionTime());
            case 0xA0000: return new EnbStepMapperClass(args, stage, EnbTextureMapperClass.ConstructionTime());
            case 0xB0000: return new EnbZigZagMapperClass(args, stage, EnbTextureMapperClass.ConstructionTime());
            case 0xC0000: return new EnbAxisClassicEnvironmentMapperClass(args, stage);
            case 0xD0000: return new EnbAxisEnvironmentMapperClass(args, stage);
            case 0xE0000: return new EnbGridClassicEnvironmentMapperClass(args, stage, EnbTextureMapperClass.ConstructionTime());
            case 0xF0000: return new EnbGridEnvironmentMapperClass(args, stage, EnbTextureMapperClass.ConstructionTime());
            case 0x100000: return new EnbRandomMapperClass(args, stage, EnbTextureMapperClass.ConstructionTime());
            case 0x110000: return new EnbScrollingEnvironmentMapperClass(args, stage, EnbTextureMapperClass.ConstructionTime());
            case 0x120000: return new EnbBumpEnvironmentMapperClass(args, stage, EnbTextureMapperClass.ConstructionTime());
            case 0x130000: return new EnbAxisGridClassicMapperClass(args, stage, EnbTextureMapperClass.ConstructionTime());
            case 0x140000: return new EnbAxisGridMapperClass(args, stage, EnbTextureMapperClass.ConstructionTime());
        }
        return null;
    }

    /// <summary>0092ED00 (EnbVertexMaterialComputeChecksum): the CRC 009E5320 chained from 0 over the 0x44-byte block
    /// *(+0x08), +0x0C, +0x18, +0x10, +0x14, the UV sources +0x40 (0x20 bytes), the byte +0x60 and +0x64; then each
    /// nonzero mapper of +0x20..+0x3C, 4 bytes each: retail hashes the pointer, the port the mapper's Id.</summary>
    public uint ComputeChecksum()
    {
        var material = Material;
        uint crc = EnbCRC.Memory(MemoryMarshal.AsBytes(new ReadOnlySpan<EnbDX8Material>(in material)), 0);
        Span<byte> word = stackalloc byte[4];
        ReadOnlySpan<uint> values = [Flags, (uint)DiffuseSource, (uint)EmissiveSource, (uint)AmbientSource];
        foreach (uint value in values)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(word, value);
            crc = EnbCRC.Memory(word, crc);
        }
        crc = EnbCRC.Memory(MemoryMarshal.AsBytes(UVSources), crc);
        crc = EnbCRC.Memory([Lighting ? (byte)1 : (byte)0], crc);
        BinaryPrimitives.WriteUInt32LittleEndian(word, Reserved64);
        crc = EnbCRC.Memory(word, crc);
        foreach (var mapper in Mappers)
        {
            if (mapper is null) continue;
            BinaryPrimitives.WriteUInt32LittleEndian(word, mapper.Id);
            crc = EnbCRC.Memory(word, crc);
        }
        return crc;
    }

    /// <summary>0092EE20: block +0x00..+0x08.</summary>
    public Vector3 GetDiffuse() => new(Material.Diffuse.X, Material.Diffuse.Y, Material.Diffuse.Z);

    /// <summary>0092F000: block +0x0C.</summary>
    public float GetOpacity() => Material.Diffuse.W;

    /// <summary>0092ED90: block +0x10..+0x18.</summary>
    public Vector3 GetAmbient() => new(Material.Ambient.X, Material.Ambient.Y, Material.Ambient.Z);

    /// <summary>0092EF40: block +0x30..+0x38.</summary>
    public Vector3 GetEmissive() => new(Material.Emissive.X, Material.Emissive.Y, Material.Emissive.Z);

    /// <summary>0092EEB0: block +0x20..+0x28 (the specular rgb). Its setter 0092EEE0 stores the same words as 0092EF10
    /// (<see cref="SetSpecular"/>), and 0092EF70 the same as 0092EFA0 (<see cref="SetEmissive"/>).</summary>
    public Vector3 GetSpecular() => new(Material.Specular.X, Material.Specular.Y, Material.Specular.Z);
}
