using EnbNext.RetailMath;
using System.Buffers.Binary;
using System.Numerics;

namespace EnbNext.RetailRender;

/// <summary>MeshModelClass (0xA4; vtables 00B11D88 / 00B11D84), built on the mesh geometry base 0092A0A0 (vtables
/// 00B10D08 / 00B10D04). Shared between meshes by .NET reference; retail's reference count is not ported. Only the
/// traced fields are declared: the other geometry arrays (+0x14, +0x38..+0x44, +0x70), the fields +0x48..+0x6C, the 0x38
/// object (+0x80) and the seam storage (+0x9C) come with their traces. The geometry
/// and materials are written by the model's Load_W3D (waiting).</summary>
public sealed unsafe class EnbMeshModelClass : EnbMeshGeometryClass, IEnbMultiListObject
{
    /// <summary>The MultiListObjectClass part at +8, its +4: the head of this model's multi-list node chain.</summary>
    public EnbMultiListNode? MultiListHead { get; set; }

    /// <summary>+0x74: the default material description.</summary>
    public EnbMaterialDescription DefaultMaterial;
    /// <summary>+0x78: the alternate material description.</summary>
    public EnbMaterialDescription AlternateMaterial;
    /// <summary>+0x7C: the material description in use.</summary>
    public EnbMaterialDescription CurrentMaterial;
    /// <summary>+0x80: the 0x38-byte material info object (00951A90; reset with 00951E20).</summary>
    public EnbMaterialInfoClass MaterialInfo;
    /// <summary>+0x84 (vtable 00B11DA0): the model's range records, in 009D1160's order (Add_Tail).
    /// In retail it lies in the model; here the model is managed and the list a block of the retail heap, there as long as the model is
    /// registered (most copies of a model are levels nobody sees); null: not registered.</summary>
    public EnbHeapMultiList* RangeRecords { get; private set; }

    /// <summary>For the first record.</summary>
    internal EnbHeapMultiList* OpenRangeRecords()
    {
        if (RangeRecords != null) return RangeRecords;
        var list = (EnbHeapMultiList*)EnbRetailHeap.AllocateMemory((uint)sizeof(EnbHeapMultiList));
        EnbHeapMultiList.Construct(list);
        return RangeRecords = list;
    }

    /// <summary>The first one, or null.</summary>
    public EnbRangeRecord* FirstRange => HasRangeRecords ? EnbRangeRecord.Of(RangeRecords->Sentinel.Next) : null;

    /// <summary>While the +0x84 list pops an entry (009D1430), that entry gets deleted (vt+0(1) = 009C4880). Then nothing is registered.</summary>
    internal void DeleteRangeRecords(EnbMeshRenderer renderer)
    {
        if (RangeRecords == null) return;
        EnbHeapMultiListObject* record;
        while ((record = EnbHeapMultiList.PopFirst(RangeRecords)) != null) EnbRangeRecord.Delete((EnbRangeRecord*)record, renderer);
        EnbRetailHeap.FreeMemory(RangeRecords);
        RangeRecords = null;
    }

    /// <summary>Whether the list +0x84 is not empty (+0x8C is not +0x88).</summary>
    public bool HasRangeRecords => RangeRecords != null && RangeRecords->Sentinel.Next != &RangeRecords->Sentinel;
    /// <summary>+0xA0: set when the model is registered (00958750).</summary>
    public bool Registered;

    /// <summary>The part of the default constructor 00958360 that writes the declared fields: Bits gets 0x1; the name,
    /// counts, geometry and registered byte start empty; the default material description is made (009461A0) and is the
    /// current one; there is no alternate; the material info object +0x80 is made (00951A90).</summary>
    public EnbMeshModelClass()
    {
        Bits |= EnbMeshModelBits.ConstructedBit;
        Name = null;
        SortLevel = 0;
        PolygonCount = 0;
        VertexCount = 0;
        DefaultMaterial = new EnbMaterialDescription();
        CurrentMaterial = DefaultMaterial;
        AlternateMaterial = default;
        MaterialInfo = new EnbMaterialInfoClass();
        Registered = false;
    }

    /// <summary>ConstructRenderModelFromCopy 00958440, in its order: the geometry base from the source (0092A170 over
    /// 0092A200); +0x74..+0x80 and the +0x84 list empty, +0x9C 0, +0xA0 0; the default description (+0x74) a copy
    /// (00946230) of the source's, the alternate (+0x78) a copy of the source's when it has one; the current (+0x7C) the
    /// default; then 009BD5A0: the material info (+0x80) a copy (00951B60) of the source's, and the copy's current
    /// description given the new info's vertex materials and textures in place of the source info's (00951EC0 / 00952080
    /// / 00951F90 over the source's current description). The copy's count is 1.</summary>
    public static EnbMeshModelClass ConstructFromCopy(EnbMeshModelClass source) => new(source);

    private EnbMeshModelClass(EnbMeshModelClass source)
    {
        BoxMin = Vector3.Zero;
        BoxMax = Vector3.One;
        SphereCenter = Vector3.Zero;
        SphereRadius = 1f;
        CopyBaseState(source, this);
        Registered = false;
        DefaultMaterial = EnbMaterialDescription.CopyFrom(source.DefaultMaterial);
        if (!source.AlternateMaterial.IsNull) AlternateMaterial = EnbMaterialDescription.CopyFrom(source.AlternateMaterial);
        CurrentMaterial = DefaultMaterial;
        MaterialInfo = EnbMaterialInfoClass.CopyFrom(source.MaterialInfo);
        RemapMaterials(source.MaterialInfo, MaterialInfo, source.CurrentMaterial, CurrentMaterial);
    }

    /// <summary>009BD5A0's remap: 00951EC0 references both infos and pairs the source info's vertex materials and textures
    /// with the new info's by index; 00952080 over the source description (+0x7C of the source) into the target: when the
    /// source info has vertex materials, per pass below the source's count the whole-pass material (no per-vertex buffer)
    /// or each vertex's (00947060, below the source's vertex count) mapped and set (00946C80 / 00946D20); when it has
    /// textures, per pass and stage the whole-pass texture or each polygon's (00947090, below the source's polygon count)
    /// mapped and set (00946CC0 / 00946EB0). A null maps to null, an unpaired one to null; 00951F90 releases both
    /// infos.</summary>
    internal static void RemapMaterials(EnbMaterialInfoClass from, EnbMaterialInfoClass to, EnbMaterialDescription source, EnbMaterialDescription target)
    {
        from.AddRef();
        to.AddRef();
        if (from.VertexMaterials.Count > 0)
        {
            for (int p = 0; p < source.PassCount; p++)
            {
                if (source.PolygonVertexMaterials[p].IsNull)
                {
                    target.SetVertexMaterial(Map(from.VertexMaterials, to.VertexMaterials, source.VertexMaterials[p]), p);
                    continue;
                }
                for (int i = 0; i < source.VertexCount; i++)
                    target.SetVertexVertexMaterial(i, Map(from.VertexMaterials, to.VertexMaterials, source.GetVertexMaterial(i, p)), p);
            }
        }
        if (from.Textures.Count > 0)
        {
            for (int p = 0; p < source.PassCount; p++)
            {
                for (int s = 0; s < 2; s++)
                {
                    int slot = p * 2 + s;
                    if (source.PolygonTextures[slot].IsNull)
                    {
                        target.SetTexture(Map(from.Textures, to.Textures, source.Textures[slot]), p, s);
                        continue;
                    }
                    for (int i = 0; i < source.PolygonCount; i++)
                        target.SetPolygonTexture(i, Map(from.Textures, to.Textures, source.GetTexture(i, p, s)), p, s);
                }
            }
        }
        from.ReleaseRef();
        to.ReleaseRef();
    }

    private static T? Map<T>(EnbCountedVector<T> from, EnbCountedVector<T> to, T? key) where T : EnbRefCountClass
    {
        if (key is null) return null;
        for (int i = 0; i < from.Count; i++)
            if (ReferenceEquals(from[i], key)) return to[i];
        return null;
    }

    /// <summary>0092A700: the name buffer's text, or null when the model has no name buffer.</summary>
    public string? GetName() => Name;

    /// <summary>0092A710: the old +0x10 buffer is released; a null name leaves Name null, else Name is the name (retail
    /// copies it into a new refcounted char array, vt 00B10D28, strlen + 1 characters).</summary>
    public void SetName(string? name) => Name = name;

    /// <summary>0092D050 (chunk 0x02): per vertex 12 bytes (x, y, z) into Positions (+0x30); 2 on the first short read.</summary>
    public int ReadVertices(EnbChunkLoadClass loader) => ReadVectors(loader, Positions);

    /// <summary>0092D0C0 (chunks 0x03 and 0x04): per vertex 12 bytes into Normals (+0x34); 2 on the first short read.</summary>
    public int ReadNormals(EnbChunkLoadClass loader) => ReadVectors(loader, Normals);

    private int ReadVectors(EnbChunkLoadClass loader, Span<Vector3> into)
    {
        Span<byte> v = stackalloc byte[12];
        for (int i = 0; i < VertexCount; i++)
        {
            if (loader.Read(v) != 12) return 2;
            into[i] = new Vector3(BinaryPrimitives.ReadSingleLittleEndian(v), BinaryPrimitives.ReadSingleLittleEndian(v[4..]),
                BinaryPrimitives.ReadSingleLittleEndian(v[8..]));
        }
        return 0;
    }

    /// <summary>0092D130 (chunk 0x20): Bits (+0x18) loses 0x2; the plane scratch grows to PolygonCount when needed; per
    /// triangle 0x20 bytes (W3dTriStruct: u32 v0, v1, v2; u32 attr; float nx, ny, nz, dist): the three indices as ushort
    /// into PolygonIndices (+0x2C), the attribute byte into PolygonSurfaceTypes (+0x44), the plane (n, -dist) into the
    /// scratch; 2 on the first short read.</summary>
    public int ReadTriangles(EnbChunkLoadClass loader)
    {
        Bits &= ~(EnbMeshModelBits)0x2;
        var planes = GrowPlaneScratch();
        Span<byte> tri = stackalloc byte[0x20];
        for (int i = 0; i < PolygonCount; i++)
        {
            if (loader.Read(tri) != 0x20) return 2;
            ushort a = (ushort)BinaryPrimitives.ReadUInt32LittleEndian(tri), b = (ushort)BinaryPrimitives.ReadUInt32LittleEndian(tri[4..]), c = (ushort)BinaryPrimitives.ReadUInt32LittleEndian(tri[8..]);
            // Everything that reads the triangles from here on takes these for vertices of the mesh.
            if (Math.Max(a, Math.Max(b, c)) >= VertexCount) EnbChunkLoadClass.Refuse($"triangle {i} names vertex {Math.Max(a, Math.Max(b, c))} of {VertexCount}");
            PolygonIndices[i * 3] = a;
            PolygonIndices[i * 3 + 1] = b;
            PolygonIndices[i * 3 + 2] = c;
            PolygonSurfaceTypes[i] = (byte)BinaryPrimitives.ReadUInt32LittleEndian(tri[12..]);
            planes[i] = new Vector4(BinaryPrimitives.ReadSingleLittleEndian(tri[16..]),
                BinaryPrimitives.ReadSingleLittleEndian(tri[20..]), BinaryPrimitives.ReadSingleLittleEndian(tri[24..]),
                -BinaryPrimitives.ReadSingleLittleEndian(tri[28..]));
        }
        return 0;
    }

    /// <summary>0092D230 (chunk 0x0C): with UserText (+0x14) already set, 0 without reading; else a new array of the
    /// chunk's length (Cur_Chunk_Length 009D43D0; vt 00B10D28) filled by one read; 2 unless all of it came.</summary>
    public int ReadUserText(EnbChunkLoadClass loader)
    {
        if (UserText is not null) return 0;
        if (!loader.CanHold(loader.CurChunkLength())) return 2; // not in retail
        UserText = new byte[loader.CurChunkLength()];
        return loader.Read(UserText) == UserText.Length ? 0 : 2;
    }

    /// <summary>0092D2B0 (chunk 0x0E): VertexInfluences (+0x40, vt 00B10D9C) made when null; per vertex 8 bytes, the first
    /// ushort kept; then Bits |= 0x400 (Skin). 2 on the first short read.</summary>
    public int ReadVertexInfluences(EnbChunkLoadClass loader)
    {
        if (VertexInfluences.IsNull) VertexInfluences = EnbShareBuffer<ushort>.MakeZeroed(VertexCount);
        Span<byte> influence = stackalloc byte[8];
        for (int i = 0; i < VertexCount; i++)
        {
            if (loader.Read(influence) != 8) return 2;
            VertexInfluences[i] = BinaryPrimitives.ReadUInt16LittleEndian(influence);
        }
        Bits |= EnbMeshModelBits.Skin;
        return 0;
    }

    /// <summary>Case 0x05 of 009BAD80: count = the chunk length / 8; the load context's UV vector (+0x200, vt 00B143D4)
    /// through its vt+8 009B9970 (only a count above the capacity and above 0 frees the old block and allocates count
    /// entries, nothing copied; else the block stays as it is); with no block (+0x204 null) 0 without reading; else per
    /// vertex (VertexCount, not count) 8 bytes (u, v) stored as (u, 1.0 - v) (float 00AE7240) at the next entry, 2 on a
    /// short read (a count below VertexCount reads short before it passes the block); then the DEFAULT material (+0x74)
    /// installs count entries for the context's current pass and stage count (ctx[0x23], ctx[0x24]) (00947490);
    /// 0.</summary>
    public int ReadTexCoords(EnbChunkLoadClass loader, ref EnbMeshLoadContext context)
    {
        int count = (int)(loader.CurChunkLength() >> 3);
        if (!loader.CanHold(count, 8)) return 2; // not in retail
        context.UVBuffer.UninitialisedGrow(count);
        var data = context.UVBuffer.Span;
        if (!data.IsEmpty)
        {
            Span<byte> uv = stackalloc byte[8];
            for (int i = 0; i < VertexCount; i++)
            {
                if (loader.Read(uv) != 8) return 2;
                data[i] = new Vector2(BinaryPrimitives.ReadSingleLittleEndian(uv), 1.0f - BinaryPrimitives.ReadSingleLittleEndian(uv[4..]));
            }
            DefaultMaterial.InstallUVArray(context.CurrentPass, context.CurrentStageCount, data, count);
        }
        return 0;
    }

    /// <summary>Case 0x28 of 009BAD80: 16 bytes into the context's +0x78 words (pass, vertex material, shader and texture
    /// counts); 2 unless all came; then the current material's (+0x7C) pass count = the context's.</summary>
    public int ReadMaterialInfo(EnbChunkLoadClass loader, ref EnbMeshLoadContext context)
    {
        Span<byte> info = stackalloc byte[16];
        if (loader.Read(info) != 16) return 2;
        context.PassCount = BinaryPrimitives.ReadInt32LittleEndian(info);
        context.VertexMaterialCount = BinaryPrimitives.ReadInt32LittleEndian(info[4..]);
        context.ShaderCount = BinaryPrimitives.ReadInt32LittleEndian(info[8..]);
        context.TextureCount = BinaryPrimitives.ReadInt32LittleEndian(info[12..]);
        if ((uint)context.PassCount > MostPasses) EnbChunkLoadClass.Refuse($"{context.PassCount} passes");
        CurrentMaterial.PassCount = context.PassCount;
        return 0;
    }

    /// <summary>0093CE00: the shader's sort class. No alpha test (0x40000) and no dest blend (0xE0) -> 0; alpha test with
    /// dest blend 0, or with (shader &amp; 0xC000) == 0x8000 and dest blend 0xA0 -> 1; (shader &amp; 0xC000) == 0x4000 with
    /// dest blend 0x20 -> 2, with 0x60 -> 3; otherwise 4.</summary>
    public static int ShaderSortClass(uint shader)
    {
        uint blend = shader & 0xE0;
        if ((shader & 0x40000) == 0 && blend == 0) return 0;
        if ((shader & 0x40000) != 0)
        {
            if (blend == 0) return 1;
            if ((shader & 0xC000) == 0x8000 && blend == 0xA0) return 1;
        }
        if ((shader & 0xC000) == 0x4000)
        {
            if (blend == 0x20) return 2;
            if (blend == 0x60) return 3;
        }
        return 4;
    }

    /// <summary>009BD140 on the current material (+0x7C): with a per-polygon shader array (+0xE4 + pass*4) the OR of
    /// 1 &lt;&lt; ShaderSortClass over its entries, else 1 &lt;&lt; ShaderSortClass of the whole-pass shader (+0x94 + pass*4).</summary>
    public int PassShaderClassMask(int pass)
    {
        var perPolygon = CurrentMaterial.PolygonShaders[pass];
        if (!perPolygon.IsNull)
        {
            int mask = 0;
            foreach (uint shader in perPolygon) mask |= 1 << ShaderSortClass(shader);
            return mask;
        }
        return 1 << ShaderSortClass(CurrentMaterial.Shaders[pass]);
    }

    /// <summary>MeshModelClass vt+0x08 Load_W3D 009BAA00: the first chunk must be the 0x1F header (else 2); the load context
    /// (009BD690) reads its 0x74 bytes (fewer -> 2); ResetGeometry(polygons, vertices, 1) (009586B0); Attributes (+0x20),
    /// SortLevel (+0x1C); the name "container.mesh" ("." 00B6E6D8) or the mesh name alone (0092A710); the context material's
    /// vertex and polygon counts (ctx[0x44]/[0x45]); the bounds (+0x48..+0x6C); the bits by version and attributes and
    /// the prelit chunk id (DAT_00BB9650 = 1); the sub-chunks (009BAD80, result unused); pre-0x30000 skins get their
    /// influences +1; collision without an AABTree runs 0092C910; then 009BD480, the context's release 009BD7C0, PostLoad
    /// (009BCC40) and 0.</summary>
    public int LoadW3D(EnbChunkLoadClass loader)
    {
        loader.OpenChunk();
        if (loader.CurChunkId() != 0x1F) return 2;
        var context = new EnbMeshLoadContext();
        bool there = true;
        try { return Load(loader, ref context, ref there); }
        finally { if (there) context.Destroy(); } // a load that fails; the context lies on retail's stack
    }

    private int Load(EnbChunkLoadClass loader, ref EnbMeshLoadContext context, ref bool there)
    {
        Span<byte> header = stackalloc byte[0x74];
        if (loader.Read(header) != 0x74) return 2;
        context.ReadHeader(header);
        loader.CloseChunk();
        if (!loader.CanHold(context.PolygonCount, 0x20) || !loader.CanHold(context.VertexCount, 12))
            return 2; // not in retail
        ResetGeometry(context.PolygonCount, context.VertexCount, 1);
        Attributes = context.Attributes;
        SortLevel = (byte)context.SortLevel;
        // Retail measures both names with strlen in the 0x74-byte header (+8 the mesh, +0x18 the container): a name filling
        // its 16 bytes runs on into the fields after it, up to the first 0.
        Span<char> name = stackalloc char[0x100]; // the header behind both names has no 0: 201 at most
        SetName(new string(name[..FullName(header, name)]));
        context.Material.VertexCount = VertexCount;
        context.Material.PolygonCount = PolygonCount;
        BoxMin = context.Min;
        BoxMax = context.Max;
        SphereCenter = context.SphereCenter;
        SphereRadius = context.SphereRadius;
        uint bits = (uint)Bits;
        if (context.Version > 0x40000)
        {
            switch (Attributes & 0xFF0000)
            {
                case 0x10000: bits |= 0x200; break;
                case 0x20000: bits |= 0x10400; break;
                case 0x60000: bits |= 0x800; break;
            }
        }
        if ((Attributes & 0x2000) != 0) bits |= 0x100;
        if ((Attributes & 0x8000) != 0) bits |= 0x1000;
        if ((Attributes & 0x20000000) != 0) bits |= 0x10000;
        if ((Attributes & 0x0F000000) == 0)
        {
            if ((Attributes & 0x4000) != 0) bits |= 0x4000;
        }
        else if ((Attributes & 0x4000000) != 0)
        {
            context.PrelitChunkId = 0x25;
            bits |= 0x4000;
        }
        else if ((Attributes & 0x2000000) != 0)
        {
            context.PrelitChunkId = 0x24;
            bits |= 0x2000;
        }
        else
        {
            context.PrelitChunkId = 0x23;
        }
        Bits = (EnbMeshModelBits)bits;
        LoadSubChunks(loader, ref context);
        if (context.Version < 0x30000 && (Bits & EnbMeshModelBits.Skin) != 0)
        {
            // +0x40 unset: retail allocates the vertex-count array here (fresh heap, nothing in the call wrote it: 0).
            if (VertexInfluences.IsNull) VertexInfluences = EnbShareBuffer<ushort>.MakeZeroed(VertexCount);
            for (int i = 0; i < VertexCount; i++) VertexInfluences[i]++;
        }
        if ((Attributes & 0xFF0) != 0 && AABTree is null)
            BuildAABTree();
        InstallMaterials(ref context);
        there = false;
        context.Destroy();
        PostLoad();
        return 0;
    }

    /// <summary>0092AD70(point): per ray d = 0..5 the flags byte cleared and 0092B390 (<see
    /// cref="CountAxisCrossings"/>) run; flags bit 2 -> true at once; w = 0.1f (00AE74F8) with flags bit 1, else 1.0f
    /// (00AE7240), added (w + sum, stored) to the odd sum when the count's low bit is set, else to the even sum. Inside
    /// when the odd sum is above the even one (FCOMP, TEST AH,0x41).</summary>
    public bool IsPointInside(Vector3 point)
    {
        float odd = 0f, even = 0f;
        for (int d = 0; d < 6; d++)
        {
            byte flags = 0;
            int count = CountAxisCrossings(point, d, ref flags);
            if ((flags & 2) != 0) return true;
            float w = (flags & 1) != 0 ? BitConverter.UInt32BitsToSingle(0x3DCCCCCD) : BitConverter.UInt32BitsToSingle(0x3F800000);
            if ((count & 1) != 0) odd = w + odd;
            else even = w + even;
        }
        return odd > even;
    }

    /// <summary>0092B390(point, d, &amp;flags) (raw for the paths): with an AABTree (+0x70) flags = 0 and 009B3A20 on node 0
    /// with the ray tables (<see cref="EnbAABTreeClass.CountAxisCrossings"/>); else the plane scratch grown (0092D780) and
    /// filled by vt+0xC, flags = 0, and per triangle (+0x24): 0092B5E0 on the ray's two other axes (its own flags byte
    /// cleared first), then the plane step (<see cref="EnbCollisionMath.AxisPlaneCrossing"/>); the crossings
    /// counted.</summary>
    public int CountAxisCrossings(Vector3 point, int d, ref byte flags)
    {
        if (AABTree is { } tree)
        {
            flags = 0;
            return tree.CountAxisCrossings(0, point, EnbCollisionMath.RayAxis[d], EnbCollisionMath.RayU[d], EnbCollisionMath.RayV[d],
                EnbCollisionMath.RaySign[d], ref flags);
        }
        var planes = GetPlaneEquations();
        flags = 0;
        int count = PolygonCount;
        if (count <= 0) return 0;
        Span<ushort> tris = PolygonIndices;
        Span<Vector3> pos = Positions;
        int hits = 0;
        for (int i = 0; i < count; i++)
        {
            var v0 = pos[tris[i * 3]];
            var v1 = pos[tris[i * 3 + 1]];
            var v2 = pos[tris[i * 3 + 2]];
            byte local = 0;
            if (!EnbCollisionMath.AxisPointInTriangle(v0, v1, v2, point, EnbCollisionMath.RayU[d], EnbCollisionMath.RayV[d], ref local)) continue;
            hits += EnbCollisionMath.AxisPlaneCrossing(planes[i], v0, v1, v2, point, EnbCollisionMath.RayAxis[d], EnbCollisionMath.RaySign[d], local, ref flags);
        }
        return hits;
    }

    /// <summary>0092A900(dir, list): the plane scratch grown (0092D780) and filled by vt+0xC
    /// (<see cref="GetPlaneEquations"/>); each triangle whose (n.z * d.z + n.x * d.x) + d.y * n.y is below 0.0 (00AE7244;
    /// FCOMP and TEST AH,1, so an unordered sum counts as below) is appended to the list.</summary>
    public void CollectFacingFaces(System.Numerics.Vector3 dir, EnbProjectedFaceList list)
    {
        var planes = GetPlaneEquations();
        for (int i = 0; i < PolygonCount; i++)
        {
            var n = planes[i];
            float dot = n.Z * dir.Z + n.X * dir.X;
            dot += dir.Y * n.Y;
            if (!(dot >= 0f)) list.Add(i);
        }
    }

    /// <summary>0092A9B0(box, list): with an AABTree (+0x70) its 009B3220(box, list) (<see
    /// cref="EnbAABTreeClass.CollectBoxFaces(in EnbOBBoxClass, EnbProjectedFaceList)"/>) and nothing else. Otherwise the
    /// plane scratch grown (0092D780) and filled by vt+0xC (<see cref="GetPlaneEquations"/>); per triangle i (+0x24) its
    /// vertices from the positions (+0x30) by its three indices (+0x2C); when 008D0740(box, {plane, V0, V1, V2}) overlaps,
    /// i is appended (the list's growth inline). No facing test.</summary>
    public void CollectBoxFaces(in EnbOBBoxClass box, EnbProjectedFaceList list)
    {
        if (AABTree is { } tree)
        {
            tree.CollectBoxFaces(box, list);
            return;
        }
        Span<Vector3> pos = Positions;
        GetPlaneEquations();
        Span<ushort> tris = PolygonIndices;
        for (int i = 0; i < PolygonCount; i++)
        {
            var v0 = pos[tris[i * 3]];
            var v1 = pos[tris[i * 3 + 1]];
            var v2 = pos[tris[i * 3 + 2]];
            if (EnbOBBoxTriangleIntersection.Intersects(box, v0, v1, v2)) list.Add(i);
        }
    }

    /// <summary>00958AB0(output, htree): per vertex i (+0x28) the position (+0x30) through its bone's pivot
    /// transform (the influence +0x40[i]; the HTree's pivot block +0x14, 0xB0 apart, the transform at +0x48), in the asm's
    /// order: x' = ((m02 * z + m01 * y) + m00 * x) + m03, y' = ((m12 * z + m10 * x) + m11 * y) + m13, z' = ((m22 * z + m20
    /// * x) + m21 * y) + m23. An output aliasing the input reads a copy of the point first.</summary>
    public void DeformSkinPositions(Span<Vector3> output, EnbHTreeClass htree)
    {
        Span<Vector3> pos = Positions;
        Span<ushort> bones = VertexInfluences;
        for (int i = 0; i < VertexCount; i++)
        {
            ref readonly EnbMatrix3D m = ref EnbMeshDeform.Bone(htree, bones[i]).Transform;
            var p = pos[i];
            float x = m.M13 * p.Z + m.M12 * p.Y; x += m.M11 * p.X; x += m.M14;
            float y = m.M23 * p.Z + m.M21 * p.X; y += m.M22 * p.Y; y += m.M24;
            float z = m.M33 * p.Z + m.M31 * p.X; z += m.M32 * p.Y; z += m.M34;
            output[i] = new Vector3(x, y, z);
        }
    }

    /// <summary>0092AC40(box, list, positions): the skin decal face collection: per triangle i (+0x24) its three
    /// vertices from the given (deformed) positions by its indices (+0x2C), and 008D0740(box, {the static unit z normal
    /// 00C006F0, V0, V1, V2}); an overlap appends i (the list's growth inline). No AABTree, no planes, no facing test.
    /// The static normal reaches nothing: the port's 008D0740 reads only the box and the vertices.</summary>
    public void CollectSkinBoxFaces(in EnbOBBoxClass box, EnbProjectedFaceList list, ReadOnlySpan<Vector3> positions)
    {
        Span<ushort> tris = PolygonIndices;
        for (int i = 0; i < PolygonCount; i++)
        {
            var v0 = positions[tris[i * 3]];
            var v1 = positions[tris[i * 3 + 1]];
            var v2 = positions[tris[i * 3 + 2]];
            if (EnbOBBoxTriangleIntersection.Intersects(box, v0, v1, v2)) list.Add(i);
        }
    }

    /// <summary>0092AAE0(box, dir, list): with an AABTree (+0x70) its 009B3560(box, dir, list)
    /// (<see cref="EnbAABTreeClass.CollectProjectedFaces"/>) and nothing else. Otherwise the plane scratch grown (0092D780)
    /// and filled by vt+0xC (<see cref="GetPlaneEquations"/>); per triangle i its vertices from the model's positions
    /// (+0x30) by the triangle's three indices (+0x2C); when (n.z * d.z + d.y * n.y) + n.x * d.x is below 0.0 (FCOMP,
    /// TEST AH,1, so unordered counts as below) and 008D0740(box, {plane, V0, V1, V2}) says they overlap, i is appended.</summary>
    public void CollectProjectedFaces(in EnbOBBoxClass box, System.Numerics.Vector3 dir, EnbProjectedFaceList list)
    {
        if (AABTree is { } tree)
        {
            tree.CollectProjectedFaces(box, dir, list);
            return;
        }
        Span<Vector3> pos = Positions;
        var planes = GetPlaneEquations();
        Span<ushort> tris = PolygonIndices;
        for (int i = 0; i < PolygonCount; i++)
        {
            var v0 = pos[tris[i * 3]];
            var v1 = pos[tris[i * 3 + 1]];
            var v2 = pos[tris[i * 3 + 2]];
            var n = planes[i];
            float dot = n.Z * dir.Z + dir.Y * n.Y;
            dot += n.X * dir.X;
            if (!(dot >= 0f) && EnbOBBoxTriangleIntersection.Intersects(box, v0, v1, v2)) list.Add(i);
        }
    }

    /// <summary>0092C720 (0092D780 does the same growth): the plane scratch (DAT_00C006E4) grown to the triangle count
    /// (+0x24) when it is larger and positive, filled by vt+0xC (<see cref="ComputePlaneEquations"/>) and
    /// returned.</summary>
    public Span<Vector4> GetPlaneEquations()
    {
        var planes = GrowPlaneScratch();
        ComputePlaneEquations(planes);
        return planes;
    }

    /// <summary>0092C7B0(polygon, out plane): V0 / V1 / V2 the positions (+0x30) of the polygon's three indices
    /// (+0x2C); a = V2 - V0, b = V1 - V0; n = (b.y * a.z - b.z * a.y, b.z * a.x - a.z * b.x, a.y * b.x - b.y * a.x). All
    /// three 0.0f (or unordered: TEST AH,0x40) gives (0, 0, 1, 0). Else the sum (n.z * n.z + n.y * n.y) + n.x * n.x,
    /// unless 0.0f or unordered, scales n by 00447C40's factor; d = (n.y * V0.y + n.x * V0.x) + n.z * V0.z (not
    /// negated).</summary>
    public Vector4 ComputePolygonPlane(int polygon)
    {
        Span<ushort> tris = PolygonIndices;
        Span<Vector3> pos = Positions;
        var v0 = pos[tris[polygon * 3]];
        var v1 = pos[tris[polygon * 3 + 1]];
        var v2 = pos[tris[polygon * 3 + 2]];
        float ax = v2.X - v0.X, ay = v2.Y - v0.Y, az = v2.Z - v0.Z;
        float bx = v1.X - v0.X, by = v1.Y - v0.Y, bz = v1.Z - v0.Z;
        float nx = by * az - bz * ay;
        float ny = bz * ax - az * bx;
        float nz = ay * bx - by * ax;
        if (ZeroOrUnordered(nx) && ZeroOrUnordered(ny) && ZeroOrUnordered(nz)) return new Vector4(0f, 0f, 1f, 0f);
        float length2 = nz * nz + ny * ny;
        length2 += nx * nx;
        if (!ZeroOrUnordered(length2))
        {
            double f = EnbCollisionMath.InvSqrt(length2);
            nx = (float)(f * nx);
            ny = (float)(f * ny);
            nz = (float)(f * nz);
        }
        float d = ny * v0.Y + nx * v0.X;
        d += nz * v0.Z;
        return new Vector4(nx, ny, nz, d);
    }

    // 008D37F0's step (and 0092C220's in-place one): len = (x*x + y*y) + z*z; 0.0f or unordered: unchanged; else each
    // component times 00447C40(len), rounded to float.

    /// <summary>0092D460(scale) (asm 0092D460..0092D65E): every position (+0x30, VertexCount) times the scale per axis;
    /// the box minimum (+0x48), maximum (+0x54) and sphere centre (+0x60) likewise; the radius (+0x6C) times the largest
    /// (x above y -> x else y; that above z, else z; FCOM with TEST AH,0x41). x != y or y != z sets Bits 0x4; Bits 0x2
    /// always. With an AABTree (+0x70): |x - y| and |x - z| both below 1e-4 (the double 00AE7850 = (double)1e-4f; FABS,
    /// TEST AH,0x01) -> a copy of the tree (0x1C, 009B2E60 / 009B3000) given this model (009B3210) replaces it and is
    /// scaled by x (009B3100); otherwise the tree is dropped and rebuilt over the scaled triangles (009B4B30, 009B4CA0,
    /// 009B2EF0, 009B3210, 009B4B50).</summary>
    public void Scale(Vector3 scale)
    {
        for (int i = 0; i < VertexCount; i++)
        {
            var p = Positions[i];
            Positions[i] = new Vector3(p.X * scale.X, p.Y * scale.Y, p.Z * scale.Z);
        }
        BoxMin = new Vector3(scale.X * BoxMin.X, scale.Y * BoxMin.Y, BoxMin.Z * scale.Z);
        BoxMax = new Vector3(scale.X * BoxMax.X, scale.Y * BoxMax.Y, BoxMax.Z * scale.Z);
        SphereCenter = new Vector3(SphereCenter.X * scale.X, scale.Y * SphereCenter.Y, SphereCenter.Z * scale.Z);
        float largest = scale.X > scale.Y ? scale.X : scale.Y;
        if (!(largest > scale.Z)) largest = scale.Z;
        SphereRadius = largest * SphereRadius;
        // FCOMP / TEST AH,0x40: an unordered pair counts as equal.
        if (scale.X < scale.Y || scale.X > scale.Y || scale.Y < scale.Z || scale.Y > scale.Z)
            Bits |= EnbMeshModelBits.RecomputeNormals;
        Bits |= (EnbMeshModelBits)0x2;
        if (AABTree is null) return;
        if (!(Math.Abs(scale.X - scale.Y) >= UniformEpsilon) && !(Math.Abs(scale.X - scale.Z) >= UniformEpsilon))
        {
            var copy = new EnbAABTreeClass();
            copy.CopyFrom(AABTree);
            copy.Model = this;
            ReleaseTree();
            AABTree = copy;
            copy.Scale(scale.X);
            return;
        }
        ReleaseTree();
        BuildAABTree();
    }

    /// <summary>The double at 00AE7850 (0x3F1A36E2E0000000): exactly 1e-4f.</summary>
    private static readonly float UniformEpsilon = BitConverter.UInt32BitsToSingle(0x38D1B717);

    /// <summary>0092C910: a builder (009B4B30) builds over the triangles (+0x2C) and vertices (+0x30) (009B4CA0); the
    /// tree made from it (0x1C, 009B2EF0) goes to +0x70 with this model (009B3210); the builder is dropped (009B4B50).</summary>
    public void BuildAABTree()
    {
        var builder = new EnbAABTreeBuilder();
        builder.Build(PolygonCount, PolygonIndices, VertexCount, Positions);
        var tree = EnbAABTreeClass.FromBuilder(builder);
        builder.Dispose();
        AABTree = tree;
        tree.Model = this;
    }

    /// <summary>0092D400 (0x90): the old tree released, a new one (009B2E60) loaded (009B4970) and given the model
    /// (009B3210); 0.</summary>
    public int ReadAABTree(EnbChunkLoadClass loader)
    {
        ReleaseTree();
        var tree = new EnbAABTreeClass();
        AABTree = tree;
        if (!tree.Load(loader)) // not in retail: a model with collision makes its own tree then
        {
            ReleaseTree();
            return 0;
        }
        if (tree.WhatIsWrong(PolygonCount) is { } wrong) // not in retail
        {
            loader.Report(wrong);
            ReleaseTree();
            return 0;
        }
        tree.Model = this;
        return 0;
    }

    /// <summary>009BB260 (0x15, old-format materials), once per material of the header's count (ctx +0x30); a failed open,
    /// wrong id returns 2; the CloseChunk results are discarded as retail does. 0x16 wraps 0x17 (the name, read into a 256-byte stack buffer), 0x18 (the 0x2C-byte
    /// info: a new vertex material 0092E8D0 loads it (0092F150) and takes the name (0048CA70); 0093B3A0 turns info bit 0
    /// into shader (0x8441B &amp; 0xFFFFBFB7) | 0x80A0, and a blended shader sorts the model (Bits 0x10)), then optional
    /// 0x19 / 0x1E texture maps: 0x19 wraps 0x1A (the name, at most 0x1FF bytes) and 0x1B (8 bytes, unused), the texture
    /// from Get_Texture (DAT_00BFAEE0 vt+0x30 = 0091DE00(name, 0, 0, 1)) and shader |= 0x10000; 0x1E, only while the vertex
    /// material's diffuse (0092EE20) is 0, releases the texture held (vt+0 at 0), reads the same pair and fetches the
    /// same way, with shader = (shader &amp; 0xFFFF633F) | 0x14020. Without 0x10000 the ambient becomes the diffuse and
    /// the diffuse 0 (0092EDC0 / 0092EE50); the context adds the entry (009BDB10); the vertex material and the texture
    /// are released (reference - 1). Then the
    /// current material gets the first vertex material, texture and shader for pass 0 (00946C80, 00946CC0, 009BB6F0 /
    /// 00497350); 0.</summary>
    public int ReadLegacyMaterials(EnbChunkLoadClass loader, ref EnbMeshLoadContext context)
    {
        // local_500 (the name, 0x100), local_400 (the 0x19 texture name, 0x200) and local_200 (the 0x1E one, 0x200), back
        // to back on retail's frame and kept across the materials: the reads are not tested, a name runs on to its first 0.
        Span<byte> frame = stackalloc byte[0x500];
        Span<byte> textureInfo = stackalloc byte[8];
        Span<byte> info = stackalloc byte[0x2C];
        for (int m = 0; m < context.MaterialCount; m++)
        {
            if (!loader.OpenChunk() || loader.CurChunkId() != 0x16) return 2;
            uint shader = 0x8441B;
            EnbTextureClass? texture = null;
            textureInfo.Clear();
            if (!loader.OpenChunk() || loader.CurChunkId() != 0x17) return 2;
            if (!loader.FitsInto(frame.Length)) return 2; // not in retail
            loader.Read(frame[..(int)loader.CurChunkLength()]);
            string name = FrameString(frame, 0);
            loader.CloseChunk();
            if (!loader.OpenChunk() || loader.CurChunkId() != 0x18) return 2;
            info.Clear();
            if (loader.Read(info) != info.Length) return 2;
            var vm = new EnbVertexMaterialClass();
            vm.LoadLegacyInfo(info);
            vm.Name = name;
            if ((info[0] & 1) != 0) shader = (shader & 0xFFFFBFB7) | 0x80A0;
            if ((shader & 0xE0) != 0) Bits |= EnbMeshModelBits.Sort;
            loader.CloseChunk();
            while (loader.OpenChunk())
            {
                uint id = loader.CurChunkId();
                if (id == 0x19 || (id == 0x1E && vm.GetDiffuse() == Vector3.Zero))
                {
                    if (!loader.OpenChunk() || loader.CurChunkId() != 0x1A) return 2;
                    if (loader.CurChunkLength() > 0x1FF) return 2;
                    int textureAt = id == 0x19 ? 0x100 : 0x300;
                    loader.Read(frame.Slice(textureAt, (int)loader.CurChunkLength()));
                    if (!loader.CloseChunk()) return 2;
                    if (id == 0x1E) texture?.ReleaseRef();
                    if (!loader.OpenChunk() || loader.CurChunkId() != 0x1B) return 2;
                    if (loader.Read(textureInfo) != 8) return 2;
                    if (!loader.CloseChunk()) return 2;
                    string fetched = FrameString(frame, textureAt);
                    texture = EnbW3DAssetManager.Instance!.GetTexture(fetched, 0, 0, true);
                    shader = id == 0x19 ? shader | 0x10000 : (shader & 0xFFFF633F) | 0x14020;
                }
                loader.CloseChunk();
            }
            if ((shader & 0x10000) == 0)
            {
                vm.SetAmbient(vm.GetDiffuse());
                vm.SetDiffuse(Vector3.Zero);
            }
            context.AddMaterialRecord(shader, vm, texture);
            vm.ReleaseRef();
            texture?.ReleaseRef();
            loader.CloseChunk();
        }
        var material = CurrentMaterial;
        if (context.VertexMaterials.Count > 0) material.SetVertexMaterial(context.VertexMaterials[0], 0);
        if (context.Textures.Count > 0) material.SetTexture(context.Textures[0], 0, 0);
        if (context.Shaders.Count > 0) material.SetShader(context.Shaders[0], 0);
        return 0;
    }

    /// <summary>009BB710 (0x21, old-format per-triangle material ids): with one material nothing is read. Otherwise, on
    /// the current material, each kind with a single entry is set once for pass 0 from the first material entry (vertex
    /// material 00946C80, texture 00946CC0, shader 009BDD50 / 00497350); then per triangle a ushort id (short -> 2) picks
    /// the entry whose shader (008138B0), texture (00946EB0) and vertex material on the triangle's three vertices
    /// (00946D20) are set for each kind with several entries; an index of -1 gives null. 0.</summary>
    public int ReadLegacyTriangleMaterials(EnbChunkLoadClass loader, ref EnbMeshLoadContext context)
    {
        if (context.MaterialCount == 1) return 0;
        bool multiV = context.VertexMaterials.Count > 1, multiT = context.Textures.Count > 1, multiS = context.Shaders.Count > 1;
        static EnbVertexMaterialClass? Vmat(in EnbMeshLoadContext context, in EnbMeshMaterialRecord r) => r.VertexMaterial < 0 ? null : context.VertexMaterials[r.VertexMaterial];
        static EnbTextureClass? Texture(in EnbMeshLoadContext context, in EnbMeshMaterialRecord r) => r.Texture < 0 ? null : context.Textures[r.Texture];
        var material = CurrentMaterial;
        if (context.MaterialRecords.Count == 0) EnbChunkLoadClass.Refuse("no materials");
        ref var first = ref context.MaterialRecord(0);
        if (!multiV) material.SetVertexMaterial(Vmat(context, first), 0);
        if (!multiT) material.SetTexture(Texture(context, first), 0, 0);
        if (!multiS) material.SetShader(context.Shaders[first.Shader], 0);
        Span<byte> raw = stackalloc byte[2];
        for (int i = 0; i < PolygonCount; i++)
        {
            if (loader.Read(raw) != 2) return 2;
            int id = BinaryPrimitives.ReadUInt16LittleEndian(raw);
            if (id >= context.MaterialRecords.Count) EnbChunkLoadClass.Refuse($"triangle {i} names material {id} of {context.MaterialRecords.Count}");
            ref var entry = ref context.MaterialRecord(id);
            if (multiS) material.SetPolygonShader(i, context.Shaders[entry.Shader], 0);
            if (multiT) material.SetPolygonTexture(i, Texture(context, entry), 0, 0);
            if (multiV)
                for (int k = 0; k < 3; k++) material.SetVertexVertexMaterial(PolygonIndices[i * 3 + k], Vmat(context, entry), 0);
        }
        return 0;
    }

    /// <summary>009BAD80: every sub-chunk to its handler; a non-zero result returns at once after the chunk is closed.
    /// The prelit case (0x23..0x26) leaves the result 0; cases whose bodies are not traced throw; other ids skipped.</summary>
    public int LoadSubChunks(EnbChunkLoadClass loader, ref EnbMeshLoadContext context)
    {
        while (loader.OpenChunk())
        {
            int result = loader.CurChunkId() switch
            {
                0x02 => ReadVertices(loader),
                0x03 or 0x04 => ReadNormals(loader),
                0x05 => ReadTexCoords(loader, ref context),
                0x0C => ReadUserText(loader),
                0x0D => ReadVertexColors(loader, ref context),
                0x0E => ReadVertexInfluences(loader),
                0x15 => ReadLegacyMaterials(loader, ref context),
                0x20 => ReadTriangles(loader),
                0x21 => ReadLegacyTriangleMaterials(loader, ref context),
                0x22 => ReadShadeIndices(loader),
                0x23 or 0x24 or 0x25 or 0x26 => PrelitCase(loader, ref context),
                0x28 => ReadMaterialInfo(loader, ref context),
                0x29 => ReadShaders(loader, ref context),
                0x2A => ReadVertexMaterials(loader, ref context),
                0x38 => ReadMaterialPass(loader, ref context),
                0x30 => ReadTextures(loader, ref context),
                0x90 => ReadAABTree(loader),
                _ => 0,
            };
            loader.CloseChunk();
            if (result != 0) return result;
        }
        return 0;
    }

    private int PrelitCase(EnbChunkLoadClass loader, ref EnbMeshLoadContext context)
    {
        ReadPrelit(loader, ref context);
        return 0;
    }

    /// <summary>Case 0x30 of 009BAD80 (ref+1, 00952F40 into ctx +0xF4, ref-1) and 009BC9F0 (inline append): every texture
    /// 0094CCC0 reads is appended to the context; 0.</summary>
    private static int ReadTextures(EnbChunkLoadClass loader, ref EnbMeshLoadContext context)
    {
        while (ReadTexture(loader) is { } texture) context.Textures.Add(texture);
        return 0;
    }

    /// <summary>0094CCC0: the next sub-chunk must be 0x31 (else null, that chunk left open as retail returns); inside it
    /// 0x32 the name (a 256-byte buffer) and 0x33 the 12-byte info {u16 attr, u16 anim, u32 frames, f32 rate}. Without
    /// info Get_Texture(name, 0, 0, 1); with it the mips from attr (4 NO_LOD -> 1, else 0x40 / 0x80 / 0xC0 -> 2 / 3 / 4)
    /// and, for attr 0x1000 with the device (C0063C) and caps +0xE0, one mip and the first supported of 0x11 (+0xF3),
    /// 0x13 (+0xF5), 0x12 (+0xF4); Get_Texture(name, mip, fmt, 1), then NO_LOD clears the mip filter (+0x60) and
    /// CLAMP_U / CLAMP_V (attr bits 3 / 4) give the address modes (+0x64 / +0x68). Retail does not check the reads; the
    /// port throws on a short one and on a missing name.</summary>
    public static EnbTextureClass? ReadTexture(EnbChunkLoadClass loader)
    {
        if (!loader.OpenChunk()) return null;
        if (loader.CurChunkId() != 0x31) return null;
        bool info = false;
        int attr = 0;
        // local_10c (the 0x33 info) and local_100 (the 0x32 name, 256 bytes at the top of the frame): the reads are not
        // tested, so a short or missing one leaves what an earlier chunk of the call read there, else 0.
        Span<byte> raw = stackalloc byte[12];
        Span<byte> local100 = stackalloc byte[256];
        while (loader.OpenChunk())
        {
            uint id = loader.CurChunkId();
            if (id == 0x32)
            {
                if (loader.FitsInto(256)) loader.Read(local100[..(int)loader.CurChunkLength()]);
            }
            else if (id == 0x33)
            {
                loader.Read(raw);
                attr = BinaryPrimitives.ReadUInt16LittleEndian(raw);
                info = true;
            }
            loader.CloseChunk();
        }
        loader.CloseChunk();
        Span<char> name = stackalloc char[256];
        int length = local100.IndexOf((byte)0);
        name = name[..System.Text.Encoding.Latin1.GetChars(length < 0 ? local100 : local100[..length], name)];
        var manager = EnbW3DAssetManager.Instance!;
        if (!info) return manager.GetTexture(name, 0, 0, true);
        int mip = (attr & 4) != 0 ? 1 : (attr & 0xC0) switch { 0x40 => 2, 0x80 => 3, 0xC0 => 4, _ => 0 };
        int format = 0;
        var dx8 = manager.Dx8;
        if ((attr & 0x1000) != 0 && dx8 is not null && dx8.DeviceCreated && dx8.Caps!.BumpEnvMap)
        {
            mip = 1;
            var formats = dx8.Caps.TextureFormats;
            format = formats[0x11] ? 0x11 : formats[0x13] ? 0x13 : formats[0x12] ? 0x12 : 0;
        }
        var texture = manager.GetTexture(name, mip, format, true);
        if (texture is null) return null;
        if ((attr & 4) != 0) texture.MipFilter = 0;
        texture.AddressU = (attr >> 3) & 1;
        texture.AddressV = (attr >> 4) & 1;
        return texture;
    }

    /// <summary>Case 0x2A of 009BAD80 / 009BC9F0: per 0x2B chunk a new vertex material (0092E8D0) loads itself
    /// (0092F2A0); a non-zero result returns at once with that chunk still open, as retail jumps to the switch's close;
    /// else it is appended to the context's vertex material vector +0xC4 (007B45D0) and the chunk closed. 0.</summary>
    public int ReadVertexMaterials(EnbChunkLoadClass loader, ref EnbMeshLoadContext context)
    {
        while (loader.OpenChunk())
        {
            var vertexMaterial = new EnbVertexMaterialClass();
            int result = vertexMaterial.Load(loader);
            if (result != 0)
            {
                vertexMaterial.ReleaseRef(); // retail keeps it for good
                return result;
            }
            context.VertexMaterials.Add(vertexMaterial);
            loader.CloseChunk();
        }
        return 0;
    }

    /// <summary>One 4-byte colour entry, read into the caller's buffer; retail ignores a short read, so the bytes not read keep
    /// what the buffer held (the previous colour of the same call, else 0).</summary>
    private static void ReadColor(EnbChunkLoadClass loader, Span<byte> rgba, string rva)
    {
        _ = rva;
        loader.Read(rgba);
    }

    private static uint Opaque(ReadOnlySpan<byte> c) => 0xFF000000u | (uint)c[0] << 16 | (uint)c[1] << 8 | c[2];

    /// <summary>009BB950 (chunk 0x0D) on the current material (+0x7C): the DCG array (+0x4C, 00975040) made when missing
    /// and filled with one opaque word a vertex from {r, g, b, x} (the byte * 1/255 (00AE8BB4) and back under FPU chop
    /// round-trips to the byte); the pass's DCG source (+0x54 + ctx[0x23]*4) = 1; 0.</summary>
    public int ReadVertexColors(EnbChunkLoadClass loader, ref EnbMeshLoadContext context)
    {
        var material = CurrentMaterial;
        if (material.DiffuseColors.IsNull)
        {
            material.DiffuseColors = EnbShareBuffer<uint>.MakeZeroed(material.VertexCount);
            Span<byte> c = stackalloc byte[4];
            for (int i = 0; i < VertexCount; i++)
            {
                ReadColor(loader, c, "009BB950");
                material.DiffuseColors[i] = Opaque(c);
            }
        }
        material.DiffuseColorSource[context.CurrentPass] = 1;
        return 0;
    }

    /// <summary>009BC0D0 (0x3B in a 0x38 pass): the default material (+0x74), or the context's (+0x10C) when the default
    /// already has a DCG source for the pass. A missing DCG array is made and filled with {a, r, g, b} words; an existing
    /// one with the 0x24 prelit id gets only the alphas; otherwise nothing is read. The target's DCG source = 1; 0.</summary>
    public int ReadDiffuseColorChannel(EnbChunkLoadClass loader, ref EnbMeshLoadContext context)
    {
        int pass = context.CurrentPass;
        var target = DefaultMaterial.DiffuseColorSource[pass] != 0 ? context.Material : DefaultMaterial;
        Span<byte> c = stackalloc byte[4];
        if (target.DiffuseColors.IsNull)
        {
            target.DiffuseColors = EnbShareBuffer<uint>.MakeZeroed(target.VertexCount);
            for (int i = 0; i < VertexCount; i++)
            {
                ReadColor(loader, c, "009BC0D0");
                target.DiffuseColors[i] = (uint)c[3] << 24 | (uint)c[0] << 16 | (uint)c[1] << 8 | c[2];
            }
        }
        else if (context.PrelitChunkId == 0x24)
        {
            for (int i = 0; i < VertexCount; i++)
            {
                ReadColor(loader, c, "009BC0D0");
                target.DiffuseColors[i] = (target.DiffuseColors[i] & 0x00FFFFFFu) | (uint)c[3] << 24;
            }
        }
        target.DiffuseColorSource[pass] = 1;
        return 0;
    }

    /// <summary>009BC3A0 (0x3C): the default material, or the context's once a 0x3C was seen (ctx byte +0x20C, then set).
    /// It writes the DCG array (+0x4C, vt 00AEA668): a missing one is made and filled with opaque {r, g, b, x} words; an
    /// existing one is multiplied channel by channel (009BC54B..009BC6CF, see MultiplyIllumination). The target's DCG
    /// source = 1; 0.</summary>
    public int ReadIlluminationChannel(EnbChunkLoadClass loader, ref EnbMeshLoadContext context)
    {
        var target = context.IlluminationSeen ? context.Material : DefaultMaterial;
        context.IlluminationSeen = true;
        Span<byte> c = stackalloc byte[4];
        if (!target.DiffuseColors.IsNull)
        {
            for (int i = 0; i < VertexCount; i++)
            {
                ReadColor(loader, c, "009BC3A0");
                target.DiffuseColors[i] = MultiplyIllumination(target.DiffuseColors[i], c);
            }
        }
        else
        {
            target.DiffuseColors = EnbShareBuffer<uint>.MakeZeroed(target.VertexCount);
            for (int i = 0; i < VertexCount; i++)
            {
                ReadColor(loader, c, "009BC3A0");
                target.DiffuseColors[i] = Opaque(c);
            }
        }
        target.DiffuseColorSource[context.CurrentPass] = 1;
        return 0;
    }

    /// <summary>One u32 id into the caller's stack slot; retail ignores a short read, so the bytes not read keep what the
    /// slot held (the previous id of the same call, else 0).</summary>
    private static uint ReadId(EnbChunkLoadClass loader, Span<byte> id)
    {
        loader.Read(id);
        return BinaryPrimitives.ReadUInt32LittleEndian(id);
    }

    /// <summary>The id's entry of a context list. Retail does not look whether the list has it.</summary>
    private static T Entry<T>(in EnbHeapPointerVector<T> list, uint id, string rva) where T : class
    {
        if (id >= (uint)list.Count) EnbChunkLoadClass.Refuse($"id {id} of {list.Count} ({rva})");
        return list[(int)id];
    }

    private static uint Entry(in EnbNext.RetailMath.EnbHeapDynamicVector<uint> list, uint id, string rva)
    {
        if (id >= (uint)list.Count) EnbChunkLoadClass.Refuse($"id {id} of {list.Count} ({rva})");
        return list[(int)id];
    }

    /// <summary>A name on retail's frame: its bytes up to the first 0 (strlen runs on past its buffer), at most to the frame's
    /// end.</summary>
    private static string FrameString(ReadOnlySpan<byte> frame, int at)
    {
        var from = frame[at..];
        int end = from.IndexOf((byte)0);
        return System.Text.Encoding.Latin1.GetString(end < 0 ? from : from[..end]);
    }

    /// <summary>A name in the 0x74-byte 0x1F header (strlen up to the first 0).</summary>
    /// <summary>The name of the model, "container.mesh" ("." 00B6E6D8) or the mesh name alone, from the 0x1F header: its length.</summary>
    public static int FullName(ReadOnlySpan<byte> header, Span<char> into)
    {
        int n = HeaderText(header, 24, into);
        if (n != 0) into[n++] = '.';
        return n + HeaderText(header, 8, into[n..]);
    }

    private static int HeaderText(ReadOnlySpan<byte> header, int at, Span<char> into)
    {
        var from = header[at..];
        int end = from.IndexOf((byte)0);
        return System.Text.Encoding.Latin1.GetChars(end < 0 ? from : from[..end], into);
    }

    /// <summary>009BBEC0 (0x39): the default material, or the context's when the default already has a vertex material
    /// or per-vertex vertex materials for the pass. A 4-byte chunk is one id for the whole pass (00946C80); otherwise one
    /// id a vertex (00946D20). The ids index the context's vertex materials (ctx +0xC8).</summary>
    public int ReadVertexMaterialIds(EnbChunkLoadClass loader, ref EnbMeshLoadContext context)
    {
        int p = context.CurrentPass;
        Span<byte> slot = stackalloc byte[4];
        var target = DefaultMaterial.VertexMaterials[p] is not null || !DefaultMaterial.PolygonVertexMaterials[p].IsNull
            ? context.Material : DefaultMaterial;
        if (loader.CurChunkLength() == 4)
        {
            target.SetVertexMaterial((EnbVertexMaterialClass?)Entry(context.VertexMaterials, ReadId(loader, slot), "009BBEC0"), p);
            return 0;
        }
        for (int i = 0; i < VertexCount; i++)
            target.SetVertexVertexMaterial(i, (EnbVertexMaterialClass?)Entry(context.VertexMaterials, ReadId(loader, slot), "009BBEC0"), p);
        return 0;
    }

    /// <summary>009BBF80 (0x3A): the default material, or the context's when the default's pass shader is not
    /// DAT_00C011F0 (0) or it has per-polygon shaders. A 4-byte chunk is one id (00946D00), else one id a polygon
    /// (00946DF0); the ids index the context's shaders (ctx +0xB0). After each shader on pass 0 with a dest blend and no
    /// alpha test, a model with sort level 0 gets Bits 0x10.</summary>
    public int ReadShaderIds(EnbChunkLoadClass loader, ref EnbMeshLoadContext context)
    {
        int p = context.CurrentPass;
        Span<byte> slot = stackalloc byte[4];
        var target = DefaultMaterial.Shaders[p] != 0 || !DefaultMaterial.PolygonShaders[p].IsNull ? context.Material : DefaultMaterial;
        if (loader.CurChunkLength() == 4)
        {
            uint shader = Entry(context.Shaders, ReadId(loader, slot), "009BBF80");
            target.SetShader(shader, p);
            MarkSorted(shader, p);
            return 0;
        }
        for (int i = 0; i < PolygonCount; i++)
        {
            uint shader = Entry(context.Shaders, ReadId(loader, slot), "009BBF80");
            target.SetPolygonShader(i, shader, p);
            MarkSorted(shader, p);
        }
        return 0;
    }

    private void MarkSorted(uint shader, int pass)
    {
        if (pass == 0 && (shader & 0xE0) != 0 && (shader & 0x40000) == 0 && SortLevel == 0) Bits |= EnbMeshModelBits.Sort;
    }

    /// <summary>009BC810 (0x49 in a stage): the default material, or the context's when the default already has a texture
    /// or per-polygon textures for (pass, stage). A 4-byte chunk is one id (00946CC0), else one id a polygon with
    /// 0xFFFFFFFF skipped (00946EB0); the ids index the context's textures (ctx +0xF8).</summary>
    public int ReadTextureIds(EnbChunkLoadClass loader, ref EnbMeshLoadContext context)
    {
        int p = context.CurrentPass, s = context.CurrentStageCount, slot = p * 2 + s;
        Span<byte> idSlot = stackalloc byte[4];
        var target = DefaultMaterial.Textures[slot] is not null || !DefaultMaterial.PolygonTextures[slot].IsNull
            ? context.Material : DefaultMaterial;
        if (loader.CurChunkLength() == 4)
        {
            target.SetTexture(Entry(context.Textures, ReadId(loader, idSlot), "009BC810"), p, s);
            return 0;
        }
        for (int i = 0; i < PolygonCount; i++)
        {
            uint id = ReadId(loader, idSlot);
            if (id == 0xFFFFFFFF) continue;
            target.SetPolygonTexture(i, Entry(context.Textures, id, "009BC810"), p, s);
        }
        return 0;
    }

    /// <summary>009BC8F0 (0x4A, or 0x05 in a stage): the default material, or the context's when the default already has
    /// a UV set for (pass, stage). n = the chunk length / 8; the context's UV vector through its vt+8 009B9970 (grown only
    /// when n is above its size, nothing copied); with a block, n pairs into it as (u, 1.0 - v) (float 00AE7240); then
    /// the first n installed (00947490; n 0 installs an empty set as retail does).</summary>
    public int ReadStageTexCoords(EnbChunkLoadClass loader, ref EnbMeshLoadContext context)
    {
        int p = context.CurrentPass, s = context.CurrentStageCount;
        var target = DefaultMaterial.UVSetIndex[p * 2 + s] != -1 ? context.Material : DefaultMaterial;
        int n = (int)(loader.CurChunkLength() >> 3);
        if (!loader.CanHold(n, 8)) return 2; // not in retail
        context.UVBuffer.UninitialisedGrow(n);
        var data = context.UVBuffer.Span;
        // local_8 / local_4: the read is not tested, so a short one keeps the previous pair's bytes; before the first,
        // nothing in the call wrote them (0). The chosen material is in the slot before them, local_c.
        Span<byte> uv = stackalloc byte[8];
        for (int i = 0; !data.IsEmpty && i < n; i++)
        {
            loader.Read(uv);
            data[i] = new Vector2(BinaryPrimitives.ReadSingleLittleEndian(uv), 1.0f - BinaryPrimitives.ReadSingleLittleEndian(uv[4..]));
        }
        target.InstallUVArray(p, s, data, n);
        return 0;
    }

    /// <summary>009BBD10 (0x38): the stage count (ctx +0x90) starts at 0; its sub-chunks: 0x39, 0x3A, 0x3B, 0x3C, and 0x48
    /// stages (0x05 / 0x4A UVs, 0x49 texture ids, 0x4B whose length must be PolygonCount * 12 (else 2) and is skipped with
    /// Seek 009D44A0; each stage ends with stage count + 1); a non-zero result returns at once; other ids skipped. Then
    /// the pass (ctx +0x8C) + 1 and 0.</summary>
    public int ReadMaterialPass(EnbChunkLoadClass loader, ref EnbMeshLoadContext context)
    {
        context.CurrentStageCount = 0;
        if (context.CurrentPass >= MostPasses) EnbChunkLoadClass.Refuse("a pass too many");
        while (loader.OpenChunk())
        {
            int result = loader.CurChunkId() switch
            {
                0x39 => ReadVertexMaterialIds(loader, ref context),
                0x3A => ReadShaderIds(loader, ref context),
                0x3B => ReadDiffuseColorChannel(loader, ref context),
                0x3C => ReadIlluminationChannel(loader, ref context),
                0x48 => ReadStage(loader, ref context),
                _ => 0,
            };
            if (result != 0) return result;
            loader.CloseChunk();
        }
        context.CurrentPass++;
        return 0;
    }

    // What a material description has room for: four passes of two stages each.
    private const int MostPasses = 4, MostStages = 2;

    private int ReadStage(EnbChunkLoadClass loader, ref EnbMeshLoadContext context)
    {
        if (context.CurrentStageCount >= MostStages) EnbChunkLoadClass.Refuse("a stage too many");
        while (loader.OpenChunk())
        {
            uint id = loader.CurChunkId();
            int result = 0;
            if (id is 0x05 or 0x4A) result = ReadStageTexCoords(loader, ref context);
            else if (id == 0x49) result = ReadTextureIds(loader, ref context);
            else if (id == 0x4B)
            {
                int length = (int)loader.CurChunkLength();
                if (length != PolygonCount * 12) return 2;
                loader.Seek(length);
            }
            if (result != 0) return result;
            loader.CloseChunk();
        }
        context.CurrentStageCount++;
        return 0;
    }

    /// <summary>DAT_00AE8BB4 (float bits 0x3B808081): 1/255.</summary>
    private static readonly float ColorScale = BitConverter.Int32BitsToSingle(0x3B808081);

    /// <summary>009BC54B..009BC6CF: an existing DCG word times the file's DIG bytes {b0, b1, b2} (b3 unused). Each x87
    /// step rounds to float (precision control 24 bit, the Direct3D 8 default): the old channels times 1/255, each times
    /// its file byte and 1/255 again (alpha stays the old one's); then under RC = chop each channel is the truncation of
    /// its value times 255 (exact in double).</summary>
    public static uint MultiplyIllumination(uint old, ReadOnlySpan<byte> dig)
    {
        float k = ColorScale;
        float ak = (float)(old >> 24) * k;
        float rk = (float)((old >> 16) & 0xFF) * k;
        float gk = (float)((old >> 8) & 0xFF) * k;
        float bk = (float)(old & 0xFF) * k;
        float r = ((float)dig[0] * rk) * k;
        float g = ((float)dig[1] * gk) * k;
        float b = ((float)dig[2] * bk) * k;
        static uint Chop(float x) => (uint)(int)Math.Truncate((double)x * 255.0);
        return Chop(ak) << 24 | Chop(r) << 16 | Chop(g) << 8 | Chop(b);
    }

    /// <summary>Case 0x29 of 009BAD80 and of 009BC9F0 (the same code): for each of the context's shader count (ctx[0x20],
    /// from the 0x28 material info) a 16-byte W3dShaderStruct (fewer -> 2), converted (009957E0) from the word
    /// InitializeLineRenderableMaterial 0046C620 sets, 0x8441B, and appended to the context (009BD9F0); 0.</summary>
    public int ReadShaders(EnbChunkLoadClass loader, ref EnbMeshLoadContext context)
    {
        Span<byte> raw = stackalloc byte[16];
        for (uint i = 0; i < (uint)context.ShaderCount; i++)
        {
            if (loader.Read(raw) != 16) return 2;
            context.AddShader(EnbW3DUtil.ConvertShader(raw, 0x8441B));
        }
        return 0;
    }

    /// <summary>009BC9F0: only for the context's prelit chunk id, its sub-chunks (0x28, 0x29, 0x2A, 0x30, 0x38), others
    /// skipped; a non-zero result returns at once after the chunk is closed.</summary>
    public int ReadPrelit(EnbChunkLoadClass loader, ref EnbMeshLoadContext context)
    {
        if (loader.CurChunkId() != context.PrelitChunkId) return 0;
        while (loader.OpenChunk())
        {
            uint id = loader.CurChunkId();
            int result = id switch
            {
                0x28 => ReadMaterialInfo(loader, ref context),
                0x29 => ReadShaders(loader, ref context),
                0x2A => ReadVertexMaterials(loader, ref context),
                0x30 => ReadTextures(loader, ref context),
                0x38 => ReadMaterialPass(loader, ref context),
                _ => 0,
            };
            loader.CloseChunk();
            if (result != 0) return result;
        }
        return 0;
    }

    /// <summary>The retail global DAT_00BFAE51: 0 in the image, set to 1 by RunClient (005270F5); the client's owner sets it
    /// the same way.</summary>
    public static bool ShaderSortLevels;

    /// <summary>009BCC40, in its order: (1) Bits 0x400 with an AABTree (+0x70) releases it (not ported, nothing to do);
    /// (2) Bits 0x100: on the default (+0x74) and, when set, the alternate (+0x78) material, for each pass below its
    /// PassCount the whole-pass shader (+0x94 + p*4) and every per-polygon shader (+0xE4 + p*4) lose 0x80000; (3) the asset
    /// manager byte +0x4075 (AssetManagerCollapse) runs 009BCE00; (4) Bits 0x10, SortLevel
    /// (+0x1C) 0 and ShaderSortLevels: on the current material (+0x7C) the sort classes of pass 0 as bits (per-polygon shaders when set,
    /// else the pass-0 shader via 00813880); mask 1 -> 0; else m = the OR of PassShaderClassMask (009BD140) over the passes:
    /// 3 -> 0, 4 -> 10, 8 -> 15, other -> 20; (5) DAT_00BFAE52 (PriGradientFix) runs 009BD3A0.</summary>
    public void PostLoad()
    {
        if ((Bits & EnbMeshModelBits.Skin) != 0) ReleaseTree();
        if ((Bits & (EnbMeshModelBits)0x100) != 0)
        {
            ClearShaderBit(DefaultMaterial);
            if (!AlternateMaterial.IsNull) ClearShaderBit(AlternateMaterial);
        }
        if (AssetManagerCollapse) CollapseTwoPassDetail();
        if ((Bits & EnbMeshModelBits.Sort) != 0 && SortLevel == 0 && ShaderSortLevels) SetStaticSortLevel();
        if (PriGradientFix) ApplyPriGradientFix();
    }

    /// <summary>+0x4075: 0 after 0091C2C0; 006F5140 / 006FCB70 set it to 1 before and after the first base-asset create and
    /// nothing clears it, so it is 1 for every model loaded after that; the port starts at 1 (the window before the first
    /// base asset is not modelled; a test of it sets false).</summary>
    public static bool AssetManagerCollapse = true;

    /// <summary>DAT_00BFAE52: written 0 by RunClient (005270FC).</summary>
    public static bool PriGradientFix;

    private void SetStaticSortLevel()
    {
        int mask = 0;
        var perPolygon = CurrentMaterial.PolygonShaders[0];
        if (!perPolygon.IsNull)
            foreach (uint shader in perPolygon) mask |= 1 << ShaderSortClass(shader);
        else
            mask = 1 << ShaderSortClass(CurrentMaterial.Shaders[0]);
        if (mask == 1)
        {
            SortLevel = 0;
            return;
        }
        int m = 0;
        for (int p = 0; p < CurrentMaterial.PassCount; p++) m |= PassShaderClassMask(p);
        SortLevel = m switch { 3 => 0, 4 => 10, 8 => 15, _ => 20 };
    }

    /// <summary>009BCE00 on the default material (+0x74). With two passes and no per-polygon shaders (+0xE4 / +0xE8):
    /// case A (pass 0 opaque PriGradient-1 detail base, pass 1 alpha-test modulate) collapses the detail: shader bit
    /// edits, texture slot 0 = slot 2, per-polygon slot 0 textures from slot 2 when only slot 2 has them, and stage 0's UV
    /// source taken from pass 1's first per-vertex material (else 0: retail discards 0092F140's result on +0xA8) written
    /// into pass 0's per-vertex materials or its whole-pass material; case B swaps bits 0x100 / 0x200. Otherwise every
    /// pass shader and per-polygon shader below the pass count goes through 0093B3C0.</summary>
    public void CollapseTwoPassDetail()
    {
        var mi = DefaultMaterial;
        if (mi.PassCount == 2 && mi.PolygonShaders[0].IsNull && mi.PolygonShaders[1].IsNull)
        {
            uint s0 = mi.Shaders[0], s1 = mi.Shaders[1];
            if ((s0 & 0x10000) == 0 && (s0 & 0xC000) == 0x4000 && (s0 & 0xE0) == 0 && (s0 & 0x1C00) == 0x400 && (s0 & 0x2000) == 0
                && (s1 & 0x10000) != 0 && (s1 & 0xC000) == 0x8000 && (s1 & 0xE0) == 0x40)
            {
                s0 |= 0x10000;
                s1 = (s1 & ~0xC0u) | 0x20;
                s0 = (s0 & ~0x200u) | 0x100;
                s1 = (s1 & ~0x100u) | 0x200;
                mi.Shaders[0] = s0;
                mi.Shaders[1] = s1;
                mi.Textures.Set(0, mi.Textures[2]);
                var detail = mi.PolygonTextures[2];
                if (!detail.IsNull && mi.PolygonTextures[0].IsNull)
                {
                    var perPolygon = new EnbRefPointerArray<EnbTextureClass>(PolygonCount);
                    mi.PolygonTextures[0] = perPolygon;
                    for (int i = 0; i < PolygonCount; i++) perPolygon.Set(i, detail[i]);
                }
                int u = 0;
                var passOne = mi.PolygonVertexMaterials[1];
                if (!passOne.IsNull) u = passOne[0]!.UVSources[0];
                var passZero = mi.PolygonVertexMaterials[0];
                if (!passZero.IsNull)
                {
                    for (int i = 0; i < VertexCount; i++) passZero[i]!.SetUVSource(0, u);
                }
                else
                {
                    mi.VertexMaterials[0]!.SetUVSource(0, u);
                }
                return;
            }
            if ((s0 & 0xC000) == 0x4000 && (s0 & 0xE0) == 0 && (s1 & 0xC000) == 0x4000 && ((s1 & 0xE0) == 0x80 || (s1 & 0xE0) == 0xA0))
            {
                mi.Shaders[0] = (s0 & ~0x100u) | 0x200;
                mi.Shaders[1] = (s1 & ~0x200u) | 0x100;
                return;
            }
        }
        for (int p = 0; p < mi.PassCount; p++)
        {
            mi.Shaders[p] = FogShader(mi.Shaders[p]);
            var perPolygon = mi.PolygonShaders[p];
            if (!perPolygon.IsNull)
                for (int i = 0; i < perPolygon.Length; i++) perPolygon[i] = FogShader(perPolygon[i]);
        }
    }

    /// <summary>0093B3C0 (the model name it is passed is not read): by the depth-compare field (bits 14..15) and the dest
    /// blend (bits 5..7) the fog bits 0x100 / 0x200 are set for the blend.</summary>
    public static uint FogShader(uint w)
    {
        uint blend = (w >> 5) & 7;
        switch ((w >> 14) & 3)
        {
            case 0:
                return blend == 2 ? w | 0x300 : w;
            case 1:
                if (blend == 0) return (w & ~0x200u) | 0x100;
                return blend is 1 or 3 ? (w & ~0x100u) | 0x200 : w;
            case 2:
                return blend == 5 ? (w & ~0x200u) | 0x100 : w;
            default:
                return blend == 4 ? (w & ~0x200u) | 0x100 : w;
        }
    }

    /// <summary>009BD3A0 on the current material (+0x7C): for each pass below its count, a pass shader with PriGradient 1
    /// ((w &amp; 0x1C00) == 0x400) becomes (w &amp; ~0x800) | 0x1400 (setter 00497350 / 00946D00); with a per-polygon array the
    /// same for each polygon's shader (00946FD0, setter 008138B0 / 00946DF0).</summary>
    public void ApplyPriGradientFix()
    {
        var material = CurrentMaterial;
        for (int p = 0; p < material.PassCount; p++)
        {
            if ((material.Shaders[p] & 0x1C00) == 0x400) material.Shaders[p] = (material.Shaders[p] & ~0x800u) | 0x1400;
            var perPolygon = material.PolygonShaders[p];
            if (!perPolygon.IsNull)
                for (int i = 0; i < PolygonCount; i++)
                {
                    uint w = material.GetShader(i, p);
                    if ((w & 0x1C00) == 0x400) perPolygon[i] = (w & ~0x800u) | 0x1400;
                }
        }
    }

    private static void ClearShaderBit(EnbMaterialDescription material)
    {
        for (int p = 0; p < material.PassCount; p++)
        {
            material.Shaders[p] &= ~0x80000u;
            var perPolygon = material.PolygonShaders[p];
            if (!perPolygon.IsNull)
                for (int i = 0; i < perPolygon.Length; i++) perPolygon[i] &= ~0x80000u;
        }
    }

    /// <summary>0092D360 (chunk 0x22): ShadeIndices (+0x3C, vt 00B10DA4) made when null; per vertex 4 bytes. 2 on the first
    /// short read.</summary>
    public int ReadShadeIndices(EnbChunkLoadClass loader)
    {
        if (ShadeIndices.IsNull) ShadeIndices = EnbShareBuffer<uint>.MakeZeroed(VertexCount);
        Span<byte> index = stackalloc byte[4];
        for (int i = 0; i < VertexCount; i++)
        {
            if (loader.Read(index) != 4) return 2;
            ShadeIndices[i] = BinaryPrimitives.ReadUInt32LittleEndian(index);
            if (ShadeIndices[i] >= (uint)VertexCount) EnbChunkLoadClass.Refuse($"shade index {ShadeIndices[i]} of {VertexCount}");
        }
        return 0;
    }

    /// <summary>009BD480, in its order: a non-empty context material (00946C00) makes the alternate +0x78 (009461A0) from
    /// the default +0x74 and it (009467E0), the current one unchanged; both are baked (009475E0) with lighting = Bits
    /// (+0x18) lacks 0x2000; the context's textures (+0xF8) go to MaterialInfo (+0x80) through 00951D50 and its vertex
    /// materials (+0xC4) to MaterialInfo's vertex material vector, each referenced (+4 + 1) when set.</summary>
    public void InstallMaterials(ref EnbMeshLoadContext context)
    {
        if (!context.Material.IsEmpty())
        {
            AlternateMaterial = new EnbMaterialDescription();
            AlternateMaterial.InitAlternate(DefaultMaterial, context.Material);
        }
        bool lighting = ((uint)Bits & 0x2000) == 0;
        DefaultMaterial.PostLoadProcess(lighting);
        if (!AlternateMaterial.IsNull) AlternateMaterial.PostLoadProcess(lighting);
        for (int i = 0; i < context.Textures.Count; i++) MaterialInfo.AddTexture(context.Textures[i]);
        for (int i = 0; i < context.VertexMaterials.Count; i++)
        {
            var vertexMaterial = context.VertexMaterials[i];
            vertexMaterial?.AddRef();
            MaterialInfo.VertexMaterials.Add(vertexMaterial!);
        }
    }

    /// <summary>EnbMeshModelResetGeometry 009586B0, in its order: the seam storage +0x9C freed (00959DB0; not modelled);
    /// GeometryReset; EnbMeshRendererUnregisterModel 0097ABA0 (<see cref="UnregisterFromRenderer"/>); MaterialInfo.Reset() (00951E20 on +0x80);
    /// DefaultMaterial.Reset(polygonCount, vertexCount, passCount) (009466C0); the alternate +0x78 freed (00946690 +
    /// free); CurrentMaterial (+0x7C) = DefaultMaterial. Registered (+0xA0) is not touched.</summary>
    public void ResetGeometry(int polygonCount, int vertexCount, int passCount)
    {
        GeometryReset(polygonCount, vertexCount);
        UnregisterFromRenderer();
        MaterialInfo.Reset();
        DefaultMaterial.Reset(polygonCount, vertexCount, passCount);
        if (!AlternateMaterial.IsNull) AlternateMaterial.Destroy();
        AlternateMaterial = default;
        CurrentMaterial = DefaultMaterial;
    }

    /// <summary>EnbMeshModelComputeFVF 00978820. <paramref name="triangleSorting"/> is the global EnbTriangleSortingEnabled
    /// (00BB9644), passed by the caller. A sorted model (Bits 0x10) with sorting on takes the sorting FVF 0x252. Otherwise
    /// XYZ (2), the current material's leading UV arrays as TEXn (n &lt;&lt; 8, up to the first missing one), DIFFUSE 0x40 and
    /// SPECULAR 0x80 when their colour arrays are present, and NORMAL 0x10 when 00959940 says so (<see cref="HasNormals"/>).
    /// DAT_00C0063C, the caps byte +0xDF and DAT_00BB965C are read from <paramref name="dx8"/> and
    /// <paramref name="dat00BB965C"/>.</summary>
    public static uint ComputeFvf(EnbMeshModelClass model, bool triangleSorting, EnbDX8Wrapper dx8, uint dat00BB965C)
    {
        if ((model.Bits & EnbMeshModelBits.Sort) != 0 && triangleSorting) return 0x252;
        uint fvf = 2;
        var material = model.CurrentMaterial;
        int sets = 0;
        while (sets < material.UVArrays.Length && !material.UVArrays[sets].IsNull) sets++;
        if (!material.DiffuseColors.IsNull) fvf |= 0x40;
        if (!material.SpecularColors.IsNull) fvf |= 0x80;
        fvf |= (uint)sets << 8;
        if (HasNormals(model, dx8, dat00BB965C)) fvf |= 0x10;
        return fvf;
    }

    /// <summary>00959940(model) (fastcall): Bits (+0x18) &amp; 0xE000 clear -&gt; true; else 00948620 on the material
    /// description +0x7C (<see cref="EnbMaterialDescription.MappersNeedNormals"/>), the device flag DAT_00C0063C and
    /// the caps +0xDF read only in that order.</summary>
    public static bool HasNormals(EnbMeshModelClass model, EnbDX8Wrapper dx8, uint dat00BB965C)
    {
        if (((uint)model.Bits & 0xE000) == 0) return true;
        bool device = dx8.DeviceCreated;
        return model.CurrentMaterial.MappersNeedNormals(device, device && dx8.Caps!.NPatches, dat00BB965C);
    }

    /// <summary>EnbMeshModelRegisterForRendering 00958750: the model is marked registered (+0xA0) and given to the mesh
    /// renderer (0097AC10). The seam storage (+0x9C) is not modelled.</summary>
    public void RegisterForRendering(EnbMeshRenderer renderer)
    {
        Registered = true;
        renderer.RegisterModel(this);
    }

    /// <summary>vt+4 00958420 over 00958510: the renderer unregister 0097ABA0, ResetGeometry(0, 0, 0) (009586B0);
    /// MaterialInfo (+0x80) released; the default (+0x74) and alternate (+0x78) descriptions emptied (00946690) and freed;
    /// the +0x84 list's remaining nodes popped (009D1430; the records are not deleted here) and the list finished
    /// (009D0FE0); then 0092A410: the geometry reset (0092A450 with 0, 0) and the node +8 unlinked.</summary>
    protected override void Destruct()
    {
        UnregisterFromRenderer();
        ResetGeometry(0, 0, 0);
        MaterialInfo.ReleaseRef();
        DefaultMaterial.Destroy();
        if (!AlternateMaterial.IsNull) AlternateMaterial.Destroy();
        DefaultMaterial = AlternateMaterial = CurrentMaterial = default;
        if (RangeRecords != null)
        {
            EnbHeapMultiList.Destruct(RangeRecords);
            EnbRetailHeap.FreeMemory(RangeRecords);
            RangeRecords = null;
        }
        GeometryReset(0, 0);
        EnbMultiListObject.UnlinkAll(this);
        FreeGeometry();
    }

    /// <summary>EnbMeshModelReplaceTexture 009587E0(old, new): for stage 0 then 1, for each pass of the current description
    /// (+0x7C, its count re-read each pass): without a per-polygon array for the stage (+0xB4 + (pass*2+stage)*4) the
    /// whole-pass texture (+0x74 + ...) when it is the old one gets the new one (00946CC0); with one, every polygon (+0x24)
    /// whose texture (00947090) is the old one gets the new one (00946EB0). Then, when the model has range records (+0x84
    /// not empty), the first record's category's container (+0xC, then +0x34) gets EnbFVFContainerReplaceModelTexture
    /// 00978170(this model's list, old, new, pass, stage).</summary>
    public void ReplaceTexture(EnbTextureClass? oldTexture, EnbTextureClass? newTexture)
    {
        for (int stage = 0; stage < 2; stage++)
        {
            for (int pass = 0; pass < CurrentMaterial.PassCount; pass++)
            {
                var material = CurrentMaterial;
                if (material.PolygonTextures[pass * 2 + stage].IsNull)
                {
                    if (ReferenceEquals(material.Textures[pass * 2 + stage], oldTexture)) material.SetTexture(newTexture, pass, stage);
                }
                else
                {
                    for (int polygon = 0; polygon < PolygonCount; polygon++)
                        if (ReferenceEquals(CurrentMaterial.GetTexture(polygon, pass, stage), oldTexture))
                            CurrentMaterial.SetPolygonTexture(polygon, newTexture, pass, stage);
                }
                if (HasRangeRecords)
                {
                    var container = FirstRange->Category->Container;
                    if (container is not null)
                        container.ReplaceModelTexture(this, oldTexture, newTexture, pass, stage,
                            EnbWW3D.MeshRenderer!);
                }
            }
        }
    }

    /// <summary>EnbMeshRendererUnregisterModel 0097ABA0: while the +0x84 list pops an entry (009D1430), that entry gets
    /// deleted (vt+0(1) = 009C4880: its category's 00977830, then 009D0F50); the model unlinked from
    /// EnbRegisteredMeshModels (009D13A0); the seam storage +0x9C freed (00959DB0; not modelled). The renderer is the
    /// global one (EnbWW3D.MeshRenderer), which every model with records registered with.</summary>
    public void UnregisterFromRenderer()
    {
        if (!HasRangeRecords) return;
        var renderer = EnbWW3D.MeshRenderer!;
        DeleteRangeRecords(renderer);
        renderer.RegisteredModels.Remove(this);
    }
}
