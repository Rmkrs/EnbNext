using System.Numerics;
using EnbNext.RetailMath;

namespace EnbNext.RetailRender;

/// <summary>The mesh geometry base 0092A0A0 (0x74 bytes; vtables 00B10D08 / 00B10D04) without its table, its count and its
/// +0x08: the part MeshModelClass (0xA4, managed: <see cref="EnbMeshGeometryClass"/>) and the 2D core 009750B0 (0x84, on the
/// retail heap: <see cref="EnbRender2DClass"/>) share, one version for both. Its arrays are on the retail heap. Slots: vt+8
/// Load_W3D 0092C980, vt+0xC the planes 0092C090, vt+0x10 the normals 0092C220, vt+0x14 the bounds 0092C590; vt+0x18 /
/// vt+0x1C differ per class. The name +0x10 and the user text +0x14 lie in the managed class: a 2D core never gets one.</summary>
public struct EnbMeshGeometry
{
    /// <summary>0092A0A0: +0x18..+0x44 0 (Bits, sort level, attributes, counts, the arrays), the box minimum (+0x48) 0 and maximum
    /// (+0x54) (1, 1, 1), the sphere centre (+0x60) 0 and radius (+0x6C) 1.0f, the tree (+0x70) 0.</summary>
    public void Construct()
    {
        this = default;
        BoxMax = Vector3.One;
        SphereRadius = 1f;
    }

    /// <summary>+0x18.</summary>
    public EnbMeshModelBits Bits;

    /// <summary>+0x1C (geometry base): the static sort level, read by Render 0093F390.</summary>
    public byte SortLevel;

    /// <summary>+0x20 (geometry base): the W3D attributes (collision type (&gt;&gt;4 &amp; 0xFF), 0x1000 hidden).</summary>
    public uint Attributes;

    /// <summary>+0x24 (geometry base).</summary>
    public int PolygonCount;

    /// <summary>+0x28 (geometry base).</summary>
    public int VertexCount;

    /// <summary>+0x2C (geometry base, data at +8): three indices a triangle.</summary>
    public EnbShareBuffer<ushort> PolygonIndices;

    /// <summary>+0x30 (geometry base, data at +8).</summary>
    public EnbShareBuffer<Vector3> Positions;

    /// <summary>+0x34 (geometry base, data at +8).</summary>
    public EnbShareBuffer<Vector3> Normals;

    /// <summary>+0x44: one surface type byte a triangle (array vt 00AEA218).</summary>
    public EnbShareBuffer<byte> PolygonSurfaceTypes;

    /// <summary>+0x3C: the shade indices (array vt 00B10DA4; chunk 0x22).</summary>
    public EnbShareBuffer<uint> ShadeIndices;

    /// <summary>+0x48 (geometry): the object-space box minimum (mesh vt+0xFC 00940D10 reads it).</summary>
    public Vector3 BoxMin;

    /// <summary>+0x54 (geometry): the object-space box maximum.</summary>
    public Vector3 BoxMax;

    /// <summary>+0x60 (geometry): the object-space sphere centre (mesh vt+0xF8 00940CE0 reads it).</summary>
    public Vector3 SphereCenter;

    /// <summary>+0x6C (geometry): the object-space sphere radius.</summary>
    public float SphereRadius;

    /// <summary>+0x40 (geometry base): the vertex-influence (bone) array of a skinned model; null until the loader writes
    /// it. 0097AC10 sends a model to the skin containers only with Bits 0x400 and this array.</summary>
    public EnbShareBuffer<ushort> VertexInfluences;

    /// <summary>+0x70: the collision tree (chunk 0x90), counted; released by 0092A450 and, for a skinned model, by 009BCC40.</summary>
    private EnbManagedRef _tree;

    /// <summary>+0x70 read, no reference taken; written as a plain store: the tree's own count goes with it, an old tree is not
    /// released.</summary>
    public EnbAABTreeClass? AABTree
    {
        readonly get => _tree.Get<EnbAABTreeClass>();
        set => EnbCountedSlot.Store(ref _tree, value);
    }

    /// <summary>+0x70 released when set, and 0.</summary>
    public void ReleaseTree() => _tree.Release();

    /// <summary>0092C680: with Bits 0x4 vt+0x10 (<see cref="RecomputeNormals"/>) on the normals (+0x34 data) first;
    /// the normals.</summary>
    public EnbShareBuffer<Vector3> GetNormals()
    {
        if ((Bits & EnbMeshModelBits.RecomputeNormals) != 0) RecomputeNormals(Normals);
        return Normals;
    }

    /// <summary>vt+0x10 = 0092C220(normals): nothing unless the triangle count (+0x24) and the vertex count
    /// (+0x28) are both non-zero. The plane scratch (DAT_00C006E4 / DAT_00C006E8) grown to the triangle count when it is
    /// larger and positive, filled by vt+0xC (<see cref="ComputePlaneEquations"/>); the normals zeroed (008D37C0, count
    /// * 3 dwords). Without a shade-index map (+0x3C, or its data null) each triangle's plane normal is added (float,
    /// per component) to its three vertices; with one, to the vertices the map names, then per vertex i in order: map[i]
    /// == i normalised in place (len = (x*x + y*y) + z*z, skipped when 0.0f or unordered, TEST AH,0x40; else each
    /// component times 00447C40(len)), otherwise copied from normals[map[i]] as it stands then. Then 008D37F0 normalises
    /// every normal the same way ((x*x + y*y) + z*z from the asm's FLD / FMUL ST(i) sequence) and Bits lose
    /// 0x4.</summary>
    public void RecomputeNormals(Span<Vector3> normals)
    {
        int triangles = PolygonCount;
        if (triangles == 0 || VertexCount == 0) return;
        var planes = EnbTrianglePlanes.Grow(triangles);
        ComputePlaneEquations(planes);
        Span<ushort> tris = PolygonIndices;
        bool mapped = !ShadeIndices.IsNull;
        Span<uint> map = ShadeIndices;
        int count = VertexCount;
        normals[..count].Clear();
        for (int t = 0; t < triangles; t++)
        {
            var p = planes[t];
            for (int k = 0; k < 3; k++)
            {
                uint v = tris[t * 3 + k];
                if (mapped) v = map[(int)v];
                var n = normals[(int)v];
                normals[(int)v] = new Vector3(n.X + p.X, n.Y + p.Y, n.Z + p.Z);
            }
        }
        if (mapped)
        {
            for (int i = 0; i < count; i++)
            {
                uint target = map[i];
                if (target == i) normals[i] = NormalizeOnce(normals[i]);
                else normals[i] = normals[(int)target];
            }
        }
        for (int i = 0; i < count; i++) normals[i] = NormalizeOnce(normals[i]);
        Bits &= ~EnbMeshModelBits.RecomputeNormals;
    }

    private static Vector3 NormalizeOnce(Vector3 n)
    {
        float len = (n.X * n.X + n.Y * n.Y) + n.Z * n.Z;
        if (len == 0f || float.IsNaN(len)) return n;
        double k = EnbCollisionMath.InvSqrt(len);
        return new Vector3((float)(k * n.X), (float)(k * n.Y), (float)(k * n.Z));
    }

    /// <summary>vt+0xC = 0092C090(planes) (asm 0092C090..0092C216): per triangle a = V1 - V0, b = V2 - V0, n = (b.z*a.y -
    /// b.y*a.z, a.z*b.x - b.z*a.x, a.x*b.y - a.y*b.x); the sum (n.z*n.z + n.y*n.y) + n.x*n.x not equal to 0.0f (TEST
    /// AH,0x40) scales n by 00447C40's factor; d = -(((n.y*V0.y + n.x*V0.x) + n.z*V0.z)); the plane (n, d). Then Bits
    /// lose 0x2.</summary>
    public void ComputePlaneEquations(Span<Vector4> planes)
    {
        Span<ushort> tris = PolygonIndices;
        Span<Vector3> pos = Positions;
        for (int i = 0; i < PolygonCount; i++)
        {
            var v0 = pos[tris[i * 3]];
            var v1 = pos[tris[i * 3 + 1]];
            var v2 = pos[tris[i * 3 + 2]];
            float ax = v1.X - v0.X, ay = v1.Y - v0.Y, az = v1.Z - v0.Z;
            float bx = v2.X - v0.X, by = v2.Y - v0.Y, bz = v2.Z - v0.Z;
            float nx = bz * ay - by * az;
            float ny = az * bx - bz * ax;
            float nz = ax * by - ay * bx;
            float nx2 = nx * nx;
            float length2 = nz * nz + ny * ny;
            length2 = length2 + nx2;
            if (!(length2 == 0f || float.IsNaN(length2)))
            {
                double f = EnbCollisionMath.InvSqrt(length2);
                nx = (float)(f * nx);
                ny = (float)(f * ny);
                nz = (float)(f * nz);
            }
            float d = ny * v0.Y + nx * v0.X;
            d = d + nz * v0.Z;
            planes[i] = new Vector4(nx, ny, nz, -d);
        }
        Bits &= ~(EnbMeshModelBits)0x2;
    }

    /// <summary>EnbMeshGeometryReset 0092A450: the +0x18 word = 0 (the constructor's bit too), the counts and sort level 0; the
    /// indices, surface types, positions, normals, shade indices and vertex influences and the tree released, each when set, and 0
    /// (between the normals and the shade indices +0x38, which the port does not have); then the counts set and, when both are
    /// non-zero, zeroed arrays: indices (vt 00B10D20, 3 a triangle), surface types (vt 00AEA218), positions and normals (vt
    /// 00AEA230).</summary>
    public void GeometryReset(int polygonCount, int vertexCount)
    {
        Bits = 0;
        PolygonCount = 0;
        VertexCount = 0;
        SortLevel = 0;
        Release(ref PolygonIndices);
        Release(ref PolygonSurfaceTypes);
        Release(ref Positions);
        Release(ref Normals);
        Release(ref ShadeIndices);
        Release(ref VertexInfluences);
        _tree.Release();
        PolygonCount = polygonCount;
        VertexCount = vertexCount;
        if (polygonCount != 0 && vertexCount != 0) MakeArrays();
    }

    /// <summary>The four zeroed arrays of the counts, over what the fields hold (0092A450 and 00A0E040 have it inline).</summary>
    public void MakeArrays()
    {
        PolygonIndices = EnbShareBuffer<ushort>.MakeZeroed(PolygonCount * 3);
        PolygonSurfaceTypes = EnbShareBuffer<byte>.MakeZeroed(PolygonCount);
        Positions = EnbShareBuffer<Vector3>.MakeZeroed(VertexCount);
        Normals = EnbShareBuffer<Vector3>.MakeZeroed(VertexCount);
    }

    private static void Release<T>(ref EnbShareBuffer<T> slot) where T : unmanaged
    {
        slot.ReleaseRef();
        slot = default;
    }

    // The source's array counted, the old one released, then written.
    private static void Share<T>(ref EnbShareBuffer<T> slot, EnbShareBuffer<T> value) where T : unmanaged
    {
        value.AddRef();
        slot.ReleaseRef();
        slot = value;
    }

    /// <summary>CopyRenderModelBaseState 0092A200 (the same object -> nothing), in its order: Bits (+0x18), the sort level (+0x1C),
    /// the attributes (+0x20), the counts (+0x24 / +0x28), the box and sphere (+0x48..+0x6C); then shared, each the source's
    /// referenced and the old released: (the name +0x10 and the user text +0x14, in the managed class) the indices (+0x2C), the
    /// surface types (+0x44), the positions (+0x30), the normals (+0x34), +0x38 (not ported), the shade indices (+0x3C), the vertex
    /// influences (+0x40); the tree (+0x70) released, and with a source tree a new one (009B2E60) copied from it (009B3000) and given
    /// this model (009B3210; a 2D core is <paramref name="model"/> null and never has one).</summary>
    public void CopyFrom(ref EnbMeshGeometry source, EnbMeshModelClass? model)
    {
        if (System.Runtime.CompilerServices.Unsafe.AreSame(ref this, ref source)) return;
        Bits = source.Bits;
        SortLevel = source.SortLevel;
        Attributes = source.Attributes;
        PolygonCount = source.PolygonCount;
        VertexCount = source.VertexCount;
        BoxMin = source.BoxMin;
        BoxMax = source.BoxMax;
        SphereCenter = source.SphereCenter;
        SphereRadius = source.SphereRadius;
        Share(ref PolygonIndices, source.PolygonIndices);
        Share(ref PolygonSurfaceTypes, source.PolygonSurfaceTypes);
        Share(ref Positions, source.Positions);
        Share(ref Normals, source.Normals);
        Share(ref ShadeIndices, source.ShadeIndices);
        Share(ref VertexInfluences, source.VertexInfluences);
        _tree.Release();
        if (source.AABTree is { } tree)
        {
            var copy = new EnbAABTreeClass();
            _tree.TakeOver(copy);
            copy.CopyFrom(tree);
            copy.Model = model;
        }
    }

    /// <summary>0092C6B0: the plane scratch grown to the triangle count (+0x24).</summary>
    public readonly Span<Vector4> GrowPlaneScratch() => EnbTrianglePlanes.Grow(PolygonCount);

    /// <summary>vt+0x14 = 0092C590(positions): the box (+0x48 / +0x54) and the sphere (+0x60 / +0x6C) zeroed; with a vertex count
    /// (+0x28): the points (the argument, or the positions +0x30 when it is null: an empty span) through 008D3860 (min / max per axis
    /// from the first point: a point's value replaces the minimum unless it is above it, FCOMP with TEST AH,0x41, and replaces the
    /// maximum unless it is below it, TEST AH,0x1); the centre (min + max) * 0.5f per axis (00AE7930); Bits lose 0x1; d = max -
    /// centre per axis and the radius sqrt((dz * dz + dy * dy) + dx * dx) * 1.00001f (00B10D98), FSQRT at 24-bit precision.</summary>
    public void ComputeBounds(ReadOnlySpan<Vector3> positions)
    {
        BoxMin = Vector3.Zero;
        BoxMax = Vector3.Zero;
        SphereCenter = Vector3.Zero;
        SphereRadius = 0f;
        int count = VertexCount;
        if (count == 0) return;
        var points = positions.IsEmpty ? Positions : positions;
        Vector3 min = points[0], max = points[0];
        for (int i = 1; i < count; i++)
        {
            var p = points[i];
            min.X = !(p.X > min.X) ? p.X : min.X;
            min.Y = !(p.Y > min.Y) ? p.Y : min.Y;
            min.Z = !(p.Z > min.Z) ? p.Z : min.Z;
            max.X = p.X >= max.X ? p.X : max.X;
            max.Y = p.Y >= max.Y ? p.Y : max.Y;
            max.Z = p.Z >= max.Z ? p.Z : max.Z;
        }
        BoxMin = min;
        BoxMax = max;
        float cx = (min.X + max.X) * 0.5f;
        float cy = (min.Y + max.Y) * 0.5f;
        float cz = (min.Z + max.Z) * 0.5f;
        SphereCenter = new Vector3(cx, cy, cz);
        float dx = max.X - cx, dy = max.Y - cy, dz = max.Z - cz;
        Bits &= ~(EnbMeshModelBits)0x1;
        float sum = dz * dz + dy * dy;
        sum += dx * dx;
        SphereRadius = MathF.Sqrt(sum) * 1.00001f;
    }

    /// <summary>The model cast 0092AE10(test): with an AABTree (+0x70) its node 0 (009B38F0), else the brute force
    /// 0092BD40. The test is the model-space copy MeshClass::Cast_Ray makes: its result and LineSeg.</summary>
    public bool CastRay(in EnbLineSegClass ray, ref EnbCastResultStruct result)
        => AABTree is { } tree ? tree.CastRay(0, ray, ref result) : CastRayBruteForce(ray, ref result);

    /// <summary>0092BD40(test) (asm 0092BD40..0092BE46): the plane scratch (DAT_00C006E0, 0092D780) grown to PolygonCount
    /// when it is larger and positive, then filled by vt+0xC (<see cref="ComputePlaneEquations"/>). Per triangle 008C91E0
    /// with {the plane's normal, V0, V1, V2}; a hit sets the return and the result's surface type (+0x44); a set
    /// StartBad returns true at once.</summary>
    public bool CastRayBruteForce(in EnbLineSegClass ray, ref EnbCastResultStruct result)
    {
        var planes = GrowPlaneScratch();
        ComputePlaneEquations(planes);
        Span<ushort> tris = PolygonIndices;
        Span<Vector3> pos = Positions;
        bool hit = false;
        for (int i = 0; i < PolygonCount; i++)
        {
            var plane = planes[i];
            if (EnbCollisionMath.CastTriangle(ray, new Vector3(plane.X, plane.Y, plane.Z), pos[tris[i * 3]], pos[tris[i * 3 + 1]], pos[tris[i * 3 + 2]], ref result))
            {
                hit = true;
                result.SurfaceType = PolygonSurfaceTypes[i];
            }
            if (result.StartBad) return true;
        }
        return hit;
    }

    /// <summary>The model cast 0092AE70(test): with an AABTree (+0x70) 009B3C10 on its node 0, else the brute force
    /// 0092BF60. The arguments are the model-space copy MeshClass::Cast_OBBox makes (0092E2F0) and the shared
    /// result.</summary>
    public bool CastOBBox(in EnbOBBoxClass box, Vector3 move, Vector3 sweepMin, Vector3 sweepMax, ref EnbCastResultStruct result)
        => AABTree is { } tree ? tree.CastOBBox(0, box, move, sweepMin, sweepMax, ref result) : CastOBBoxBruteForce(box, move, ref result);

    /// <summary>0092BF60(test) (0092BF60..0092C085): the plane scratch grown to PolygonCount (0092D780) and filled by
    /// vt+0xC; per triangle 008CCBE0(the box, the move, {the plane's normal, V0, V1, V2}, the triangle move (0, 0,
    /// 0), the result); a hit records the triangle; a set StartBad returns true at once. After the loop a recorded
    /// triangle gives the result its surface type (+0x44) and true; none -> false.</summary>
    public bool CastOBBoxBruteForce(in EnbOBBoxClass box, Vector3 move, ref EnbCastResultStruct result)
    {
        var planes = GrowPlaneScratch();
        ComputePlaneEquations(planes);
        Span<ushort> tris = PolygonIndices;
        Span<Vector3> pos = Positions;
        int hit = -1;
        for (int i = 0; i < PolygonCount; i++)
        {
            var plane = planes[i];
            if (EnbCollisionMath.CastOBBoxTriangle(box, move, new Vector3(plane.X, plane.Y, plane.Z), pos[tris[i * 3]],
                    pos[tris[i * 3 + 1]], pos[tris[i * 3 + 2]], Vector3.Zero, ref result))
                hit = i;
            if (result.StartBad) return true;
        }
        if (hit == -1) return false;
        result.SurfaceType = PolygonSurfaceTypes[hit];
        return true;
    }

    /// <summary>The box cast in a transform's space 0092AED0(test, m) (__thiscall, RET 8): the test copied (0092D920)
    /// and moved by minus m's translation (0092B330); a transform that is no turn about z (M11 and M22 1.0f, compared as bits)
    /// casts it as it is; a quarter turn (M12 -1), a half turn (M11, M22 -1) and three quarters (M21 -1) turn the copy back
    /// (0092DBD0 with 3, 2, 1) and a hit's normal forward by swapping and negating x and y. No contact point is turned in those
    /// four. Any other transform: its inverse (008C2BD0), the oriented test 0092E430 and the oriented cast (0092AE70); a hit's
    /// normal and, with ComputeContactPoint, its contact go back through m. The copy points at the caller's result, so the casts
    /// write that one.</summary>
    public bool CastAABoxInSpace(ref EnbAABoxCollisionTest test, in EnbMatrix3D m)
    {
        int turn = m.M11 == 1f && m.M22 == 1f ? 0 : m.M12 == -1f && m.M21 == 1f ? 3 : m.M11 == -1f && m.M22 == -1f ? 2
            : m.M12 == 1f && m.M21 == -1f ? 1 : -1;
        ref var result = ref test.Result;
        if (turn >= 0)
        {
            var local = test;
            local.Translate(new Vector3(-m.M14, -m.M24, -m.M34));
            if (turn != 0) local.Turn(turn);
            if (!CastAABox(local.Box, local.Move, local.SweepMin, local.SweepMax, ref result)) return false;
            var r = result.Normal;
            if (turn == 3) result.Normal = new Vector3(-r.Y, r.X, r.Z);
            else if (turn == 2) result.Normal = new Vector3(-r.X, -r.Y, r.Z);
            else if (turn == 1) result.Normal = new Vector3(r.Y, -r.X, r.Z);
            return true;
        }
        test.ToOBBoxSpace(m.OrthonormalInverse(), out var box, out var move, out var sweepMin, out var sweepMax);
        if (!CastOBBox(box, move, sweepMin, sweepMax, ref result)) return false;
        var n = result.Normal;
        float nx = n.Y * m.M12 + n.X * m.M11; nx = nx + m.M13 * n.Z;
        float ny = n.X * m.M21 + m.M23 * n.Z; ny = ny + n.Y * m.M22;
        float nz = n.X * m.M31 + m.M33 * n.Z; nz = nz + n.Y * m.M32;
        result.Normal = new Vector3(nx, ny, nz);
        if (result.ComputeContactPoint)
        {
            var c = result.ContactPoint;
            float cx = m.M13 * c.Z + c.X * m.M11; cx = cx + c.Y * m.M12; cx = cx + m.M14;
            float cy = m.M22 * c.Y + c.X * m.M21; cy = cy + m.M23 * c.Z; cy = cy + m.M24;
            float cz = c.X * m.M31 + m.M33 * c.Z; cz = cz + m.M32 * c.Y; cz = cz + m.M34;
            result.ContactPoint = new Vector3(cx, cy, cz);
        }
        return true;
    }

    /// <summary>The cast 0092AED0 makes inline: with an AABTree (+0x70) 009B3B60 on its node 0, else the brute force
    /// 0092BE50.</summary>
    public bool CastAABox(in EnbAABoxClass box, Vector3 move, Vector3 sweepMin, Vector3 sweepMax, ref EnbCastResultStruct result)
        => AABTree is { } tree ? tree.CastAABox(0, box, move, sweepMin, sweepMax, ref result) : CastAABoxBruteForce(box, move, ref result);

    /// <summary>0092BE50(test): the plane scratch grown to PolygonCount (0092D780) and filled by vt+0xC; per triangle
    /// 008C9BD0(the box, the move, {the plane's normal, V0, V1, V2}, the result); a hit records the triangle; a set StartBad
    /// returns true at once. After the loop a recorded triangle gives the result its surface type (+0x44) and true; none ->
    /// false.</summary>
    public bool CastAABoxBruteForce(in EnbAABoxClass box, Vector3 move, ref EnbCastResultStruct result)
    {
        var planes = GrowPlaneScratch();
        ComputePlaneEquations(planes);
        Span<ushort> tris = PolygonIndices;
        Span<Vector3> pos = Positions;
        int hit = -1;
        for (int i = 0; i < PolygonCount; i++)
        {
            var plane = planes[i];
            if (EnbCollisionMath.CastAABoxTriangle(box, move, new Vector3(plane.X, plane.Y, plane.Z), pos[tris[i * 3]],
                    pos[tris[i * 3 + 1]], pos[tris[i * 3 + 2]], ref result))
                hit = i;
            if (result.StartBad) return true;
        }
        if (hit == -1) return false;
        result.SurfaceType = PolygonSurfaceTypes[hit];
        return true;
    }

    /// <summary>The oriented box's overlap 0092AEA0(test): with an AABTree (+0x70) 009B3CC0 on its node 0, else the brute force
    /// 0092BC20. The box is the test's +4, the bounds its +0x40 (the centre and the extent along the world axes), which only
    /// the tree reads.</summary>
    public bool IntersectOBBox(in EnbOBBoxClass box, in EnbAABoxClass bounds)
        => AABTree is { } tree ? tree.IntersectOBBox(0, box, bounds) : IntersectOBBoxBruteForce(box);

    /// <summary>0092BC20(test): the plane scratch grown and filled by vt+0xC; true at the first triangle that 008D0740 says the
    /// box overlaps.</summary>
    public bool IntersectOBBoxBruteForce(in EnbOBBoxClass box)
    {
        var planes = GrowPlaneScratch();
        ComputePlaneEquations(planes);
        Span<ushort> tris = PolygonIndices;
        Span<Vector3> pos = Positions;
        for (int i = 0; i < PolygonCount; i++)
            if (EnbOBBoxTriangleIntersection.Intersects(box, pos[tris[i * 3]], pos[tris[i * 3 + 1]], pos[tris[i * 3 + 2]]))
                return true;
        return false;
    }

    /// <summary>0092A8E0(out sphere): the centre +0x60..+0x68 and radius +0x6C.</summary>
    public EnbSphereClass GetSphere() => new() { Center = SphereCenter, Radius = SphereRadius };

    /// <summary>0092A840(out box): centre ((+0x48 + +0x54) * 0.5f, (+0x58 + +0x4C) * 0.5f, (+0x5C + +0x50) * 0.5f),
    /// extent ((+0x54 - +0x48) * 0.5f, (+0x58 - +0x4C) * 0.5f, (+0x5C - +0x50) * 0.5f) (00AE7930).</summary>
    public EnbAABoxClass GetBox() => new()
    {
        Center = new Vector3((BoxMin.X + BoxMax.X) * 0.5f, (BoxMax.Y + BoxMin.Y) * 0.5f, (BoxMax.Z + BoxMin.Z) * 0.5f),
        Extent = new Vector3((BoxMax.X - BoxMin.X) * 0.5f, (BoxMax.Y - BoxMin.Y) * 0.5f, (BoxMax.Z - BoxMin.Z) * 0.5f),
    };
}

/// <summary>The global triangle plane scratch (a SimpleVecClass: DAT_00C006E4 the block, on the retail heap, DAT_00C006E8 the
/// capacity): 0092C6B0, 0092D780 and 0092D130 replace it by one of the triangle count when that is larger and positive (the
/// old one is not copied; it never shrinks). Retail has one and uses it on the main thread only; here each thread that asks has
/// its own, because the tests run beside each other and a grown block frees the one before.</summary>
public static unsafe class EnbTrianglePlanes
{
    [ThreadStatic] private static Vector4* t_planes;
    [ThreadStatic] private static int t_capacity;

    /// <summary>The scratch, of its whole capacity.</summary>
    public static Span<Vector4> All => new(t_planes, t_capacity);

    /// <summary>Grown to the count, then the scratch.</summary>
    public static Span<Vector4> Grow(int count)
    {
        if (count > t_capacity && count > 0)
        {
            EnbRetailHeap.FreeMemory(t_planes);
            t_planes = null;
            t_capacity = 0;
            t_planes = (Vector4*)EnbRetailHeap.AllocateMemory(checked((uint)count * (uint)sizeof(Vector4)));
            t_capacity = count;
        }
        return All;
    }

    /// <summary>The block freed (retail's process exit; the tests).</summary>
    public static void Free()
    {
        EnbRetailHeap.FreeMemory(t_planes);
        t_planes = null;
        t_capacity = 0;
    }
}
