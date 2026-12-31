using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using EnbNext.RetailMath;

namespace EnbNext.RetailRender;

/// <summary>The material description (0xF4) of a mesh model and of a 2D core, on the retail heap: passes (p = 0..3), texture
/// stages (s = 0..1), UV arrays, the whole-pass texture, vertex material and shader and their per-polygon arrays. Every
/// texture, vertex material and buffer it stores holds a reference (+4 + 1 as it is stored, released with vt+0 at 0 as it is
/// replaced or reset), as retail counts them. The copy constructor is 00946230 over the assignment 009462D0 (<see
/// cref="CopyFrom"/>). This is the pointer to one: an assignment copies the pointer, <c>default</c> is null. It has no count of
/// its own; its one owner ends it with <see cref="Destroy"/>.</summary>
public readonly unsafe struct EnbMaterialDescription : IEquatable<EnbMaterialDescription>
{
    [InlineArray(8)]
    private struct UVBuffers { private EnbShareBuffer<Vector2> _first; }

    [InlineArray(8)]
    private struct TextureRefs { private EnbManagedRef _first; }

    [InlineArray(4)]
    private struct VertexMaterialRefs { private EnbManagedRef _first; }

    [InlineArray(8)]
    private struct TextureArrays { private EnbRefPointerArray<EnbTextureClass> _first; }

    [InlineArray(4)]
    private struct VertexMaterialArrays { private EnbRefPointerArray<EnbVertexMaterialClass> _first; }

    [InlineArray(4)]
    private struct ShaderArrays { private EnbShareBuffer<uint> _first; }

    private struct Block
    {
        public int PassCount;                               // +0x00
        public int VertexCount;                             // +0x04
        public int PolygonCount;                            // +0x08
        public UVBuffers UVArrays;                          // +0x0C
        public fixed int UVSetIndex[8];                     // +0x2C
        public EnbShareBuffer<uint> DiffuseColors;          // +0x4C
        public EnbShareBuffer<uint> SpecularColors;         // +0x50
        public fixed int DiffuseColorSource[4];             // +0x54
        public fixed int IlluminationColorSource[4];        // +0x64
        public TextureRefs Textures;                        // +0x74
        public fixed uint Shaders[4];                       // +0x94
        public VertexMaterialRefs VertexMaterials;          // +0xA4
        public TextureArrays PolygonTextures;               // +0xB4
        public VertexMaterialArrays PolygonVertexMaterials; // +0xD4
        public ShaderArrays PolygonShaders;                 // +0xE4
    }

    private readonly Block* _block;

    /// <summary>Whether the pointer is null.</summary>
    public bool IsNull => _block == null;

    /// <summary>+0x00.</summary>
    public ref int PassCount => ref _block->PassCount;
    /// <summary>+0x04.</summary>
    public ref int VertexCount => ref _block->VertexCount;
    /// <summary>+0x08: the polygon count (set by 009466C0).</summary>
    public ref int PolygonCount => ref _block->PolygonCount;
    /// <summary>+0x0C..+0x28: one UV array per stage set (0x14 bytes, vt 00AED570, +0x10 the CRC of its data), two floats a
    /// vertex (as 00978B70 copies them).</summary>
    public Span<EnbShareBuffer<Vector2>> UVArrays => _block->UVArrays;
    /// <summary>+0x2C..+0x48: the UV set of pass p, stage s at p*2+s (-1: none).</summary>
    public Span<int> UVSetIndex => new(_block->UVSetIndex, 8);
    /// <summary>+0x4C: the DCG colour array: one ARGB word a vertex (a &lt;&lt; 24 | r &lt;&lt; 16 | g &lt;&lt; 8 | b).</summary>
    public ref EnbShareBuffer<uint> DiffuseColors => ref _block->DiffuseColors;
    /// <summary>+0x50: the DIG colour array: one ARGB word a vertex.</summary>
    public ref EnbShareBuffer<uint> SpecularColors => ref _block->SpecularColors;
    /// <summary>+0x54 + p*4: the DCG colour source of pass p (the 0x0D handler writes 1; 009475E0 passes it to
    /// SetDiffuseSource).</summary>
    public Span<int> DiffuseColorSource => new(_block->DiffuseColorSource, 4);
    /// <summary>+0x64 + p*4: the DIG colour source of pass p (009475E0 passes it to SetAmbientSource, then clears it).</summary>
    public Span<int> IlluminationColorSource => new(_block->IlluminationColorSource, 4);
    /// <summary>+0x74 + (p*2+s)*4: the whole-pass texture of each stage (referenced).</summary>
    public EnbCountedSlots<EnbTextureClass> Textures => new((EnbManagedRef*)&_block->Textures, 8);
    /// <summary>+0x94 + p*4: the whole-pass shader.</summary>
    public Span<uint> Shaders => new(_block->Shaders, 4);
    /// <summary>+0xA4 + p*4: the whole-pass vertex material (referenced).</summary>
    public EnbCountedSlots<EnbVertexMaterialClass> VertexMaterials => new((EnbManagedRef*)&_block->VertexMaterials, 4);
    /// <summary>+0xB4 + (p*2+s)*4: per-polygon textures (vt 00B119B0, referenced; null: the whole-pass texture).</summary>
    public Span<EnbRefPointerArray<EnbTextureClass>> PolygonTextures => _block->PolygonTextures;
    /// <summary>+0xD4 + p*4: the per-vertex vertex materials of pass p (null: the whole-pass material); retail indexes
    /// this array by vertex (009475E0 walks it over the vertex count). Vt 00B119A0, referenced.</summary>
    public Span<EnbRefPointerArray<EnbVertexMaterialClass>> PolygonVertexMaterials => _block->PolygonVertexMaterials;
    /// <summary>+0xE4 + p*4: per-polygon shaders (vt 00B119C0; null: the whole-pass shader).</summary>
    public Span<EnbShareBuffer<uint>> PolygonShaders => _block->PolygonShaders;

    /// <summary>00948620 (fastcall, this = the description), the mappers' normal decision of 00959940: the device up
    /// (DAT_00C0063C), the caps byte +0xDF set and DAT_00BB965C above 1 (CMP / JBE: unsigned) -&gt; true. Else per pass p
    /// below PassCount (+0): with the whole-pass material (+0xA4 + 4p) its 8 mappers (+0x20..+0x3C), each non-null one's
    /// vt+0x1C (NeedsNormals), true on the first true; without it, per vertex v below VertexCount (+4) the per-vertex
    /// material (+0xD4 + 4p's +8 [v]; no array: none) when it is not the one checked last in this pass and not null, its
    /// 8 mappers as above. None: false.</summary>
    public bool MappersNeedNormals(bool deviceCreated, bool capsNPatches, uint dat00BB965C)
    {
        if (deviceCreated && capsNPatches && dat00BB965C > 1) return true;
        for (int p = 0; p < PassCount; p++)
        {
            var whole = VertexMaterials[p];
            if (whole is not null)
            {
                if (AnyMapperNeedsNormals(whole)) return true;
                continue;
            }
            var perVertex = PolygonVertexMaterials[p];
            EnbVertexMaterialClass? last = null;
            for (int v = 0; v < VertexCount; v++)
            {
                var material = perVertex.IsNull ? whole : perVertex[v];
                if (material == last || material is null) continue;
                if (AnyMapperNeedsNormals(material)) return true;
                last = material;
            }
        }
        return false;
    }

    // 00948620's inner walk: the 8 stage mappers +0x20..+0x3C, vt+0x1C of each non-null one.
    private static bool AnyMapperNeedsNormals(EnbVertexMaterialClass material)
    {
        for (int stage = 0; stage < 8; stage++)
            if (material.Mappers[stage] is { } mapper && mapper.NeedsNormals()) return true;
        return false;
    }

    /// <summary>AllocateMemory(0xF4) and 009461A0: one pass, no vertices, no polygons, no arrays, every UV set index -1, every
    /// shader 0 (the constructor stores 0x8441B and its loop then clears it).</summary>
    public EnbMaterialDescription()
    {
        _block = EnbRetailHeap.AllocateMemory<Block>();
        new Span<byte>(_block, sizeof(Block)).Clear();
        _block->PassCount = 1;
        UVSetIndex.Fill(-1);
        EnbMaterialBlocks.Made();
    }

    /// <summary>009466C0: +0x08 = polygonCount, +0x04 = vertexCount, +0x00 = passCount; the diffuse and specular arrays
    /// (+0x4C/+0x50) and the 8 UV arrays (+0x0C..) released and cleared; per pass p &lt; 4, per stage: the UV set index
    /// -1, the whole-pass texture (+0x74) released and cleared, the per-polygon textures (+0xB4) released and cleared;
    /// then the colour sources +0x54 / +0x64 and the shader +0x94 0, the per-polygon shaders (+0xE4), the vertex material
    /// (+0xA4) and the per-vertex vertex materials (+0xD4) released and cleared, in that order.</summary>
    public void Reset(int polygonCount, int vertexCount, int passCount)
    {
        PolygonCount = polygonCount;
        VertexCount = vertexCount;
        PassCount = passCount;
        Release(ref DiffuseColors);
        Release(ref SpecularColors);
        foreach (ref var uv in UVArrays) Release(ref uv);
        for (int p = 0; p < 4; p++)
        {
            for (int s = 0; s < 2; s++)
            {
                int idx = p * 2 + s;
                UVSetIndex[idx] = -1;
                Textures.Release(idx);
                PolygonTextures[idx].ReleaseRef();
                PolygonTextures[idx] = default;
            }
            DiffuseColorSource[p] = 0;
            IlluminationColorSource[p] = 0;
            Shaders[p] = 0;
            Release(ref PolygonShaders[p]);
            VertexMaterials.Release(p);
            PolygonVertexMaterials[p].ReleaseRef();
            PolygonVertexMaterials[p] = default;
        }
    }

    // A buffer slot released when it is set, then 0.
    private static void Release<T>(ref EnbShareBuffer<T> slot) where T : unmanaged
    {
        slot.ReleaseRef();
        slot = default;
    }

    // A buffer slot that takes a share of another one: the new one counted, the old one released, then written.
    private static void Share<T>(ref EnbShareBuffer<T> slot, EnbShareBuffer<T> value) where T : unmanaged
    {
        value.AddRef();
        slot.ReleaseRef();
        slot = value;
    }

    /// <summary>00947490: the CRC 009E5320 (seed 0) of the count*8 bytes of uv; among the leading non-null UV arrays the
    /// first with that hash becomes the stage's set (identical UV sets are shared); else the first free slot (none of
    /// the 8 free: nothing set) gets a copy of the first count entries and its hash, and becomes the stage's set.</summary>
    public void InstallUVArray(int pass, int stage, ReadOnlySpan<Vector2> uv, int count)
    {
        uv = uv[..count];
        uint hash = EnbCRC.Memory(MemoryMarshal.AsBytes(uv), 0);
        int used = 0;
        while (used < 8 && !UVArrays[used].IsNull) used++;
        for (int i = 0; i < used; i++)
        {
            if (UVArrays[i].Hash != hash) continue;
            UVSetIndex[pass * 2 + stage] = i;
            return;
        }
        if (used == 8) return;
        var copy = EnbShareBuffer.CreateHashed(uv);
        UVArrays[used] = copy;
        copy.Hash = EnbCRC.Memory(MemoryMarshal.AsBytes(copy.Span), 0);
        UVSetIndex[pass * 2 + stage] = used;
    }

    /// <summary>00946C00: false as soon as any of these is set, in its order: the colour arrays +0x4C / +0x50; the UV
    /// arrays +0x0C..+0x28; per pass p &lt; 4 the stage-0 texture and per-polygon textures, the stage-1 texture and
    /// per-polygon textures (+0x74 / +0xB4), the vertex material and the per-vertex vertex materials (+0xA4 / +0xD4).
    /// Shaders, per-polygon shaders, colour sources and UV set indices are not looked at.</summary>
    public bool IsEmpty()
    {
        if (!DiffuseColors.IsNull || !SpecularColors.IsNull) return false;
        foreach (var uv in UVArrays) if (!uv.IsNull) return false;
        for (int p = 0; p < 4; p++)
        {
            for (int s = 0; s < 2; s++)
                if (Textures[p * 2 + s] is not null || !PolygonTextures[p * 2 + s].IsNull) return false;
            if (VertexMaterials[p] is not null || !PolygonVertexMaterials[p].IsNull) return false;
        }
        return true;
    }

    /// <summary>009467E0 on a new description (the alternate +0x78): counts from baseMaterial (the model's +0x74);
    /// the colour arrays from overrides (the load context's +0x10C) when set, else shared from baseMaterial; the
    /// overrides' leading UV arrays with their hashes; per pass p &lt; 4 and stage: the UV index (a base set used where
    /// the overrides have -1 is found by hash or put in the next free slot), the textures as a pair from the side that
    /// has either; then the DCG source (overrides' when non-zero), the shaders from baseMaterial, and the vertex
    /// material (the overrides' pair, else a deep copy 0092E9B0 of the base one, or none). The DIG
    /// source +0x64 is not copied. Every texture, vertex material and per-polygon / per-vertex buffer taken from either
    /// side is referenced (+4 + 1) and the one it replaces released, in the order stored (whole-pass texture, then its
    /// per-polygon buffer; vertex material, then the per-vertex buffer); the deep copy is stored with its own count of 1.</summary>
    public void InitAlternate(EnbMaterialDescription baseMaterial, EnbMaterialDescription overrides)
    {
        PassCount = baseMaterial.PassCount;
        VertexCount = baseMaterial.VertexCount;
        PolygonCount = baseMaterial.PolygonCount;
        Share(ref DiffuseColors, overrides.DiffuseColors.IsNull ? baseMaterial.DiffuseColors : overrides.DiffuseColors);
        Share(ref SpecularColors, overrides.SpecularColors.IsNull ? baseMaterial.SpecularColors : overrides.SpecularColors);
        for (int i = 0; i < 8 && !overrides.UVArrays[i].IsNull; i++) Share(ref UVArrays[i], overrides.UVArrays[i]);
        for (int p = 0; p < 4; p++)
        {
            for (int s = 0; s < 2; s++)
            {
                int idx = p * 2 + s;
                int b = baseMaterial.UVSetIndex[idx];
                if (overrides.UVSetIndex[idx] == -1)
                {
                    if (b != -1)
                    {
                        uint h = baseMaterial.UVArrays[b].Hash;
                        int n = 0;
                        while (n < 8 && !UVArrays[n].IsNull) n++;
                        int j = 0;
                        while (j < n && UVArrays[j].Hash != h) j++;
                        if (j == n)
                        {
                            // j == 8 (all eight sets in use): retail writes a 9th UV slot past the array into its own following
                            // fields; the port's index faults here instead (only malformed data reaches it).
                            Share(ref UVArrays[j], baseMaterial.UVArrays[b]);
                        }
                        UVSetIndex[idx] = j;
                    }
                }
                else
                {
                    UVSetIndex[idx] = overrides.UVSetIndex[idx];
                }
                var from = overrides.Textures[idx] is null && overrides.PolygonTextures[idx].IsNull ? baseMaterial : overrides;
                Textures.Set(idx, from.Textures[idx]);
                var perPolygon = from.PolygonTextures[idx];
                perPolygon.AddRef();
                PolygonTextures[idx].ReleaseRef();
                PolygonTextures[idx] = perPolygon;
            }
            DiffuseColorSource[p] = overrides.DiffuseColorSource[p] != 0 ? overrides.DiffuseColorSource[p] : baseMaterial.DiffuseColorSource[p];
            Shaders[p] = baseMaterial.Shaders[p];
            Share(ref PolygonShaders[p], baseMaterial.PolygonShaders[p]);
            if (overrides.VertexMaterials[p] is null && overrides.PolygonVertexMaterials[p].IsNull)
            {
                VertexMaterials.Store(p, baseMaterial.VertexMaterials[p] is { } baseVertexMaterial
                    ? EnbVertexMaterialClass.CopyFrom(baseVertexMaterial) : null);
            }
            else
            {
                VertexMaterials.Set(p, overrides.VertexMaterials[p]);
                var perVertex = overrides.PolygonVertexMaterials[p];
                perVertex.AddRef();
                PolygonVertexMaterials[p].ReleaseRef();
                PolygonVertexMaterials[p] = perVertex;
            }
        }
    }

    /// <summary>00946C80: the new vertex material referenced (+4 + 1), the pass's old one (+0xA4 + pass*4) released (vt+0
    /// at 0), the new one stored.</summary>
    public void SetVertexMaterial(EnbVertexMaterialClass? vmat, int pass)
        => VertexMaterials.Set(pass, vmat);

    /// <summary>00946D20: the per-vertex vertex material array of the pass (+0xD4 + pass*4, vt 00B119A0) is made with
    /// VertexCount (+0x04) null entries when missing (count 1), then the vertex's entry is set: the new material
    /// referenced, the old one released, the new one stored (on the retail block: <see
    /// cref="EnbRefPointerArray{T}.StoreInBlock"/>).</summary>
    public void SetVertexVertexMaterial(int vertex, EnbVertexMaterialClass? vmat, int pass)
    {
        ref var perVertex = ref PolygonVertexMaterials[pass];
        if (perVertex.IsNull) perVertex = new EnbRefPointerArray<EnbVertexMaterialClass>(VertexCount);
        perVertex.StoreInBlock(vertex, vmat);
    }

    /// <summary>00946D00: the whole-pass shader (+0x94 + pass*4).</summary>
    public void SetShader(uint shader, int pass) => Shaders[pass] = shader;

    /// <summary>00946DF0: the per-polygon shader array of the pass (+0xE4 + pass*4, vt 00B119C0) is made with PolygonCount
    /// (+0x08) entries when missing (filled with 0x8441B, then zeroed: all 0), then the polygon's entry is set.</summary>
    public void SetPolygonShader(int polygon, uint shader, int pass)
    {
        ref var perPolygon = ref PolygonShaders[pass];
        if (perPolygon.IsNull) perPolygon = EnbShareBuffer<uint>.MakeZeroed(PolygonCount);
        perPolygon[polygon] = shader;
    }

    /// <summary>00946CC0: the new texture referenced (+4 + 1), the stage's old one (+0x74 + (pass*2+stage)*4) released
    /// (vt+0 at 0), the new one stored.</summary>
    public void SetTexture(EnbTextureClass? texture, int pass, int stage)
        => Textures.Set(pass * 2 + stage, texture);

    /// <summary>00946EB0: the per-polygon texture array of the stage (+0xB4 + (pass*2+stage)*4, vt 00B119B0) is made with
    /// PolygonCount null entries when missing (count 1), then the polygon's entry is set through 00946010: the new texture
    /// referenced, the old one released, the new one stored (inline, as 00946010; on the retail block: <see
    /// cref="EnbRefPointerArray{T}.StoreInBlock"/>).</summary>
    public void SetPolygonTexture(int polygon, EnbTextureClass? texture, int pass, int stage)
    {
        ref var perPolygon = ref PolygonTextures[pass * 2 + stage];
        if (perPolygon.IsNull) perPolygon = new EnbRefPointerArray<EnbTextureClass>(PolygonCount);
        perPolygon.StoreInBlock(polygon, texture);
    }

    /// <summary>009475E0 (MaterialInfo post-load, called by 009BD480): per pass, the vertex material setup (a new one
    /// when the pass has none; sources from +0x54 / +0x64, lighting, UV sources from +0x2C); then, with a DCG or DIG
    /// array, the DCG x DIG bake (+0x64 cleared after) and the DCG x material bake by which of diffuse / ambient /
    /// emissive the pass's materials have; after all passes, only when no pass cleared the single-pass flag, an
    /// emissive-only material under a DCG source loses lighting. Every float-to-int conversion chops (FPU blocks
    /// 00947B20, 00947D39, 00947EDB, 00948145, 009482CC).</summary>
    public void PostLoadProcess(bool lighting)
    {
        const float k = 0.003921569f; // DAT_00AE8BB4
        bool singlePass = true;
        for (int p = 0; p < PassCount; p++)
        {
            if (VertexMaterials[p] is null && PolygonVertexMaterials[p].IsNull)
                VertexMaterials.Store(p, new EnbVertexMaterialClass());
            if (VertexMaterials[p] is { } whole)
            {
                SetUp(whole, p, lighting);
            }
            else
            {
                EnbVertexMaterialClass? prev = null;
                var polygons = PolygonVertexMaterials[p];
                for (int i = 0; i < polygons.Count; i++)
                {
                    var entry = polygons[i];
                    if (entry is null || ReferenceEquals(entry, prev)) continue;
                    SetUp(entry, p, lighting);
                    prev = entry;
                }
            }

            if (DiffuseColors.IsNull && SpecularColors.IsNull) continue;

            var (hasDiffuse, hasAmbient, hasEmissive, ambient, emissive) = ScanFlags(p, true);

            if (DiffuseColorSource[p] != 0 && !DiffuseColors.IsNull && IlluminationColorSource[p] != 0 && !SpecularColors.IsNull)
            {
                Span<uint> dcg = DiffuseColors, dig = SpecularColors;
                for (int i = 0; i < VertexCount; i++)
                {
                    uint c = dcg[i], d = dig[i];
                    float a = (c >> 24) * k;
                    float r = Channel(c, 16, k) * Channel(d, 16, k);
                    float g = Channel(c, 8, k) * Channel(d, 8, k);
                    float b = Channel(c, 0, k) * Channel(d, 0, k);
                    dcg[i] = Pack(a, r, g, b);
                }
            }
            IlluminationColorSource[p] = 0;

            if (DiffuseColorSource[p] != 0 && !DiffuseColors.IsNull)
            {
                Span<uint> colours = DiffuseColors;
                EnbVertexMaterialClass? lastM = null;
                Vector3 dm = default;
                float o = 1f;
                for (int i = 0; i < VertexCount; i++)
                {
                    var m = MaterialOfVertex(p, i);
                    if (!ReferenceEquals(m, lastM))
                    {
                        lastM = m;
                        dm = m.GetDiffuse();
                        o = m.GetOpacity();
                    }
                    uint c = colours[i];
                    float a = (c >> 24) * k;
                    a *= o;
                    float xr = Channel(c, 16, k), xg = Channel(c, 8, k), xb = Channel(c, 0, k);
                    switch ((hasDiffuse, hasAmbient, hasEmissive))
                    {
                        case (false, true, false):
                            colours[i] = Pack(a, xr * ambient.X, xg * ambient.Y, xb * ambient.Z);
                            m.SetEmissiveSource(1); m.SetDiffuseSource(0); m.SetAmbientSource(0);
                            break;
                        case (false, false, true):
                            colours[i] = Pack(a, xr * emissive.X, xg * emissive.Y, xb * emissive.Z);
                            m.SetEmissiveSource(0); m.SetDiffuseSource(1); m.SetAmbientSource(0);
                            break;
                        case (true, false, false):
                            colours[i] = Pack(a, xr * dm.X, xg * dm.Y, xb * dm.Z);
                            m.SetEmissiveSource(0); m.SetDiffuseSource(1); m.SetAmbientSource(0);
                            break;
                        case (true, true, false):
                            colours[i] = Pack(a, xr * dm.X, xg * dm.Y, xb * dm.Z);
                            m.SetEmissiveSource(1); m.SetDiffuseSource(1); m.SetAmbientSource(0);
                            break;
                    }
                    // LAB_00947F8D: every combination but (0, 0, 1) passes the single-pass test.
                    if (!(!hasDiffuse && !hasAmbient && hasEmissive) && PassCount != 1) singlePass = false;
                }
            }
        }

        if (!singlePass) return;
        for (int p = 0; p < PassCount; p++)
        {
            var (hasDiffuse, hasAmbient, hasEmissive, _, _) = ScanFlags(p, false);
            if (DiffuseColorSource[p] == 0 || DiffuseColors.IsNull) continue;
            EnbVertexMaterialClass? previous = null;
            for (int i = 0; i < VertexCount; i++)
            {
                var m = MaterialOfVertex(p, i);
                if (ReferenceEquals(m, previous)) continue;
                previous = m;
                if (!hasDiffuse && !hasAmbient && hasEmissive)
                {
                    m.Dirty = true;
                    m.Lighting = false;
                }
            }
        }
    }

    // 009475E0 step 1 on one vertex material.
    private void SetUp(EnbVertexMaterialClass material, int pass, bool lighting)
    {
        material.SetDiffuseSource(DiffuseColorSource[pass]);
        material.SetAmbientSource(IlluminationColorSource[pass]);
        material.Dirty = true;
        material.Lighting = lighting;
        for (int s = 0; s < 2; s++)
        {
            int set = UVSetIndex[pass * 2 + s];
            material.SetUVSource(s, set == -1 ? 0 : set);
        }
    }

    // The material of vertex i as 009475E0's scans take it: the per-vertex array first, then the whole-pass one.
    private EnbVertexMaterialClass MaterialOfVertex(int pass, int vertex)
    {
        var perVertex = PolygonVertexMaterials[pass];
        return (perVertex.IsNull ? VertexMaterials[pass] : perVertex[vertex])!;
    }

    // 009475E0 step 2a: which of diffuse / ambient / emissive is non-zero on the pass's materials; ambient and emissive
    // of the last material fetched.
    private (bool Diffuse, bool Ambient, bool Emissive, Vector3 A, Vector3 E) ScanFlags(int pass, bool getOpacity)
    {
        bool hasDiffuse = false, hasAmbient = false, hasEmissive = false;
        var f = MaterialOfVertex(pass, 0);
        var d = f.GetDiffuse();
        if (getOpacity) f.GetOpacity();
        var a = f.GetAmbient();
        var e = f.GetEmissive();
        hasDiffuse |= NonZero(d); hasAmbient |= NonZero(a); hasEmissive |= NonZero(e);
        EnbVertexMaterialClass? last = null;
        for (int i = 0; i < VertexCount; i++)
        {
            var m = MaterialOfVertex(pass, i);
            if (!ReferenceEquals(m, last))
            {
                last = m;
                d = m.GetDiffuse();
                if (getOpacity) m.GetOpacity();
                a = m.GetAmbient();
                e = m.GetEmissive();
            }
            hasDiffuse |= NonZero(d); hasAmbient |= NonZero(a); hasEmissive |= NonZero(e);
        }
        return (hasDiffuse, hasAmbient, hasEmissive, a, e);
    }

    private static bool NonZero(Vector3 v) => v.X != 0f || v.Y != 0f || v.Z != 0f;

    // A colour byte of an ARGB word times 1/255, stored as a float.
    private static float Channel(uint argb, int shift, float k) => ((argb >> shift) & 0xFF) * k;

    // trunc(x * 255f) with the FPU set to chop, shifted into place without masking.
    private static uint Pack(float a, float r, float g, float b)
        => (uint)Chop(a * 255f) << 24 | (uint)Chop(r * 255f) << 16 | (uint)Chop(g * 255f) << 8 | (uint)Chop(b * 255f);

    private static int Chop(float x) => (int)x;

    /// <summary>The copy constructor 00946230: the 009461A0 state (one pass, no arrays, every UV set index -1, the shaders
    /// 0x8441B then cleared), then the assignment 009462D0 from the source.</summary>
    public static EnbMaterialDescription CopyFrom(EnbMaterialDescription source)
    {
        var copy = new EnbMaterialDescription();
        copy.Assign(source);
        return copy;
    }

    /// <summary>009462D0 (the assignment), in its order: the same object -> nothing; the pass, vertex and polygon counts
    /// (+0x00 / +0x04 / +0x08); the two colour arrays (+0x4C / +0x50) and then the eight UV arrays (+0x0C..+0x28)
    /// shared (the source's referenced, the old released); then per pass p: per stage s the UV set index (+0x2C), the
    /// texture (+0x74; referenced, old released, stored) and the per-polygon texture buffer (+0xB4: the old released and
    /// cleared, a set source buffer copied into a new one (vt 00B119B0) whose entries are each referenced); then the DCG
    /// source (+0x54), the DIG source (+0x64), the shader (+0x94), the vertex material (+0xA4; referenced, old released,
    /// stored), the per-vertex vertex materials (+0xD4: old released, a set source buffer copied into a new one, vt
    /// 00B119A0, each entry referenced) and the per-polygon shaders (+0xE4: old released, a set source buffer copied into a
    /// new one, vt 00B119C0).</summary>
    public void Assign(EnbMaterialDescription source)
    {
        if (this == source) return;
        PassCount = source.PassCount;
        VertexCount = source.VertexCount;
        PolygonCount = source.PolygonCount;
        Share(ref DiffuseColors, source.DiffuseColors);
        Share(ref SpecularColors, source.SpecularColors);
        for (int i = 0; i < 8; i++) Share(ref UVArrays[i], source.UVArrays[i]);
        for (int p = 0; p < 4; p++)
        {
            for (int s = 0; s < 2; s++)
            {
                int slot = p * 2 + s;
                UVSetIndex[slot] = source.UVSetIndex[slot];
                Textures.Set(slot, source.Textures[slot]);
                PolygonTextures[slot].ReleaseRef();
                PolygonTextures[slot] = default;
                if (!source.PolygonTextures[slot].IsNull) PolygonTextures[slot] = source.PolygonTextures[slot].Copy();
            }
            DiffuseColorSource[p] = source.DiffuseColorSource[p];
            IlluminationColorSource[p] = source.IlluminationColorSource[p];
            Shaders[p] = source.Shaders[p];
            VertexMaterials.Set(p, source.VertexMaterials[p]);
            PolygonVertexMaterials[p].ReleaseRef();
            PolygonVertexMaterials[p] = default;
            if (!source.PolygonVertexMaterials[p].IsNull) PolygonVertexMaterials[p] = source.PolygonVertexMaterials[p].Copy();
            Release(ref PolygonShaders[p]);
            if (!source.PolygonShaders[p].IsNull) PolygonShaders[p] = source.PolygonShaders[p].Copy();
        }
    }

    /// <summary>00946690: Reset(0, 0, 0).</summary>
    public void Free() => Reset(0, 0, 0);

    /// <summary>What every owner does at its end (00975140, 009585D0 with an old alternate, the mesh model's destructor): 00946690, then
    /// the block freed. (The load context has its one inside itself: 009BD7C0 only empties it.)</summary>
    public void Destroy()
    {
        Free();
        EnbRetailHeap.FreeMemory(_block);
        EnbMaterialBlocks.Freed();
    }

    /// <summary>009473F0(index) (reached through the model's 00959890 on +0x7C): colour array 0 (+0x4C, diffuse) or 1 (+0x50,
    /// specular), when present and shared (its count +4 above 1), replaced by a new 0x10 array (vtable 00AEA668) with a copy of
    /// its words, the old one released. The callers pass 0 and 1; an index 2..9 reads the pass colour-source words (+0x54
    /// DiffuseColorSource, +0x64 IlluminationColorSource) as the array: 0 does nothing, any other value is read as an address in
    /// the null page, which faults.</summary>
    public void MakeColourArrayUnique(int index)
    {
        if (index is 0 or 1)
        {
            ref var array = ref index == 0 ? ref DiffuseColors : ref SpecularColors;
            if (array.IsNull || array.RefCount <= 1) return;
            var copy = array.Copy();
            array.ReleaseRef();
            array = copy;
        }
        else
        {
            int word = index < 6 ? DiffuseColorSource[index - 2] : IlluminationColorSource[index - 6];
            if (word != 0)
            {
                uint[]? nullPage = null;
                _ = nullPage![1];
            }
        }
    }

    /// <summary>0048FE60(n, create): the dword colour array +0x4C + n*4 (0 the DCG, 1 the DIG); with create and none, a new one
    /// of VertexCount (+0x04) words (count 1, vtable 00AEA668; the words stay as the allocation holds them); its words, or null
    /// without one. The UI element passes 0 and 1.</summary>
    public EnbShareBuffer<uint> GetColourArray(int n, bool create)
    {
        ref var array = ref n == 0 ? ref DiffuseColors : ref SpecularColors;
        if (create && array.IsNull) array = EnbShareBuffer<uint>.Make(VertexCount);
        return array;
    }

    /// <summary>00947190(pass, create): the per-vertex vertex material array of the pass (+0xD4 + pass*4); with create and
    /// none, a new one of VertexCount null entries (count 1, vtable 00B119A0).</summary>
    public EnbRefPointerArray<EnbVertexMaterialClass> GetVertexMaterialArray(int pass, bool create)
    {
        ref var array = ref PolygonVertexMaterials[pass];
        if (create && array.IsNull) array = new EnbRefPointerArray<EnbVertexMaterialClass>(VertexCount);
        return array;
    }

    /// <summary>009470C0(pass, stage, create): the per-polygon texture array of the stage (+0xB4 + (pass*2 + stage)*4); with
    /// create and none, a new one of PolygonCount (+0x08) null entries (count 1, vtable 00B119B0).</summary>
    public EnbRefPointerArray<EnbTextureClass> GetPolygonTextureArray(int pass, int stage, bool create)
    {
        ref var array = ref PolygonTextures[stage + pass * 2];
        if (create && array.IsNull) array = new EnbRefPointerArray<EnbTextureClass>(PolygonCount);
        return array;
    }

    /// <summary>00947090: the polygon's texture when the stage has a per-polygon array, else the whole-pass texture.</summary>
    public EnbTextureClass? GetTexture(int polygon, int pass, int stage)
    {
        int slot = pass * 2 + stage;
        return PolygonTextures[slot].IsNull ? Textures[slot] : PolygonTextures[slot].PeekInBlock(polygon);
    }

    /// <summary>00947060: the vertex material at that index when the pass has a per-vertex array, else the whole-pass one.</summary>
    public EnbVertexMaterialClass? GetVertexMaterial(int polygon, int pass)
        => PolygonVertexMaterials[pass].IsNull ? VertexMaterials[pass] : PolygonVertexMaterials[pass].PeekInBlock(polygon);

    /// <summary>00946FD0 / 009794A0: the polygon's shader when the pass has a per-polygon array, else the whole-pass one.</summary>
    public uint GetShader(int polygon, int pass)
        => PolygonShaders[pass].IsNull ? Shaders[pass] : PolygonShaders[pass][polygon];

    /// <summary>The same object (the pointers).</summary>
    public bool Equals(EnbMaterialDescription other) => _block == other._block;
    public override bool Equals(object? obj) => obj is EnbMaterialDescription other && Equals(other);
    public override int GetHashCode() => ((nint)_block).GetHashCode();
    public static bool operator ==(EnbMaterialDescription a, EnbMaterialDescription b) => a.Equals(b);
    public static bool operator !=(EnbMaterialDescription a, EnbMaterialDescription b) => !a.Equals(b);
}
