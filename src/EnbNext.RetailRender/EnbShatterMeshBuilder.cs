using System.Buffers.Text;
using System.Numerics;
using System.Text;
using System.Runtime.CompilerServices;
using EnbNext.RetailMath;

namespace EnbNext.RetailRender;

/// <summary>The four per-pass colours of a shatter vertex (+0x1C / +0x2C, one dword each).</summary>
[InlineArray(4)]
public struct EnbShatterColours
{
    private uint _element;
}

/// <summary>The eight UV pairs of a shatter vertex (+0x3C: pass p, stage s at 2p + s).</summary>
[InlineArray(8)]
public struct EnbShatterUVs
{
    private Vector2 _element;
}

/// <summary>One shatter vertex, 0x7C bytes: +0 the position, +0xC the normal, +0x18 the pass count (the copy 009AC340 and
/// the lerp 009AC3F0 walk it; 009AE070 does not read it), +0x1C the first colour per pass, +0x2C the second colour per
/// pass, +0x3C the UV pairs.</summary>
public struct EnbShatterVertex
{
    public Vector3 Position;
    public Vector3 Normal;
    public int PassCount;
    public EnbShatterColours ColourA;
    public EnbShatterColours ColourB;
    public EnbShatterUVs UV;
}

/// <summary>The 24 vertex slots of a shatter polygon (+8, 0x7C apart).</summary>
[InlineArray(24)]
public struct EnbShatterVertices
{
    private EnbShatterVertex _element;
}

/// <summary>One 3000-byte (0xBB8) shatter polygon slot of a piece's vector: +0 a dword 009AE070 never reads (copied by
/// 009AC750), +4 the vertex count, +8 the vertices (24 fit), +0xBA8 the plane (normal x, y, z, distance; 009AC7D0 fits
/// it, 009AC750 copies it).</summary>
public struct EnbShatterPolygon
{
    public int Field0;
    public int VertexCount;
    public EnbShatterVertices Vertices;
    public Vector4 Plane;
}

/// <summary>One ShatterPlanes node (0x20, 009AD120): +0 the plane normal (a pivot's transform column 3: M13, M23,
/// M33), +0xC the plane distance, +0x10 the front child, +0x14 the back child, +0x18 the front leaf number, +0x1C the
/// back leaf number (-1 where the side has a child).</summary>
public sealed class EnbShatterPlaneNode
{
    /// <summary>+0 / +4 / +8 (0, 0, 1.0f before 009AD120 writes them).</summary>
    public Vector3 Normal = new(0f, 0f, 1f);
    /// <summary>+0xC.</summary>
    public float Distance;
    /// <summary>+0x10.</summary>
    public EnbShatterPlaneNode? Front;
    /// <summary>+0x14.</summary>
    public EnbShatterPlaneNode? Back;
    /// <summary>+0x18 (-1 until set).</summary>
    public int FrontLeaf = -1;
    /// <summary>+0x1C (-1 until set).</summary>
    public int BackLeaf = -1;

    /// <summary>009AD120(tree, index, leaves) (thiscall, RET 0xC). The fields as above; pivot index's transform
    /// (+0x48): normal = (M13, M23, M33), distance = (M33 * M34 + M23 * M24) + M13 * M14 (x87 order). Over every pivot
    /// j of the tree whose parent index (0098A070) is index: (M34 * n.z + M24 * n.y) + M14 * n.x of pivot j compared
    /// with the distance (FCOMP, TEST AH,0x41): above -&gt; the front pivot j, else (below, equal, unordered) the back
    /// pivot j; the last match wins. A front pivot -&gt; a new node (0x20) for it at +0x10; else (or with no pivots)
    /// +0x18 = *leaves and *leaves + 1. Then a back pivot -&gt; a new node at +0x14; else +0x1C = *leaves and *leaves +
    /// 1.</summary>
    public EnbShatterPlaneNode(EnbHTreeClass tree, int index, ref int leaves)
    {
        int front = -1;
        int back = -1;
        ref readonly var m = ref tree.Pivots[index].Transform;
        float x = m.M13;
        float y = m.M23;
        float z = m.M33;
        Normal.X = x;
        Normal.Y = y;
        Normal.Z = z;
        Distance = (z * m.M34 + y * m.M24) + x * m.M14;
        if (0 < tree.PivotCount)
        {
            for (int j = 0; j < tree.PivotCount; j++)
            {
                if (tree.GetParentIndex(j) != index) continue;
                ref readonly var c = ref tree.Pivots[j].Transform;
                float side = (c.M34 * Normal.Z + c.M24 * Normal.Y) + c.M14 * Normal.X;
                if (side > Distance) front = j;
                else back = j;
            }
            if (front != -1)
            {
                Front = new EnbShatterPlaneNode(tree, front, ref leaves);
                goto BackSide;
            }
        }
        FrontLeaf = leaves;
        leaves++;
    BackSide:
        if (back == -1)
        {
            BackLeaf = leaves;
            leaves++;
            return;
        }
        Back = new EnbShatterPlaneNode(tree, back, ref leaves);
    }

    /// <summary>009AD8E0(1) (the scalar deleting destructor): the front child deleted (009AD8E0(1)), then the back
    /// child, +0x14 = 0, +0x10 = 0, the node freed.</summary>
    public void Delete()
    {
        Front?.Delete();
        Back?.Delete();
        Back = null;
        Front = null;
    }
}

/// <summary>The shatter pieces' mesh building (the ShatterPlanes%d family: its static set-up 009AD650 and tear-down
/// 009AD810, which run from the DX8 wrapper's init / shutdown, as in retail; the slicing that
/// fills the pieces and calls 009AE070 (the call at 009ADF08) is not ported yet). The 32 piece vectors are retail's SimpleDynVecClass globals at
/// 00C0C960 + 0x10 * i (data +4, capacity +8, count +0xC) of 3000-byte polygon slots; the built elements go to the
/// SimpleDynVecClass at 00C0CB60 (constructed with capacity 0x20 by 009AD650).</summary>
public static unsafe class EnbShatterMeshBuilder
{
    /// <summary>00C0C960 + 0x10 * i (i below 32): the pieces' polygon vectors.</summary>
    public static readonly EnbHeapSimpleDynVec<EnbShatterPolygon>[] Pieces = new EnbHeapSimpleDynVec<EnbShatterPolygon>[32];
    /// <summary>00C0CB60: the elements 009AE070 built, one per non-empty piece, each holding its creator's reference.</summary>
    public static readonly EnbSimpleDynVecClass<EnbInterfaceElementRenderObj?> Elements = new();

    /// <summary>00C0C940: the ShatterPlanes trees 009AD650 builds (SimpleDynVecClass: data +4, capacity +8, count +0xC),
    /// one root node per loaded ShatterPlanes%d hierarchy.</summary>
    public static readonly EnbSimpleDynVecClass<EnbShatterPlaneNode?> Planes = new();

    /// <summary>DAT_00AE8BB4: 1 / 255 as a float.</summary>
    private static readonly float ColourScale = BitConverter.Int32BitsToSingle(0x3B808081);

    // A slot of a new piece block (in 009AEC60): the count 0, the 24 vertices as 009AC240 makes them, the default plane; +0 is not
    // written.
    private static void ConstructPolygon(EnbShatterPolygon* polygon)
    {
        polygon->VertexCount = 0;
        for (int i = 0; i < 24; i++) ResetVertex(ref polygon->Vertices[i]);
        polygon->Plane = DefaultPlane;
    }

    /// <summary>009AD650: 009AED80(0x20) on 00C0CB60 (Resize; its true return and a count above the capacity cut to it);
    /// a StringClass (009CF040(0, 0), byte 0 = DAT_00C1DD7C) formatted "ShatterPlanes%d" (00BBBADC, 009CF640) with 0; the
    /// asset manager's (DAT_00BFAEE0) Get_HTree (vt+0x54) of it. While a tree comes back: a pivot count above 1 and below
    /// 0x20 -&gt; a leaf counter 0, the tree's base pose with the identity (009895B0), a new node (0x20) for pivot 1
    /// (009AD120) appended to 00C0C940 (growth: capacity + capacity / 4, at least capacity + 4, 0 when not positive,
    /// through vt+4; a failed grow leaves it out); the name formatted again with 00C0C940's count (not a loop counter: a
    /// tree left out asks for the same name again) and Get_HTree of it. Last the string released (009CF4B0).</summary>
    public static void SetUpPlanes()
    {
        Elements.Resize(0x20);
        var name = new EnbStringClass();
        FormatPlanesName(ref name, 0);
        var tree = EnbW3DAssetManager.Instance!.GetHTree(Encoding.ASCII.GetString(name.Text));
        while (tree is not null)
        {
            if (1 < tree.PivotCount && tree.PivotCount < 0x20)
            {
                int leaves = 0;
                tree.UpdateBasePose(EnbMatrix3D.Identity);
                var node = new EnbShatterPlaneNode(tree, 1, ref leaves);
                Planes.Add(node);
            }
            FormatPlanesName(ref name, Planes.Count);
            tree = EnbW3DAssetManager.Instance!.GetHTree(Encoding.ASCII.GetString(name.Text));
        }
        name.Free();
    }

    /// <summary>009AD810: each of 00C0CB60's first count elements released (+4 - 1, vt+0 at zero) and its slot 0, the
    /// count 0 (the storage kept); each of 00C0C940's trees deleted (its children through 009AD8E0(1), +0x14 = +0x10 =
    /// 0, freed) and its slot 0, the count 0; then a capacity / 4 (truncated) above 0 -&gt; vt+4(0).</summary>
    public static void TearDownPlanes()
    {
        for (int i = 0; i < Elements.Count; i++)
        {
            Elements[i]?.ReleaseRef();
            Elements[i] = null;
        }
        Elements.Count = 0;
        for (int i = 0; i < Planes.Count; i++)
        {
            Planes[i]?.Delete();
            Planes[i] = null;
        }
        Planes.Reset(true);
    }

    /// <summary>009AC240 (fastcall), the vertex reset: +0..+0x10 0 (the position, the normal's x and y), +0x14 1.0f, the
    /// pass count 0; per pass slot both colours 0xFFFFFFFF and its two UV pairs 0.</summary>
    public static void ResetVertex(ref EnbShatterVertex vertex)
    {
        vertex.Position = default;
        vertex.Normal = new Vector3(0f, 0f, 1f);
        vertex.PassCount = 0;
        for (int k = 0; k < 4; k++)
        {
            vertex.ColourA[k] = 0xFFFFFFFF;
            vertex.ColourB[k] = 0xFFFFFFFF;
            vertex.UV[2 * k] = default;
            vertex.UV[2 * k + 1] = default;
        }
    }

    /// <summary>009AC340(source) (thiscall), the vertex copy: nothing onto itself; the position, the normal and the pass
    /// count; per pass below the (new) count the two colours and the two UV pairs. Pass slots at or above the count keep
    /// what they held.</summary>
    public static void CopyVertex(ref EnbShatterVertex target, ref EnbShatterVertex source)
    {
        if (Unsafe.AreSame(ref target, ref source)) return;
        target.Position = source.Position;
        target.Normal = source.Normal;
        target.PassCount = source.PassCount;
        for (int p = 0; p < target.PassCount; p++)
        {
            target.ColourA[p] = source.ColourA[p];
            target.ColourB[p] = source.ColourB[p];
            for (int s = 0; s < 2; s++) target.UV[2 * p + s] = source.UV[2 * p + s];
        }
    }

    /// <summary>009AC750(source) (thiscall), the polygon copy: nothing onto itself; +0, the vertex count, the plane
    /// (+0xBA8..+0xBB4), then each vertex below the count through 009AC340.</summary>
    public static void CopyPolygon(ref EnbShatterPolygon target, ref EnbShatterPolygon source)
    {
        if (Unsafe.AreSame(ref target, ref source)) return;
        target.Field0 = source.Field0;
        target.VertexCount = source.VertexCount;
        target.Plane = source.Plane;
        for (int i = 0; i < target.VertexCount; i++) CopyVertex(ref target.Vertices[i], ref source.Vertices[i]);
    }

    /// <summary>009AF0C0(minimum) (thiscall), a piece vector's grow: capacity + capacity / 4 (truncated toward zero), at
    /// least capacity + 4, at least minimum; vt+4 (Resize) with it, its result returned.</summary>
    public static bool GrowPiece(ref EnbHeapSimpleDynVec<EnbShatterPolygon> piece, int minimum) => piece.Grow(minimum, &ConstructPolygon);

    /// <summary>009AC7D0 (fastcall; traced by hand on the x87 stack), the polygon's plane: over vertex i and next = (i +
    /// 1) % count the Newell sums a += (yi - yn) * (zi + zn), b += (zi - zn) * (xi + xn), c += (xi - xn) * (yn + yi) and
    /// the position sums; the centroid = each sum / count; length = sqrt((c * c + b * b) + a * a) (stored as a float,
    /// FSQRT, stored as a float); the plane (a / length, b / length, c / length) and the distance (nx * mx + nz * mz) + ny
    /// * my. Every step is a 24-bit result (the doubles hold float values).</summary>
    public static void FitPlane(ref EnbShatterPolygon polygon)
    {
        float a = 0f, b = 0f, c = 0f, sx = 0f, sy = 0f, sz = 0f;
        int count = polygon.VertexCount;
        int i = 0;
        if (0 < count)
        {
            do
            {
                ref var v = ref polygon.Vertices[i];
                i++;
                ref var n = ref polygon.Vertices[i % count];
                a = a + (v.Position.Z + n.Position.Z) * (v.Position.Y - n.Position.Y);
                b = b + (v.Position.Z - n.Position.Z) * (v.Position.X + n.Position.X);
                c = c + (v.Position.X - n.Position.X) * (n.Position.Y + v.Position.Y);
                sx = sx + v.Position.X;
                sy = sy + v.Position.Y;
                sz = sz + v.Position.Z;
            } while (i < count);
        }
        float fcount = count;
        float mx = sx / fcount;
        float my = sy / fcount;
        float mz = sz / fcount;
        float length2 = (c * c + b * b) + a * a;
        float length = MathF.Sqrt(length2);
        float nx = a / length;
        float ny = b / length;
        float nz = c / length;
        polygon.Plane = new Vector4(nx, ny, nz, (nx * mx + nz * mz) + ny * my);
    }

    /// <summary>009AC3F0(a, b, t, out) (cdecl), the vertex lerp: out's pass count = a's; each of the position and normal
    /// components (b - a) * t + a; length2 = (nx * nx + ny * ny) + nz * nz, and unless it is 0 or unordered (FCOMP, TEST
    /// AH,0x40) the normal times 00447C40(length2) (EnbCollisionMath.InvSqrt); per pass below a's count both UV pairs
    /// through 009AC520 ((b - a) * t + a per component). The colours are not written: out keeps its own.</summary>
    public static void LerpVertex(ref EnbShatterVertex a, ref EnbShatterVertex b, float t, ref EnbShatterVertex result)
    {
        result.PassCount = a.PassCount;
        result.Position.X = (b.Position.X - a.Position.X) * t + a.Position.X;
        result.Position.Y = (b.Position.Y - a.Position.Y) * t + a.Position.Y;
        result.Position.Z = (b.Position.Z - a.Position.Z) * t + a.Position.Z;
        result.Normal.X = (b.Normal.X - a.Normal.X) * t + a.Normal.X;
        result.Normal.Y = (b.Normal.Y - a.Normal.Y) * t + a.Normal.Y;
        result.Normal.Z = (b.Normal.Z - a.Normal.Z) * t + a.Normal.Z;
        float x = result.Normal.X, y = result.Normal.Y, z = result.Normal.Z;
        float length2 = (x * x + y * y) + z * z;
        if (!(length2 == 0f || float.IsNaN(length2)))
        {
            float f = EnbCollisionMath.InvSqrt(length2);
            result.Normal.X = f * result.Normal.X;
            result.Normal.Y = f * result.Normal.Y;
            result.Normal.Z = f * result.Normal.Z;
        }
        for (int p = 0; p < a.PassCount; p++)
        {
            for (int s = 0; s < 2; s++)
            {
                Vector2 ua = a.UV[2 * p + s], ub = b.UV[2 * p + s];
                result.UV[2 * p + s] = new Vector2((ub.X - ua.X) * t + ua.X, (ub.Y - ua.Y) * t + ua.Y);
            }
        }
    }

    /// <summary>DAT_00AE7840: 1e-4f, the front side test (above it: front).</summary>
    private static readonly float SideFront = BitConverter.Int32BitsToSingle(0x38D1B717);
    /// <summary>DAT_00AE785C: -1e-4f, the back side test (below it, or unordered: back).</summary>
    private static readonly float SideBack = BitConverter.Int32BitsToSingle(unchecked((int)0xB8D1B717));
    /// <summary>DAT_00AE7928: 1e-6f, the closest two vertices may be.</summary>
    private static readonly float VertexEpsilon = BitConverter.Int32BitsToSingle(0x358637BD);

    // The side of a distance (FCOM DAT_00AE7840, TEST AH,0x41; FCOMP DAT_00AE785C, TEST AH,0x1): 1 front, 2 back
    // (below or unordered), 4 on the plane.
    private static int SideOf(float d) => d > SideFront ? 1 : !(d >= SideBack) ? 2 : 4;

    // The position of vertex slot i, read as retail reads it: slot 24 starts at +0xBA8, the plane.
    private static Vector3 SlotPosition(ref EnbShatterPolygon polygon, int i) =>
        i == 24 ? new Vector3(polygon.Plane.X, polygon.Plane.Y, polygon.Plane.Z) : polygon.Vertices[i].Position;

    // dist = sqrt((dz * dz + dy * dy) + dx * dx) with d = a - b; the sum stored as a float, FSQRT, stored as a float.
    private static float Distance(Vector3 a, Vector3 b)
    {
        float dx = a.X - b.X;
        float dy = a.Y - b.Y;
        float dz = a.Z - b.Z;
        float sum = (dz * dz + dy * dy) + dx * dx;
        return MathF.Sqrt(sum);
    }

    // Appends a copy of vertex to polygon (count + 1, then 009AC340 into the old count's slot).
    private static void Append(ref EnbShatterPolygon polygon, ref EnbShatterVertex vertex)
    {
        int slot = polygon.VertexCount;
        polygon.VertexCount = slot + 1;
        CopyVertex(ref polygon.Vertices[slot], ref vertex);
    }

    /// <summary>009AC9E0(plane, front, back) (thiscall, RET 0xC), the polygon split by a plane (the node's normal +0 and
    /// distance +0xC). front and back get a copy of the polygon (009AC750 inlined; nothing onto itself), both counts 0,
    /// the stack vertex reset (009AC240), both counts 0 again. The first vertex off the plane, as (z * nz + x * nx) + y *
    /// ny - d, sets the previous side (4 when every vertex is on it, its index then the count); the walk starts at (that
    /// index + 1) % count (IDIV) and runs count times, each vertex's side as (z * nz + y * ny) + x * nx - d against the
    /// previous one: front to front / on, and back to back / on: the vertex to its side (on also sets the pending side 1 /
    /// 2); front to back: t from the previous vertex P, the lerp 009AC3F0(P, v, t) into the stack vertex, it to front, to
    /// back, then the vertex to back; back to front: the same with back first, then the vertex to front; on to front: P to
    /// front first when pending is 2, then the vertex; on to on: the vertex to front when pending is 1, else to back; on
    /// to back: P to back first when pending is 1, then the vertex. t = -((P.y * ny + P.z * nz) + nx * P.x - d) / ((dx *
    /// nx + dz * nz) + dy * ny) (front to back) or -((P.z * nz + P.x * nx) + P.y * ny - d) / the same (back to front),
    /// with d = v - P, and 0 where the divisor is 0 or unordered (FCOM DAT_00AE7244, TEST AH,0x40). Then 009AC7D0 on front
    /// and back, and each degenerate one (009ACEF0) cleaned (009AD050).</summary>
    public static void SplitPolygon(ref EnbShatterPolygon polygon, Vector3 normal, float distance,
        ref EnbShatterPolygon front, ref EnbShatterPolygon back)
    {
        CopyPolygon(ref front, ref polygon);
        CopyPolygon(ref back, ref polygon);
        back.VertexCount = 0;
        front.VertexCount = 0;
        // ESP + 0x2C: the stack vertex the intersections are built in.
        var cut = new EnbShatterVertex();
        ResetVertex(ref cut);
        front.VertexCount = 0;
        back.VertexCount = 0;

        int count = polygon.VertexCount;
        int i = 0;
        int previous = 4;
        for (; i < count; i++)
        {
            ref var v = ref polygon.Vertices[i];
            float d = (v.Position.Z * normal.Z + v.Position.X * normal.X) + v.Position.Y * normal.Y - distance;
            if (d > SideFront) { previous = 1; break; }
            if (!(d >= SideBack)) { previous = 2; break; }
        }
        int next = (i + 1) % count;
        // ESP + 0x1C: the side a run of on-plane vertices came from (0 none).
        int pending = 0;
        for (int k = 0; k < count;)
        {
            ref var v = ref polygon.Vertices[next];
            float d = (v.Position.Z * normal.Z + v.Position.Y * normal.Y) + v.Position.X * normal.X - distance;
            int side = SideOf(d);
            if (previous == 1)
            {
                if (side == 1)
                    Append(ref front, ref v);
                else if (side == 4)
                {
                    pending = 1;
                    Append(ref front, ref v);
                }
                else
                {
                    ref var p = ref polygon.Vertices[i];
                    float dx = v.Position.X - p.Position.X;
                    float dy = v.Position.Y - p.Position.Y;
                    float dz = v.Position.Z - p.Position.Z;
                    float divisor = (dx * normal.X + dz * normal.Z) + dy * normal.Y;
                    float t = 0f;
                    if (!(divisor == 0f || float.IsNaN(divisor)))
                        t = -((p.Position.Y * normal.Y + p.Position.Z * normal.Z) + normal.X * p.Position.X - distance) / divisor;
                    LerpVertex(ref p, ref v, t, ref cut);
                    Append(ref front, ref cut);
                    Append(ref back, ref cut);
                    Append(ref back, ref v);
                }
            }
            else if (previous == 2)
            {
                if (side == 1)
                {
                    ref var p = ref polygon.Vertices[i];
                    float dx = v.Position.X - p.Position.X;
                    float dy = v.Position.Y - p.Position.Y;
                    float dz = v.Position.Z - p.Position.Z;
                    float divisor = (dx * normal.X + dz * normal.Z) + dy * normal.Y;
                    float t = 0f;
                    if (!(divisor == 0f || float.IsNaN(divisor)))
                        t = -((p.Position.Z * normal.Z + p.Position.X * normal.X) + p.Position.Y * normal.Y - distance) / divisor;
                    LerpVertex(ref p, ref v, t, ref cut);
                    Append(ref back, ref cut);
                    Append(ref front, ref cut);
                    Append(ref front, ref v);
                }
                else if (side == 4)
                {
                    pending = 2;
                    Append(ref back, ref v);
                }
                else
                    Append(ref back, ref v);
            }
            else if (previous == 4)
            {
                if (side == 1)
                {
                    if (pending == 2) Append(ref front, ref polygon.Vertices[i]);
                    Append(ref front, ref v);
                }
                else if (side == 4)
                {
                    if (pending == 1) Append(ref front, ref v);
                    else Append(ref back, ref v);
                }
                else
                {
                    if (pending == 1) Append(ref back, ref polygon.Vertices[i]);
                    Append(ref back, ref v);
                }
            }
            // A previous side other than 1 / 2 / 4 adds nothing (falls through to the step, as the asm).
            previous = side;
            i = next;
            count = polygon.VertexCount;
            next = (i + 1) % count;
            k++;
        }
        FitPlane(ref front);
        FitPlane(ref back);
        if (IsDegenerate(ref front)) CleanPolygon(ref front);
        if (IsDegenerate(ref back)) CleanPolygon(ref back);
    }

    /// <summary>009ACEF0 (fastcall), the degenerate test: true under 3 vertices; true when any two vertices (i below j)
    /// are closer than DAT_00AE7928 (sqrt((dz * dz + dy * dy) + dx * dx), unordered counts as closer); then per vertex
    /// (pz * z + py * y) + px * x - pw: off the plane (above DAT_00AE7840, or not at or above DAT_00AE785C) refits the
    /// plane (009AC7D0) and tests again, still off -&gt; true. False otherwise.</summary>
    public static bool IsDegenerate(ref EnbShatterPolygon polygon)
    {
        if (polygon.VertexCount <= 2) return true;
        for (int i = 0; i < polygon.VertexCount; i++)
        {
            for (int j = i + 1; j < polygon.VertexCount; j++)
            {
                if (!(Distance(polygon.Vertices[i].Position, polygon.Vertices[j].Position) >= VertexEpsilon)) return true;
            }
        }
        for (int k = 0; k < polygon.VertexCount; k++)
        {
            ref var v = ref polygon.Vertices[k];
            Vector4 p = polygon.Plane;
            float d = (p.Z * v.Position.Z + p.Y * v.Position.Y) + v.Position.X * p.X - p.W;
            if (d > SideFront || !(d >= SideBack))
            {
                FitPlane(ref polygon);
                p = polygon.Plane;
                d = (p.Z * v.Position.Z + p.Y * v.Position.Y) + p.X * v.Position.X - p.W;
                if (d > SideFront || !(d >= SideBack)) return true;
            }
        }
        return false;
    }

    /// <summary>009AD050 (fastcall), the clean-up: from i = 1 while i - 1 is below the count, vertex i - 1 against slot
    /// i (the slot at the count is read too: what it holds, slot 24 being the plane at +0xBA8): closer than DAT_00AE7928
    /// (or unordered) drops slot i (the slots above it moved down one through 009AC340, the count - 1, i kept), else i +
    /// 1. Returns !009ACEF0.</summary>
    public static bool CleanPolygon(ref EnbShatterPolygon polygon)
    {
        if (0 < polygon.VertexCount)
        {
            int i = 1;
            do
            {
                if (!(Distance(polygon.Vertices[i - 1].Position, SlotPosition(ref polygon, i)) >= VertexEpsilon))
                {
                    for (int m = i; m < polygon.VertexCount - 1; m++)
                        CopyVertex(ref polygon.Vertices[m], ref polygon.Vertices[m + 1]);
                    polygon.VertexCount--;
                }
                else
                    i++;
            } while (i - 1 < polygon.VertexCount);
        }
        return !IsDegenerate(ref polygon);
    }

    /// <summary>00943D50 (InitializeDefaultVector4): (0, 0, 1.0f, 0).</summary>
    private static readonly Vector4 DefaultPlane = new(0f, 0f, 1f, 0f);

    /// <summary>009AD330(polygon) (thiscall on the node, RET 4), the slice of a polygon through a ShatterPlanes tree. Its
    /// 0x1770-byte frame holds two polygons, front (ESP + 0x10) and back (ESP + 0xBC8): each constructed with its 24
    /// vertices reset (009AC240) and the plane 00943D50, both counts 0. Each vertex's side, as (x * nx + z * nz) + y * ny
    /// - d against DAT_00AE7840 / DAT_00AE785C, is ORed into a mask: exactly 4 (all on the plane, at least one vertex) or
    /// no bit but 1 / 4 (all front, or no vertices) copies the polygon to front; no bit but 2 / 4 copies it to back; else
    /// (front and back) 009AC9E0 splits it into front and back (the copies are 009AC750 inlined, nothing onto itself).
    /// Then per side, front first: no child (+0x10 / +0x14 null) and 3 or more vertices appends the polygon to piece +0x18
    /// / +0x1C (00C0C960 + 0x10 * leaf: when the count is not below the capacity 009AF0C0(0) first, nothing appended when
    /// it fails; count + 1, 009AC750 into the old count's slot); a child and 3 or more vertices recurses into
    /// it.</summary>
    public static void SlicePolygon(EnbShatterPlaneNode node, ref EnbShatterPolygon polygon)
    {
        // The two frame polygons are C# locals: nothing heap-held points at them. Their +0 is not written at entry in
        // retail (stack contents); every path that appends one copies the source's +0 over it first.
        var front = new EnbShatterPolygon();
        front.VertexCount = 0;
        for (int i = 0; i < 24; i++) ResetVertex(ref front.Vertices[i]);
        front.Plane = DefaultPlane;
        var back = new EnbShatterPolygon();
        back.VertexCount = 0;
        for (int i = 0; i < 24; i++) ResetVertex(ref back.Vertices[i]);
        back.Plane = DefaultPlane;
        front.VertexCount = 0;
        back.VertexCount = 0;

        int count = polygon.VertexCount;
        int sides = 0;
        for (int i = 0; i < count; i++)
        {
            ref var v = ref polygon.Vertices[i];
            float d = (v.Position.X * node.Normal.X + v.Position.Z * node.Normal.Z) + v.Position.Y * node.Normal.Y - node.Distance;
            sides |= SideOf(d);
        }
        int kind;
        if (sides == 4) kind = 4;
        else if ((sides & ~5) == 0) kind = 1;
        else kind = (sides & ~6) != 0 ? 8 : 2;

        if (kind == 1 || kind == 4)
            CopyPolygon(ref front, ref polygon);
        else if (kind == 2)
            CopyPolygon(ref back, ref polygon);
        else
            SplitPolygon(ref polygon, node.Normal, node.Distance, ref front, ref back);

        if (node.Front == null)
        {
            if (front.VertexCount >= 3) AppendToPiece(ref Pieces[node.FrontLeaf], ref front);
        }
        else if (front.VertexCount >= 3)
            SlicePolygon(node.Front, ref front);

        if (node.Back == null)
        {
            if (back.VertexCount >= 3) AppendToPiece(ref Pieces[node.BackLeaf], ref back);
        }
        else if (back.VertexCount >= 3)
            SlicePolygon(node.Back, ref back);
    }

    // 009AD330's leaf append: the count not below the capacity -> 009AF0C0(0), nothing appended when it fails; then
    // count + 1 and 009AC750 into the old count's slot.
    private static void AppendToPiece(ref EnbHeapSimpleDynVec<EnbShatterPolygon> piece, ref EnbShatterPolygon polygon)
    {
        if (piece.Count >= piece.Capacity && !GrowPiece(ref piece, 0)) return;
        int slot = piece.Count;
        piece.Count = slot + 1;
        CopyPolygon(ref piece[slot], ref polygon);
    }

    /// <summary>DAT_00AF8428: 5.0f, the sphere radius 009AD930 scales the model to.</summary>
    private static readonly float SliceRadius = BitConverter.Int32BitsToSingle(0x40A00000);

    /// <summary>00C0CB70: 009AD930's transformed positions (SimpleVecClass&lt;Vector3&gt;: +4 the data, +8 the capacity;
    /// vt+4 Resize 009636F0).</summary>
    public static EnbHeapSimpleVec<Vector3> SlicePositions;

    /// <summary>009ADF30(pass) (thiscall on the description, RET 4): the DCG colour source of the pass (+0x54 + 4 * pass):
    /// 1 the DCG colours (+0x4C), 2 the DIG colours (+0x50), their data (+8); any other source, or no array,
    /// null.</summary>
    public static EnbShareBuffer<uint> ColourArrayA(EnbMaterialDescription description, int pass) =>
        description.DiffuseColorSource[pass] switch
        {
            1 => description.DiffuseColors,
            2 => description.SpecularColors,
            _ => default,
        };

    /// <summary>009ADF70(pass) (thiscall on the description, RET 4): the same over the DIG colour source of the pass
    /// (+0x64 + 4 * pass).</summary>
    public static EnbShareBuffer<uint> ColourArrayB(EnbMaterialDescription description, int pass) =>
        description.IlluminationColorSource[pass] switch
        {
            1 => description.DiffuseColors,
            2 => description.SpecularColors,
            _ => default,
        };

    // 009AD930's UV source of pass k, stage s: the UV set index (+0x2C + 4(2k + s)); -1 -> null, else that set's array
    // (+0xC + 4 * index) data (+8), null when the set has none.
    private static EnbShareBuffer<Vector2> UVSource(EnbMaterialDescription description, int pass, int stage)
    {
        int index = description.UVSetIndex[2 * pass + stage];
        if (index == -1) return default;
        return description.UVArrays[index];
    }

    /// <summary>009AD930(mesh, from, offset) (cdecl), the ShatterPlanes slicing of a mesh. Nothing without a ShatterPlanes
    /// tree (00C0C94C). The 32 piece counts 0; the old elements (00C0CB60) released (vt+0 at zero), each slot cleared, the
    /// count 0. The model (0093EDB0, referenced): more than 4 passes, or any pass with per-polygon vertex materials
    /// (+0xD4), per-polygon shaders (+0xE4) or a per-polygon texture array (+0xB4, both stages) -&gt; released, nothing
    /// else. The tree = 00C0C944[_rand % count]; the mesh's vt+0x4C; M = the mesh transform (+0x1C); target = from + offset
    /// (per axis); L = Obj_Look_At(from, target, 0) (008C2780); A = L's orthonormal inverse (008C2BD0) times M (008C2CD0);
    /// B = A's orthonormal inverse; s = DAT_00AF8428 / the model sphere's radius (0092A8E0), A = diag(s) times A, B = B
    /// times diag(MaximumNormalizedReaction (1.0f) / s). The indices (+0x2C +8), positions (+0x30 +8), normals (0092C680);
    /// 00C0CB70 resized (009636F0) to the vertex count (+0x28) when its capacity is below it, the positions through A into
    /// it (008D3260). The layout (ESP + 0x110): [0] the pass count; per pass k 009ADF30 / 009ADF70 at [1 + k] / [5 + k],
    /// the UV sources at [9 + 2k + s] (the port keeps 0 / 1 where retail keeps the data pointers; 009AE070 only tests
    /// them). Per triangle (+0x24): a polygon (+0 not written in retail: 0 here), its 24 vertices reset (009AC240), the
    /// plane 00943D50, count 0; per corner the pass count, the moved position and the normal of its index, and per pass k
    /// below 4 the colour A / B and both UV pairs where the source is set; count 3, 009AC7D0, 009AD330 on the tree. Then
    /// 009AE070(B, mesh, layout) (the call at 009ADF08) and the model released. </summary>
    public static void ShatterMesh(EnbMeshClass mesh, Vector3 from, Vector3 offset)
    {
        if (Planes.Count == 0) return;
        for (int i = 0; i < Pieces.Length; i++) Pieces[i].Count = 0;
        for (int i = 0; i < Elements.Count; i++)
        {
            Elements[i]?.ReleaseRef();
            Elements[i] = null;
        }
        Elements.Count = 0;
        var model = EnbRenderObjectInstanceLocal.GetModel(mesh)!;
        var description = model.CurrentMaterial;
        int passes = description.PassCount;
        if (passes > 4)
        {
            model.ReleaseRef();
            return;
        }
        for (int p = 0; p < passes; p++)
        {
            if (!description.PolygonVertexMaterials[p].IsNull || !description.PolygonShaders[p].IsNull
                || !description.PolygonTextures[2 * p].IsNull || !description.PolygonTextures[2 * p + 1].IsNull)
            {
                model.ReleaseRef();
                return;
            }
        }
        var tree = Planes[EnbCrtRand.Shared.Next() % Planes.Count]!;
        mesh.ValidateTransform();
        EnbMatrix3D m = mesh.Transform;
        var target = new Vector3(from.X + offset.X, from.Y + offset.Y, from.Z + offset.Z);
        var look = EnbRingRenderObjClass.ObjLookAt(from, target);
        var lookInverse = look.OrthonormalInverse();
        var toSlice = EnbMatrix3D.MultiplyTransform(in lookInverse, in m);
        var fromSlice = toSlice.OrthonormalInverse();
        float radius = model.GetSphere().Radius;
        float s = SliceRadius / radius;
        float unscale = 1f / s;
        var scale = new EnbMatrix3D { M11 = s, M22 = s, M33 = s };
        var back = new EnbMatrix3D { M11 = unscale, M22 = unscale, M33 = unscale };
        toSlice = EnbMatrix3D.MultiplyTransform(in scale, in toSlice);
        fromSlice = EnbMatrix3D.MultiplyTransform(in fromSlice, in back);

        Span<ushort> indices = model.PolygonIndices;
        Span<Vector3> positions = model.Positions;
        Span<Vector3> normals = model.GetNormals();
        if (SlicePositions.Size < model.VertexCount) SlicePositions.Resize(model.VertexCount);
        var moved = SlicePositions.Span;
        EnbMeshDeform.Transform3x4(moved, positions, in toSlice, model.VertexCount);

        Span<int> layout = stackalloc int[17];
        layout[0] = description.PassCount;
        for (int k = 0; k < 4; k++)
        {
            layout[1 + k] = ColourArrayA(description, k).IsNull ? 0 : 1;
            layout[5 + k] = ColourArrayB(description, k).IsNull ? 0 : 1;
            for (int stage = 0; stage < 2; stage++)
                layout[9 + 2 * k + stage] = UVSource(description, k, stage).IsNull ? 0 : 1;
        }

        int corner = 0;
        for (int t = 0; t < model.PolygonCount; t++)
        {
            var polygon = new EnbShatterPolygon();
            polygon.VertexCount = 0;
            for (int i = 0; i < 24; i++) ResetVertex(ref polygon.Vertices[i]);
            polygon.Plane = DefaultPlane;
            for (int v = 0; v < 3; v++)
            {
                ref var vertex = ref polygon.Vertices[v];
                vertex.PassCount = layout[0];
                int index = indices[corner];
                vertex.Position = moved[index];
                vertex.Normal = normals![index];
                for (int k = 0; k < 4; k++)
                {
                    var colourA = ColourArrayA(description, k);
                    if (!colourA.IsNull) vertex.ColourA[k] = colourA[index];
                    var colourB = ColourArrayB(description, k);
                    if (!colourB.IsNull) vertex.ColourB[k] = colourB[index];
                    for (int stage = 0; stage < 2; stage++)
                    {
                        var uv = UVSource(description, k, stage);
                        if (!uv.IsNull) vertex.UV[2 * k + stage] = uv[index];
                    }
                }
                corner++;
            }
            polygon.VertexCount = 3;
            FitPlane(ref polygon);
            SlicePolygon(tree, ref polygon);
        }
        BuildElements(in fromSlice, mesh, layout);
        model.ReleaseRef();
    }

    // 009CF640("ShatterPlanes%d", n): the _vsnprintf into the zeroed 0x200-byte stack buffer, then into the string.
    private static void FormatPlanesName(ref EnbStringClass name, int n)
    {
        Span<byte> buffer = stackalloc byte[0x200];
        buffer.Clear();
        "ShatterPlanes"u8.CopyTo(buffer);
        Utf8Formatter.TryFormat(n, buffer[13..], out _);
        name.SetFormatted(buffer);
    }

    /// <summary>009AE070(transform, mesh, layout) (cdecl), in the asm order. The old elements (00C0CB60) released (vt+0 at
    /// zero), each slot cleared, the count 0. The mesh's model (0093EDB0, referenced; read without a test). Per piece with
    /// polygons: polygons = the sum of (count - 2), vertices = the sum of counts; a new element 00976320(polygons, vertices)
    /// and a new material info 00951A90; the model's Bits 0x10 -> the element model's Bits |= 0x10 (0067FC20 through
    /// 0040D99A); the element description's pass count (+0x7C +0) = layout[0]; per pass p of the model's description
    /// (+0x7C): its vertex material (+0xA4 + 4p) referenced and appended to the info (007B45D0 through 004023B0), its stage
    /// textures (+0x74 + 4(2p + s)) to the info's textures (00951D50); the element's vt+0x1C8(info); per pass p:
    /// 00976A60(the vertex material, 0, p), the shader (+0x94 + 4p) a copy (00497330) to the element model's pass p
    /// (0051A650), each stage texture set (00946CC0(texture, p, s)); the info released. Per polygon: +0xE4 = 0, +0xEC = 1,
    /// +0xE8 = +0xE0; per vertex the position through the 3x4 transform (009AE339..009AE3D1: x = ((m11 * px + py *
    /// m12) + m13 * pz) + m14, y = ((py * m22 + m23 * pz) + m21 * px) + m24, z = ((m33 * pz + py * m32) + m31 * px) + m34)
    /// to the model's positions at +0xE0; the normal copied to the normals of 009AE900; per layout pass k: the colour =
    /// layout[1 + k] set: the first colour, else 0; layout[5 + k] set: modulated with the second (see <see
    /// cref="Modulate"/>); stored in the description's colour array 0 (0048FE60 through 0040B122, made when missing) at
    /// +0xE0; each stage s with layout[9 + 2k + s] set: the UV pair 2k + s into the description's UV array s (0051A4F0
    /// through 0040B5E6, made when missing); then the append 00976010; after the polygon +0xE4 = 0. Then the model's Bits |=
    /// 1; the box (vt+0xF4) centre c: the move 00976970(-c); the 3x4 (1, 0, 0, (0 + 0) + c.x; 0, 1, 0, (0 + 0) + c.y; 0, 0,
    /// 1, (0 + 0) + c.z); the mesh's Validate_Transform (vt+0x4C) and that times the mesh's transform (008C2CD0(local, mesh
    /// +0x1C, local)); the element's Set_Transform (vt+0x50); the model's Bits |= 1, |= 2, &amp;= ~4; appended to 00C0CB60
    /// (SimpleDynVecClass growth through vt+4; a failed grow leaves it out). Last the model released.</summary>
    public static void BuildElements(in EnbMatrix3D transform, EnbMeshClass mesh, ReadOnlySpan<int> layout)
    {
        for (int i = 0; i < Elements.Count; i++)
        {
            Elements[i]?.ReleaseRef();
            Elements[i] = null;
        }
        Elements.Count = 0;
        var model = EnbRenderObjectInstanceLocal.GetModel(mesh);
        for (int piece = 0; piece < Pieces.Length; piece++)
        {
            ref var polygonsOfPiece = ref Pieces[piece];
            int count = polygonsOfPiece.Count;
            if (count <= 0) continue;
            int polygons = 0, vertices = 0;
            for (int j = 0; j < count; j++)
            {
                int n = polygonsOfPiece[j].VertexCount;
                vertices += n;
                polygons = polygons + n - 2;
            }
            var element = new EnbInterfaceElementRenderObj(polygons, vertices);
            var info = new EnbMaterialInfoClass();
            if ((model!.Bits & (EnbMeshModelBits)0x10) != 0) element.Model!.Bits |= (EnbMeshModelBits)0x10;
            element.Model!.Material!.PassCount = layout[0];
            var source = model.CurrentMaterial;
            for (int p = 0; p < source.PassCount; p++)
            {
                var vmat = source.VertexMaterials[p];
                if (vmat is not null)
                {
                    vmat.AddRef();
                    info.VertexMaterials.Add(vmat);
                }
                for (int s = 0; s < 2; s++)
                {
                    var texture = source.Textures[p * 2 + s];
                    if (texture is not null) info.AddTexture(texture);
                }
            }
            element.SetMaterialInfo(info);
            for (int p = 0; p < source.PassCount; p++)
            {
                element.SetVertexMaterialSlot(source.VertexMaterials[p], false, p);
                element.Model!.Material!.SetShader(source.Shaders[p], p);
                for (int s = 0; s < 2; s++)
                {
                    var texture = source.Textures[p * 2 + s];
                    if (texture is not null) element.Model!.Material!.SetTexture(texture, p, s);
                }
            }
            info.ReleaseRef();
            for (int j = 0; j < count; j++)
            {
                ref var polygon = ref polygonsOfPiece[j];
                element.FieldE4 = 0;
                element.FieldEC = 1;
                element.FieldE8 = element.FieldE0;
                for (int v = 0; v < polygon.VertexCount; v++)
                {
                    ref var src = ref polygon.Vertices[v];
                    AppendVertex(element, in transform, ref src, layout);
                }
                element.FieldE4 = 0;
            }
            element.Model!.Bits |= (EnbMeshModelBits)1;
            Vector3 c = element.GetBoundingBox().Center;
            var offset = new Vector3(-c.X, -c.Y, -c.Z);
            element.Translate(offset);
            float zero = 0f;
            var local = new EnbMatrix3D
            {
                M11 = 1f, M12 = 0f, M13 = 0f, M14 = (zero + 0f) + c.X,
                M21 = 0f, M22 = 1f, M23 = 0f, M24 = (zero + 0f) + c.Y,
                M31 = 0f, M32 = 0f, M33 = 1f, M34 = (zero + zero) + c.Z,
            };
            mesh.ValidateTransform();
            local = EnbMatrix3D.MultiplyTransform(in local, in mesh.Transform);
            element.SetTransform(in local);
            element.Model!.Bits |= (EnbMeshModelBits)1;
            element.Model!.Bits |= (EnbMeshModelBits)2;
            element.Model!.Bits &= ~(EnbMeshModelBits)4;
            Elements.Add(element);
        }
        model?.ReleaseRef();
    }

    // One vertex of 009AE070's inner loop (009AE2FD..009AE6F5).
    private static void AppendVertex(EnbInterfaceElementRenderObj element, in EnbMatrix3D m, ref EnbShatterVertex src,
        ReadOnlySpan<int> layout)
    {
        var model = element.Model!;
        Vector3 p = src.Position;
        float y = ((p.Y * m.M22) + (m.M23 * p.Z)) + (m.M21 * p.X) + m.M24;
        float z = ((m.M33 * p.Z) + (p.Y * m.M32)) + (m.M31 * p.X) + m.M34;
        float x = ((m.M11 * p.X) + (p.Y * m.M12)) + (m.M13 * p.Z) + m.M14;
        Span<Vector3> positions = model.Positions;
        positions[element.FieldE0].X = x;
        positions[element.FieldE0].Y = y;
        positions[element.FieldE0].Z = z;
        Span<Vector3> normals = NormalsOf(model);
        normals[element.FieldE0].X = src.Normal.X;
        normals[element.FieldE0].Y = src.Normal.Y;
        normals[element.FieldE0].Z = src.Normal.Z;
        for (int k = 0; k < layout[0]; k++)
        {
            uint colour = 0;
            if (layout[1 + k] != 0) colour = src.ColourA[k];
            if (layout[5 + k] != 0) colour = Modulate(colour, src.ColourB[k]);
            model.Material!.GetColourArray(0, true)![element.FieldE0] = colour;
            for (int s = 0; s < 2; s++)
            {
                if (layout[9 + 2 * k + s] == 0) continue;
                Vector2 uv = src.UV[2 * k + s];
                var array = UVArray(model.Material!, s);
                array[element.FieldE0].X = uv.X;
                array[element.FieldE0].Y = uv.Y;
            }
        }
        element.AppendVertex();
    }

    /// <summary>009AE900 (fastcall): the model's Bits 0x4 -&gt; its vt+0x1C (00975390, the normals recomputed over the
    /// counts in use); then 0092C670, the normals' data.</summary>
    public static EnbShareBuffer<Vector3> NormalsOf(EnbRender2DClass model)
    {
        if ((model.Bits & (EnbMeshModelBits)4) != 0) model.UpdateNormals();
        return model.Normals;
    }

    /// <summary>009AE453..009AE62B: first = (a, r, g, b) bytes, second = (r, g, b); each byte FILD and times
    /// 1/255 (00AE8BB4, rounded to a float); r = (rA * k) * (rB * k), g = (gB * k) * (gA * k), b = (bB * k) * (bA * k), a
    /// = aA * k; packed under FLDCW 0xC00 (chop) as trunc(b * 255) | trunc(a * 255) &lt;&lt; 24 | trunc(r * 255) &lt;&lt;
    /// 16 | trunc(g * 255) &lt;&lt; 8 (the chopped FMUL then FISTP is the truncated exact product).</summary>
    public static uint Modulate(uint first, uint second)
    {
        float k = ColourScale;
        float gA = (float)(int)((first >> 8) & 0xFF) * k;
        float bA = (float)(int)(first & 0xFF) * k;
        float gB = (float)(int)((second >> 8) & 0xFF) * k;
        float bB = (float)(int)(second & 0xFF) * k;
        float g = gB * gA;
        float b = bB * bA;
        float a = (float)(int)(first >> 24) * k;
        float r = ((float)(int)((first >> 16) & 0xFF) * k) * ((float)(int)((second >> 16) & 0xFF) * k);
        int ia = Chop255(a), ib = Chop255(b), ig = Chop255(g), ir = Chop255(r);
        return unchecked((uint)(ib | (ia << 24) | (ir << 16) | (ig << 8)));
    }

    // FMUL by 255.0f and FISTP with the rounding control at chop: the exact product truncated.
    private static int Chop255(float v) => (int)((double)v * 255.0);

    // 0051A4F0(set, 1) on the description: the set's UV array, made (VertexCount entries, hash -1) when missing.
    private static EnbShareBuffer<Vector2> UVArray(EnbMaterialDescription description, int set)
    {
        if (description.UVArrays[set].IsNull)
        {
            description.UVArrays[set] = EnbShareBuffer<Vector2>.MakeHashed(description.VertexCount);
        }
        return description.UVArrays[set];
    }
}
