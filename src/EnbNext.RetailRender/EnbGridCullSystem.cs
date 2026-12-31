using System.Numerics;

namespace EnbNext.RetailRender;

/// <summary>GridCullSystemClass (0x68; constructor 008D6FA0, vtable 00B0C7DC; the game scene's dynamic culling system uses
/// the same body under vtable 00AEA860, whose vt+0x28 / vt+0x2C add and remove objects). +0x08 the minimum cell size,
/// +0x14 the largest extent an object may have and still live in a cell, +0x18 the most cells, +0x1C the grid origin,
/// +0x28 the cell size, +0x34 its inverse, +0x40 the cell counts, +0x4C the cells (each the head of an object list),
/// +0x50 the list of objects outside the cells, +0x54 the object count, +0x58 the constructor's cell-count word,
/// +0x5C..+0x64 statistics.</summary>
public sealed class EnbGridCullSystem : EnbCullSystemClass
{
    /// <summary>DAT_00AE7240 (1.0f).</summary>
    private const float One = 1.0f;
    /// <summary>DAT_00AE7930 (0.5f).</summary>
    private const float Half = 0.5f;

    /// <summary>+0x08..+0x10.</summary>
    public Vector3 MinCellSize;
    /// <summary>+0x14.</summary>
    public float MaxObjectExtent;
    /// <summary>+0x18.</summary>
    public int MaxCells;
    /// <summary>+0x1C..+0x24.</summary>
    public Vector3 Origin;
    /// <summary>+0x28..+0x30.</summary>
    public Vector3 CellSize;
    /// <summary>+0x34..+0x3C.</summary>
    public Vector3 OneOverCellSize;
    /// <summary>+0x40.</summary>
    public int CellsX;
    /// <summary>+0x44.</summary>
    public int CellsY;
    /// <summary>+0x48.</summary>
    public int CellsZ;
    /// <summary>+0x4C: the head object of each cell, index (z * CellsY + y) * CellsX + x.</summary>
    public EnbCullableClass?[] Cells;
    /// <summary>+0x50.</summary>
    public EnbCullableClass? NoGridList;
    /// <summary>+0x54.</summary>
    public int ObjectCount;
    /// <summary>+0x58: cells x * y * z * 2 - 1 after the constructor's partition.</summary>
    public int TerminatorWord;
    /// <summary>+0x5C.</summary>
    public int StatCellsVisited;
    /// <summary>+0x60.</summary>
    public int StatObjectsVisited;
    /// <summary>+0x64.</summary>
    public int StatObjectsAccepted;

    /// <summary>008D6FA0: base 008C8E70; minimum cell (10, 10, 10), largest object extent 15.0, at most 0x4000 cells,
    /// origin (-100, -100, -100) and cell size (10, 10, 10) before the partition; no cells, no outside list, no objects,
    /// counts 0; then 008D7E10 over (-100..100) with 15.0; +0x5C..+0x64 = 0 and +0x58 = y * z * x * 2 - 1.</summary>
    public EnbGridCullSystem()
    {
        MinCellSize = new Vector3(10f);
        MaxObjectExtent = 15f;
        MaxCells = 0x4000;
        Origin = new Vector3(-100f);
        CellSize = new Vector3(10f);
        Cells = [];
        NoGridList = null;
        ObjectCount = 0;
        CellsX = CellsY = CellsZ = 0;
        RePartition(new Vector3(-100f), new Vector3(100f), 15f);
        StatCellsVisited = 0;
        StatObjectsVisited = 0;
        StatObjectsAccepted = 0;
        TerminatorWord = CellsY * CellsZ * CellsX * 2 - 1;
    }

    /// <summary>The cell index 008D8820 / 008D8300 / 008D7E10 / 008D84B0 compute inline: per axis (centre - origin) *
    /// inverse cell size in float, rounded down by the CRT's floor (00A26D75) and truncated by __ftol (00A264EC); -1
    /// when any is negative or not below its count.</summary>
    private int CellIndexOf(Vector3 center)
    {
        int x = (int)EnbX87.Ftol(EnbX87.CrtFloor((center.X - Origin.X) * OneOverCellSize.X));
        int y = (int)EnbX87.Ftol(EnbX87.CrtFloor((center.Y - Origin.Y) * OneOverCellSize.Y));
        int z = (int)EnbX87.Ftol(EnbX87.CrtFloor((center.Z - Origin.Z) * OneOverCellSize.Z));
        if (x < 0 || y < 0 || z < 0 || x >= CellsX || y >= CellsY || z >= CellsZ) return -1;
        return (CellsY * z + y) * CellsX + x;
    }

    /// <summary>The placement 008D8820 / 008D8300 / 008D7E10 / 008D84B0 share: an object with an extent above +0x14 on any
    /// axis, or no cell, goes at the head of the outside list (link cell -1); otherwise at the head of its cell's list
    /// (008D8C30: link next = the old head, prev = null, the old head's prev = the object).</summary>
    private void Place(EnbCullableClass obj, int cell)
    {
        var link = (EnbGridLinkClass)obj.CullLink!;
        var e = obj.CullBox.Extent;
        if (MaxObjectExtent < e.X || MaxObjectExtent < e.Y || MaxObjectExtent < e.Z || cell == -1)
        {
            link.Cell = -1;
            link.NextObject = NoGridList;
            link.PrevObject = null;
            if (NoGridList is { } head) ((EnbGridLinkClass)head.CullLink!).PrevObject = obj;
            NoGridList = obj;
        }
        else
        {
            link.Cell = cell;
            link.NextObject = Cells[cell];
            link.PrevObject = null;
            if (Cells[cell] is { } head) ((EnbGridLinkClass)head.CullLink!).PrevObject = obj;
            Cells[cell] = obj;
        }
    }

    /// <summary>The removal 008D8C60 / 008D8300 / 008D8160 / 008D8950 share: the list head (the cell's, or the outside
    /// list's for cell -1) moves on if it is the object; the neighbours are joined; the link's prev / next cleared.</summary>
    private void Unlink(EnbCullableClass obj)
    {
        var link = (EnbGridLinkClass)obj.CullLink!;
        if (link.Cell == -1)
        {
            if (obj == NoGridList) NoGridList = link.NextObject;
        }
        else if (obj == Cells[link.Cell])
        {
            Cells[link.Cell] = link.NextObject;
        }
        if (link.PrevObject is { } prev) ((EnbGridLinkClass)prev.CullLink!).NextObject = link.NextObject;
        if (link.NextObject is { } next) ((EnbGridLinkClass)next.CullLink!).PrevObject = link.PrevObject;
        link.PrevObject = null;
        link.NextObject = null;
    }

    /// <summary>008D8820 Add_Object(obj) (the scene wrapper's vt+0x28, 00495CD0): a pool link (008D8EA0; vtable 00B0C7D4, +4
    /// = this, cell -1, prev / next null) to obj +0x08, placed by its cull box's centre, the count and the object's
    /// reference count up.</summary>
    public void AddObject(EnbCullableClass obj)
    {
        var link = EnbGridLinkClass.Allocate();
        link.System = this;
        link.Cell = -1;
        link.PrevObject = null;
        link.NextObject = null;
        obj.CullLink = link;
        Place(obj, CellIndexOf(obj.CullBox.Center));
        ObjectCount++;
        obj.RefCount++;
    }

    /// <summary>008D8950 Remove_Object(obj) (the scene wrapper's vt+0x2C, 00495CF0): out of its list (the outside list, or
    /// its cell through 008D8C60); the link's system cleared and the link deleted (vt+0, 008D6F20: back to its pool); obj
    /// +0x08 null; the count and the object's reference count down.</summary>
    public void RemoveObject(EnbCullableClass obj)
    {
        var link = (EnbGridLinkClass)obj.CullLink!;
        Unlink(obj);
        link.System = null;
        EnbGridLinkClass.Free(link);
        obj.CullLink = null;
        ObjectCount--;
        obj.ReleaseRef();
    }

    /// <summary>008D70A0 (the destructor body): the cells (+0x4C) freed and cleared, then 008C8EA0 (the base vtable
    /// 00B0C630 only). The objects' links are left as they are.</summary>
    public void Destroy() => Cells = [];

    /// <summary>vt+0x24 (thunk 0040E66A -&gt; 00494EC0): +0x54.</summary>
    public int GetObjectCount() => ObjectCount;

    /// <summary>vt+0x14 Update_Culling 008D8300(obj): the centre's cell; only when it differs from the link's cell is the
    /// object taken out of its list and placed again (an object grown past +0x14 in the same cell stays).</summary>
    public override void UpdateCulling(EnbCullableClass obj)
    {
        int cell = CellIndexOf(obj.CullBox.Center);
        var link = (EnbGridLinkClass)obj.CullLink!;
        if (cell == link.Cell) return;
        Unlink(obj);
        Place(obj, cell);
    }

    /// <summary>008D8160: the collection reset (008C8F10), then every object (cells in index order, then the outside list)
    /// taken out of its list and collected (008C8F20), so the collection holds them all.</summary>
    private void CollectAndUnlinkAll()
    {
        ResetCollection();
        for (int z = 0; z < CellsZ; z++)
            for (int y = 0; y < CellsY; y++)
                for (int x = 0; x < CellsX; x++)
                {
                    var obj = Cells[(z * CellsY + y) * CellsX + x];
                    while (obj is not null)
                    {
                        var next = ((EnbGridLinkClass)obj.CullLink!).NextObject;
                        Unlink(obj);
                        Collect(obj);
                        obj = next;
                    }
                }
        for (var obj = NoGridList; obj is not null; )
        {
            var next = ((EnbGridLinkClass)obj.CullLink!).NextObject;
            Unlink(obj);
            Collect(obj);
            obj = next;
        }
    }

    /// <summary>The cells reallocated zeroed and every collected object placed by its centre (008D7E10 / 008D84B0); the
    /// collection is left as it is.</summary>
    private void RebuildCells()
    {
        Cells = new EnbCullableClass?[CellsY * CellsZ * CellsX];
        for (var obj = GetFirstCollectedObject(); obj is not null; obj = GetNextCollectedObject(obj))
            Place(obj, CellIndexOf(obj.CullBox.Center));
    }

    /// <summary>vt+0x18 Re_Partition 008D7E10(min, max, maxObjectExtent): the collection reset and every object collected
    /// (008D8160); an axis spanning less than 1.0 grows by the minimum cell size each way; origin = min, +0x14 = the
    /// extent, one cell per axis, cell size = the span; then, until no cell is at least twice the minimum on any axis or
    /// the cell count has reached +0x18, the axis with the most minimum cells (x against y, the winner against z, an
    /// unordered compare picking the later axis) is halved when its cell is at least twice the minimum (count doubled);
    /// inverse sizes 1.0 / size; the cells rebuilt and the objects placed again.</summary>
    public void RePartition(Vector3 min, Vector3 max, float maxObjectExtent)
    {
        CollectAndUnlinkAll();
        if (!(max.X - min.X >= One)) { max.X += MinCellSize.X; min.X -= MinCellSize.X; }
        if (!(max.Y - min.Y >= One)) { max.Y += MinCellSize.Y; min.Y -= MinCellSize.Y; }
        if (!(max.Z - min.Z >= One)) { max.Z += MinCellSize.Z; min.Z -= MinCellSize.Z; }
        Origin = min;
        MaxObjectExtent = maxObjectExtent;
        CellsX = CellsY = CellsZ = 1;
        CellSize = new Vector3(max.X - min.X, max.Y - min.Y, max.Z - min.Z);
        bool full = false;
        do
        {
            int axis = !(CellSize.X / MinCellSize.X >= CellSize.Y / MinCellSize.Y) ? 1 : 0;
            if (!(Size(axis) / MinSize(axis) >= CellSize.Z / MinCellSize.Z)) axis = 2;
            float twice = MinSize(axis) + MinSize(axis);
            if (!(twice > Size(axis)))
            {
                SetSize(axis, Size(axis) * Half);
                SetCount(axis, Count(axis) << 1);
            }
            if (CellsY * CellsX * CellsZ >= MaxCells) full = true;
        } while ((!(MinCellSize.X + MinCellSize.X > CellSize.X) || !(MinCellSize.Y + MinCellSize.Y > CellSize.Y)
                  || !(MinCellSize.Z + MinCellSize.Z > CellSize.Z)) && !full);
        OneOverCellSize = new Vector3(One / CellSize.X, One / CellSize.Y, One / CellSize.Z);
        RebuildCells();
    }

    private float Size(int axis) => axis switch { 0 => CellSize.X, 1 => CellSize.Y, _ => CellSize.Z };
    private float MinSize(int axis) => axis switch { 0 => MinCellSize.X, 1 => MinCellSize.Y, _ => MinCellSize.Z };
    private int Count(int axis) => axis switch { 0 => CellsX, 1 => CellsY, _ => CellsZ };
    private void SetSize(int axis, float value)
    {
        if (axis == 0) CellSize.X = value; else if (axis == 1) CellSize.Y = value; else CellSize.Z = value;
    }
    private void SetCount(int axis, int value)
    {
        if (axis == 0) CellsX = value; else if (axis == 1) CellsY = value; else CellsZ = value;
    }

    /// <summary>008C8F20 Add_To_Collection: obj +0x24 = the head, the head = obj.</summary>
    private void Collect(EnbCullableClass obj)
    {
        obj.NextCollected = CollectionHead;
        CollectionHead = obj;
    }

    /// <summary>One cell coordinate as 008D76F0 / 008D7420 take it: (value - origin) * inverse in float, floor (00A26D75), __ftol.</summary>
    private static int Coordinate(float value, float origin, float inverse)
        => (int)EnbX87.Ftol(EnbX87.CrtFloor((value - origin) * inverse));

    /// <summary>008D76F0(min, max): the cell range of a box widened by +0x14: per axis ((min - +0x14) - origin) and ((max +
    /// +0x14) - origin) as cell coordinates, each clamped into [0, count - 1], the upper ends then + 1 (exclusive).</summary>
    private (int X0, int Y0, int Z0, int X1, int Y1, int Z1) CellRange(Vector3 min, Vector3 max)
    {
        int x0 = Coordinate(min.X - MaxObjectExtent, Origin.X, OneOverCellSize.X);
        int y0 = Coordinate(min.Y - MaxObjectExtent, Origin.Y, OneOverCellSize.Y);
        int z0 = Coordinate(min.Z - MaxObjectExtent, Origin.Z, OneOverCellSize.Z);
        int x1 = Coordinate(max.X + MaxObjectExtent, Origin.X, OneOverCellSize.X);
        int y1 = Coordinate(max.Y + MaxObjectExtent, Origin.Y, OneOverCellSize.Y);
        int z1 = Coordinate(max.Z + MaxObjectExtent, Origin.Z, OneOverCellSize.Z);
        Clamp(ref x0, ref y0, ref z0);
        Clamp(ref x1, ref y1, ref z1);
        return (x0, y0, z0, x1 + 1, y1 + 1, z1 + 1);
    }

    /// <summary>008D73C0: each coordinate clamped into [0, count - 1].</summary>
    private void Clamp(ref int x, ref int y, ref int z)
    {
        if (x < 0) x = 0;
        if (CellsX <= x) x = CellsX - 1;
        if (y < 0) y = 0;
        if (CellsY <= y) y = CellsY - 1;
        if (z < 0) z = 0;
        if (CellsZ <= z) z = CellsZ - 1;
    }

    /// <summary>The cell walk the collects share: only a range with x1 &gt; x0, y1 &gt; y0 and z1 &gt; z0; z outermost, then y,
    /// then x; each object of each cell offered to the test; then the outside list (008D7CB0 / 008D79F0 / 008D74D0 /
    /// 008D70D0).</summary>
    private void Walk<TTest>((int X0, int Y0, int Z0, int X1, int Y1, int Z1) r, in TTest test) where TTest : struct, ICollectTest
    {
        if (r.X1 - r.X0 > 0 && r.Y1 - r.Y0 > 0 && r.Z1 - r.Z0 > 0)
        {
            for (int z = r.Z0; z < r.Z1; z++)
                for (int y = r.Y0; y < r.Y1; y++)
                    for (int x = r.X0; x < r.X1; x++)
                        for (var o = Cells[(z * CellsY + y) * CellsX + x]; o is not null; o = ((EnbGridLinkClass)o.CullLink!).NextObject)
                            if (test.InCell(o)) Collect(o);
        }
        for (var o = NoGridList; o is not null; o = ((EnbGridLinkClass)o.CullLink!).NextObject)
            if (test.Outside(o)) Collect(o);
    }

    // The tests of the four collects, for the cells and for the outside list; structs, as retail has them written out in its loops.
    private interface ICollectTest
    {
        bool InCell(EnbCullableClass o);
        bool Outside(EnbCullableClass o);
    }

    private readonly struct FrustumTest(EnbFrustumClass frustum) : ICollectTest
    {
        public bool InCell(EnbCullableClass o) => frustum.TestBox(o.CullBox) != 1;
        public bool Outside(EnbCullableClass o) => frustum.TestBox(o.CullBox) != 1;
    }

    private readonly struct OBBoxTest(in EnbOBBoxClass box) : ICollectTest
    {
        private readonly EnbOBBoxClass _box = box;
        public bool InCell(EnbCullableClass o) => EnbOBBoxIntersection.Classify(_box, o.CullBox) != 1;
        public bool Outside(EnbCullableClass o) => EnbOBBoxIntersection.Classify(_box, o.CullBox) != 1;
    }

    private readonly struct AABoxTest(EnbAABoxClass box) : ICollectTest
    {
        public bool InCell(EnbCullableClass o) => EnbAABTreeCullSystem.Classify(box, o.CullBox) != 1;
        public bool Outside(EnbCullableClass o)
        {
            var oc = o.CullBox.Center; var oe = o.CullBox.Extent;
            return MathF.Abs(oc.X - box.Center.X) <= oe.X + box.Extent.X
                && MathF.Abs(oc.Y - box.Center.Y) <= box.Extent.Y + oe.Y
                && MathF.Abs(oc.Z - box.Center.Z) <= box.Extent.Z + oe.Z;
        }
    }

    private readonly struct PointTest(Vector3 point) : ICollectTest
    {
        public bool InCell(EnbCullableClass o)
        {
            var c = o.CullBox.Center; var e = o.CullBox.Extent;
            // Left out only when a distance is above (TEST AH,0x41, JZ): one that is no number is not.
            return !(MathF.Abs(point.X - c.X) > e.X) && !(MathF.Abs(point.Y - c.Y) > e.Y) && !(MathF.Abs(point.Z - c.Z) > e.Z);
        }
        public bool Outside(EnbCullableClass o) => InCell(o);
    }

    /// <summary>vt+0x04 Collect_Objects(frustum) 008D7CB0: the cells under the frustum's corner box (+0xF0 / +0xFC) through
    /// 008D76F0; every object whose cull box 008E2000 does not put outside, in the cells and in the outside list.</summary>
    public void CollectObjects(EnbFrustumClass frustum)
        => Walk(CellRange(frustum.BoundsMin, frustum.BoundsMax), new FrustumTest(frustum));

    /// <summary>vt+0x08 Collect_Objects(OBBox) 008D79F0: e = the box's world extent (008D7BA0); the cells under (c - e)..(e +
    /// c) through 008D76F0, then the outside list (+0x50); each object whose cull box 008E1B00 does not put outside.</summary>
    public void CollectObjects(in EnbOBBoxClass box)
    {
        var e = box.WorldExtent();
        var max = new Vector3(e.X + box.Center.X, e.Y + box.Center.Y, e.Z + box.Center.Z);
        var min = new Vector3(box.Center.X - e.X, box.Center.Y - e.Y, box.Center.Z - e.Z);
        Walk(CellRange(min, max), new OBBoxTest(box));
    }

    /// <summary>vt+0x0C Collect_Objects(AABox) 008D74D0: the cells under (c - e)..(c + e) through 008D76F0; in the cells
    /// each object 008D78C0(box, object box) does not put apart; in the outside list each object with |obj c - c| &lt;= obj
    /// e + e on every axis.</summary>
    public void CollectObjects(EnbAABoxClass box)
    {
        var max = new Vector3(box.Extent.X + box.Center.X, box.Extent.Y + box.Center.Y, box.Extent.Z + box.Center.Z);
        var min = new Vector3(box.Center.X - box.Extent.X, box.Center.Y - box.Extent.Y, box.Center.Z - box.Extent.Z);
        Walk(CellRange(min, max), new AABoxTest(box));
    }

    /// <summary>vt+0x10 Collect_Objects(point) 008D70D0: the cells of (p - +0x14) and (p + +0x14) (008D7420, clamped by
    /// 008D73C0, the upper + 1); in the cells and the outside list each object whose cull box holds the point (|p - c|
    /// &lt;= e on every axis).</summary>
    public void CollectObjects(Vector3 point)
    {
        float m = MaxObjectExtent;
        int x0 = Coordinate(point.X - m, Origin.X, OneOverCellSize.X);
        int y0 = Coordinate(point.Y - m, Origin.Y, OneOverCellSize.Y);
        int z0 = Coordinate(point.Z - m, Origin.Z, OneOverCellSize.Z);
        int x1 = Coordinate(point.X + m, Origin.X, OneOverCellSize.X);
        int y1 = Coordinate(point.Y + m, Origin.Y, OneOverCellSize.Y);
        int z1 = Coordinate(point.Z + m, Origin.Z, OneOverCellSize.Z);
        Clamp(ref x0, ref y0, ref z0);
        Clamp(ref x1, ref y1, ref z1);
        Walk((x0, y0, z0, x1 + 1, y1 + 1, z1 + 1), new PointTest(point));
    }

    /// <summary>vt+0x1C Load 008D84B0(loader): a chunk with the version word (read, not checked), then a chunk with the
    /// 0x34-byte record (minimum cell, origin, cell size, cell counts, +0x14); every object collected (008D8160), the record
    /// applied (the inverse sizes 1.0 / size), the cells rebuilt and the objects placed
    /// again.</summary>
    public void Load(EnbChunkLoadClass loader)
    {
        Span<byte> word = stackalloc byte[4];
        loader.OpenChunk();
        loader.Read(word);
        loader.CloseChunk();
        Span<byte> r = stackalloc byte[0x34];
        loader.OpenChunk();
        loader.Read(r);
        loader.CloseChunk();
        CollectAndUnlinkAll();
        static float F(ReadOnlySpan<byte> r, int i) => BitConverter.ToSingle(r[(i * 4)..]);
        static int I(ReadOnlySpan<byte> r, int i) => BitConverter.ToInt32(r[(i * 4)..]);
        CellsY = I(r, 10);
        CellsX = I(r, 9);
        CellSize = new Vector3(F(r, 6), F(r, 7), F(r, 8));
        CellsZ = I(r, 11);
        MinCellSize = new Vector3(F(r, 0), F(r, 1), F(r, 2));
        MaxObjectExtent = F(r, 12);
        Origin = new Vector3(F(r, 3), F(r, 4), F(r, 5));
        OneOverCellSize = new Vector3(One / CellSize.X, One / CellSize.Y, One / CellSize.Z);
        RebuildCells();
    }
}

/// <summary>The grid link (0x14; vtable 00B0C7D4, reset to 00B0C7D8 by its destructor 008D6F20) at a cullable's +0x08,
/// taken from the pool at DAT_00BF98D8 (free list), 00BF98DC (block chain), 00BF98E0 (free count), 00BF98E4 (total
/// count), 00BF98E8 (spin lock): +0x04 the system, +0x08 the cell (-1 for the outside list), +0x0C the previous object,
/// +0x10 the next object.</summary>
public sealed class EnbGridLinkClass : EnbCullLinkClass
{
    /// <summary>00BF98D8.</summary>
    private static EnbGridLinkClass? _freeHead;
    /// <summary>00BF98E0.</summary>
    public static int FreeCount;
    /// <summary>00BF98E4.</summary>
    public static int TotalCount;
    /// <summary>00BF98E8: the spin lock, as a lock on this object.</summary>
    private static readonly object PoolLock = new();

    /// <summary>+0x00 while free.</summary>
    private EnbGridLinkClass? _nextFree;
    /// <summary>+0x08.</summary>
    public int Cell;
    /// <summary>+0x0C.</summary>
    public EnbCullableClass? PrevObject;
    /// <summary>+0x10.</summary>
    public EnbCullableClass? NextObject;

    /// <summary>008D8EA0: an empty free list gets a block of 0x100 links chained in order (both counts + 0x100); the head is
    /// taken (free count - 1).</summary>
    public static EnbGridLinkClass Allocate()
    {
        lock (PoolLock)
        {
            if (_freeHead is null)
            {
                EnbGridLinkClass? next = null;
                for (int i = 0; i < 0x100; i++) next = new EnbGridLinkClass { _nextFree = next };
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

    /// <summary>008D6F20(1): back at the head of the free list, free count + 1.</summary>
    public static void Free(EnbGridLinkClass link)
    {
        lock (PoolLock)
        {
            // Not retail's, whose free list keeps no memory alive: here the link would.
            link.System = null;
            link.PrevObject = null;
            link.NextObject = null;
            link._nextFree = _freeHead;
            FreeCount++;
            _freeHead = link;
        }
    }
}
