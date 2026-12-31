using System.Buffers.Binary;
using System.Numerics;
using EnbNext.RetailMath;

namespace EnbNext.RetailRender;

/// <summary>One 0x20-byte AABTree node: +0x00 min, +0x0C max, +0x18 0x80000000 | first polygon index in a leaf (else the
/// front child), +0x1C the polygon count in a leaf (else the back child).</summary>
public struct EnbAABTreeNode
{
    public Vector3 Min;
    public Vector3 Max;
    public uint FrontOrPoly;
    public uint BackOrCount;

    /// <summary>A leaf has bit 31 of +0x18.</summary>
    public readonly bool IsLeaf => (FrontOrPoly & 0x80000000) != 0;
}

/// <summary>AABTreeClass (0x1C, vtable 00B14330, constructor 009B2E60: no nodes, no polygon indices, no model). Its two arrays are on retail's
/// heap; they go with the last release, or when others take their place.</summary>
public sealed unsafe class EnbAABTreeClass : EnbRefCountClass
{
    private EnbAABTreeNode* _nodes;
    private uint* _polygonIndices;
    private int _nodeCount, _polygonCount;

    /// <summary>+0x08 count / +0x0C data; set: a copy.</summary>
    public Span<EnbAABTreeNode> Nodes
    {
        get => new(_nodes, _nodeCount);
        set => Copy(value, ref _nodes, ref _nodeCount);
    }

    /// <summary>+0x10 count / +0x14 data; set: a copy.</summary>
    public Span<uint> PolygonIndices
    {
        get => new(_polygonIndices, _polygonCount);
        set => Copy(value, ref _polygonIndices, ref _polygonCount);
    }

    private static void Copy<T>(ReadOnlySpan<T> from, ref T* data, ref int count) where T : unmanaged
    {
        T* made = null;
        if (from.Length > 0)
        {
            made = (T*)EnbRetailHeap.AllocateMemory(checked((uint)from.Length * (uint)sizeof(T)));
            from.CopyTo(new Span<T>(made, from.Length));
        }
        EnbRetailHeap.FreeMemory(data);
        data = made;
        count = from.Length;
    }

    // Both arrays of this length, all 0, for a tree that has none.
    private void Make(int nodes, int polygons)
    {
        if (nodes > 0) _nodes = (EnbAABTreeNode*)EnbRetailHeap.AllocateMemory(checked((uint)nodes * (uint)sizeof(EnbAABTreeNode)));
        _nodeCount = nodes;
        if (polygons > 0) _polygonIndices = (uint*)EnbRetailHeap.AllocateMemory(checked((uint)polygons * 4));
        _polygonCount = polygons;
        Nodes.Clear();
        PolygonIndices.Clear();
    }

    private void Clear()
    {
        Nodes = default;
        PolygonIndices = default;
        Model = null;
    }

    /// <summary>+0x18: the model (009B3210).</summary>
    public EnbMeshModelClass? Model;

    /// <summary>vt+4: the nodes and the polygon indices freed, the model 0.</summary>
    protected override void Destruct() => Clear();

    /// <summary>009B3000: the nodes and polygon indices freed, then copies of the source's (none when its count is 0);
    /// the model (+0x18) is the source's.</summary>
    public void CopyFrom(EnbAABTreeClass source)
    {
        Nodes = source.Nodes;
        PolygonIndices = source.PolygonIndices;
        Model = source.Model;
    }

    /// <summary>009B4970: cleared; the first sub-chunk (0x91, id not checked) gives {u32 nodes, u32 polygons, 24 unused};
    /// then 0x92 the polygon indices in one read and 0x93 the nodes (009B4A90, 0x20 bytes each); other ids skipped.
    /// Retail does not check the reads. False, and no tree, when the counts are more than the chunk holds (not in
    /// retail).</summary>
    public bool Load(EnbChunkLoadClass loader)
    {
        Clear();
        loader.OpenChunk();
        Span<byte> header = stackalloc byte[0x20];
        Read(loader, header);
        loader.CloseChunk();
        uint nodes = BinaryPrimitives.ReadUInt32LittleEndian(header), polygons = BinaryPrimitives.ReadUInt32LittleEndian(header[4..]);
        if (!loader.CanHold(nodes, 0x20) || !loader.CanHold(polygons, 4)) return false;
        Make((int)nodes, (int)polygons);
        while (loader.OpenChunk())
        {
            switch (loader.CurChunkId())
            {
                case 0x92:
                {
                    Read(loader, System.Runtime.InteropServices.MemoryMarshal.AsBytes(PolygonIndices));
                    break;
                }
                case 0x93:
                {
                    Span<byte> node = stackalloc byte[0x20];
                    for (int i = 0; i < Nodes.Length; i++)
                    {
                        Read(loader, node);
                        Nodes[i] = new EnbAABTreeNode
                        {
                            Min = new Vector3(F(node, 0), F(node, 4), F(node, 8)),
                            Max = new Vector3(F(node, 12), F(node, 16), F(node, 20)),
                            FrontOrPoly = BinaryPrimitives.ReadUInt32LittleEndian(node[24..]),
                            BackOrCount = BinaryPrimitives.ReadUInt32LittleEndian(node[28..]),
                        };
                    }
                    break;
                }
            }
            loader.CloseChunk();
        }
        return true;
    }

    /// <summary>What a loaded tree has that its walks cannot take, or null: they go from node to node and from a leaf to its polygons without a look
    /// at any number. A node's children stand behind it, each node is the child of one, a leaf's polygons lie in the list and name the
    /// model's. Not in retail.</summary>
    public string? WhatIsWrong(int polygonCount)
    {
        if (Nodes.Length == 0) return "a tree without nodes";
        var room = EnbRetailHeap.AllocateMemory((uint)Nodes.Length);
        string? wrong = WhatIsWrong(polygonCount, new Span<bool>(room, Nodes.Length));
        EnbRetailHeap.FreeMemory(room);
        return wrong;
    }

    private string? WhatIsWrong(int polygonCount, Span<bool> taken)
    {
        taken.Clear();
        for (int i = 0; i < Nodes.Length; i++)
        {
            uint a = Nodes[i].FrontOrPoly, b = Nodes[i].BackOrCount;
            if (Nodes[i].IsLeaf)
            {
                if ((ulong)(a & 0x7FFFFFFF) + b > (ulong)PolygonIndices.Length) return $"node {i} has {b} polygons from {a & 0x7FFFFFFF} of {PolygonIndices.Length}";
                continue;
            }
            foreach (uint child in (ReadOnlySpan<uint>)[a, b])
            {
                if (child <= (uint)i || child >= (uint)Nodes.Length || taken[(int)child]) return $"node {i} has the child {child} of {Nodes.Length}";
                taken[(int)child] = true;
            }
        }
        foreach (uint polygon in PolygonIndices) if (polygon >= (uint)polygonCount) return $"polygon {polygon} of {polygonCount}";
        return null;
    }

    /// <summary>009B2EF0: a tree with CountNodes(Root) nodes (009B5AE0) and the builder's polygon count of indices, filled
    /// by 009B3160 in pre-order: a leaf (no front) {Min, Max, 0x80000000 | cursor, PolygonCount}, an inner node {Min, Max,
    /// front index, back index}; each node's own polygons appended at the cursor; Front visited, then Back.</summary>
    public static EnbAABTreeClass FromBuilder(in EnbAABTreeBuilder builder)
    {
        var tree = new EnbAABTreeClass();
        tree.Make(EnbAABTreeBuilder.CountNodes(builder.Root), builder.PolygonCount);
        int cursor = 0;
        if (builder.Root != null) tree.Fill(builder.Root, ref cursor);
        return tree;
    }

    // 009B3160.
    private void Fill(EnbAABTreeBuilderNode* node, ref int cursor)
    {
        Nodes[node->Index] = node->Front == null
            ? new EnbAABTreeNode { Min = node->Min, Max = node->Max, FrontOrPoly = 0x80000000u | (uint)cursor, BackOrCount = (uint)node->PolygonCount }
            : new EnbAABTreeNode { Min = node->Min, Max = node->Max, FrontOrPoly = (uint)node->Front->Index, BackOrCount = node->Back != null ? (uint)node->Back->Index : 0 };
        for (int i = 0; i < node->PolygonCount; i++) PolygonIndices[cursor++] = (uint)node->Polygons[i];
        if (node->Front != null) Fill(node->Front, ref cursor);
        if (node->Back != null) Fill(node->Back, ref cursor);
    }

    /// <summary>009B3220(box, list): the box (0x3C) and the list copied into one context, then 009B32B0 from node 0
    /// (the node data +0x0C).</summary>
    public void CollectBoxFaces(in EnbOBBoxClass box, EnbProjectedFaceList list) => CollectBoxFaces(0, box, list);

    /// <summary>009B32B0(node, context): 009B3610 without the direction test. The node box as centre (max + min) * 0.5 and
    /// extent (max - min) * 0.5 against the context box (008C51A0); apart -> nothing. A leaf (bit 31 of +0x18) with a
    /// positive count (+0x1C): per polygon (PolygonIndices[(+0x18 &amp; 0x7FFFFFFF) + k]) its model triangle over the
    /// model's positions; the triangle's unit normal is made for 008D0740's triangle (which the port's 008D0740 does not
    /// read); when 008D0740(box, {n, V0, V1, V2}) overlaps, the polygon index is appended (the list's growth inline).
    /// Otherwise the front child (+0x18), then the back child (+0x1C).</summary>
    public void CollectBoxFaces(int node, in EnbOBBoxClass box, EnbProjectedFaceList list)
    {
        var n = Nodes[node];
        var nodeBox = new EnbAABoxClass
        {
            Center = new Vector3((n.Max.X + n.Min.X) * Half, (n.Max.Y + n.Min.Y) * Half, (n.Max.Z + n.Min.Z) * Half),
            Extent = new Vector3((n.Max.X - n.Min.X) * Half, (n.Max.Y - n.Min.Y) * Half, (n.Max.Z - n.Min.Z) * Half),
        };
        if (!EnbOBBoxIntersection.Intersects(box, nodeBox)) return;
        if (n.IsLeaf)
        {
            int count = (int)n.BackOrCount;
            if (count <= 0) return;
            var model = Model!;
            Span<ushort> tris = model.PolygonIndices;
            Span<Vector3> pos = model.Positions;
            uint first = n.FrontOrPoly & 0x7FFFFFFF;
            for (int k = 0; k < count; k++)
            {
                uint poly = PolygonIndices[(int)(first + k)];
                var v0 = pos[tris[(int)poly * 3]];
                var v1 = pos[tris[(int)poly * 3 + 1]];
                var v2 = pos[tris[(int)poly * 3 + 2]];
                if (EnbOBBoxTriangleIntersection.Intersects(box, v0, v1, v2)) list.Add((int)poly);
            }
            return;
        }
        CollectBoxFaces((int)n.FrontOrPoly, box, list);
        CollectBoxFaces((int)n.BackOrCount, box, list);
    }

    /// <summary>009B3560(box, dir, list): the box (0x3C), the direction and the list copied into one
    /// context, then 009B3610 from node 0 (the node data +0x0C).</summary>
    public void CollectProjectedFaces(in EnbOBBoxClass box, Vector3 dir, EnbProjectedFaceList list)
        => CollectProjectedFaces(0, box, dir, list);

    /// <summary>009B3610(node, context): the node box as centre (max + min) * 0.5 and extent (max - min) * 0.5
    /// (00AE7930 = 0.5f) against the context box by 008C51A0 (<see cref="EnbOBBoxIntersection"/>); apart -> nothing. A
    /// leaf (bit 31 of +0x18) with a positive count (+0x1C) runs <see cref="CollectProjectedFacesLeaf"/>; otherwise the
    /// front child (+0x18) and then the back child (+0x1C).</summary>
    public void CollectProjectedFaces(int node, in EnbOBBoxClass box, Vector3 dir, EnbProjectedFaceList list)
    {
        var n = Nodes[node];
        var nodeBox = new EnbAABoxClass
        {
            Center = new Vector3((n.Max.X + n.Min.X) * Half, (n.Max.Y + n.Min.Y) * Half, (n.Max.Z + n.Min.Z) * Half),
            Extent = new Vector3((n.Max.X - n.Min.X) * Half, (n.Max.Y - n.Min.Y) * Half, (n.Max.Z - n.Min.Z) * Half),
        };
        if (!EnbOBBoxIntersection.Intersects(box, nodeBox)) return;
        if (n.IsLeaf)
        {
            CollectProjectedFacesLeaf(n, box, dir, list);
            return;
        }
        CollectProjectedFaces((int)n.FrontOrPoly, box, dir, list);
        CollectProjectedFaces((int)n.BackOrCount, box, dir, list);
    }

    /// <summary>009B3610's leaf loop (asm 009B36E6..009B38AF): per polygon of the leaf (PolygonIndices[(+0x18 &amp;
    /// 0x7FFFFFFF) + k]) its model triangle (+0x2C) over the model's positions (+0x30); a = V1 - V0, b = V2 - V0, n = (a.y*b.z
    /// - a.z*b.y, a.z*b.x - b.z*a.x, b.y*a.x - a.y*b.x), (n.z*n.z + n.y*n.y) + n.x*n.x stored; not equal to 0.0f (TEST
    /// AH,0x40, so unordered skips too) scales n by 00405F1A (= 00447C40)'s factor, each component stored. When
    /// (n.z*d.z + n.y*d.y) + d.x*n.x is below 0.0 (TEST AH,1, unordered included) and 008D0740(box, {n, V0, V1, V2})
    /// overlaps, the polygon index is appended to the list.</summary>
    public void CollectProjectedFacesLeaf(in EnbAABTreeNode node, in EnbOBBoxClass box, Vector3 dir, EnbProjectedFaceList list)
    {
        int count = (int)node.BackOrCount;
        if (count <= 0) return;
        var model = Model!;
        Span<ushort> tris = model.PolygonIndices;
        Span<Vector3> pos = model.Positions;
        uint first = node.FrontOrPoly & 0x7FFFFFFF;
        for (int k = 0; k < count; k++)
        {
            uint poly = PolygonIndices[(int)(first + k)];
            var v0 = pos[tris[(int)poly * 3]];
            var v1 = pos[tris[(int)poly * 3 + 1]];
            var v2 = pos[tris[(int)poly * 3 + 2]];
            float bx = v2.X - v0.X, by = v2.Y - v0.Y, bz = v2.Z - v0.Z;
            float ax = v1.X - v0.X, ay = v1.Y - v0.Y, az = v1.Z - v0.Z;
            float nx = ay * bz - az * by;
            float ny = az * bx - bz * ax;
            float nz = by * ax - ay * bx;
            float length2 = nz * nz + ny * ny;
            length2 = length2 + nx * nx;
            if (!(length2 == 0f || float.IsNaN(length2)))
            {
                double f = EnbCollisionMath.InvSqrt(length2);
                nx = (float)(nx * f);
                ny = (float)(ny * f);
                nz = (float)(nz * f);
            }
            float dot = nz * dir.Z + ny * dir.Y;
            dot += dir.X * nx;
            if (!(dot >= 0f) && EnbOBBoxTriangleIntersection.Intersects(box, v0, v1, v2)) list.Add((int)poly);
        }
    }

    /// <summary>009B38F0(node, test) (asm 009B38F0..009B3A0F): the node box as centre (max + min) * 0.5 and extent
    /// (max - min) * 0.5 (00AE7930 = 0.5f) against the test's LineSeg (008E2450); 1 (apart) -> false. A leaf (bit 31 of
    /// +0x18) runs <see cref="CastRayLeaf"/>; otherwise the front child (+0x18) and then the back child (+0x1C), or-ed.</summary>
    public bool CastRay(int node, in EnbLineSegClass ray, ref EnbCastResultStruct result)
    {
        var n = Nodes[node];
        var center = new Vector3((n.Max.X + n.Min.X) * Half, (n.Max.Y + n.Min.Y) * Half, (n.Max.Z + n.Min.Z) * Half);
        var extent = new Vector3((n.Max.X - n.Min.X) * Half, (n.Max.Y - n.Min.Y) * Half, (n.Max.Z - n.Min.Z) * Half);
        if (EnbCollisionMath.OverlapBoxLine(center, extent, ray) == 1) return false;
        if (n.IsLeaf) return CastRayLeaf(n, ray, ref result);
        bool front = CastRay((int)n.FrontOrPoly, ray, ref result);
        bool back = CastRay((int)n.BackOrCount, ray, ref result);
        return front | back;
    }

    /// <summary>009B3C10(node, test): false when the test's SweepMin (+0x54) is above the node's max on x, y or z
    /// (FCOMP, TEST AH,0x41: unordered goes on) or its SweepMax (+0x60) is below the node's min or unordered (TEST
    /// AH,0x1), in the order x min / x max, y, z. A leaf (bit 31 of +0x18) runs <see cref="CastOBBoxLeaf"/>; otherwise
    /// the front child (+0x18) and then the back child (+0x1C), or-ed.</summary>
    public bool CastOBBox(int node, in EnbOBBoxClass box, Vector3 move, Vector3 sweepMin, Vector3 sweepMax, ref EnbCastResultStruct result)
    {
        var n = Nodes[node];
        if (sweepMin.X > n.Max.X) return false;
        if (!(sweepMax.X >= n.Min.X)) return false;
        if (sweepMin.Y > n.Max.Y) return false;
        if (!(sweepMax.Y >= n.Min.Y)) return false;
        if (sweepMin.Z > n.Max.Z) return false;
        if (!(sweepMax.Z >= n.Min.Z)) return false;
        if (n.IsLeaf) return CastOBBoxLeaf(n, box, move, ref result);
        bool front = CastOBBox((int)n.FrontOrPoly, box, move, sweepMin, sweepMax, ref result);
        bool back = CastOBBox((int)n.BackOrCount, box, move, sweepMin, sweepMax, ref result);
        return front | back;
    }

    /// <summary>009B4350(node, test): per polygon of the leaf the same unit normal as <see cref="CastRayLeaf"/> (the
    /// same cross, (n.z*n.z + n.y*n.y) + n.x*n.x, TEST AH,0x40, 00405F1A), then 008CCBE0(the test box +0xC, the move
    /// +0x48, {n, V0, V1, V2}, the triangle move (0, 0, 0), the result); a hit records the polygon; a set StartBad
    /// returns true at once. After the loop a recorded polygon gives the result its surface type (the model's +0x44)
    /// and true; none (or a count not above 0) -> false.</summary>
    public bool CastOBBoxLeaf(in EnbAABTreeNode node, in EnbOBBoxClass box, Vector3 move, ref EnbCastResultStruct result)
    {
        int count = (int)node.BackOrCount;
        if (count <= 0) return false;
        var model = Model!;
        Span<ushort> tris = model.PolygonIndices;
        Span<Vector3> pos = model.Positions;
        uint hit = 0xFFFFFFFF;
        uint first = node.FrontOrPoly & 0x7FFFFFFF;
        for (int k = 0; k < count; k++)
        {
            uint poly = PolygonIndices[(int)(first + k)];
            var v0 = pos[tris[(int)poly * 3]];
            var v1 = pos[tris[(int)poly * 3 + 1]];
            var v2 = pos[tris[(int)poly * 3 + 2]];
            float bx = v2.X - v0.X, by = v2.Y - v0.Y, bz = v2.Z - v0.Z;
            float ax = v1.X - v0.X, ay = v1.Y - v0.Y, az = v1.Z - v0.Z;
            float nx = ay * bz - az * by;
            float ny = az * bx - bz * ax;
            float nz = ax * by - ay * bx;
            float length2 = nz * nz + ny * ny;
            length2 = length2 + nx * nx;
            if (!(length2 == 0f || float.IsNaN(length2)))
            {
                double f = EnbCollisionMath.InvSqrt(length2);
                nx = (float)(nx * f);
                ny = (float)(ny * f);
                nz = (float)(nz * f);
            }
            if (EnbCollisionMath.CastOBBoxTriangle(box, move, new Vector3(nx, ny, nz), v0, v1, v2, Vector3.Zero, ref result))
                hit = poly;
            if (result.StartBad) return true;
        }
        if (hit == 0xFFFFFFFF) return false;
        result.SurfaceType = model.PolygonSurfaceTypes![hit];
        return true;
    }

    /// <summary>009B3B60(node, test): the axis-aligned cast's walk: the culling and the children as <see
    /// cref="CastOBBox"/> (the test's +0x30 and +0x3C here), a leaf <see cref="CastAABoxLeaf"/>.</summary>
    public bool CastAABox(int node, in EnbAABoxClass box, Vector3 move, Vector3 sweepMin, Vector3 sweepMax, ref EnbCastResultStruct result)
    {
        var n = Nodes[node];
        if (sweepMin.X > n.Max.X) return false;
        if (!(sweepMax.X >= n.Min.X)) return false;
        if (sweepMin.Y > n.Max.Y) return false;
        if (!(sweepMax.Y >= n.Min.Y)) return false;
        if (sweepMin.Z > n.Max.Z) return false;
        if (!(sweepMax.Z >= n.Min.Z)) return false;
        if (n.IsLeaf) return CastAABoxLeaf(n, box, move, ref result);
        bool front = CastAABox((int)n.FrontOrPoly, box, move, sweepMin, sweepMax, ref result);
        bool back = CastAABox((int)n.BackOrCount, box, move, sweepMin, sweepMax, ref result);
        return front | back;
    }

    /// <summary>009B4170(node, test): per polygon of the leaf its unit normal (as <see cref="CastOBBoxLeaf"/>, the same
    /// instructions) and 008C9BD0; a hit records the polygon; a set StartBad returns true at once. After the loop a recorded
    /// polygon gives the result its surface type and true; none -> false.</summary>
    public bool CastAABoxLeaf(in EnbAABTreeNode node, in EnbAABoxClass box, Vector3 move, ref EnbCastResultStruct result)
    {
        int count = (int)node.BackOrCount;
        if (count <= 0) return false;
        var model = Model!;
        Span<ushort> tris = model.PolygonIndices;
        Span<Vector3> pos = model.Positions;
        uint hit = 0xFFFFFFFF;
        uint first = node.FrontOrPoly & 0x7FFFFFFF;
        for (int k = 0; k < count; k++)
        {
            uint poly = PolygonIndices[(int)(first + k)];
            var v0 = pos[tris[(int)poly * 3]];
            var v1 = pos[tris[(int)poly * 3 + 1]];
            var v2 = pos[tris[(int)poly * 3 + 2]];
            float bx = v2.X - v0.X, by = v2.Y - v0.Y, bz = v2.Z - v0.Z;
            float ax = v1.X - v0.X, ay = v1.Y - v0.Y, az = v1.Z - v0.Z;
            float nx = ay * bz - az * by;
            float ny = az * bx - bz * ax;
            float nz = ax * by - ay * bx;
            float length2 = nz * nz + ny * ny;
            length2 = length2 + nx * nx;
            if (!(length2 == 0f || float.IsNaN(length2)))
            {
                float f = EnbCollisionMath.InvSqrt(length2);
                nx = nx * f;
                ny = ny * f;
                nz = nz * f;
            }
            if (EnbCollisionMath.CastAABoxTriangle(box, move, new Vector3(nx, ny, nz), v0, v1, v2, ref result)) hit = poly;
            if (result.StartBad) return true;
        }
        if (hit == 0xFFFFFFFF) return false;
        result.SurfaceType = model.PolygonSurfaceTypes![hit];
        return true;
    }

    /// <summary>009B3CC0(node, test): the oriented box's overlap: the bounds' (+0x40, extent +0x4C) minimum c - e above the node's
    /// max (TEST AH,0x41: unordered goes on) or their maximum e + c below its min or unordered (TEST AH,0x1) -> false, x, y, z in
    /// turn; a leaf <see cref="IntersectOBBoxLeaf"/>; otherwise both children, or-ed.</summary>
    public bool IntersectOBBox(int node, in EnbOBBoxClass box, in EnbAABoxClass bounds)
    {
        var n = Nodes[node];
        if (bounds.Center.X - bounds.Extent.X > n.Max.X) return false;
        if (!(bounds.Extent.X + bounds.Center.X >= n.Min.X)) return false;
        if (bounds.Center.Y - bounds.Extent.Y > n.Max.Y) return false;
        if (!(bounds.Extent.Y + bounds.Center.Y >= n.Min.Y)) return false;
        if (bounds.Center.Z - bounds.Extent.Z > n.Max.Z) return false;
        if (!(bounds.Extent.Z + bounds.Center.Z >= n.Min.Z)) return false;
        if (n.IsLeaf) return IntersectOBBoxLeaf(n, box);
        bool front = IntersectOBBox((int)n.FrontOrPoly, box, bounds);
        bool back = IntersectOBBox((int)n.BackOrCount, box, bounds);
        return front | back;
    }

    /// <summary>009B4540(node, test): true at the first polygon of the leaf that 008D0740 says the box overlaps. Retail makes the
    /// polygon's unit normal for the triangle it passes; 008D0740 does not read it.</summary>
    public bool IntersectOBBoxLeaf(in EnbAABTreeNode node, in EnbOBBoxClass box)
    {
        int count = (int)node.BackOrCount;
        uint first = node.FrontOrPoly & 0x7FFFFFFF;
        for (int k = 0; k < count; k++)
        {
            uint poly = PolygonIndices[(int)(first + k)];
            Span<ushort> tris = Model!.PolygonIndices;
            Span<Vector3> pos = Model.Positions;
            if (EnbOBBoxTriangleIntersection.Intersects(box, pos[tris[(int)poly * 3]], pos[tris[(int)poly * 3 + 1]], pos[tris[(int)poly * 3 + 2]])) return true;
        }
        return false;
    }

    /// <summary>009B3DC0(node, test) (asm 009B3DC0..009B3F8C): per polygon of the leaf (index PolygonIndices[(+0x18 &amp;
    /// 0x7FFFFFFF) + k]) its model triangle (+0x2C) over the model's positions (+0x30): a = V1 - V0, b = V2 - V0,
    /// n = (a.y*b.z - a.z*b.y, a.z*b.x - b.z*a.x, b.y*a.x - a.y*b.x); the sum (n.z*n.z + n.y*n.y) + n.x*n.x not equal to
    /// 0.0f (TEST AH,0x40) scales n by 00447C40's factor. 008C91E0 with {n, V0, V1, V2}; a hit records the polygon. A set
    /// StartBad returns true at once. After the loop a recorded polygon gives the result its surface type (the model's
    /// +0x44) and true; none -> false.</summary>
    public bool CastRayLeaf(in EnbAABTreeNode node, in EnbLineSegClass ray, ref EnbCastResultStruct result)
    {
        int count = (int)node.BackOrCount;
        if (count <= 0) return false;
        var model = Model!;
        Span<ushort> tris = model.PolygonIndices;
        Span<Vector3> pos = model.Positions;
        uint hit = 0xFFFFFFFF;
        uint first = node.FrontOrPoly & 0x7FFFFFFF;
        for (int k = 0; k < count; k++)
        {
            uint poly = PolygonIndices[(int)(first + k)];
            var v0 = pos[tris[(int)poly * 3]];
            var v1 = pos[tris[(int)poly * 3 + 1]];
            var v2 = pos[tris[(int)poly * 3 + 2]];
            float bx = v2.X - v0.X, by = v2.Y - v0.Y, bz = v2.Z - v0.Z;
            float ax = v1.X - v0.X, ay = v1.Y - v0.Y, az = v1.Z - v0.Z;
            float nx = ay * bz - az * by;
            float ny = az * bx - bz * ax;
            float nz = by * ax - ay * bx;
            float length2 = nz * nz + ny * ny;
            length2 = length2 + nx * nx;
            if (!(length2 == 0f || float.IsNaN(length2)))
            {
                double f = EnbCollisionMath.InvSqrt(length2);
                nx = (float)(nx * f);
                ny = (float)(ny * f);
                nz = (float)(nz * f);
            }
            if (EnbCollisionMath.CastTriangle(ray, new Vector3(nx, ny, nz), v0, v1, v2, ref result)) hit = poly;
            if (result.StartBad) return true;
        }
        if (hit == 0xFFFFFFFF) return false;
        result.SurfaceType = model.PolygonSurfaceTypes![hit];
        return true;
    }

    /// <summary>009B3A20(node, point, axis, u, v, sign, &amp;flags): the point outside the node box on u or v (below the
    /// min: FCOMP, TEST AH,0x01, unordered included; above the max: TEST AH,0x41, ordered only) -> 0; with {-p[axis],
    /// p[axis], -min[axis], max[axis]} (stored floats) entry [sign] above entry [sign + 2] -> 0 (the ray starts past the
    /// box); a leaf (bit 31 of +0x18) -> 009B3F90 (<see cref="CountAxisCrossingsLeaf"/>); otherwise the front child (+0x18)
    /// then the back child (+0x1C), summed.</summary>
    public int CountAxisCrossings(int node, Vector3 p, int axis, int u, int v, int sign, ref byte flags)
    {
        var n = Nodes[node];
        Span<float> l = [-EnbCollisionMath.Component(p, axis), EnbCollisionMath.Component(p, axis),
            -EnbCollisionMath.Component(n.Min, axis), EnbCollisionMath.Component(n.Max, axis)];
        float pu = EnbCollisionMath.Component(p, u), pv = EnbCollisionMath.Component(p, v);
        float minU = EnbCollisionMath.Component(n.Min, u), minV = EnbCollisionMath.Component(n.Min, v);
        if (pu < minU || float.IsNaN(pu) || float.IsNaN(minU)) return 0;
        if (pv < minV || float.IsNaN(pv) || float.IsNaN(minV)) return 0;
        if (pu > EnbCollisionMath.Component(n.Max, u)) return 0;
        if (pv > EnbCollisionMath.Component(n.Max, v)) return 0;
        if (l[sign] > l[sign + 2]) return 0;
        if (n.IsLeaf) return CountAxisCrossingsLeaf(n, p, axis, u, v, sign, ref flags);
        int front = CountAxisCrossings((int)n.FrontOrPoly, p, axis, u, v, sign, ref flags);
        int back = CountAxisCrossings((int)n.BackOrCount, p, axis, u, v, sign, ref flags);
        return back + front;
    }

    /// <summary>009B3F90(node, ...) (raw for the float path): a count (+0x1C) not above 0 -> 0; the model's (+0x18) planes
    /// (0092C720, <see cref="EnbMeshModelClass.GetPlaneEquations"/>); per polygon of the leaf (index PolygonIndices[+0x18 *
    /// 4 / 4 + k], the high bit shifted out) its triangle as 0092B390 tests one (<see
    /// cref="EnbCollisionMath.AxisPointInTriangle"/>, then <see cref="EnbCollisionMath.AxisPlaneCrossing"/> with that
    /// polygon's plane); the crossings counted.</summary>
    public int CountAxisCrossingsLeaf(in EnbAABTreeNode node, Vector3 p, int axis, int u, int v, int sign, ref byte flags)
    {
        int count = (int)node.BackOrCount;
        if (count <= 0) return 0;
        var model = Model!;
        Span<Vector3> pos = model.Positions;
        Span<ushort> tris = model.PolygonIndices;
        var planes = model.GetPlaneEquations();
        uint first = node.FrontOrPoly & 0x3FFFFFFF;
        int hits = 0;
        for (int k = 0; k < count; k++)
        {
            uint poly = PolygonIndices[(int)(first + k)];
            var v0 = pos[tris[(int)poly * 3]];
            var v1 = pos[tris[(int)poly * 3 + 1]];
            var v2 = pos[tris[(int)poly * 3 + 2]];
            byte local = 0;
            if (!EnbCollisionMath.AxisPointInTriangle(v0, v1, v2, p, u, v, ref local)) continue;
            hits += EnbCollisionMath.AxisPlaneCrossing(planes[(int)poly], v0, v1, v2, p, axis, sign, local, ref flags);
        }
        return hits;
    }

    /// <summary>009B3100(scale): every node's min and max times the scale.</summary>
    public void Scale(float scale)
    {
        for (int i = 0; i < Nodes.Length; i++)
        {
            Nodes[i].Min = new Vector3(scale * Nodes[i].Min.X, scale * Nodes[i].Min.Y, scale * Nodes[i].Min.Z);
            Nodes[i].Max = new Vector3(scale * Nodes[i].Max.X, scale * Nodes[i].Max.Y, scale * Nodes[i].Max.Z);
        }
    }

    /// <summary>DAT_00AE7930: 0.5f.</summary>
    private static readonly float Half = BitConverter.UInt32BitsToSingle(0x3F000000);

    private static float F(ReadOnlySpan<byte> bytes, int at) => BinaryPrimitives.ReadSingleLittleEndian(bytes[at..]);

    private static void Read(EnbChunkLoadClass loader, Span<byte> into)
    {
        // 009B4970 does not test the count: a short read leaves the rest of the buffer as it was (0 in a fresh frame).
        loader.Read(into);
    }
}
