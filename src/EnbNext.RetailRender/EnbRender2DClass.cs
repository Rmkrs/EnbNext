using System.Buffers.Binary;
using System.Numerics;
using EnbNext.RetailMath;

namespace EnbNext.RetailRender;

/// <summary>The 2D core of a UI element or a text, retail's dynamic mesh model 009750B0 (0x84 bytes on the retail heap; vtables
/// 00B12A0C / 00B12A08) on the mesh geometry base 0092A0A0 (<see cref="EnbMeshGeometry"/>): the UI element render object 00976320
/// has one at its +0x8C, and a text that changes makes it anew (00976760). The geometry's counts (+0x24 / +0x28) are the
/// capacities; +0x74 / +0x78 the polygons and vertices in use; +0x7C its material description, +0x80 its material info. Slots:
/// vt+4 00975140, vt+8 0092C980 and vt+0xC / vt+0x10 0092C090 / 0092C220 (the base's), vt+0x14 009753D0, vt+0x18 00975350, vt+0x1C
/// 00975390; nothing else overrides them, so all but the destructor are called directly. This is the pointer to one: an assignment
/// copies the pointer and counts nothing, <c>default</c> is null. Its multi-list part +0x08 is left out: a core is never in a
/// list. Not ported: 009751B0, the core over a given material info; its one caller, the element constructor 009764A0, has no
/// reference in the file.</summary>
public readonly unsafe struct EnbRender2DClass : IEquatable<EnbRender2DClass>
{
    /// <summary>The 0x252 vertex (position, normal, diffuse, two UV sets): 0x2C bytes.</summary>
    public const int Stride = 0x2C;

    private struct Block
    {
        public EnbHeapRefCountClass Counted;       // +0x00, +0x04
        public EnbMeshGeometry Geometry;           // +0x18..+0x70
        public int DynamicPolygonCount;            // +0x74
        public int DynamicVertexCount;             // +0x78
        public EnbMaterialDescription Material;    // +0x7C
        public EnbMaterialInfoClass MaterialInfo;  // +0x80
    }

    private readonly Block* _block;

    private static readonly EnbHeapRefCountClassVt* s_table = MakeTable();

    private static EnbHeapRefCountClassVt* MakeTable()
    {
        var table = EnbRetailHeap.StaticTable<EnbHeapRefCountClassVt>(typeof(EnbRender2DClass));
        table->DeleteThis = &EnbHeapRefCountClass.DeleteThis;
        table->ScalarDeletingDestructor = &Delete;
        return table;
    }

    /// <summary>Whether the pointer is null.</summary>
    public bool IsNull => _block == null;
    /// <summary>+0x04.</summary>
    public int RefCount => _block->Counted.RefCount;
    /// <summary>+4 + 1.</summary>
    public void AddRef() => _block->Counted.RefCount++;
    /// <summary>+4 - 1, and at 0 vt+0.</summary>
    public void ReleaseRef() => EnbHeapRefCountClass.ReleaseRef(&_block->Counted);

    /// <summary>The geometry base's fields.</summary>
    public ref EnbMeshGeometry Geometry => ref _block->Geometry;
    /// <summary>+0x18.</summary>
    public ref EnbMeshModelBits Bits => ref _block->Geometry.Bits;
    /// <summary>+0x24: the polygons there is room for.</summary>
    public ref int PolygonCount => ref _block->Geometry.PolygonCount;
    /// <summary>+0x28: the vertices there is room for.</summary>
    public ref int VertexCount => ref _block->Geometry.VertexCount;
    /// <summary>+0x2C.</summary>
    public ref EnbShareBuffer<ushort> PolygonIndices => ref _block->Geometry.PolygonIndices;
    /// <summary>+0x30.</summary>
    public ref EnbShareBuffer<Vector3> Positions => ref _block->Geometry.Positions;
    /// <summary>+0x34.</summary>
    public ref EnbShareBuffer<Vector3> Normals => ref _block->Geometry.Normals;
    /// <summary>+0x48.</summary>
    public ref Vector3 BoxMin => ref _block->Geometry.BoxMin;
    /// <summary>+0x54.</summary>
    public ref Vector3 BoxMax => ref _block->Geometry.BoxMax;
    /// <summary>+0x60.</summary>
    public ref Vector3 SphereCenter => ref _block->Geometry.SphereCenter;
    /// <summary>+0x6C.</summary>
    public ref float SphereRadius => ref _block->Geometry.SphereRadius;
    /// <summary>+0x74: the polygons in use.</summary>
    public ref int DynamicPolygonCount => ref _block->DynamicPolygonCount;
    /// <summary>+0x78: the vertices in use.</summary>
    public ref int DynamicVertexCount => ref _block->DynamicVertexCount;
    /// <summary>+0x7C: the 0xF4-byte material description (009461A0).</summary>
    public ref EnbMaterialDescription Material => ref _block->Material;
    /// <summary>+0x80: the 0x38-byte material info (00951A90), reference counted.</summary>
    public ref EnbMaterialInfoClass MaterialInfo => ref _block->MaterialInfo;
    /// <summary>0092C680.</summary>
    public EnbShareBuffer<Vector3> GetNormals() => _block->Geometry.GetNormals();
    /// <summary>0092A8E0.</summary>
    public EnbSphereClass GetSphere() => _block->Geometry.GetSphere();
    /// <summary>0092A840.</summary>
    public EnbAABoxClass GetBox() => _block->Geometry.GetBox();

    // AllocateMemory(0x84), the geometry base (0092A0A0; 0092A170 writes the same before it copies) and the core's own table.
    private static Block* MakeBlock()
    {
        var block = EnbRetailHeap.AllocateMemory<Block>();
        block->Counted.RefCount = 1;
        block->Geometry.Construct();
        block->DynamicPolygonCount = 0;
        block->DynamicVertexCount = 0;
        block->Material = default;
        block->MaterialInfo = default;
        block->Counted.Vt = s_table;
        EnbMaterialBlocks.Made();
        return block;
    }

    /// <summary>009750B0(maxPolygons, maxVertices): the geometry base (0092A0A0); +0x74..+0x80 0; +0x80 a new material
    /// info (00951A90); +0x7C a new description (009461A0) given +8 = maxPolygons and +4 = maxVertices; then
    /// EnbMeshGeometryReset 0092A450(maxPolygons, maxVertices).</summary>
    public EnbRender2DClass(int maxPolygons, int maxVertices)
    {
        _block = MakeBlock();
        _block->MaterialInfo = new EnbMaterialInfoClass();
        _block->Material = new EnbMaterialDescription();
        _block->Material.PolygonCount = maxPolygons;
        _block->Material.VertexCount = maxVertices;
        _block->Geometry.GeometryReset(maxPolygons, maxVertices);
    }

    /// <summary>00975230(source): the geometry base from the source (ConstructRenderModelBaseFromCopy: 0092A170 over
    /// 0092A200); +0x74 / +0x78 copied; +0x7C / +0x80 0; +0x80 a copy (00951B60) of the source's info; +0x7C a new
    /// description (009461A0); then 00951EC0 / 00952080 / 00951F90 over the source's description, as the mesh model's
    /// copy (the new info's vertex materials and textures in place of the source info's). Nothing sizes the new
    /// description first, so its +4 / +8 stay 0 and the remap's per-vertex / per-polygon arrays are AllocateMemory(0)
    /// blocks of 3 entries (<see cref="EnbRefPointerArray{T}.StoreInBlock"/>).</summary>
    public EnbRender2DClass(EnbRender2DClass source)
    {
        _block = MakeBlock();
        _block->Geometry.CopyFrom(ref source._block->Geometry, null);
        _block->DynamicPolygonCount = source._block->DynamicPolygonCount;
        _block->DynamicVertexCount = source._block->DynamicVertexCount;
        _block->MaterialInfo = EnbMaterialInfoClass.CopyFrom(source._block->MaterialInfo);
        _block->Material = new EnbMaterialDescription();
        EnbMeshModelClass.RemapMaterials(source._block->MaterialInfo, _block->MaterialInfo, source._block->Material, _block->Material);
    }

    /// <summary>vt+4 = 00975140: the description (+0x7C) emptied (00946690) and freed, +0x7C 0; the material info (+0x80)
    /// released, +0x80 0; then the geometry destructor 0092A410 (0092A450 with 0, 0); the object freed.</summary>
    private static void* Delete(EnbHeapRefCountClass* counted, byte flags)
    {
        var self = (Block*)counted;
        if (!self->Material.IsNull)
        {
            self->Material.Destroy();
            self->Material = default;
        }
        if (!self->MaterialInfo.IsNull) self->MaterialInfo.ReleaseRef();
        self->MaterialInfo = default;
        self->Geometry.GeometryReset(0, 0);
        if ((flags & 1) != 0)
        {
            EnbRetailHeap.FreeMemory(self);
            EnbMaterialBlocks.Freed();
        }
        return self;
    }

    /// <summary>vt+0x14 = 009753D0(positions): 0092C590 over the counts in use (+0x24 / +0x28 swapped for +0x74 / +0x78
    /// around the call, then restored).</summary>
    public void ComputeDynamicBounds(ReadOnlySpan<Vector3> positions)
    {
        int vertices = VertexCount, polygons = PolygonCount;
        VertexCount = DynamicVertexCount;
        PolygonCount = DynamicPolygonCount;
        _block->Geometry.ComputeBounds(positions);
        PolygonCount = polygons;
        VertexCount = vertices;
    }

    /// <summary>vt+0x1C = 00975390: the plane scratch grown to the capacity (0092C6B0), then the normals 0092C220 over
    /// the counts in use (swapped as vt+0x14).</summary>
    public void UpdateNormals()
    {
        _block->Geometry.GrowPlaneScratch();
        int vertices = VertexCount, polygons = PolygonCount;
        VertexCount = DynamicVertexCount;
        PolygonCount = DynamicPolygonCount;
        _block->Geometry.RecomputeNormals(Normals);
        VertexCount = vertices;
        PolygonCount = polygons;
    }

    /// <summary>00975400 (the reset the element's 0067E9B0 tail calls): +0x74 / +0x78 0; the geometry reset (0092A450)
    /// with the capacities; the description reset (009466C0) to them with one pass; the material info released and a new
    /// one made (00951A90).</summary>
    public void Reset()
    {
        int vertices = VertexCount, polygons = PolygonCount;
        DynamicPolygonCount = 0;
        DynamicVertexCount = 0;
        _block->Geometry.GeometryReset(polygons, vertices);
        Material.Reset(polygons, vertices, 1);
        if (!MaterialInfo.IsNull) MaterialInfo.ReleaseRef();
        MaterialInfo = default;
        MaterialInfo = new EnbMaterialInfoClass();
    }

    /// <summary>Render 00975480, in its order. Type 3 (sorting) when Bits hold 0x10 and triangle sorting is on, else 2. A
    /// dynamic VB (type, 0x252, +0x78 vertices): per vertex the position (+0x30, read without a test), the normal (0092C680),
    /// UV set 0 (description +0xC) and 1 (+0x10), each (0, 0) (DAT_00C07578) without its array, the diffuse (+0x4C) or
    /// 0xFFFFFFFF; unlocked. A dynamic IB (type, (short)+0x74 * 3) of the polygon indices; unlocked; 00924F60(VB),
    /// 00924FF0(IB, 0). Per pass below the description's count (+0): the per-polygon textures of stages 0 / 1 (009470C0), the
    /// per-vertex vertex materials (00947190) and the per-polygon shaders (00947250); the first polygon's (or the whole-pass)
    /// texture 0 (+0x74), texture 1 (+0x78), vertex material (of the first polygon's first vertex, or +0xA4) and shader (or
    /// +0x94) set; the sphere (0092A8E0). Without any per-polygon array one draw (0, +0x74 polygons, 0, +0x78 vertices); else
    /// runs: each polygon widens the run's lowest / highest vertex (from +0x78 - 1 / 0); a run ends at the last polygon or
    /// when the next polygon's texture 0, vertex material or shader differs (a stage 1 texture change alone does not end it:
    /// 00975480 leaves it out of the test); the run is drawn (start index, polygons, lowest, highest - lowest + 1) and the
    /// next polygon's changed states set (stage 1 too). A draw is EnbSortingInsertTriangles 00982C50 with the sphere at type
    /// 3, else EnbDX8DrawTriangleList. Both accesses retired.</summary>
    public void Render(EnbDX8Wrapper dx8)
    {
        int type = (Bits & (EnbMeshModelBits)0x10) != 0 && (EnbWW3D.MeshRenderer?.TriangleSorting ?? false) ? 3 : 2;
        int vertexCount = DynamicVertexCount;
        var vb = new EnbDynamicVBAccess(dx8, type, 0x252, unchecked((ushort)vertexCount));
        var bytes = vb.Lock();
        // +0x30 and 0092C680's +0x34 are read through without a test: a missing array faults, as in retail.
        var positions = Positions.Span;
        var normals = GetNormals().Span;
        var material = Material;
        var uv0 = material.UVArrays[0];
        var uv1 = material.UVArrays[1];
        var diffuse = material.DiffuseColors;
        for (int i = 0, at = 0; i < vertexCount; i++, at += Stride)
        {
            var v = bytes.Slice(at, Stride);
            WriteVector3(v, positions[i]);
            WriteVector3(v[0xC..], normals[i]);
            WriteVector2(v[0x1C..], uv0.IsNull ? Vector2.Zero : uv0[i]);
            WriteVector2(v[0x24..], uv1.IsNull ? Vector2.Zero : uv1[i]);
            BinaryPrimitives.WriteUInt32LittleEndian(v[0x18..], diffuse.IsNull ? 0xFFFFFFFFu : diffuse[i]);
        }
        vb.Unlock();
        int polygonCount = DynamicPolygonCount;
        var ib = new EnbDynamicIBAccess(dx8, type, unchecked((ushort)((short)polygonCount * 3)));
        var indices = PolygonIndices!;
        var ibSpan = ib.Lock();
        for (int i = 0; i < polygonCount * 3; i++) ibSpan[i] = indices[i];
        ib.Unlock();
        dx8.SetDynamicVertexBuffer(vb);
        dx8.SetDynamicIndexBuffer(ib, 0);
        uint passes = (uint)material.PassCount;
        for (uint pass = 0; pass < passes; pass++)
        {
            int p = (int)pass;
            ushort lowest = unchecked((ushort)(vertexCount - 1)), highest = 0;
            var textures0 = material.PolygonTextures[p * 2];
            var textures1 = material.PolygonTextures[p * 2 + 1];
            var vertexMaterials = material.PolygonVertexMaterials[p];
            var shaders = material.PolygonShaders[p];
            dx8.SetTexture(0, textures0.IsNull ? material.Textures[p * 2] : textures0[0]);
            dx8.SetTexture(1, textures1.IsNull ? material.Textures[p * 2 + 1] : textures1[0]);
            dx8.SetMaterial(vertexMaterials.IsNull ? material.VertexMaterials[p] : vertexMaterials[indices[0]]);
            dx8.SetShader(shaders.IsNull ? material.Shaders[p] : shaders[0]);
            var sphere = GetSphere();
            if (textures0.IsNull && textures1.IsNull && vertexMaterials.IsNull && shaders.IsNull)
            {
                Draw(dx8, type, sphere, 0, unchecked((ushort)polygonCount), 0, unchecked((ushort)vertexCount));
                continue;
            }
            int startIndex = 0, indexCount = 0, runStart = 0, polygon = 0;
            bool last;
            do
            {
                int at = (polygon & 0xFFFF) * 3;
                ushort a = indices[at], b = indices[at + 1], c = indices[at + 2];
                ushort low = Math.Min(Math.Min(a, b), c), high = Math.Max(Math.Max(a, b), c);
                if (low <= lowest) lowest = low;
                if (highest <= high) highest = high;
                indexCount += 3;
                int next = polygon + 1;
                int n = next & 0xFFFF, cur = polygon & 0xFFFF;
                last = DynamicPolygonCount <= n;
                bool texture0 = false, texture1 = false, vertexMaterial = false, shader = false;
                if (!last)
                {
                    texture0 = !textures0.IsNull && !ReferenceEquals(textures0[cur], textures0[n]);
                    texture1 = !textures1.IsNull && !ReferenceEquals(textures1[cur], textures1[n]);
                    vertexMaterial = !vertexMaterials.IsNull && !ReferenceEquals(vertexMaterials[indices[at]], vertexMaterials[indices[n * 3]]);
                    shader = !shaders.IsNull && shaders[cur] != shaders[n];
                }
                if (last || texture0 || vertexMaterial || shader)
                {
                    Draw(dx8, type, sphere, startIndex, (polygon - runStart) + 1, lowest, (highest - lowest) + 1);
                    lowest = unchecked((ushort)(vertexCount - 1));
                    highest = 0;
                    if (texture0) dx8.SetTexture(0, textures0![n]);
                    if (texture1) dx8.SetTexture(1, textures1![n]);
                    if (vertexMaterial) dx8.SetMaterial(vertexMaterials![indices[n * 3]]);
                    runStart = next;
                    startIndex = indexCount;
                    if (shader) dx8.SetShader(shaders![n]);
                }
                polygon = next;
            } while (!last);
        }
        ib.Retire();
        vb.Retire();
    }

    private static void Draw(EnbDX8Wrapper dx8, int type, in EnbSphereClass sphere, int startIndex, int polygons, int lowest, int vertices)
    {
        if (type == 3) EnbWW3D.SortingRenderer!.InsertTriangles(dx8, true, sphere, startIndex, polygons, unchecked((ushort)lowest), vertices);
        else dx8.DrawTriangleList(startIndex, polygons, lowest, vertices);
    }

    private static void WriteVector3(Span<byte> at, Vector3 v)
    {
        BinaryPrimitives.WriteSingleLittleEndian(at, v.X);
        BinaryPrimitives.WriteSingleLittleEndian(at[4..], v.Y);
        BinaryPrimitives.WriteSingleLittleEndian(at[8..], v.Z);
    }

    private static void WriteVector2(Span<byte> at, Vector2 v)
    {
        BinaryPrimitives.WriteSingleLittleEndian(at, v.X);
        BinaryPrimitives.WriteSingleLittleEndian(at[4..], v.Y);
    }

    /// <summary>The same object (the pointers).</summary>
    public bool Equals(EnbRender2DClass other) => _block == other._block;
    public override bool Equals(object? obj) => obj is EnbRender2DClass other && Equals(other);
    public override int GetHashCode() => ((nint)_block).GetHashCode();
    public static bool operator ==(EnbRender2DClass a, EnbRender2DClass b) => a.Equals(b);
    public static bool operator !=(EnbRender2DClass a, EnbRender2DClass b) => !a.Equals(b);
}
