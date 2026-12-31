namespace EnbNext.RetailRender;

/// <summary>The mesh prototype (12 bytes {vtable 00B11154, +0x04 chain, +0x08 render object}) made by 0093E690 for a mesh and by 00A08B70
/// (0093E5D0) for a ShdMeshClass. Its destructor
/// 0093E5F0 releases the mesh.</summary>
public sealed class EnbMeshPrototype : EnbPrototypeClass
{
    /// <summary>Step 3 of 0093E690: no chain, the loaded mesh.</summary>
    public EnbMeshPrototype(EnbRenderObjClass mesh) => Mesh = mesh;

    /// <summary>+0x08.</summary>
    public EnbRenderObjClass Mesh { get; }

    /// <summary>vt+0x04 = 0093E660: the mesh's name (its vt+0x10).</summary>
    public override string? GetName() => Mesh.GetName();
    /// <summary>vt+0x08 = 0093E670: the mesh's Class_ID (its vt+0x0C).</summary>
    public override int GetClassId() => Mesh.GetClassId();
    /// <summary>vt+0x0C = 0093E680 EnbMeshPrototypeCreate: the mesh's clone (its vt+0x08).</summary>
    public override EnbRenderObjClass Create() => Mesh.Clone();

    /// <summary>The destructor 0093E5F0: the mesh (+0x08) released.</summary>
    public override void Destroy() => Mesh.ReleaseRef();
}
