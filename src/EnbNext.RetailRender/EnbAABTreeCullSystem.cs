using System.Numerics;

namespace EnbNext.RetailRender;

/// <summary>AABTreeCullSystemClass (0x28; constructor 008D9000, vtable 00B0C804; the game scene's static culling system
/// uses the same body under vtable 00AEA820, whose vt+0x2C / vt+0x30 add and remove objects). +0x08 the root node, +0x0C
/// the object count, +0x10 the node count and +0x14 the node table (index to node, preorder), +0x18..+0x24 the
/// statistics Load resets.</summary>
public sealed class EnbAABTreeCullSystem : EnbCullSystemClass
{
    /// <summary>Load's version word (008DAC20 compares it, 008DB0A0 writes it).</summary>
    public const uint Version = 0x10000;
    /// <summary>DAT_00B0C838 (8.0 as a double): the factor 008D96E0 scales both child volumes by before comparing them.</summary>
    private const double VolumeScale = 8.0;
    /// <summary>DAT_00AE7930 (0.5f).</summary>
    private const float Half = 0.5f;

    /// <summary>+0x08.</summary>
    public EnbAABTreeCullNodeClass Root;
    /// <summary>+0x0C.</summary>
    public int ObjectCount;
    /// <summary>+0x10.</summary>
    public int NodeCount;
    /// <summary>+0x14: node by index, filled by 008DB380.</summary>
    public EnbAABTreeCullNodeClass[] NodeTable;
    /// <summary>+0x18: the node count after Load (the constructor does not write +0x18..+0x24).</summary>
    public int StatNodeCount;
    /// <summary>+0x1C.</summary>
    public int StatNodesVisited;
    /// <summary>+0x20.</summary>
    public int StatNodesAccepted;
    /// <summary>+0x24.</summary>
    public int StatNodesTriviallyAccepted;

    /// <summary>008D9000: base 008C8E70; +0x0C..+0x14 zero; the root a zeroed pool node (008DD580's body inline); the node
    /// count from 008D9660 over the root's children and the node table built in preorder (root 0, then 008DB380 on the
    /// front and back children).</summary>
    public EnbAABTreeCullSystem()
    {
        ObjectCount = 0;
        NodeCount = 0;
        NodeTable = [];
        Root = EnbAABTreeCullNodeClass.Allocate();
        BuildNodeTable();
    }

    /// <summary>The node count (008D9660 on each child, plus the root) and the table (+0x14 freed and reallocated; root at
    /// 0 with index 0, then 008DB380 on the front child, then the back child), as 008D9000 and 008DAC20 both do it.</summary>
    private void BuildNodeTable()
    {
        int count = 1;
        if (Root.Front is { } front) count = CountNodes(front) + 1;
        if (Root.Back is { } back) count += CountNodes(back);
        NodeCount = count;
        NodeTable = new EnbAABTreeCullNodeClass[count];
        Root.Index = 0;
        NodeTable[0] = Root;
        int next = 1;
        if (Root.Front is { } f) AssignIndices(f, ref next);
        if (Root.Back is { } b) AssignIndices(b, ref next);
    }

    /// <summary>008D9660: 1 + the front subtree + the back subtree.</summary>
    public static int CountNodes(EnbAABTreeCullNodeClass node)
    {
        int count = 1;
        if (node.Front is { } front) count = CountNodes(front) + 1;
        if (node.Back is { } back) count += CountNodes(back);
        return count;
    }

    /// <summary>008DB380(node, &amp;next): along the back chain, each node takes the next index and its table slot, then its
    /// front subtree is numbered.</summary>
    private void AssignIndices(EnbAABTreeCullNodeClass? node, ref int next)
    {
        do
        {
            node!.Index = next;
            NodeTable[next] = node;
            next++;
            if (node.Front is { } front) AssignIndices(front, ref next);
            node = node.Back;
        } while (node is not null);
    }

    /// <summary>008D9360 Add_Object(obj, nodeIndex) (the scene wrapper's vt+0x2C, 00495C80): a pool link (008DD630; vtable
    /// 00B0C830, +4 = this, +8 / +0xC null) to obj +0x08; nodeIndex -1 inserts through 008D96E0 from the root (which
    /// counts the object); otherwise the object goes at the head of that node's list and the count goes up. The object's
    /// reference count goes up either way.</summary>
    public void AddObject(EnbCullableClass obj, int nodeIndex = -1)
    {
        var link = EnbAABTreeLinkClass.Allocate();
        link.System = this;
        link.Node = null;
        link.NextObject = null;
        obj.CullLink = link;
        if (nodeIndex == -1)
        {
            AddObjectRecursive(Root, obj);
            obj.RefCount++;
            return;
        }
        var node = NodeTable[nodeIndex];
        link.Node = node;
        link.NextObject = node.Objects;
        node.Objects = obj;
        ObjectCount++;
        obj.RefCount++;
    }

    /// <summary>008D9430 Remove_Object(obj) (the scene wrapper's vt+0x30, 00495CB0): unlinked from its node's list (the
    /// link's node and next cleared); the link's system cleared and the link deleted (vt+0, 008D93E0: back to its pool);
    /// obj +0x08 null; the count down; the object's reference count down (retail deletes it at zero).</summary>
    public void RemoveObject(EnbCullableClass obj)
    {
        var link = (EnbAABTreeLinkClass)obj.CullLink!;
        Unlink(link.Node!, obj);
        link.System = null;
        EnbAABTreeLinkClass.Free(link);
        obj.CullLink = null;
        ObjectCount--;
        obj.ReleaseRef();
    }

    /// <summary>The list removal 008D9430 / 008D94B0 / 008D91B0 share: walk the node's list (through each object's link
    /// +0x0C); the matching object's predecessor (or the head) takes its next, and its link's +0x08 / +0x0C are cleared.
    /// An object not in the list changes nothing.</summary>
    private static void Unlink(EnbAABTreeCullNodeClass node, EnbCullableClass obj)
    {
        EnbCullableClass? previous = null;
        for (var current = node.Objects; current is not null; )
        {
            var link = (EnbAABTreeLinkClass)current.CullLink!;
            if (current == obj)
            {
                if (previous is null) node.Objects = link.NextObject;
                else ((EnbAABTreeLinkClass)previous.CullLink!).NextObject = link.NextObject;
                link.NextObject = null;
                link.Node = null;
                return;
            }
            previous = current;
            current = link.NextObject;
        }
    }

    /// <summary>vt+0x14 Update_Culling 008D94B0(obj): out of its node's list (as 008D9430's walk), the count down, then
    /// 008D96E0 from the root re-inserts it (and counts it again). Node boxes never shrink.</summary>
    public override void UpdateCulling(EnbCullableClass obj)
    {
        var link = (EnbAABTreeLinkClass)obj.CullLink!;
        Unlink(link.Node!, obj);
        ObjectCount--;
        AddObjectRecursive(Root, obj);
    }

    /// <summary>008D96E0(node, obj): from the node, step into a child whose box holds the object's cull box (008D78C0 gives
    /// 2), trying the child of smaller volume first (extent z * y * x * 8.0, the back child first unless its volume is
    /// greater); the object goes at the head of the node where neither child holds it (link +0x08 = node, +0x0C = old
    /// head). That node's box becomes the object's box when it is a leaf holding only this object, else the union of both
    /// boxes as centre ((max + min) * 0.5) and extent ((max - min) * 0.5). The object count goes up.</summary>
    private void AddObjectRecursive(EnbAABTreeCullNodeClass node, EnbCullableClass obj)
    {
        var box = obj.CullBox;
        while (true)
        {
            var first = node.Back;
            var second = node.Front;
            if (second is not null && first is not null)
            {
                // The x87 products are rounded to float precision; the scale by 8.0 is exact.
                double frontVolume = second.Box.Extent.Z * second.Box.Extent.Y * second.Box.Extent.X * VolumeScale;
                double backVolume = first.Box.Extent.Z * first.Box.Extent.Y * first.Box.Extent.X * VolumeScale;
                if (backVolume > frontVolume) (first, second) = (second, first);
            }
            if (first is not null && Classify(first.Box, box) == 2) { node = first; continue; }
            if (second is not null && Contains(second.Box, box)) { node = second; continue; }
            break;
        }

        var link = (EnbAABTreeLinkClass)obj.CullLink!;
        link.Node = node;
        link.NextObject = node.Objects;
        node.Objects = obj;
        int count = 0;
        for (var o = node.Objects; o is not null; o = ((EnbAABTreeLinkClass)o.CullLink!).NextObject) count++;
        if (count == 1 && node.Front is null && node.Back is null)
        {
            node.Box = box;
        }
        else
        {
            var nc = node.Box.Center; var ne = node.Box.Extent;
            float minX = nc.X - ne.X, minY = nc.Y - ne.Y, minZ = nc.Z - ne.Z;
            float maxX = ne.X + nc.X, maxY = ne.Y + nc.Y, maxZ = ne.Z + nc.Z;
            var oc = box.Center; var oe = box.Extent;
            float x = oc.X - oe.X, y = oc.Y - oe.Y, z = oc.Z - oe.Z;
            if (!(x >= minX)) minX = x;
            if (!(y >= minY)) minY = y;
            if (!(z >= minZ)) minZ = z;
            x = oe.X + oc.X; y = oe.Y + oc.Y; z = oe.Z + oc.Z;
            if (x > maxX) maxX = x;
            if (y > maxY) maxY = y;
            if (z > maxZ) maxZ = z;
            node.Box = new EnbAABoxClass
            {
                Center = new Vector3((maxX + minX) * Half, (maxY + minY) * Half, (maxZ + minZ) * Half),
                Extent = new Vector3((maxX - minX) * Half, (maxY - minY) * Half, (maxZ - minZ) * Half),
            };
        }
        ObjectCount++;
    }

    /// <summary>008D78C0(outer, inner): 1 when the boxes are apart on an axis (inner e + outer e &lt; |d|, d = inner c - outer
    /// c); 2 when inner lies within outer (d + inner e &lt;= outer e and -outer e &lt;= d - inner e on every axis); else 8.</summary>
    public static int Classify(in EnbAABoxClass outer, in EnbAABoxClass inner)
    {
        float dx = inner.Center.X - outer.Center.X, dy = inner.Center.Y - outer.Center.Y, dz = inner.Center.Z - outer.Center.Z;
        if (inner.Extent.X + outer.Extent.X < MathF.Abs(dx)) return 1;
        if (inner.Extent.Y + outer.Extent.Y < MathF.Abs(dy)) return 1;
        if (inner.Extent.Z + outer.Extent.Z < MathF.Abs(dz)) return 1;
        if (outer.Extent.X < dx + inner.Extent.X || outer.Extent.Y < dy + inner.Extent.Y || outer.Extent.Z < dz + inner.Extent.Z
            || dx - inner.Extent.X < -outer.Extent.X || dy - inner.Extent.Y < -outer.Extent.Y || dz - inner.Extent.Z < -outer.Extent.Z)
            return 8;
        return 2;
    }

    /// <summary>008D96E0's inline test of the other child (its asm): apart when |d| exceeds the extents' sum (an unordered
    /// compare counting as apart); not held when d + inner e &gt; outer e or -outer e &gt; d - inner e on an axis (an unordered
    /// compare counting as held).</summary>
    private static bool Contains(in EnbAABoxClass outer, in EnbAABoxClass inner)
    {
        float dx = inner.Center.X - outer.Center.X, dy = inner.Center.Y - outer.Center.Y, dz = inner.Center.Z - outer.Center.Z;
        if (!(inner.Extent.X + outer.Extent.X >= MathF.Abs(dx))) return false;
        if (!(inner.Extent.Y + outer.Extent.Y >= MathF.Abs(dy))) return false;
        if (!(outer.Extent.Z + inner.Extent.Z >= MathF.Abs(dz))) return false;
        if (dx + inner.Extent.X > outer.Extent.X) return false;
        if (dy + inner.Extent.Y > outer.Extent.Y) return false;
        if (dz + inner.Extent.Z > outer.Extent.Z) return false;
        if (-outer.Extent.X > dx - inner.Extent.X) return false;
        if (-outer.Extent.Y > dy - inner.Extent.Y) return false;
        if (-outer.Extent.Z > dz - inner.Extent.Z) return false;
        return true;
    }

    /// <summary>008C8F20 Add_To_Collection: obj +0x24 = the head, the head = obj (the collection runs newest first).</summary>
    private void Collect(EnbCullableClass obj)
    {
        obj.NextCollected = CollectionHead;
        CollectionHead = obj;
    }

    /// <summary>008DA0C0: every object of the node, the back subtree, then on along the front chain.</summary>
    private void CollectAll(EnbAABTreeCullNodeClass? node)
    {
        do
        {
            for (var o = node!.Objects; o is not null; o = ((EnbAABTreeLinkClass)o.CullLink!).NextObject) Collect(o);
            if (node.Back is { } back) CollectAll(back);
            node = node.Front;
        } while (node is not null);
    }

    /// <summary>vt+0x04 Collect_Objects(frustum) 008D9580: 008DA540 from the root with no plane known inside.</summary>
    public void CollectObjects(EnbFrustumClass frustum) => CollectFrustum(Root, frustum, 0);

    /// <summary>008DA540(node, frustum, insideMask): each plane (frustum +0x30) not yet in the mask through 008DA640; 1 ends
    /// the subtree, 2 adds the plane to the mask; all six inside collects the node, its back subtree and its front
    /// subtree whole (008DA0C0). Otherwise each object whose cull box 008E2000 does not put outside is collected, the back
    /// child is searched with the mask, and the walk goes on into the front child.</summary>
    private void CollectFrustum(EnbAABTreeCullNodeClass? node, EnbFrustumClass frustum, uint mask)
    {
        while (true)
        {
            uint all = 0;
            for (int i = 0; i < 6; i++)
            {
                uint bit = 1u << i;
                if ((bit & mask) == 0)
                {
                    int r = TestPlaneBox(frustum.Planes[i], node!.Box);
                    if (r == 1) return;
                    if (r == 2) mask |= bit;
                    all |= (uint)r;
                }
                else all |= 2;
            }
            if (all == 2)
            {
                for (var o = node!.Objects; o is not null; o = ((EnbAABTreeLinkClass)o.CullLink!).NextObject) Collect(o);
                if (node.Back is { } b) CollectAll(b);
                if (node.Front is { } f) CollectAll(f);
                return;
            }
            for (var o = node!.Objects; o is not null; o = ((EnbAABTreeLinkClass)o.CullLink!).NextObject)
                if (frustum.TestBox(o.CullBox) != 1) Collect(o);
            if (node.Back is { } back) CollectFrustum(back, frustum, mask);
            node = node.Front;
            if (node is null) return;
        }
    }

    /// <summary>008DA640(plane, box): the extent signed by the normal's sign bits (e'); near = ((cy - e'y) * ny + (cz - e'z)
    /// * nz) + (cx - e'x) * nx - d greater than DAT_00B0C9C8 gives 1; far = ((cy + e'y) * ny + (cz + e'z) * nz) + (cx +
    /// e'x) * nx - d below -DAT_00B0C9C8 (or unordered) gives 2; else 8. The sums are in the asm's order.</summary>
    public static int TestPlaneBox(Vector4 plane, in EnbAABoxClass box)
    {
        float ex = float.IsNegative(plane.X) ? -box.Extent.X : box.Extent.X;
        float ey = float.IsNegative(plane.Y) ? -box.Extent.Y : box.Extent.Y;
        float ez = float.IsNegative(plane.Z) ? -box.Extent.Z : box.Extent.Z;
        var c = box.Center;
        float near = (-ey + c.Y) * plane.Y + (-ez + c.Z) * plane.Z;
        near += (-ex + c.X) * plane.X;
        near -= plane.W;
        float epsilon = EnbFrustumClass.Epsilon;
        if (epsilon < near) return 1;
        float far = (ey + c.Y) * plane.Y + (ez + c.Z) * plane.Z;
        far += (ex + c.X) * plane.X;
        far -= plane.W;
        if (epsilon < far) return 8;
        return !(far >= -epsilon) ? 2 : 8;
    }

    /// <summary>vt+0x08 Collect_Objects(OBBox) 008D9560: 008DA480 from the root.</summary>
    public void CollectObjects(in EnbOBBoxClass box) => CollectOriented(Root, box);

    /// <summary>008DA480(node, box): the node box classified by 008E1B00 (1 outside ends the subtree; it never answers 2);
    /// while not 2: each of the node's objects whose cull box 008E1B00 does not put outside is collected, the back child
    /// (+0x24) searched, and the walk goes on into the front child (+0x20), classified the same way. A 2 would collect the
    /// node's objects and both subtrees whole (008DA0C0, back then front).</summary>
    private void CollectOriented(EnbAABTreeCullNodeClass? node, in EnbOBBoxClass box)
    {
        int c = EnbOBBoxIntersection.Classify(box, node!.Box);
        if (c == 1) return;
        while (c != 2)
        {
            for (var o = node.Objects; o is not null; o = ((EnbAABTreeLinkClass)o.CullLink!).NextObject)
                if (EnbOBBoxIntersection.Classify(box, o.CullBox) != 1) Collect(o);
            if (node.Back is { } back) CollectOriented(back, box);
            node = node.Front;
            if (node is null) return;
            c = EnbOBBoxIntersection.Classify(box, node.Box);
            if (c == 1) return;
        }
        for (var o = node.Objects; o is not null; o = ((EnbAABTreeLinkClass)o.CullLink!).NextObject) Collect(o);
        if (node.Back is { } b) CollectAll(b);
        if (node.Front is { } f) CollectAll(f);
    }

    /// <summary>vt+0x0C Collect_Objects(AABox) 008D9540: 008DA250 from the root.</summary>
    public void CollectObjects(in EnbAABoxClass box) => CollectBox(Root, box);

    /// <summary>008DA250(node, box): d = node c - box c; apart on an axis (box e + node e &lt; |d|) ends the subtree; a node
    /// box inside the query box (d + node e &lt;= box e, then -box e &lt;= d - node e, per axis) collects the subtree whole
    /// (objects, 008DA0C0 on the back then the front child); otherwise each object with |obj c - box c| &lt;= box e + obj e on
    /// every axis is collected, the back child searched and the walk goes on into the front child.</summary>
    private void CollectBox(EnbAABTreeCullNodeClass? node, in EnbAABoxClass box)
    {
        while (true)
        {
            var nc = node!.Box.Center; var ne = node.Box.Extent;
            float dx = nc.X - box.Center.X, dy = nc.Y - box.Center.Y, dz = nc.Z - box.Center.Z;
            if (box.Extent.X + ne.X < MathF.Abs(dx)) return;
            if (box.Extent.Y + ne.Y < MathF.Abs(dy)) return;
            if (ne.Z + box.Extent.Z < MathF.Abs(dz)) return;
            if (dx + ne.X <= box.Extent.X && dy + ne.Y <= box.Extent.Y && dz + ne.Z <= box.Extent.Z
                && -box.Extent.X <= dx - ne.X && -box.Extent.Y <= dy - ne.Y && -box.Extent.Z <= dz - ne.Z)
            {
                for (var o = node.Objects; o is not null; o = ((EnbAABTreeLinkClass)o.CullLink!).NextObject) Collect(o);
                if (node.Back is { } b) CollectAll(b);
                if (node.Front is { } f) CollectAll(f);
                return;
            }
            for (var o = node.Objects; o is not null; o = ((EnbAABTreeLinkClass)o.CullLink!).NextObject)
            {
                var oc = o.CullBox.Center; var oe = o.CullBox.Extent;
                if (MathF.Abs(oc.X - box.Center.X) <= box.Extent.X + oe.X
                    && MathF.Abs(oc.Y - box.Center.Y) <= box.Extent.Y + oe.Y
                    && MathF.Abs(oc.Z - box.Center.Z) <= oe.Z + box.Extent.Z)
                    Collect(o);
            }
            if (node.Back is { } back) CollectBox(back, box);
            node = node.Front;
            if (node is null) return;
        }
    }

    /// <summary>vt+0x10 Collect_Objects(point) 008D9520: 008DA110 from the root.</summary>
    public void CollectObjects(Vector3 point) => CollectPoint(Root, point);

    /// <summary>008DA110(node, point): a point outside the node box (|p - c| &gt; e on an axis) ends the subtree; each object
    /// whose cull box holds the point (|p - c| &lt;= e on every axis) is collected, the back child searched and the walk goes
    /// on into the front child.</summary>
    private void CollectPoint(EnbAABTreeCullNodeClass? node, Vector3 p)
    {
        do
        {
            var nc = node!.Box.Center; var ne = node.Box.Extent;
            if (ne.X < MathF.Abs(p.X - nc.X)) return;
            if (ne.Y < MathF.Abs(p.Y - nc.Y)) return;
            if (ne.Z < MathF.Abs(p.Z - nc.Z)) return;
            for (var o = node.Objects; o is not null; o = ((EnbAABTreeLinkClass)o.CullLink!).NextObject)
            {
                var oc = o.CullBox.Center; var oe = o.CullBox.Extent;
                if (MathF.Abs(p.X - oc.X) <= oe.X && MathF.Abs(p.Y - oc.Y) <= oe.Y && MathF.Abs(p.Z - oc.Z) <= oe.Z) Collect(o);
            }
            if (node.Back is { } back) CollectPoint(back, p);
            node = node.Front;
        } while (node is not null);
    }

    /// <summary>vt+0x18 Collect_Objects(sphere) 008D95A0: 008DA770 from the root.</summary>
    public void CollectObjects(in EnbSphereClass sphere) => CollectSphere(Root, sphere);

    /// <summary>008DA770(node, sphere): 008E2380 on the node box gives 1 (apart) to end the subtree; each object whose cull
    /// box 008E2380 does not put apart is collected, the back child searched and the walk goes on into the front
    /// child.</summary>
    private void CollectSphere(EnbAABTreeCullNodeClass? node, in EnbSphereClass sphere)
    {
        while (node is not null)
        {
            if (TestBoxSphere(node.Box, sphere) == 1) return;
            for (var o = node.Objects; o is not null; o = ((EnbAABTreeLinkClass)o.CullLink!).NextObject)
                if (TestBoxSphere(o.CullBox, sphere) != 1) Collect(o);
            if (node.Back is { } back) CollectSphere(back, sphere);
            node = node.Front;
        }
    }

    /// <summary>008E2380(box, sphere): 1 when |s - c| exceeds e + r on an axis (the radius standing for the sphere on each
    /// axis), else 2.</summary>
    public static int TestBoxSphere(in EnbAABoxClass box, in EnbSphereClass sphere)
    {
        if (box.Extent.X + sphere.Radius < MathF.Abs(sphere.Center.X - box.Center.X)) return 1;
        if (box.Extent.Y + sphere.Radius < MathF.Abs(sphere.Center.Y - box.Center.Y)) return 1;
        return MathF.Abs(sphere.Center.Z - box.Center.Z) <= box.Extent.Z + sphere.Radius ? 2 : 1;
    }

    /// <summary>vt+0x1C Load 008DAC20(loader): the tree is freed (008D92F0 on each child, the root back to the pool) and a
    /// zeroed root taken; a first chunk other than 1, or a version word other than 0x10000, closes it and returns with the
    /// node table as it was. Otherwise 008DADC0 reads the root's subtree, the node count and table are rebuilt, +0x18 =
    /// the node count and +0x1C / +0x20 / +0x24 = 0.</summary>
    public void Load(EnbChunkLoadClass loader)
    {
        if (Root.Front is { } oldFront) { EnbAABTreeCullNodeClass.FreeTree(oldFront); Root.Front = null; }
        if (Root.Back is { } oldBack) { EnbAABTreeCullNodeClass.FreeTree(oldBack); Root.Back = null; }
        EnbAABTreeCullNodeClass.Free(Root);
        Root = EnbAABTreeCullNodeClass.Allocate();
        loader.OpenChunk();
        if (loader.CurChunkId() != 1) { loader.CloseChunk(); return; }
        Span<byte> word = stackalloc byte[4];
        loader.Read(word);
        if (BitConverter.ToUInt32(word) != Version) { loader.CloseChunk(); return; }
        loader.CloseChunk();
        LoadNode(Root, loader);
        BuildNodeTable();
        StatNodesVisited = 0;
        StatNodeCount = NodeCount;
        StatNodesAccepted = 0;
        StatNodesTriviallyAccepted = 0;
    }

    /// <summary>008DADC0(node, loader): in the node's chunk, a 0x102 chunk gives the 0x1C-byte record (box centre, extent,
    /// child flags), or a 0x104 chunk's micro chunks give it (id 0) and node +0x2C (id 1); then the contents chunk is
    /// handed to vt+0x24 (00494E80, empty here); child flag 1 makes a front child and 2 a back child (pool nodes, +0x1C =
    /// this node), each read the same way from the chunks that follow.</summary>
    private void LoadNode(EnbAABTreeCullNodeClass node, EnbChunkLoadClass loader)
    {
        loader.OpenChunk();
        Span<byte> record = stackalloc byte[0x1C];
        record.Clear();
        loader.OpenChunk();
        if (loader.CurChunkId() == 0x102)
        {
            loader.Read(record);
        }
        else if (loader.CurChunkId() == 0x104)
        {
            Span<byte> word = stackalloc byte[4];
            while (loader.OpenMicroChunk())
            {
                switch (loader.CurMicroChunkId())
                {
                    case 0: loader.Read(record); break;
                    case 1:
                        word.Clear();
                        BitConverter.TryWriteBytes(word, node.UserWord);
                        if (loader.Read(word) != 0) node.UserWord = BitConverter.ToInt32(word);
                        break;
                }
                loader.CloseMicroChunk();
            }
        }
        loader.CloseChunk();
        node.Box = new EnbAABoxClass
        {
            Center = new Vector3(BitConverter.ToSingle(record[0..]), BitConverter.ToSingle(record[4..]), BitConverter.ToSingle(record[8..])),
            Extent = new Vector3(BitConverter.ToSingle(record[12..]), BitConverter.ToSingle(record[16..]), BitConverter.ToSingle(record[20..])),
        };
        uint flags = BitConverter.ToUInt32(record[24..]);
        loader.OpenChunk();
        LoadNodeContents(node, loader);
        loader.CloseChunk();
        loader.CloseChunk();
        if ((flags & 1) != 0)
        {
            var front = EnbAABTreeCullNodeClass.Allocate();
            node.Front = front;
            front.Parent = node;
            LoadNode(front, loader);
        }
        if ((flags & 2) != 0)
        {
            var back = EnbAABTreeCullNodeClass.Allocate();
            node.Back = back;
            back.Parent = node;
            LoadNode(back, loader);
        }
    }

    /// <summary>vt+0x24 Load_Node_Contents (thunk 00401D2F -&gt; 00494E80): empty in both vtables.</summary>
    private static void LoadNodeContents(EnbAABTreeCullNodeClass node, EnbChunkLoadClass loader) { }

    /// <summary>DAT_00AE7840 (1e-4f): the margin 008DBFF0 adds to each half's extent.</summary>
    private const float SplitMargin = 1e-4f;
    /// <summary>DAT_00B0C9C8 (1e-6f): 008E2FA0's tolerance.</summary>
    private const float PlaneTolerance = 1e-6f;
    /// <summary>008DC990's cap on the random candidates.</summary>
    private const int MaxRandomCandidates = 300;

    /// <summary>008D9CB0 Re_Partition: a new pool root (008DD580, zeroed); the old root's objects (each taken off the head
    /// of its list) go to it through 008DB880(obj, 1), then 008DBAF0 moves those of the old front and back subtrees; the
    /// old root's children (008D92F0) and the old root go back to the pool; the new root is +0x08 and 008DBD90 partitions
    /// it; the node table is rebuilt (008D9660 on the root, 008DB380 on its children); +0x1C = 0, +0x18 = the node count,
    /// +0x20 = +0x24 = 0. The object count is unchanged.</summary>
    public void Repartition()
    {
        var root = EnbAABTreeCullNodeClass.Allocate();
        var old = Root;
        while (old.Objects is { } obj)
        {
            TakeHead(old, obj);
            AddToNode(root, obj, true);
        }
        if (old.Front is { } front) MoveObjects(front, root);
        if (old.Back is { } back) MoveObjects(back, root);
        if (old.Front is { } f) { EnbAABTreeCullNodeClass.FreeTree(f); old.Front = null; }
        if (old.Back is { } b) { EnbAABTreeCullNodeClass.FreeTree(b); old.Back = null; }
        EnbAABTreeCullNodeClass.Free(old);
        Root = root;
        Partition(root);
        BuildNodeTable();
        StatNodesVisited = 0;
        StatNodeCount = NodeCount;
        StatNodesAccepted = 0;
        StatNodesTriviallyAccepted = 0;
    }

    /// <summary>The head removal of the list walk 008D9CB0 / 008DBAF0 / 008DBFF0 inline: the node's head takes the
    /// object's next, the link's +0x0C / +0x08 are cleared.</summary>
    private static void TakeHead(EnbAABTreeCullNodeClass node, EnbCullableClass obj)
    {
        var link = (EnbAABTreeLinkClass)obj.CullLink!;
        node.Objects = link.NextObject;
        link.NextObject = null;
        link.Node = null;
    }

    /// <summary>The objects in a node's list (008DBD50).</summary>
    public static int CountObjects(EnbAABTreeCullNodeClass node)
    {
        int count = 0;
        for (var o = node.Objects; o is not null; o = ((EnbAABTreeLinkClass)o.CullLink!).NextObject) count++;
        return count;
    }

    /// <summary>008DB880(node, obj, updateBox) (and its inline copies in 008DBAF0 / 008DBFF0): the object at the head of
    /// the node's list (link +0x08 = node, +0x0C = the old head); with updateBox the node's box becomes the object's box
    /// when the node is a leaf holding only it (008DC450), else the union of both (008DC2B0's body: min (c - e) and max
    /// (e + c) per axis, centre (max + min) * 0.5, extent (max - min) * 0.5).</summary>
    private static void AddToNode(EnbAABTreeCullNodeClass node, EnbCullableClass obj, bool updateBox)
    {
        var link = (EnbAABTreeLinkClass)obj.CullLink!;
        link.Node = node;
        link.NextObject = node.Objects;
        node.Objects = obj;
        if (!updateBox) return;
        if (CountObjects(node) == 1 && node.Front is null && node.Back is null)
        {
            node.Box = obj.CullBox;
            return;
        }
        node.Box = UnionBox(node.Box, obj.CullBox);
    }

    /// <summary>008DC2B0(box) on a node box.</summary>
    private static EnbAABoxClass UnionBox(in EnbAABoxClass nodeBox, in EnbAABoxClass box)
    {
        var nc = nodeBox.Center; var ne = nodeBox.Extent;
        float minX = nc.X - ne.X, minY = nc.Y - ne.Y, minZ = nc.Z - ne.Z;
        float maxX = ne.X + nc.X, maxY = ne.Y + nc.Y, maxZ = ne.Z + nc.Z;
        var oc = box.Center; var oe = box.Extent;
        float x = oc.X - oe.X, y = oc.Y - oe.Y, z = oc.Z - oe.Z;
        if (!(x >= minX)) minX = x;
        if (!(y >= minY)) minY = y;
        if (!(z >= minZ)) minZ = z;
        x = oe.X + oc.X; y = oe.Y + oc.Y; z = oe.Z + oc.Z;
        if (x > maxX) maxX = x;
        if (y > maxY) maxY = y;
        if (z > maxZ) maxZ = z;
        return new EnbAABoxClass
        {
            Center = new Vector3((maxX + minX) * Half, (maxY + minY) * Half, (maxZ + minZ) * Half),
            Extent = new Vector3((maxX - minX) * Half, (maxY - minY) * Half, (maxZ - minZ) * Half),
        };
    }

    /// <summary>008DBAF0(node, target): along the back chain, each node's objects (taken off the head) go to the target
    /// through 008DB880's body (box updated), then its front subtree is moved.</summary>
    private static void MoveObjects(EnbAABTreeCullNodeClass? node, EnbAABTreeCullNodeClass target)
    {
        for (; node is not null; node = node.Back)
        {
            while (node.Objects is { } obj)
            {
                TakeHead(node, obj);
                AddToNode(target, obj, true);
            }
            if (node.Front is { } front) MoveObjects(front, target);
        }
    }

    /// <summary>The 0x44-byte split candidate of 008DBD90 / 008DC990 / 008DCB60: +0x00 the cost, +0x04 / +0x08 the
    /// front / back counts, +0x0C / +0x18 the front min / max, +0x24 / +0x30 the back min / max (008E2F80: min FLT_MAX,
    /// max -FLT_MAX), +0x3C the axis, +0x40 the plane value.</summary>
    private struct SplitCandidate
    {
        public float Cost;
        public int FrontCount, BackCount;
        public Vector3 FrontMin, FrontMax, BackMin, BackMax;
        public int Axis;
        public float Value;

        public static SplitCandidate Empty() => new()
        {
            Cost = float.MaxValue,
            FrontMin = new Vector3(float.MaxValue), FrontMax = new Vector3(-float.MaxValue),
            BackMin = new Vector3(float.MaxValue), BackMax = new Vector3(-float.MaxValue),
        };
    }

    /// <summary>008DBD90(node): fewer than 3 objects: nothing. Otherwise their cull boxes (list order) are the candidates'
    /// input; the best plane starts at cost FLT_MAX and 008DC990 picks it; still FLT_MAX (00B068F4): nothing. Else two pool
    /// nodes (front, back), 008DBFF0 splits the objects into them; a side with objects becomes the node's +0x20 / +0x24
    /// (parent = node) and is partitioned at once (the front before the back is looked at), an empty one goes back to the
    /// pool (008DB3F0 on its no children, 008DD600).</summary>
    private static void Partition(EnbAABTreeCullNodeClass node)
    {
        int count = CountObjects(node);
        if (count < 3) return;
        var boxes = new EnbAABoxClass[count];
        int i = 0;
        for (var o = node.Objects; o is not null; o = ((EnbAABTreeLinkClass)o.CullLink!).NextObject) boxes[i++] = o.CullBox;
        var best = SplitCandidate.Empty();
        SelectPlane(ref best, boxes);
        if (best.Cost == float.MaxValue) return;
        var front = EnbAABTreeCullNodeClass.Allocate();
        var back = EnbAABTreeCullNodeClass.Allocate();
        SplitObjects(node, best, front, back);
        if (CountObjects(front) > 0)
        {
            node.Front = front;
            front.Parent = node;
            Partition(front);
        }
        else EnbAABTreeCullNodeClass.Free(front);
        if (CountObjects(back) > 0)
        {
            node.Back = back;
            back.Parent = node;
            Partition(back);
        }
        else EnbAABTreeCullNodeClass.Free(back);
    }

    /// <summary>008DC990(best, boxes): min(count, 300) tries, each a fresh candidate on the face of a random box (rand() %
    /// count, then rand() % 6: 0 x max (e + c), 1 x min (c - e), 2 y max, 3 y min, 4 z max, 5 z min; axis 0 / 1 / 2) costed
    /// by 008DCD30 and kept when it is not >= the best (FCOMP, C0); a best still at FLT_MAX after the tries gets 008DCB60.</summary>
    private static void SelectPlane(ref SplitCandidate best, EnbAABoxClass[] boxes)
    {
        int count = boxes.Length;
        int tries = count < MaxRandomCandidates + 1 ? count : MaxRandomCandidates;
        for (int k = 0; k < tries; k++)
        {
            var c = SplitCandidate.Empty();
            var box = boxes[EnbCrtRand.Shared.Next() % count];
            Vector3 bc = box.Center, be = box.Extent;
            switch (EnbCrtRand.Shared.Next() % 6)
            {
                case 0: c.Value = be.X + bc.X; c.Axis = 0; break;
                case 1: c.Value = bc.X - be.X; c.Axis = 0; break;
                case 2: c.Value = be.Y + bc.Y; c.Axis = 1; break;
                case 3: c.Value = bc.Y - be.Y; c.Axis = 1; break;
                case 4: c.Value = be.Z + bc.Z; c.Axis = 2; break;
                default: c.Value = bc.Z - be.Z; c.Axis = 2; break;
            }
            Evaluate(ref c, boxes);
            if (!(c.Cost >= best.Cost)) best = c;
        }
        if (best.Cost == float.MaxValue) TryAllFaces(ref best, boxes);
    }

    /// <summary>008DCB60(best, boxes): for every box in order, faces 0..5, each a fresh candidate costed by 008DCD30 and kept
    /// when not >= the best. Its face table is retail's (the asm): 0 x = e.x + c.x, 1 x = c.x - c.y, 2 y = c.y + c.y,
    /// 3 y = 0, 4 z = c.z + c.z, 5 z = 0.</summary>
    private static void TryAllFaces(ref SplitCandidate best, EnbAABoxClass[] boxes)
    {
        foreach (var box in boxes)
        {
            Vector3 bc = box.Center, be = box.Extent;
            for (int face = 0; face < 6; face++)
            {
                var c = SplitCandidate.Empty();
                switch (face)
                {
                    case 0: c.Value = be.X + bc.X; c.Axis = 0; break;
                    case 1: c.Value = bc.X - bc.Y; c.Axis = 0; break;
                    case 2: c.Value = bc.Y + bc.Y; c.Axis = 1; break;
                    case 3: c.Value = 0f; c.Axis = 1; break;
                    case 4: c.Value = bc.Z + bc.Z; c.Axis = 2; break;
                    default: c.Value = 0f; c.Axis = 2; break;
                }
                Evaluate(ref c, boxes);
                if (!(c.Cost >= best.Cost)) best = c;
            }
        }
    }

    /// <summary>008E2FA0(plane, centre): d = centre[axis] - value; d &gt; 1e-6 gives 1 (front), d &lt; -1e-6 or unordered 2,
    /// else 4 (on the plane); every answer but 1 is the back side.</summary>
    public static int ClassifyPoint(int axis, float value, Vector3 centre)
    {
        float d = (axis == 0 ? centre.X : axis == 1 ? centre.Y : centre.Z) - value;
        if (d > PlaneTolerance) return 1;
        return !(d >= -PlaneTolerance) ? 2 : 4;
    }

    /// <summary>008DCD30(candidate, boxes): each box by 008E2FA0 on its centre counts to the front (1) or the back; unless
    /// all three extents compare equal (or unordered) to 0.0 (00AE7244), its min (c - e) and max (e + c) widen that side's
    /// box (min when not >=, max when >). Cost (the x87 order, every step rounded to 24 bits on the 80-bit range):
    /// front count * fz * fy * fx + back count * bz * by * bx with each extent max - min, FSTP to float; FLT_MAX when either
    /// count is 0.</summary>
    private static void Evaluate(ref SplitCandidate c, EnbAABoxClass[] boxes)
    {
        foreach (var box in boxes)
        {
            Vector3 bc = box.Center, be = box.Extent;
            bool front = ClassifyPoint(c.Axis, c.Value, bc) == 1;
            if (front) c.FrontCount++; else c.BackCount++;
            if (ZeroOrUnordered(be.X) && ZeroOrUnordered(be.Y) && ZeroOrUnordered(be.Z)) continue;
            ref Vector3 min = ref front ? ref c.FrontMin : ref c.BackMin;
            ref Vector3 max = ref front ? ref c.FrontMax : ref c.BackMax;
            float x = bc.X - be.X, y = bc.Y - be.Y, z = bc.Z - be.Z;
            if (!(x >= min.X)) min.X = x;
            if (!(y >= min.Y)) min.Y = y;
            if (!(z >= min.Z)) min.Z = z;
            x = be.X + bc.X; y = be.Y + bc.Y; z = be.Z + bc.Z;
            if (x > max.X) max.X = x;
            if (y > max.Y) max.Y = y;
            if (z > max.Z) max.Z = z;
        }
        double bx = Pc24((double)c.BackMax.X - c.BackMin.X);
        double by = Pc24((double)c.BackMax.Y - c.BackMin.Y);
        double bz = Pc24((double)c.BackMax.Z - c.BackMin.Z);
        double fx = Pc24((double)c.FrontMax.X - c.FrontMin.X);
        double fy = Pc24((double)c.FrontMax.Y - c.FrontMin.Y);
        double fz = Pc24((double)c.FrontMax.Z - c.FrontMin.Z);
        double frontCost = Pc24(Pc24(Pc24(c.FrontCount * fz) * fy) * fx);
        double backCost = Pc24(Pc24(Pc24(c.BackCount * bz) * by) * bx);
        c.Cost = (float)Pc24(frontCost + backCost);
        if (c.FrontCount == 0 || c.BackCount == 0) c.Cost = float.MaxValue;
    }

    /// <summary>FCOMP against 0.0 with TEST AH,0x40: C3 is set for equal or unordered.</summary>
    private static bool ZeroOrUnordered(float v) => !(v < 0f || v > 0f);

    /// <summary>An x87 result under FLDCW 24-bit precision: the exact value (a double holds every sum and product of these
    /// operands closely enough that the second rounding is innocuous, 53 &gt;= 2 * 24 + 2) rounded to nearest-even at 24
    /// mantissa bits, with the 80-bit exponent range (no overflow to infinity until a float store).</summary>
    public static double Pc24(double v)
    {
        if (v == 0 || double.IsNaN(v) || double.IsInfinity(v)) return v;
        long bits = BitConverter.DoubleToInt64Bits(v);
        const long mask = (1L << 29) - 1;
        long low = bits & mask;
        long kept = bits & ~mask;
        if (low > (1L << 28) || (low == (1L << 28) && ((kept >> 29) & 1) != 0)) kept += 1L << 29;
        return BitConverter.Int64BitsToDouble(kept);
    }

    /// <summary>008DBFF0(node, plane, front, back): each object off the head of the node's list goes by 008E2FA0 on its
    /// centre to the front (1) or the back, through 008DB880's body (box updated); then each side's box is the plane's
    /// half (the asm: x centre (min + max) and x extent (max - min) kept on the x87 stack, y / z stored as floats first;
    /// each * 0.5) and every extent + 1e-4 (00AE7840).</summary>
    private static void SplitObjects(EnbAABTreeCullNodeClass node, in SplitCandidate plane, EnbAABTreeCullNodeClass front, EnbAABTreeCullNodeClass back)
    {
        while (node.Objects is { } obj)
        {
            TakeHead(node, obj);
            AddToNode(ClassifyPoint(plane.Axis, plane.Value, obj.CullBox.Center) == 1 ? front : back, obj, true);
        }
        front.Box = HalfBox(plane.FrontMin, plane.FrontMax);
        back.Box = HalfBox(plane.BackMin, plane.BackMax);
    }

    /// <summary>The box 008DBFF0 stores for one side.</summary>
    public static EnbAABoxClass HalfBox(Vector3 min, Vector3 max)
    {
        float cx = (float)(Pc24((double)min.X + max.X) * 0.5);
        float sy = min.Y + max.Y, sz = min.Z + max.Z;
        float ex = (float)(Pc24((double)max.X - min.X) * 0.5);
        float dy = max.Y - min.Y, dz = max.Z - min.Z;
        return new EnbAABoxClass
        {
            Center = new Vector3(cx, sy * Half, sz * Half),
            Extent = new Vector3(ex + SplitMargin, dy * Half + SplitMargin, dz * Half + SplitMargin),
        };
    }

    /// <summary>008D91B0 (the destructor body; the scene wrapper's 00495630 runs it): every node in table order drops its
    /// objects as 008D9430 does (link system cleared, link deleted, obj +0x08 null, count and object reference count
    /// down); then the root's children (008D92F0) and the root go back to the pool and the table is freed.</summary>
    public void Destroy()
    {
        for (int i = 0; i < NodeCount; i++)
        {
            while (NodeTable[i].Objects is { } obj)
            {
                var link = (EnbAABTreeLinkClass)obj.CullLink!;
                Unlink(link.Node!, obj);
                link.System = null;
                EnbAABTreeLinkClass.Free(link);
                obj.CullLink = null;
                ObjectCount--;
                obj.ReleaseRef();
            }
        }
        if (Root.Front is { } front) { EnbAABTreeCullNodeClass.FreeTree(front); Root.Front = null; }
        if (Root.Back is { } back) { EnbAABTreeCullNodeClass.FreeTree(back); Root.Back = null; }
        EnbAABTreeCullNodeClass.Free(Root);
        NodeTable = [];
    }
}

/// <summary>The AABTree cull node (0x30), taken from the pool at DAT_00BF9908 (free list), 00BF990C (block chain),
/// 00BF9910 (free count), 00BF9914 (total count), 00BF9918 (spin lock): +0x00 the index (the free-list link while free),
/// +0x04 the box (centre, extent), +0x1C the parent, +0x20 the front child, +0x24 the back child, +0x28 the first object
/// (the rest through each link's +0x0C), +0x2C the word Load's micro chunk 1 gives.</summary>
public sealed class EnbAABTreeCullNodeClass
{
    /// <summary>00BF9908.</summary>
    private static EnbAABTreeCullNodeClass? _freeHead;
    /// <summary>00BF9910.</summary>
    public static int FreeCount;
    /// <summary>00BF9914.</summary>
    public static int TotalCount;
    /// <summary>00BF9918: the spin lock, as a lock on this object.</summary>
    private static readonly object PoolLock = new();

    /// <summary>+0x00 while in a tree.</summary>
    public int Index;
    /// <summary>+0x00 while free.</summary>
    private EnbAABTreeCullNodeClass? _nextFree;
    /// <summary>+0x04..+0x18.</summary>
    public EnbAABoxClass Box;
    /// <summary>+0x1C.</summary>
    public EnbAABTreeCullNodeClass? Parent;
    /// <summary>+0x20.</summary>
    public EnbAABTreeCullNodeClass? Front;
    /// <summary>+0x24.</summary>
    public EnbAABTreeCullNodeClass? Back;
    /// <summary>+0x28.</summary>
    public EnbCullableClass? Objects;
    /// <summary>+0x2C.</summary>
    public int UserWord;

    /// <summary>008DD580 (inline in 008D9000 / 008DADC0): an empty free list gets a block of 0x100 nodes chained in order
    /// (both counts + 0x100); the head is taken (free count - 1) and every field zeroed.</summary>
    public static EnbAABTreeCullNodeClass Allocate()
    {
        lock (PoolLock)
        {
            if (_freeHead is null)
            {
                EnbAABTreeCullNodeClass? next = null;
                for (int i = 0; i < 0x100; i++) next = new EnbAABTreeCullNodeClass { _nextFree = next };
                _freeHead = next;
                FreeCount += 0x100;
                TotalCount += 0x100;
            }
            var node = _freeHead!;
            _freeHead = node._nextFree;
            FreeCount--;
            node.Index = 0;
            node._nextFree = null;
            node.Box = default;
            node.Parent = null;
            node.Front = null;
            node.Back = null;
            node.Objects = null;
            node.UserWord = 0;
            return node;
        }
    }

    /// <summary>The pool's free: the node at the head of the free list, free count + 1.</summary>
    public static void Free(EnbAABTreeCullNodeClass node)
    {
        lock (PoolLock)
        {
            // Not retail's, whose free list keeps no memory alive: here the node would.
            node.Parent = null;
            node.Front = null;
            node.Back = null;
            node.Objects = null;
            node._nextFree = _freeHead;
            FreeCount++;
            _freeHead = node;
        }
    }

    /// <summary>008D92F0(node, 1): the front subtree, then the back subtree, then the node go back to the pool.</summary>
    public static void FreeTree(EnbAABTreeCullNodeClass node)
    {
        if (node.Front is { } front) { FreeTree(front); node.Front = null; }
        if (node.Back is { } back) { FreeTree(back); node.Back = null; }
        Free(node);
    }
}

/// <summary>The AABTree link (0x10; vtable 00B0C830, reset to 00B0C7D8 by its destructor 008D93E0) at a cullable's +0x08,
/// taken from the pool at DAT_00BF98F0 (free list), 00BF98F4 (block chain), 00BF98F8 (free count), 00BF98FC (total
/// count), 00BF9900 (spin lock): +0x04 the system, +0x08 the node, +0x0C the next object in the node's list.</summary>
public sealed class EnbAABTreeLinkClass : EnbCullLinkClass
{
    /// <summary>00BF98F0.</summary>
    private static EnbAABTreeLinkClass? _freeHead;
    /// <summary>00BF98F8.</summary>
    public static int FreeCount;
    /// <summary>00BF98FC.</summary>
    public static int TotalCount;
    /// <summary>00BF9900: the spin lock, as a lock on this object.</summary>
    private static readonly object PoolLock = new();

    /// <summary>+0x00 while free.</summary>
    private EnbAABTreeLinkClass? _nextFree;
    /// <summary>+0x08.</summary>
    public EnbAABTreeCullNodeClass? Node;
    /// <summary>+0x0C.</summary>
    public EnbCullableClass? NextObject;

    /// <summary>008DD630: an empty free list gets a block of 0x100 links chained in order (both counts + 0x100); the head is
    /// taken (free count - 1).</summary>
    public static EnbAABTreeLinkClass Allocate()
    {
        lock (PoolLock)
        {
            if (_freeHead is null)
            {
                EnbAABTreeLinkClass? next = null;
                for (int i = 0; i < 0x100; i++) next = new EnbAABTreeLinkClass { _nextFree = next };
                _freeHead = next;
                FreeCount += 0x100;
                TotalCount += 0x100;
            }
            var link = _freeHead!;
            _freeHead = link._nextFree;
            link._nextFree = null;
            FreeCount--;
            return link;
        }
    }

    /// <summary>008D93E0(1): back at the head of the free list, free count + 1.</summary>
    public static void Free(EnbAABTreeLinkClass link)
    {
        lock (PoolLock)
        {
            // As in the node's Free.
            link.System = null;
            link.Node = null;
            link.NextObject = null;
            link._nextFree = _freeHead;
            FreeCount++;
            _freeHead = link;
        }
    }
}
