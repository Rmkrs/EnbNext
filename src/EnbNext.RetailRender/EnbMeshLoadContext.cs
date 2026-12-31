using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using EnbNext.RetailMath;

namespace EnbNext.RetailRender;

/// <summary>One 0x10-byte material entry of the load context, a block of its own: a name that nothing writes, then indices into the
/// context's lists, -1 for none.</summary>
public struct EnbMeshMaterialRecord
{
    /// <summary>+0x00: made empty (0053F1C0 with 0, 0), freed with the entry.</summary>
    public EnbStringClass Name;
    /// <summary>+0x04.</summary>
    public int VertexMaterial;
    /// <summary>+0x08.</summary>
    public int Shader;
    /// <summary>+0x0C.</summary>
    public int Texture;
}

/// <summary>The W3D mesh load context (0x210 bytes, made by 009BAA00 for one load and freed after it; constructor
/// 009BD690, destructor 009BD7C0 releases references only); here on the stack of the load, passed by reference, never copied. +0x00..+0x73 hold the W3dMeshHeader3 words the load reads
/// (0x1D dwords).</summary>
public unsafe struct EnbMeshLoadContext
{
    /// <summary>Header word [0].</summary>
    public uint Version;
    /// <summary>Header word [1].</summary>
    public uint Attributes;
    /// <summary>Header words [2..5]: 16 zero-padded bytes, text up to the first 0.</summary>
    public readonly string MeshName => Text(0);
    /// <summary>Header words [6..9]: 16 zero-padded bytes, text up to the first 0.</summary>
    public readonly string ContainerName => Text(16);
    private fixed byte _names[32];

    private readonly string Text(int at)
    {
        fixed (byte* names = _names)
        {
            var bytes = new ReadOnlySpan<byte>(names + at, 16);
            int end = bytes.IndexOf((byte)0);
            return Encoding.ASCII.GetString(end < 0 ? bytes : bytes[..end]);
        }
    }
    /// <summary>Header word [10].</summary>
    public int PolygonCount;
    /// <summary>Header word [11].</summary>
    public int VertexCount;
    /// <summary>Header word [12].</summary>
    public int MaterialCount;
    /// <summary>Header word [13].</summary>
    public int DamageStageCount;
    /// <summary>Header word [14].</summary>
    public int SortLevel;
    /// <summary>Header word [15].</summary>
    public int PrelitVersion;
    /// <summary>Header word [16].</summary>
    public int FutureCount;
    /// <summary>Header word [17].</summary>
    public uint VertexChannels;
    /// <summary>Header word [18].</summary>
    public uint FaceChannels;
    /// <summary>Header words [0x13..0x15].</summary>
    public Vector3 Min;
    /// <summary>Header words [0x16..0x18].</summary>
    public Vector3 Max;
    /// <summary>Header words [0x19..0x1B].</summary>
    public Vector3 SphereCenter;
    /// <summary>Header word [0x1C].</summary>
    public float SphereRadius;

    /// <summary>+0x78.</summary>
    public int PassCount;
    /// <summary>+0x7C.</summary>
    public int VertexMaterialCount;
    /// <summary>+0x80.</summary>
    public int ShaderCount;
    /// <summary>+0x84.</summary>
    public int TextureCount;
    /// <summary>+0x88: 0xFFFFFFFF after the constructor.</summary>
    public uint PrelitChunkId;
    /// <summary>+0x8C.</summary>
    public int CurrentPass;
    /// <summary>+0x90.</summary>
    public int CurrentStageCount;
    /// <summary>+0xAC: the shader vector (vt 00B11AC8, ctor 00953520, growth 10; a new block's slots are shaders of
    /// 0x8441B).</summary>
    public EnbHeapDynamicVector<uint> Shaders = EnbHeapDynamicVector<uint>.Empty;
    /// <summary>+0xC4: the vertex material vector (vt 00B11A80, data +0xC8, count +0xD4).</summary>
    public EnbHeapPointerVector<EnbVertexMaterialClass> VertexMaterials = EnbHeapPointerVector<EnbVertexMaterialClass>.Empty;
    /// <summary>+0xF4: the texture vector (vt 00B11A68, ctor 009534D0; data +0xF8, count +0x104).</summary>
    public EnbHeapPointerVector<EnbTextureClass> Textures = EnbHeapPointerVector<EnbTextureClass>.Empty;
    /// <summary>+0x10C: the 0xF4-byte material description (009461A0).</summary>
    public EnbMaterialDescription Material;
    /// <summary>+0x200: the UV vector (SimpleVecClass, vt 00B143D4; data +0x204, size +0x208; no count word). Both readers
    /// grow it through vt+8 009B9970, so a smaller set is read into the block a larger one left.</summary>
    public EnbHeapSimpleVec<Vector2> UVBuffer;

    /// <summary>009BD690: header 0 and empty names, the material-info words 0, PrelitChunkId 0xFFFFFFFF, current pass and
    /// stage count 0, the vectors empty, a new material description.</summary>
    public EnbMeshLoadContext()
    {
        PrelitChunkId = 0xFFFFFFFF;
        CurrentPass = 0;
        CurrentStageCount = 0;
        Material = new EnbMaterialDescription();
    }

    /// <summary>+0x94 (vt 00B14438; data +0x98, count +0xA4): pointers to the old-format material entries, which only 009BDB10
    /// makes.</summary>
    public EnbHeapDynamicVector<nint> MaterialRecords = EnbHeapDynamicVector<nint>.Empty;

    /// <summary>The entry at i of +0x94, tested against the count (retail reads on).</summary>
    public readonly ref EnbMeshMaterialRecord MaterialRecord(int i) => ref *(EnbMeshMaterialRecord*)MaterialRecords.Entries[i];

    /// <summary>+0xDC (vt 00B11D54; data +0xE0, count +0xEC): the checksum of each vertex material of +0xC4, in the same
    /// order.</summary>
    public EnbHeapDynamicVector<uint> VertexMaterialChecksums = EnbHeapDynamicVector<uint>.Empty;

    /// <summary>009BDB10: a new entry; the shader's index is its first equal word, else it is appended (009BD9F0); the vertex material's index is
    /// that of its checksum (0092ED00 into +0x68 when Dirty, which it clears), else it is referenced (+4 + 1) and appended with its checksum; the
    /// texture's index is that of the same texture or of one whose name (+0x38) matches case-insensitively, else it is appended with a reference (+4
    /// + 1); no vertex material or texture -> -1; the entry is appended. The index stored for a new one is the vector's count before the append,
    /// whether or not the vector took it. An entry the vector does not take is lost in retail; here it is freed.</summary>
    public void AddMaterialRecord(uint shader, EnbVertexMaterialClass? vmat, object? texture)
    {
        var block = EnbRetailHeap.AllocateMemory<EnbMeshMaterialRecord>();
        ref var entry = ref *block;
        entry.Name = new EnbStringClass();
        entry.VertexMaterial = -1;
        entry.Texture = -1;
        int s = 0;
        while (s < Shaders.Count && Shaders[s] != shader) s++;
        entry.Shader = s == Shaders.Count ? AddShader(shader) : s;
        if (vmat is not null)
        {
            if (vmat.Dirty)
            {
                vmat.Checksum = vmat.ComputeChecksum();
                vmat.Dirty = false;
            }
            int v = 0;
            while (v < VertexMaterialChecksums.Count && VertexMaterialChecksums[v] != vmat.Checksum) v++;
            entry.VertexMaterial = v;
            if (v == VertexMaterials.Count)
            {
                vmat.AddRef();
                VertexMaterials.Add(vmat);
                VertexMaterialChecksums.Add(vmat.Checksum);
            }
        }
        if (texture is EnbTextureClass t)
        {
            int index = 0;
            while (index < Textures.Count && !ReferenceEquals(Textures[index], t)
                && !EnbInfluenceRoom.AsciiEqualsIgnoreCase(t.Name, Textures[index].Name)) index++;
            entry.Texture = index;
            if (index == Textures.Count)
            {
                t.AddRef();
                Textures.Add(t);
            }
        }
        if (!MaterialRecords.Add((nint)block)) FreeRecord(block);
    }

    // In 009BD7C0: the name (009CF4B0), then the entry.
    private static void FreeRecord(EnbMeshMaterialRecord* record)
    {
        record->Name.Free();
        EnbRetailHeap.FreeMemory(record);
    }

    /// <summary>009BD7C0, the context's destructor, in its order: +0x74 freed; each texture of +0xF4 released (no null test), then
    /// each vertex material of +0xC4; the +0x94 entries destroyed and freed; the UV vector (+0x200) freed; the material
    /// description emptied (00946690); the vectors' storage freed.</summary>
    public void Destroy()
    {
        for (int i = 0; i < Textures.Count; i++) Textures[i].ReleaseRef();
        for (int i = 0; i < VertexMaterials.Count; i++) VertexMaterials[i].ReleaseRef();
        for (int i = 0; i < MaterialRecords.Count; i++) FreeRecord((EnbMeshMaterialRecord*)MaterialRecords[i]);
        UVBuffer.Free();
        Material.Destroy();
        Textures.Destruct();
        VertexMaterialChecksums.Destruct();
        VertexMaterials.Destruct();
        Shaders.Destruct();
        MaterialRecords.Destruct();
    }

    /// <summary>Byte +0x20C: set by the first 0x3C (009BC3A0); false from 009BD690.</summary>
    public bool IlluminationSeen;

    /// <summary>009BD9F0: append to the shader vector (+0xAC: data +0xB0, count +0xBC, growth +0xC0); the count before
    /// it, also when the vector cannot grow.</summary>
    public int AddShader(uint word)
    {
        int index = Shaders.Count;
        Shaders.Add(word, &EnbShaderSlot.Construct);
        return index;
    }

    /// <summary>The 0x74 little-endian header bytes the load reads into +0x00..+0x73, decoded into the header fields.</summary>
    public void ReadHeader(ReadOnlySpan<byte> header74)
    {
        // 009BAA00 reads exactly 0x74 bytes into +0x00..+0x73 (a short read returns 2 before this).
        var h = header74[..0x74];
        static uint U(ReadOnlySpan<byte> h, int word) => BinaryPrimitives.ReadUInt32LittleEndian(h.Slice(word * 4, 4));
        static int I(ReadOnlySpan<byte> h, int word) => (int)U(h, word);
        static float F(ReadOnlySpan<byte> h, int word) => BitConverter.Int32BitsToSingle(I(h, word));
        Version = U(h, 0);
        Attributes = U(h, 1);
        fixed (byte* names = _names) h.Slice(8, 32).CopyTo(new Span<byte>(names, 32));
        PolygonCount = I(h, 10);
        VertexCount = I(h, 11);
        MaterialCount = I(h, 12);
        DamageStageCount = I(h, 13);
        SortLevel = I(h, 14);
        PrelitVersion = I(h, 15);
        FutureCount = I(h, 16);
        VertexChannels = U(h, 17);
        FaceChannels = U(h, 18);
        Min = new Vector3(F(h, 0x13), F(h, 0x14), F(h, 0x15));
        Max = new Vector3(F(h, 0x16), F(h, 0x17), F(h, 0x18));
        SphereCenter = new Vector3(F(h, 0x19), F(h, 0x1A), F(h, 0x1B));
        SphereRadius = F(h, 0x1C);
    }
}
