using System.Buffers.Binary;
using System.Numerics;

namespace EnbNext.RetailRender;

/// <summary>SkinDecalMeshClass (009B8180, vtable 00B143EC, 0x84 bytes). After the shared head (<see
/// cref="EnbDecalMeshClass"/>) seven SimpleDynVecClass members, each count written 0 by the constructor: +0x14 the
/// triangles (vtable 00B143B0, count +0x20), +0x24 the skin vertex indices (vtable 00B11174, count +0x30, the vertex
/// count), +0x34 the per-triangle shaders (00B143A4, count +0x40), +0x44 the per-triangle textures (00B14398, count
/// +0x50), +0x54 the per-vertex materials (00B1438C, count +0x60), +0x64 the vertex UVs (00B14380, count +0x70), +0x74
/// the decal entries (009BA540 with 0, vtable 00B14408, count +0x80). Vtable: vt+0 0045CC10, vt+4 009B8250, vt+8 Render
/// 009B8470, vt+0x0C Add_Decal 009B8A10, vt+0x10 Delete_Decal 009B8D90, vt+0x14 009B8230, vt+0x18 009B8240.</summary>
public sealed unsafe class EnbSkinDecalMeshClass : EnbDecalMeshClass
{
    /// <summary>+0x14 (vtable 00B143B0).</summary>
    public EnbHeapSimpleDynVec<EnbDecalTriangle> Triangles;
    /// <summary>+0x24 (vtable 00B11174): per decal vertex, the skin vertex it follows.</summary>
    public EnbHeapSimpleDynVec<int> VertexIndices;
    /// <summary>+0x34 (vtable 00B143A4).</summary>
    public EnbHeapSimpleDynVec<uint> Shaders;
    /// <summary>+0x44 (vtable 00B14398).</summary>
    public readonly EnbSimpleDynVecClass<EnbTextureClass?> Textures = new();
    /// <summary>+0x54 (vtable 00B1438C).</summary>
    public readonly EnbSimpleDynVecClass<EnbVertexMaterialClass?> Materials = new();
    /// <summary>+0x64 (vtable 00B14380).</summary>
    public EnbHeapSimpleDynVec<Vector2> UVs;
    /// <summary>+0x74 (vtable 00B14408).</summary>
    public EnbHeapSimpleDynVec<EnbDecalEntry> Decals;

    /// <summary>009B8180(parent, system): +0x04 = 1, +0x08 = parent, +0x0C = system; the seven members built empty (the
    /// last through 009BA540 with 0) and their counts 0.</summary>
    public EnbSkinDecalMeshClass(EnbMeshClass? parent, IEnbDecalSystem? decalSystem) : base(parent, decalSystem)
    {
    }

    /// <summary>vt+0x14 = 009B8230: +0x80.</summary>
    public override int DecalCount() => Decals.Count;

    /// <summary>vt+0x18 = 009B8240(i): the dword at +0x78 + i * 0xC.</summary>
    public override uint GetDecalId(int index) => Decals[index].DecalId;

    /// <summary>DAT_00C0CBDC / DAT_00C0CBE0: the deformed positions scratch of 009B8470 and its capacity.</summary>
    public static EnbHeapSimpleVec<Vector3> DeformedPositions;
    /// <summary>DAT_00C0CBCC / DAT_00C0CBD0: the deformed normals scratch of 009B8470 and its capacity.</summary>
    public static EnbHeapSimpleVec<Vector3> DeformedNormals;

    /// <summary>The vertex fill of 009B8470 (FVF 0x252, stride 0x2C), for each of the +0x30 decal vertices with v its skin
    /// vertex (+0x28[i]): +0 the deformed position v, +0xC the deformed normal v, +0x18 0xFFFFFFFF, +0x1C / +0x20 the UV
    /// (+0x68[i]), +0x24 and +0x28 0.</summary>
    public void WriteVertices(Span<byte> dest, ReadOnlySpan<Vector3> positions, ReadOnlySpan<Vector3> normals)
    {
        for (int i = 0; i < VertexIndices.Count; i++)
        {
            var at = dest.Slice(i * 0x2C, 0x2C);
            int v = VertexIndices[i];
            var p = positions[v];
            var n = normals[v];
            var uv = UVs[i];
            BinaryPrimitives.WriteSingleLittleEndian(at, p.X);
            BinaryPrimitives.WriteSingleLittleEndian(at[4..], p.Y);
            BinaryPrimitives.WriteSingleLittleEndian(at[8..], p.Z);
            BinaryPrimitives.WriteSingleLittleEndian(at[0xC..], n.X);
            BinaryPrimitives.WriteSingleLittleEndian(at[0x10..], n.Y);
            BinaryPrimitives.WriteSingleLittleEndian(at[0x14..], n.Z);
            BinaryPrimitives.WriteUInt32LittleEndian(at[0x18..], 0xFFFFFFFFu);
            BinaryPrimitives.WriteSingleLittleEndian(at[0x1C..], uv.X);
            BinaryPrimitives.WriteSingleLittleEndian(at[0x20..], uv.Y);
            BinaryPrimitives.WriteUInt32LittleEndian(at[0x24..], 0u);
            BinaryPrimitives.WriteUInt32LittleEndian(at[0x28..], 0u);
        }
    }

    /// <summary>The index fill of 009B8470: each of the +0x20 triangles' three indices in order.</summary>
    public void WriteIndices(Span<ushort> dest)
    {
        for (int i = 0; i < Triangles.Count; i++)
        {
            var t = Triangles[i];
            dest[i * 3] = t.I;
            dest[i * 3 + 1] = t.J;
            dest[i * 3 + 2] = t.K;
        }
    }

    /// <summary>009B88F0(first): the rigid 009B7130's shape on the skin members: the texture of triangle first
    /// (+0x48[first]) on stage 0 (0x40), the material of its first vertex (+0x58[triangle.I]) (0x4000), its shader
    /// (+0x38[first]) (0x8000, or always with 00BBB034). Then from first on, the first triangle whose texture, shader or
    /// material differs from those at first, or the count (+0x20); the material compare is +0x58 at the triangle index,
    /// as retail reads it.</summary>
    public int ApplyRunState(EnbDX8Wrapper dx8, int first)
    {
        dx8.SetTexture(0, Textures[first]);
        dx8.SetMaterial(Materials[Triangles[first].I]);
        dx8.SetShader(Shaders[first]);
        int i = first;
        while (i < Triangles.Count)
        {
            if (!ReferenceEquals(Textures[i], Textures[first])) break;
            if (Shaders[i] != Shaders[first]) break;
            if (!ReferenceEquals(Materials[i], Materials[first])) break;
            i++;
        }
        return i;
    }

    /// <summary>vt+0x08 = 009B8470: only with decals (+0x80), the decal switch 00BB9645 and the parent's model (+0x8C)
    /// without Bits 0x10. The world cache 00BFFE4C gets the identity DAT_00BF9330 (rows into columns; dirty &amp; ~0x40000
    /// | 1). The two scratch arrays (00C0CBDC positions, 00C0CBCC normals) grown to the model's vertex count (+0x28) and
    /// filled by the parent's 0093EF80. A dynamic VB (type 2, FVF 0x252, (short)+0x30) locked and filled (<see
    /// cref="WriteVertices"/>), unlocked; a dynamic IB (type 2, (short)+0x20 * 3) locked and filled (<see
    /// cref="WriteIndices"/>), unlocked. Then per run (009B88F0 from the run's first triangle): 00924FF0(IB, 0),
    /// 00924F60(VB), EnbDX8DrawTriangleList 00925460(first * 3, end - first, the first triangle's I, the last triangle's K
    /// + 1 - that I; 16-bit). The IB retired, then the VB.</summary>
    public override void Render(EnbMeshRenderer renderer)
    {
        if (Decals.Count == 0 || !renderer.DecalsEnabled) return;
        var parent = Parent!;
        var model = parent.Model!;
        if ((model.Bits & EnbMeshModelBits.Sort) != 0) return;
        var dx8 = renderer.Dx8;
        dx8.SetWorldTransform(EnbTextureCategory.ToD3D(EnbMatrix3D.Identity));
        DeformedPositions.UninitialisedGrow(model.VertexCount);
        DeformedNormals.UninitialisedGrow(model.VertexCount);
        parent.DeformUsingParentHierarchy(DeformedPositions.Span, DeformedNormals.Span);
        var vb = new EnbDynamicVBAccess(dx8, 2, 0x252, unchecked((ushort)VertexIndices.Count));
        WriteVertices(vb.Lock(), DeformedPositions.Span, DeformedNormals.Span);
        vb.Unlock();
        var ib = new EnbDynamicIBAccess(dx8, 2, unchecked((ushort)(short)(Triangles.Count * 3)));
        WriteIndices(ib.Lock());
        ib.Unlock();
        int first = 0;
        while (first < Triangles.Count)
        {
            int end = ApplyRunState(dx8, first);
            dx8.SetDynamicIndexBuffer(ib, 0);
            dx8.SetDynamicVertexBuffer(vb);
            ushort low = Triangles[first].I;
            ushort span = unchecked((ushort)(Triangles[end - 1].K + (1 - low)));
            dx8.DrawTriangleList(first * 3, end - first, low, span);
            first = end;
        }
        ib.Retire();
        vb.Retire();
    }

    /// <summary>vt+0x0C = Add_Decal 009B8A10(generator, box, faces, positions), in its order. No faces: false. The first
    /// triangle (+0x20) and first vertex (+0x30), 16-bit; the generator's id (+0xD0); the parent model's triangle indices
    /// (+0x2C); the generator's material pass (+0xDC) referenced; 00981490 with the identity DAT_00BF9330 (the positions
    /// are already in world space). Per face, with v the vertex count before the loop plus 3 per face (16-bit): the
    /// triangle (v, v + 1, v + 2), the pass shader (+0x28) and its stage-0 texture (0092E890, referenced), each grown at
    /// capacity with the minimum the triangle count + the face count (009BA220 / 009BA290 / 009BA2C0). Then per face its
    /// model triangle's three indices in order: the index appended to the skin vertex indices (minimum the vertex count + 3
    /// * the face count, 009BA4F0), the pass's vertex material (0092E8C0, referenced; 009BA370, the same minimum) and the
    /// UV (x, y of 00965250 on the deformed position of the index just stored; the inline growth, vt+4). The entry {id,
    /// first vertex, the vertex count since, first triangle, the triangle count since} appended (the inline growth), the
    /// pass released, the parent put on the generator's mesh list (00981450). True: unlike the rigid 009B7250 there is no
    /// clip, no facing test and no offset.</summary>
    public override bool AddDecal(EnbDecalGeneratorClass generator, in EnbOBBoxClass box, EnbProjectedFaceList faces, EnbDX8Wrapper dx8,
        ReadOnlySpan<Vector3> skinPositions = default)
    {
        if (faces.Count == 0) return false;
        short firstTriangle = unchecked((short)Triangles.Count);
        short firstVertex = unchecked((short)VertexIndices.Count);
        uint decalId = generator.DecalId;
        var parent = Parent!;
        Span<ushort> tris = parent.Model!.PolygonIndices;
        var pass = generator.MaterialPass!;
        pass.AddRef();
        generator.SetMeshTransform(EnbMatrix3D.Identity, dx8);
        int v = VertexIndices.Count;
        int minimum = Triangles.Count + faces.Count;
        for (int f = 0; f < faces.Count; f++)
        {
            ushort s = unchecked((ushort)v);
            Triangles.Add(new EnbDecalTriangle(s, unchecked((ushort)(s + 1)), unchecked((ushort)(s + 2))), minimum);
            Shaders.Add(pass.Shader, minimum, &EnbShaderSlot.Construct);
            Textures.Add(pass.GetTexture(0), minimum);
            v += 3;
        }
        minimum = faces.Count * 3 + VertexIndices.Count;
        for (int f = 0; f < faces.Count; f++)
        {
            int face = faces.Data[f];
            for (int k = 0; k < 3; k++)
            {
                VertexIndices.Add(tris[face * 3 + k], minimum);
                Materials.Add(pass.GetMaterial(), minimum);
                var uvw = generator.ComputeTextureCoordinate(skinPositions[VertexIndices[VertexIndices.Count - 1]]);
                UVs.Add(new Vector2(uvw.X, uvw.Y));
            }
        }
        Decals.Add(new EnbDecalEntry
        {
            DecalId = decalId,
            VertexStart = unchecked((ushort)firstVertex),
            VertexCount = unchecked((ushort)((short)VertexIndices.Count - firstVertex)),
            TriangleStart = unchecked((ushort)firstTriangle),
            TriangleCount = unchecked((ushort)((short)Triangles.Count - firstTriangle)),
        });
        pass.ReleaseRef();
        generator.AddMesh(parent);
        return true;
    }

    /// <summary>vt+0x10 = 009B8D90(id): the first entry with that id (none: false). Its triangles removed from +0x14
    /// (009BA250 shrink), its vertices from the skin vertex indices +0x24 (009BA520) and the UVs +0x64 (009BA440); every
    /// remaining triangle index above the entry's first vertex (unsigned 16-bit) lowered by its vertex count. The
    /// textures +0x48 released and cleared from the first triangle while below the triangle COUNT, and the materials
    /// +0x58 from the first vertex while below the vertex count (retail's bounds, as the rigid 009B7BF0 has them). The
    /// shaders +0x34, the textures +0x44 (the triangle range) and the materials +0x54 (the vertex range) removed, each
    /// shrunk inline. Each later entry's first triangle and first vertex lowered (16-bit); the entry removed, the
    /// entries shrunk. True.</summary>
    public override bool DeleteDecal(uint decalId)
    {
        int index = 0;
        if (Decals.Count <= 0) return false;
        while (Decals[index].DecalId != decalId)
        {
            index++;
            if (Decals.Count <= index) return false;
        }
        ref var e = ref Decals[index];
        Triangles.RemoveRange(e.TriangleStart, e.TriangleCount);
        Triangles.Shrink();
        VertexIndices.RemoveRange(e.VertexStart, e.VertexCount);
        VertexIndices.Shrink();
        UVs.RemoveRange(e.VertexStart, e.VertexCount);
        UVs.Shrink();
        for (int i = 0; i < Triangles.Count; i++)
        {
            ref var t = ref Triangles[i];
            if (e.VertexStart < t.I) t.I = unchecked((ushort)(t.I - e.VertexCount));
            if (e.VertexStart < t.J) t.J = unchecked((ushort)(t.J - e.VertexCount));
            if (e.VertexStart < t.K) t.K = unchecked((ushort)(t.K - e.VertexCount));
        }
        for (int i = e.TriangleStart; i < e.TriangleCount; i++)
        {
            Textures[i]?.ReleaseRef();
            Textures[i] = null;
        }
        for (int i = e.VertexStart; i < e.VertexCount; i++)
        {
            Materials[i]?.ReleaseRef();
            Materials[i] = null;
        }
        Shaders.RemoveRange(e.TriangleStart, e.TriangleCount);
        Shaders.Shrink(&EnbShaderSlot.Construct);
        Textures.RemoveRange(e.TriangleStart, e.TriangleCount);
        Textures.Shrink();
        Materials.RemoveRange(e.VertexStart, e.VertexCount);
        Materials.Shrink();
        for (int j = index + 1; j < Decals.Count; j++)
        {
            ref var later = ref Decals[j];
            later.TriangleStart = unchecked((ushort)(later.TriangleStart - e.TriangleCount));
            later.VertexStart = unchecked((ushort)(later.VertexStart - e.VertexCount));
        }
        Decals.RemoveRange(index, 1);
        Decals.Shrink();
        return true;
    }

    /// <summary>009B8270 (vt+4 009B8250 runs it, then FreeMemory with bit 0): each decal entry (count +0x80) handed back
    /// to the system (vt+0x0C(id, this)); each triangle's texture (+0x48, count +0x20) released and cleared; each
    /// vertex's material (+0x58, count +0x30) released and cleared; then the members freed from the last to the first
    /// (+0x74, +0x64, +0x54, +0x44, +0x34, +0x24 with 009B9C10, +0x14 with 009B91D0).</summary>
    protected override void Destruct()
    {
        for (int i = 0; i < Decals.Count; i++) DecalSystem!.DecalRemoved(Decals[i].DecalId, this);
        for (int i = 0; i < Triangles.Count; i++)
        {
            Textures[i]?.ReleaseRef();
            Textures[i] = null;
        }
        for (int i = 0; i < VertexIndices.Count; i++)
        {
            Materials[i]?.ReleaseRef();
            Materials[i] = null;
        }
        Decals.Free();
        UVs.Free();
        Materials.Free();
        Textures.Free();
        Shaders.Free();
        VertexIndices.Free();
        Triangles.Free();
    }
}
