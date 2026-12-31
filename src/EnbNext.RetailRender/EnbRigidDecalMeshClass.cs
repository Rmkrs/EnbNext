using System.Buffers.Binary;
using System.Numerics;

namespace EnbNext.RetailRender;

/// <summary>One triangle of a rigid decal mesh (6 bytes: three 16-bit vertex indices).</summary>
public struct EnbDecalTriangle
{
    /// <summary>+0 / +2 / +4.</summary>
    public ushort I, J, K;

    /// <summary>The three indices.</summary>
    public EnbDecalTriangle(ushort i, ushort j, ushort k)
    {
        I = i;
        J = j;
        K = k;
    }
}

/// <summary>One decal entry of a rigid decal mesh (12 bytes, written by Add_Decal 009B7250): +0 the decal id (vt+0x18
/// returns it, the destructor hands it back to the decal system), +4 / +6 the first vertex and the vertex count, +8 / +0xA
/// the first triangle and the triangle count (16-bit each).</summary>
public struct EnbDecalEntry
{
    /// <summary>+0.</summary>
    public uint DecalId;
    /// <summary>+4.</summary>
    public ushort VertexStart;
    /// <summary>+6.</summary>
    public ushort VertexCount;
    /// <summary>+8.</summary>
    public ushort TriangleStart;
    /// <summary>+0xA.</summary>
    public ushort TriangleCount;
}

/// <summary>RigidDecalMeshClass (009B6A70, vtable 00B14358, 0x94 bytes). After the shared
/// head (<see cref="EnbDecalMeshClass"/>) eight SimpleDynVecClass members, each count written 0 by the constructor:
/// +0x14 the triangles (count +0x20), +0x24 the vertex positions (count +0x30, the vertex count), +0x34 the vertex
/// normals (count +0x40), +0x44 the per-triangle shaders (count +0x50), +0x54 the per-triangle textures (count +0x60),
/// +0x64 the per-vertex materials (count +0x70), +0x74 the vertex UVs (count +0x80), +0x84 the decal entries (count
/// +0x90). Vtable: vt+0 0045CC10, vt+4 009B6B60, vt+8 Render 009B6DB0, vt+0x0C Add_Decal 009B7250 and vt+0x10
/// Delete_Decal 009B7BF0, vt+0x14 009B6B30, vt+0x18 009B6B40.</summary>
public sealed unsafe class EnbRigidDecalMeshClass : EnbDecalMeshClass
{

    /// <summary>+0x14 (vtable 00B143B0).</summary>
    public EnbHeapSimpleDynVec<EnbDecalTriangle> Triangles;
    /// <summary>+0x24 (vtable 00B12040).</summary>
    public EnbHeapSimpleDynVec<Vector3> Positions;
    /// <summary>+0x34 (vtable 00B12040).</summary>
    public EnbHeapSimpleDynVec<Vector3> Normals;
    /// <summary>+0x44 (vtable 00B143A4).</summary>
    public EnbHeapSimpleDynVec<uint> Shaders;
    /// <summary>+0x54 (vtable 00B14398).</summary>
    public readonly EnbSimpleDynVecClass<EnbTextureClass?> Textures = new();
    /// <summary>+0x64 (vtable 00B1438C).</summary>
    public readonly EnbSimpleDynVecClass<EnbVertexMaterialClass?> Materials = new();
    /// <summary>+0x74 (vtable 00B14380).</summary>
    public EnbHeapSimpleDynVec<Vector2> UVs;
    /// <summary>+0x84 (vtable 00B14374).</summary>
    public EnbHeapSimpleDynVec<EnbDecalEntry> Decals;

    /// <summary>009B6A70(parent, system): +0x08 = parent, +0x04 = 1, +0x0C = system; the eight members built empty
    /// (009BA2F0 / 009BA3A0 / 009BA460 with 0 for the last three) and their counts 0.</summary>
    public EnbRigidDecalMeshClass(EnbMeshClass? parent, IEnbDecalSystem? decalSystem) : base(parent, decalSystem)
    {
    }

    /// <summary>vt+0x14 = 009B6B30: +0x90.</summary>
    public override int DecalCount() => Decals.Count;

    /// <summary>vt+0x18 = 009B6B40(i): the dword at +0x88 + i * 0xC.</summary>
    public override uint GetDecalId(int index) => Decals[index].DecalId;

    /// <summary>The vertex fill of 009B6DB0 (FVF 0x252, stride 0x2C), for each of the +0x30 vertices: +0 the position
    /// (+0x28), +0xC the normal (+0x38), +0x18 0xFFFFFFFF, +0x1C / +0x20 the UV (+0x78), +0x24 and +0x28 0.</summary>
    public void WriteVertices(Span<byte> dest)
    {
        for (int i = 0; i < Positions.Count; i++)
        {
            var at = dest.Slice(i * 0x2C, 0x2C);
            var p = Positions[i];
            var n = Normals[i];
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

    /// <summary>The index fill of 009B6DB0: each of the +0x20 triangles' three indices in order.</summary>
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

    /// <summary>009B7130(first) (asm): the state of triangle first applied as 0097A230 does inline: its texture
    /// (+0x58[first]) on stage 0 (0x40), the material of its first vertex (+0x68[triangle.I]) (0x4000), its shader
    /// (+0x48[first]) (0x8000, or always with 00BBB034). Then from first on, the first triangle whose texture, shader or
    /// material differs from those at first, or the count (+0x20); the material compare is +0x68 at the triangle index,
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

    /// <summary>vt+0x08 = 009B6DB0: only with decals (+0x90) and the decal switch 00BB9645. The parent's
    /// Validate_Transform (vt+0x4C); its transform into the world cache 00BFFE4C (rows into columns, translation in
    /// the fourth row; dirty &amp; ~0x40000 | 1). A dynamic VB (type 2, FVF 0x252, (short)+0x30) locked and filled
    /// (<see cref="WriteVertices"/>), unlocked; a dynamic IB (type 2, (short)+0x20 * 3) locked and filled
    /// (<see cref="WriteIndices"/>), unlocked. Then per run (009B7130 from the run's first triangle): 00924FF0(IB, 0),
    /// 00924F60(VB), EnbDX8DrawTriangleList 00925460(first * 3, end - first, the first triangle's I, the last
    /// triangle's K + 1 - that I; 16-bit). The IB retired, then the VB.</summary>
    public override void Render(EnbMeshRenderer renderer)
    {
        if (Decals.Count == 0 || !renderer.DecalsEnabled) return;
        var parent = Parent!;
        parent.ValidateTransform();
        var dx8 = renderer.Dx8;
        dx8.SetWorldTransform(EnbTextureCategory.ToD3D(parent.Transform));
        var vb = new EnbDynamicVBAccess(dx8, 2, 0x252, unchecked((ushort)Positions.Count));
        WriteVertices(vb.Lock());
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

    /// <summary>DAT_00AE74FC (0.01f): the scale of the z-bias substitute offset.</summary>
    public const float DecalOffsetScale = 0.01f;

    /// <summary>vt+0x0C = Add_Decal 009B7250(generator, local box, faces), in its order. Without
    /// z-bias support (caps C006A0 +0x11C clear): the generator's vt+8 transform's third column (x, y, z) = (m[0,2],
    /// m[1,2], m[2,2]); the parent's vt+0x4C; the parent transform's orthonormal inverse m (008C2BD0); the offset = (((m02
    /// * z + m01 * y) + m00 * x), ((m12 * z + m11 * y) + m10 * x), ((m22 * z + m20 * x) + y * m21)) each times 0.01f
    /// (else the offset is 0). No faces: false. Then the generator's id (+0xD0), the first triangle (+0x20) and first
    /// vertex (+0x30); the parent's model (+0x8C) with its triangle indices, positions and normals (0092C680); the
    /// generator's material pass (+0xDC) referenced; the parent's vt+0x4C and the generator's 00981490 on the parent's
    /// transform. The four box planes (each starting (0, 0, 1, 0)) from axis a = basis column 0 with u = (e.x * a) + 0 and
    /// p = u + c: plane 0 (-a, ((-a.z * p.z + -a.y * p.y) + -a.x * p.x)), plane 1 (a, ((q.x * a.x + q.z * a.z) + q.y *
    /// a.y)) with q = c - u; planes 2 and 3 the same from column 1 and e.y with the sums ((-b.x * p.x + -b.z * p.z) +
    /// -b.y * p.y) and ((q.x * b.x + q.z * b.z) + q.y * b.y). Per face: its plane (0092C7B0); unless the threshold
    /// (+0xD4) is at or above (n.x * k.x + n.z * k.z) + n.y * k.y with k the basis column 2 (FCOMPP, TEST AH,1: unordered
    /// goes on), the polygon 00C0CB88 gets the face's three corners (offset + position, the model normal) and is clipped
    /// by the planes into 00C0CBA8 and back twice (009B6460). Three or more vertices: a fan (base, base + k, base + k + 1)
    /// for k = 1..count - 2 with base the vertex count (16-bit), each with the pass shader (+0x28) and its stage-0
    /// texture (0092E890, referenced) and the decal marked added; then per vertex its position, its normal normalised
    /// in place in the polygon ((x * x + y * y) + z * z unless 0.0f or unordered, times 00447C40's factor), the pass's
    /// vertex material (0092E8C0, referenced) and the UV (x, y of 00965250 on the position just stored). Every append
    /// grows as 009BA220 / 009BA290 / 009BA2C0 and the inline copies do. Added: the entry {id, first vertex, the vertex
    /// count since, first triangle, the triangle count since} appended and the parent put on the generator's mesh list
    /// (00981450). Last the pass released; the result is whether anything was added.</summary>
    public override bool AddDecal(EnbDecalGeneratorClass generator, in EnbOBBoxClass box, EnbProjectedFaceList faces, EnbDX8Wrapper dx8,
        ReadOnlySpan<Vector3> skinPositions = default)
    {
        float ox = 0f, oy = 0f, oz = 0f;
        var parent = Parent!;
        if (!dx8.Caps!.ZBias)
        {
            ref var g = ref generator.GetTransform();
            float x = g.M13, y = g.M23, z = g.M33;
            parent.ValidateTransform();
            var m = parent.Transform.OrthonormalInverse();
            float sx = m.M13 * z + m.M12 * y;
            sx += m.M11 * x;
            float sy = m.M23 * z + m.M22 * y;
            sy += m.M21 * x;
            float sz = m.M33 * z + m.M31 * x;
            sz += y * m.M32;
            ox = sx * DecalOffsetScale;
            oy = sy * DecalOffsetScale;
            oz = sz * DecalOffsetScale;
        }
        if (faces.Count == 0) return false;
        uint decalId = generator.DecalId;
        ushort firstTriangle = (ushort)Triangles.Count;
        ushort firstVertex = (ushort)Positions.Count;
        var model = parent.Model!;
        Span<ushort> tris = model.PolygonIndices;
        Span<Vector3> pos = model.Positions;
        Span<Vector3> normals = model.GetNormals();
        var pass = generator.MaterialPass!;
        pass.AddRef();
        parent.ValidateTransform();
        generator.SetMeshTransform(parent.Transform, dx8);
        Span<Vector4> planes = stackalloc Vector4[4];
        BoxPlanes(box, planes);
        var dir = new Vector3(box.M13, box.M23, box.M33);
        bool added = false;
        var a = EnbDecalPolygon.ClipA;
        var b = EnbDecalPolygon.ClipB;
        for (int f = 0; f < faces.Count; f++)
        {
            int face = faces.Data[f];
            var plane = model.ComputePolygonPlane(face);
            float dot = plane.X * dir.X + plane.Z * dir.Z;
            dot += plane.Y * dir.Y;
            if (generator.BackfaceThreshold >= dot) continue;
            a.Positions.Count = 0;
            a.Normals.Reset(false);
            for (int k = 0; k < 3; k++)
            {
                int v = tris[face * 3 + k];
                var p = pos[v];
                a.Positions.Add(new Vector3(ox + p.X, oy + p.Y, oz + p.Z));
                a.Normals.Add(normals[v]);
            }
            a.Clip(planes[0], b);
            b.Clip(planes[1], a);
            a.Clip(planes[2], b);
            b.Clip(planes[3], a);
            int count = a.Positions.Count;
            if (count < 3) continue;
            int baseVertex = Positions.Count;
            for (int k = 1; k < count - 1; k++)
            {
                added = true;
                Triangles.Add(new EnbDecalTriangle((ushort)baseVertex, (ushort)(baseVertex + k), (ushort)(baseVertex + 1 + k)));
                Shaders.Add(pass.Shader, &EnbShaderSlot.Construct);
                Textures.Add(pass.GetTexture(0));
            }
            for (int j = 0; j < count; j++)
            {
                Positions.Add(a.Positions[j]);
                ref var n = ref a.Normals[j];
                float length2 = n.X * n.X + n.Y * n.Y;
                length2 += n.Z * n.Z;
                if (!(length2 == 0f || float.IsNaN(length2)))
                {
                    double s = EnbCollisionMath.InvSqrt(length2);
                    n = new Vector3((float)(s * n.X), (float)(s * n.Y), (float)(s * n.Z));
                }
                Normals.Add(n);
                Materials.Add(pass.GetMaterial());
                var uvw = generator.ComputeTextureCoordinate(Positions[Positions.Count - 1]);
                UVs.Add(new Vector2(uvw.X, uvw.Y));
            }
        }
        if (added)
        {
            Decals.Add(new EnbDecalEntry
            {
                DecalId = decalId,
                VertexStart = firstVertex,
                VertexCount = (ushort)(Positions.Count - firstVertex),
                TriangleStart = firstTriangle,
                TriangleCount = (ushort)(Triangles.Count - firstTriangle),
            });
            generator.AddMesh(parent);
        }
        pass.ReleaseRef();
        return added;
    }

    /// <summary>The four planes Add_Decal 009B7250 builds from the local box, in its x87 order (see
    /// <see cref="AddDecal"/>): -a, a, -b, b with a / b the basis columns 0 / 1.</summary>
    public static void BoxPlanes(in EnbOBBoxClass box, Span<Vector4> planes)
    {
        var c = box.Center;
        for (int side = 0; side < 2; side++)
        {
            float ax = side == 0 ? box.M11 : box.M12;
            float ay = side == 0 ? box.M21 : box.M22;
            float az = side == 0 ? box.M31 : box.M32;
            float e = side == 0 ? box.Extent.X : box.Extent.Y;
            float ux = e * ax + 0f, uy = e * ay + 0f, uz = e * az + 0f;
            float px = ux + c.X, py = uy + c.Y, pz = uz + c.Z;
            float nx = -ax, ny = -ay, nz = -az;
            float d0;
            if (side == 0)
            {
                d0 = nz * pz + ny * py;
                d0 += nx * px;
            }
            else
            {
                d0 = nx * px + nz * pz;
                d0 += ny * py;
            }
            float qx = c.X - ux, qy = c.Y - uy, qz = c.Z - uz;
            float d1 = qx * ax + qz * az;
            d1 += qy * ay;
            planes[side * 2] = new Vector4(nx, ny, nz, d0);
            planes[side * 2 + 1] = new Vector4(ax, ay, az, d1);
        }
    }

    /// <summary>vt+0x10 = 009B7BF0(id): the first entry with that id (none: false). Its triangles removed from +0x14
    /// (009BA250 shrink), its vertices from +0x24, +0x34 (009BA270) and the UVs +0x74 (009BA440); every remaining triangle
    /// index above the entry's first vertex (unsigned) lowered by its vertex count. The textures +0x58 released and
    /// cleared from the first triangle while below the triangle COUNT, and the materials +0x68 from the first vertex while
    /// below the vertex count (retail's bounds, as read). The shaders +0x44, the textures +0x54 (the triangle range) and
    /// the materials +0x64 (the vertex range) removed, each shrunk inline. Each later entry's first triangle and first
    /// vertex lowered (16-bit); the entry removed, the entries shrunk. True.</summary>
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
        Positions.RemoveRange(e.VertexStart, e.VertexCount);
        Positions.Shrink();
        Normals.RemoveRange(e.VertexStart, e.VertexCount);
        Normals.Shrink();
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

    /// <summary>009B6B80 (vt+4 009B6B60 runs it, then FreeMemory with bit 0): each decal entry (count +0x90) handed back
    /// to the system (vt+0x0C(id, this)); each triangle's texture (+0x58, count +0x20) released and cleared; each
    /// vertex's material (+0x68, count +0x30) released and cleared; then the members freed from the last to the first
    /// (+0x84, +0x74, +0x64, +0x54, +0x44, +0x34, +0x24, +0x14).</summary>
    protected override void Destruct()
    {
        for (int i = 0; i < Decals.Count; i++) DecalSystem!.DecalRemoved(Decals[i].DecalId, this);
        for (int i = 0; i < Triangles.Count; i++)
        {
            Textures[i]?.ReleaseRef();
            Textures[i] = null;
        }
        for (int i = 0; i < Positions.Count; i++)
        {
            Materials[i]?.ReleaseRef();
            Materials[i] = null;
        }
        Decals.Free();
        UVs.Free();
        Materials.Free();
        Textures.Free();
        Shaders.Free();
        Normals.Free();
        Positions.Free();
        Triangles.Free();
    }
}
