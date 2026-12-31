namespace EnbNext.RetailRender;

/// <summary>DecalMeshClass, the decal manager a mesh holds at +0x90 (Create_Decal 0093F020 makes it: 009B6A70 rigid,
/// vtable 00B14358, 0x94 bytes; 009B8180 skin, vtable 00B143EC, 0x84 bytes). Both constructors start the same way:
/// +0x04 the reference count 1, +0x08 the parent mesh, +0x0C the decal system (the generator's +0xCC), and +0x10 the next
/// decal mesh on the mesh renderer's visible-decal list (00C07630 +0x1C, pushed by 0097B0E0, walked by Flush 0097AF40).
/// vt+0x08 renders it (rigid 009B6DB0, skin 009B8470); vt+0x14 / vt+0x18 the decal count and the decal id at an index
/// (rigid 009B6B30 / 009B6B40, skin 009B8230 / 009B8240).</summary>
public abstract class EnbDecalMeshClass : EnbRefCountClass
{
    /// <summary>+0x08.</summary>
    public EnbMeshClass? Parent;
    /// <summary>+0x0C.</summary>
    public IEnbDecalSystem? DecalSystem;
    /// <summary>+0x10.</summary>
    public EnbDecalMeshClass? NextVisible;

    /// <summary>The shared head of 009B6A70 / 009B8180: +0x08 = parent, +0x04 = 1, +0x0C = system.</summary>
    protected EnbDecalMeshClass(EnbMeshClass? parent, IEnbDecalSystem? decalSystem)
    {
        Parent = parent;
        DecalSystem = decalSystem;
    }

    /// <summary>vt+0x08: the decal mesh's render (rigid 009B6DB0, skin 009B8470), called by Flush 0097AF40 on the mesh
    /// renderer 00C07630 (its DX8 wrapper and the decal switch 00BB9645).</summary>
    public abstract void Render(EnbMeshRenderer renderer);

    /// <summary>vt+0x0C(generator, box, faces, skin positions): Add_Decal (rigid 009B7250, which 0093F020 passes 0; skin
    /// 009B8A10, passed the deformed positions vector 00C011C0); the two vtables are the only DecalMeshClass ones.</summary>
    public abstract bool AddDecal(EnbDecalGeneratorClass generator, in EnbOBBoxClass box, EnbProjectedFaceList faces, EnbDX8Wrapper dx8,
        ReadOnlySpan<System.Numerics.Vector3> skinPositions = default);

    /// <summary>vt+0x10(id): Delete_Decal (rigid 009B7BF0, skin 009B8D90); false when the id is not held.</summary>
    public abstract bool DeleteDecal(uint decalId);

    /// <summary>vt+0x14: the number of decals.</summary>
    public abstract int DecalCount();

    /// <summary>vt+0x18(i): the id of decal i.</summary>
    public abstract uint GetDecalId(int index);
}

/// <summary>The decal system a decal mesh keeps at +0x0C (the generator's +0xCC). Only the slot the decal meshes call is
/// here; the system itself is game-side.</summary>
public interface IEnbDecalSystem
{
    /// <summary>vt+0x0C(decal id, decal mesh): called by the decal mesh's destructor (rigid 009B6B80) for each decal it
    /// still holds.</summary>
    void DecalRemoved(uint decalId, EnbDecalMeshClass mesh);
}
