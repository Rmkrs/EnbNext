using System.Numerics;
using EnbNext.RetailMath;

namespace EnbNext.RetailRender;

/// <summary>The AABTree builder (0x18 bytes, constructor 009B4B30: all 0): the triangle count +0x08, the triangles +0x0C
/// (3 vertex indices each), the vertex count +0x10 and the vertices +0x14; Root is the built node tree. Retail makes the copies, each node and
/// each list by AllocateMemory for itself and frees them in 009B4B50; here they lie in one block of retail's heap that Dispose gives back.</summary>
public unsafe ref struct EnbAABTreeBuilder
{
    // The copies of the vertices and the triangles, the nodes, the list of the triangles and room for the back half of one that is parted.
    private void* _block;
    private EnbAABTreeBuilderNode* _free;
    private int* _back;

    /// <summary>DAT_00B14338: the on-plane tolerance of 009B57C0.</summary>
    private const float PlaneEpsilon = 0.001f;
    /// <summary>DAT_00AE7840: what 009B5590 grows the back box by.</summary>
    private const float BackGrowth = 1e-4f;
    /// <summary>The start of both boxes in 009B5590.</summary>
    private const float BoxStart = 1e5f;

    /// <summary>+0x08</summary>
    public int PolygonCount;
    /// <summary>+0x0C: 3 vertex indices a triangle.</summary>
    public Span<ushort> Polygons;
    /// <summary>+0x10</summary>
    public int VertexCount;
    /// <summary>+0x14</summary>
    public Span<Vector3> Vertices;
    /// <summary>The root node of the build (+0x00).</summary>
    public EnbAABTreeBuilderNode* Root;

    /// <summary>009B4B50.</summary>
    public void Dispose()
    {
        EnbRetailHeap.FreeMemory(_block);
        this = default;
    }

    private EnbAABTreeBuilderNode* NewNode()
    {
        var node = _free++;
        *node = default;
        return node;
    }

    /// <summary>009B57C0: per vertex d = vertex[axis] - value; bit 1 when d &gt; 0.001, bit 2 when d &lt; -0.001; none -&gt;
    /// 4 (on the plane), only 1 -&gt; 1 (front), only 2 -&gt; 2 (back), both -&gt; 8 (straddling).</summary>
    public readonly int ClassifyPolygon(int polygon, int axis, float value)
    {
        int bits = 0;
        for (int i = 0; i < 3; i++)
        {
            float d = Component(Vertices[Polygons[polygon * 3 + i]], axis) - value;
            if (d > PlaneEpsilon) bits |= 1;
            if (d < -PlaneEpsilon) bits |= 2;
        }
        return bits switch { 0 => 4, 1 => 1, 2 => 2, _ => 8 };
    }

    /// <summary>009B5C50: min / max folded over the polygon's 3 vertices, in order.</summary>
    public readonly void GetPolygonBounds(int polygon, ref Vector3 min, ref Vector3 max)
    {
        for (int i = 0; i < 3; i++)
        {
            var v = Vertices[Polygons[polygon * 3 + i]];
            FoldMin(ref min, v);
            FoldMax(ref max, v);
        }
    }

    /// <summary>009B5590: both boxes start at (1e5) / (-1e5); classes 1, 4 and 8 count front and extend the front box,
    /// polygons of type 2 the back; then the back box only grows by 1e-4; an empty side costs FLT_MAX (DAT_00B068F4), else the back
    /// volume times BackCount plus the front volume times FrontCount, in float (x87 at 24-bit precision: the device is
    /// made without FPU_PRESERVE).</summary>
    public readonly EnbAABTreeSplit ComputeSplitCost(int count, ReadOnlySpan<int> polygons, int axis, float value)
    {
        var split = new EnbAABTreeSplit
        {
            FrontMin = new Vector3(BoxStart), FrontMax = new Vector3(-BoxStart),
            BackMin = new Vector3(BoxStart), BackMax = new Vector3(-BoxStart),
        };
        for (int i = 0; i < count; i++)
        {
            int polygon = polygons[i];
            switch (ClassifyPolygon(polygon, axis, value))
            {
                case 1: case 4: case 8:
                    split.FrontCount++;
                    GetPolygonBounds(polygon, ref split.FrontMin, ref split.FrontMax);
                    break;
                case 2:
                    split.BackCount++;
                    GetPolygonBounds(polygon, ref split.BackMin, ref split.BackMax);
                    break;
            }
        }
        split.BackMin -= new Vector3(BackGrowth);
        split.BackMax += new Vector3(BackGrowth);
        if (split.FrontCount == 0 || split.BackCount == 0)
        {
            split.Cost = float.MaxValue;
        }
        else
        {
            var back = split.BackMax - split.BackMin;
            var front = split.FrontMax - split.FrontMin;
            float backCost = back.X * back.Y * back.Z * split.BackCount;
            float frontCost = front.X * front.Y * front.Z * split.FrontCount;
            split.Cost = backCost + frontCost;
        }
        split.Axis = axis;
        split.Value = value;
        return split;
    }

    /// <summary>009B52A0: min(count, 50) tries; each draws a polygon (rand % count), one of its vertices (rand % 3) and
    /// an axis (rand % 3) from the shared CRT rand 00A28A31, costs that plane, and replaces the best only when strictly
    /// cheaper.</summary>
    public readonly EnbAABTreeSplit ChooseSplit(int count, ReadOnlySpan<int> polygons)
    {
        var best = new EnbAABTreeSplit { Cost = float.MaxValue };
        int tries = Math.Min(count, 50);
        for (int t = 0; t < tries; t++)
        {
            int polygon = polygons[EnbCrtRand.Shared.Next() % count];
            int vertex = Polygons[polygon * 3 + EnbCrtRand.Shared.Next() % 3];
            int axis = EnbCrtRand.Shared.Next() % 3;
            float value = Component(Vertices[vertex], axis);
            var tried = ComputeSplitCost(count, polygons, axis, value);
            if (tried.Cost < best.Cost) best = tried;
        }
        return best;
    }

    /// <summary>009B4CA0: copies of the vertices (+0x14) and triangles (+0x0C) and their counts; the list
    /// 0..polygonCount-1; Root a new zeroed node; BuildNode (009B5060), ComputeBounds (009B5930), AssignIndices (009B5AA0).</summary>
    public void Build(int polygonCount, ReadOnlySpan<ushort> polygons, int vertexCount, ReadOnlySpan<Vector3> vertices)
    {
        Dispose();
        // A node that is parted has something on both sides, so there are at most as many nodes as two for each triangle, less one.
        int nodes = Math.Max(1, checked(polygonCount * 2 - 1));
        _block = EnbRetailHeap.AllocateMemory(checked((uint)((long)nodes * sizeof(EnbAABTreeBuilderNode) + (long)vertexCount * sizeof(Vector3) + polygonCount * (2L * sizeof(int) + 3 * sizeof(ushort)))));
        _free = (EnbAABTreeBuilderNode*)_block;
        Vertices = new Span<Vector3>(_free + nodes, vertexCount);
        var list = (int*)((Vector3*)(_free + nodes) + vertexCount);
        _back = list + polygonCount;
        Polygons = new Span<ushort>(_back + polygonCount, polygonCount * 3);
        vertices[..vertexCount].CopyTo(Vertices);
        polygons[..(polygonCount * 3)].CopyTo(Polygons);
        VertexCount = vertexCount;
        PolygonCount = polygonCount;
        for (int i = 0; i < polygonCount; i++) list[i] = i;
        Root = NewNode();
        BuildNode(Root, polygonCount, list);
        ComputeBounds(Root);
        AssignIndices(Root, 0);
    }

    /// <summary>009B5060: under 5 polygons a leaf; else ChooseSplit (009B52A0), and a split whose counts do not add up to
    /// count makes a leaf too; else Partition (009B5860).</summary>
    private void BuildNode(EnbAABTreeBuilderNode* node, int count, int* list)
    {
        if (count < 5)
        {
            node->PolygonCount = count;
            node->Polygons = list;
            return;
        }
        var split = ChooseSplit(count, new ReadOnlySpan<int>(list, count));
        if (split.FrontCount + split.BackCount != count)
        {
            node->PolygonCount = count;
            node->Polygons = list;
            return;
        }
        Partition(node, split, list);
    }

    /// <summary>009B5860: the front (types 1, 4, 8) and back (type 2) lists in list order; the input list is dropped (here the two lie in its
    /// place, the front one first); each non-empty side gets a new zeroed child, Front (+0x1C) built first, then Back (+0x20).</summary>
    private void Partition(EnbAABTreeBuilderNode* node, in EnbAABTreeSplit split, int* list)
    {
        int f = 0, b = 0, count = split.FrontCount + split.BackCount;
        for (int i = 0; i < count; i++)
        {
            int polygon = list[i];
            switch (ClassifyPolygon(polygon, split.Axis, split.Value))
            {
                case 1: case 4: case 8: list[f++] = polygon; break;
                case 2: _back[b++] = polygon; break;
            }
        }
        new ReadOnlySpan<int>(_back, b).CopyTo(new Span<int>(list + f, b));
        if (split.FrontCount != 0) node->Front = NewNode();
        if (split.BackCount != 0) node->Back = NewNode();
        if (node->Front != null) BuildNode(node->Front, split.FrontCount, list);
        if (node->Back != null) BuildNode(node->Back, split.BackCount, list + f);
    }

    /// <summary>009B5930: children first; Min = +FLT_MAX, Max = -FLT_MAX; folded over the node's own polygons, then the
    /// children's boxes.</summary>
    public readonly void ComputeBounds(EnbAABTreeBuilderNode* node)
    {
        if (node->Front != null) ComputeBounds(node->Front);
        if (node->Back != null) ComputeBounds(node->Back);
        node->Min = new Vector3(float.MaxValue);
        node->Max = new Vector3(-float.MaxValue);
        for (int i = 0; i < node->PolygonCount; i++) GetPolygonBounds(node->Polygons[i], ref node->Min, ref node->Max);
        if (node->Front != null) FoldChild(node, node->Front);
        if (node->Back != null) FoldChild(node, node->Back);
    }

    // 009B5C50 and 009B5930 write these out for each axis: a minimum is taken when it is below or not to be compared (FCOMP, TEST
    // AH,0x1: a NaN on either side), a maximum only when it is above (TEST AH,0x41).
    private static void FoldMin(ref Vector3 min, in Vector3 v)
    {
        if (!(v.X >= min.X)) min.X = v.X;
        if (!(v.Y >= min.Y)) min.Y = v.Y;
        if (!(v.Z >= min.Z)) min.Z = v.Z;
    }

    private static void FoldMax(ref Vector3 max, in Vector3 v)
    {
        if (v.X > max.X) max.X = v.X;
        if (v.Y > max.Y) max.Y = v.Y;
        if (v.Z > max.Z) max.Z = v.Z;
    }

    private static void FoldChild(EnbAABTreeBuilderNode* node, EnbAABTreeBuilderNode* child)
    {
        FoldMin(ref node->Min, child->Min);
        FoldMax(ref node->Max, child->Max);
    }

    /// <summary>009B5AA0: pre-order indices: the node, then its Front subtree, then its Back subtree; returns the next
    /// free index.</summary>
    private static int AssignIndices(EnbAABTreeBuilderNode* node, int next)
    {
        node->Index = next++;
        if (node->Front != null) next = AssignIndices(node->Front, next);
        if (node->Back != null) next = AssignIndices(node->Back, next);
        return next;
    }

    /// <summary>009B5AE0: the nodes of the subtree.</summary>
    public static int CountNodes(EnbAABTreeBuilderNode* node)
        => node == null ? 0 : 1 + CountNodes(node->Front) + CountNodes(node->Back);

    private static float Component(Vector3 v, int axis) => axis switch { 0 => v.X, 1 => v.Y, _ => v.Z };
}

/// <summary>An AABTree builder node (0x2C bytes): +0x00 index, +0x04 min, +0x10 max, +0x1C front, +0x20 back, +0x24 the
/// polygon count and +0x28 the polygon list.</summary>
public unsafe struct EnbAABTreeBuilderNode
{
    /// <summary>+0x00</summary>
    public int Index;
    /// <summary>+0x04</summary>
    public Vector3 Min;
    /// <summary>+0x10</summary>
    public Vector3 Max;
    /// <summary>+0x1C</summary>
    public EnbAABTreeBuilderNode* Front;
    /// <summary>+0x20</summary>
    public EnbAABTreeBuilderNode* Back;
    /// <summary>+0x24</summary>
    public int PolygonCount;
    /// <summary>+0x28: the polygon list.</summary>
    public int* Polygons;
}

/// <summary>The 0x44-byte split cost layout that 009B5590 fills: [0] cost, [1] front count, [2] back count, [3..5] back min,
/// [6..8] back max, [9..11] front min, [12..14] front max, [15] axis, [16] value.</summary>
public struct EnbAABTreeSplit
{
    /// <summary>[0] (+0x00)</summary>
    public float Cost;
    /// <summary>[1] (+0x04)</summary>
    public int FrontCount;
    /// <summary>[2] (+0x08)</summary>
    public int BackCount;
    /// <summary>[3..5] (+0x0C)</summary>
    public Vector3 BackMin;
    /// <summary>[6..8] (+0x18)</summary>
    public Vector3 BackMax;
    /// <summary>[9..11] (+0x24)</summary>
    public Vector3 FrontMin;
    /// <summary>[12..14] (+0x30)</summary>
    public Vector3 FrontMax;
    /// <summary>[15] (+0x3C)</summary>
    public int Axis;
    /// <summary>[16] (+0x40)</summary>
    public float Value;
}
