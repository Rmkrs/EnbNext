using System.Numerics;
using EnbNext.RetailMath;

namespace EnbNext.RetailRender;

/// <summary>The mesh geometry base 0092A0A0 as the managed classes on it have it, MeshModelClass (0xA4) and the shader sub-mesh
/// (0xA8): the shared fields and functions are those of <see cref="EnbMeshGeometry"/>, which the 2D core on the retail heap
/// (<see cref="EnbRender2DClass"/>) uses too; here are only the name and the user text. Their arrays are on the retail heap, so a
/// model that nobody releases keeps them, as in retail.</summary>
public abstract unsafe class EnbMeshGeometryClass : EnbRefCountClass
{
    /// <summary>+0x18..+0x70, which holds no managed reference: one block of the retail heap from the constructor to the end of the destructor.</summary>
    private EnbMeshGeometry* _geometry = EnbRetailHeap.AllocateMemory<EnbMeshGeometry>();

    /// <summary>0092A0A0: reference count 1, no name and no user text (+0x10, +0x14), then the fields of the struct.</summary>
    protected EnbMeshGeometryClass() => _geometry->Construct();

    /// <summary>Geometry +0x10: the text of the reference-counted name buffer (at its +8); null when there is no buffer.
    /// Written by the model's Load_W3D.</summary>
    public string? Name;

    /// <summary>+0x14: the user text (refcounted char array, vt 00B10D28; chunk 0x0C).</summary>
    public byte[]? UserText;

    /// <summary>+0x18.</summary>
    public ref EnbMeshModelBits Bits => ref _geometry->Bits;
    /// <summary>+0x1C.</summary>
    public ref byte SortLevel => ref _geometry->SortLevel;
    /// <summary>+0x20.</summary>
    public ref uint Attributes => ref _geometry->Attributes;
    /// <summary>+0x24.</summary>
    public ref int PolygonCount => ref _geometry->PolygonCount;
    /// <summary>+0x28.</summary>
    public ref int VertexCount => ref _geometry->VertexCount;
    /// <summary>+0x2C: three indices a triangle. A write is a plain store: the buffer's own count goes with it.</summary>
    public ref EnbShareBuffer<ushort> PolygonIndices => ref _geometry->PolygonIndices;
    /// <summary>+0x30.</summary>
    public ref EnbShareBuffer<Vector3> Positions => ref _geometry->Positions;
    /// <summary>+0x34.</summary>
    public ref EnbShareBuffer<Vector3> Normals => ref _geometry->Normals;
    /// <summary>+0x44: one surface type byte a triangle.</summary>
    public ref EnbShareBuffer<byte> PolygonSurfaceTypes => ref _geometry->PolygonSurfaceTypes;
    /// <summary>+0x3C: the shade indices.</summary>
    public ref EnbShareBuffer<uint> ShadeIndices => ref _geometry->ShadeIndices;
    /// <summary>+0x40: the vertex influences.</summary>
    public ref EnbShareBuffer<ushort> VertexInfluences => ref _geometry->VertexInfluences;
    /// <summary>+0x48.</summary>
    public ref Vector3 BoxMin => ref _geometry->BoxMin;
    /// <summary>+0x54.</summary>
    public ref Vector3 BoxMax => ref _geometry->BoxMax;
    /// <summary>+0x60.</summary>
    public ref Vector3 SphereCenter => ref _geometry->SphereCenter;
    /// <summary>+0x6C.</summary>
    public ref float SphereRadius => ref _geometry->SphereRadius;

    /// <summary>+0x70 (<see cref="EnbMeshGeometry.AABTree"/>).</summary>
    public EnbAABTreeClass? AABTree
    {
        get => _geometry->AABTree;
        set => _geometry->AABTree = value;
    }

    /// <summary>The last step of a destructor, behind GeometryReset(0, 0).</summary>
    protected void FreeGeometry()
    {
        EnbRetailHeap.FreeMemory(_geometry);
        _geometry = null;
    }

    /// <summary>+0x70 released when set, and 0.</summary>
    public void ReleaseTree() => _geometry->ReleaseTree();

    /// <summary>0092A450: the name and the user text released with the rest.</summary>
    public void GeometryReset(int polygonCount, int vertexCount)
    {
        Name = null;
        UserText = null;
        _geometry->GeometryReset(polygonCount, vertexCount);
    }

    /// <summary>0092A200: the name and the user text shared with the rest; a copied tree points at <paramref name="model"/>.</summary>
    protected void CopyBaseState(EnbMeshGeometryClass source, EnbMeshModelClass? model)
    {
        if (ReferenceEquals(this, source)) return;
        Name = source.Name;
        UserText = source.UserText;
        _geometry->CopyFrom(ref *source._geometry, model);
    }

    /// <summary>0092C680.</summary>
    public EnbShareBuffer<Vector3> GetNormals() => _geometry->GetNormals();

    /// <summary>vt+0x10 = 0092C220.</summary>
    public void RecomputeNormals(Span<Vector3> normals) => _geometry->RecomputeNormals(normals);

    /// <summary>vt+0xC = 0092C090.</summary>
    public void ComputePlaneEquations(Span<Vector4> planes) => _geometry->ComputePlaneEquations(planes);

    /// <summary>0092C6B0.</summary>
    public Span<Vector4> GrowPlaneScratch() => _geometry->GrowPlaneScratch();

    /// <summary>0092AE10.</summary>
    public bool CastRay(in EnbLineSegClass ray, ref EnbCastResultStruct result) => _geometry->CastRay(ray, ref result);

    /// <summary>0092AE70.</summary>
    public bool CastOBBox(in EnbOBBoxClass box, Vector3 move, Vector3 sweepMin, Vector3 sweepMax, ref EnbCastResultStruct result)
        => _geometry->CastOBBox(box, move, sweepMin, sweepMax, ref result);

    /// <summary>0092AED0.</summary>
    public bool CastAABoxInSpace(ref EnbAABoxCollisionTest test, in EnbMatrix3D m) => _geometry->CastAABoxInSpace(ref test, m);

    /// <summary>0092AEA0.</summary>
    public bool IntersectOBBox(in EnbOBBoxClass box, in EnbAABoxClass bounds) => _geometry->IntersectOBBox(box, bounds);

    /// <summary>0092A8E0.</summary>
    public EnbSphereClass GetSphere() => _geometry->GetSphere();

    protected static bool ZeroOrUnordered(float v) => v == 0f || float.IsNaN(v);
}
