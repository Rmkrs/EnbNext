using System.Numerics;

namespace EnbNext.RetailRender;

/// <summary>DecalGeneratorClass (0xF8, vtable 00B12F08; constructor 009812D0(id, system), the system's maker 009811E0
/// allocates it and takes the id from the system's vt+0x10) over ProjectorClass (00964E20, the same projector part
/// <see cref="EnbTexProjectClass"/> carries: +0x04..+0x30 the transform, +0x34..+0x70 the projection, +0x74 the local
/// box, +0x8C the world box, +0xC8 the matrix mapper). Its own fields: +0xCC the decal system, +0xD0 the decal id, +0xD4
/// the backface threshold (0), +0xD8 a byte (0; apply to translucent meshes), +0xDC the material pass (a new one,
/// 0092E620), +0xE0 the mesh list (list vtable 00B12F20, sentinel +0xE4). vt+8 is ProjectorClass Get_Transform
/// 00965010 (slot shared with 00B1207C).</summary>
public sealed class EnbDecalGeneratorClass
{
    /// <summary>+0x04..+0x30 (00964E20: identity).</summary>
    public EnbMatrix3D Transform = EnbMatrix3D.Identity;
    /// <summary>+0x34..+0x70 (00964E20: identity).</summary>
    public Matrix4x4 Projection = Matrix4x4.Identity;
    /// <summary>+0x74..+0x88 (00964E20: centre 0, extent 1).</summary>
    public EnbAABoxClass LocalBox = new() { Center = Vector3.Zero, Extent = Vector3.One };
    /// <summary>+0x8C..+0xC4: basis identity, centre 0, extent 1.</summary>
    public EnbOBBoxClass WorldBox = new() { M11 = 1f, M22 = 1f, M33 = 1f, Center = Vector3.Zero, Extent = Vector3.One };
    /// <summary>+0xC8: the matrix mapper 00964E20 makes (stage 0).</summary>
    public EnbMatrixMapperClass? Mapper = new(0);
    /// <summary>+0xCC.</summary>
    public IEnbDecalSystem? DecalSystem;
    /// <summary>+0xD0.</summary>
    public uint DecalId;
    /// <summary>+0xD4: Add_Decal keeps a face whose plane normal dotted with the box's third axis is above it.</summary>
    public float BackfaceThreshold;
    /// <summary>+0xD8.</summary>
    public bool ApplyToTranslucentMeshes;
    /// <summary>+0xDC.</summary>
    public EnbMaterialPassClass? MaterialPass;
    /// <summary>+0xE0: the meshes a decal went onto (009D1040 at the head, once).</summary>
    public readonly EnbMultiListClass<EnbMeshClass> MeshList = new();

    /// <summary>009812D0(id, system), in its order: 00964E20; +0xCC = system, +0xD0 = id, +0xD4 = 0, +0xD8 = 0, +0xDC = 0;
    /// the mesh list empty; +0xDC = a new material pass (0092E620).</summary>
    public EnbDecalGeneratorClass(uint decalId, IEnbDecalSystem? decalSystem)
    {
        DecalSystem = decalSystem;
        DecalId = decalId;
        BackfaceThreshold = 0f;
        ApplyToTranslucentMeshes = false;
        MaterialPass = null;
        MaterialPass = new EnbMaterialPassClass();
    }

    /// <summary>vt+8 = ProjectorClass Get_Transform 00965010: the address of +0x04.</summary>
    public ref EnbMatrix3D GetTransform() => ref Transform;

    /// <summary>vt+4 = ProjectorClass Set_Transform 00964FB0(m), then vt+0x14, the world box 00965270.</summary>
    public void SetTransform(in EnbMatrix3D m)
    {
        Transform = m;
        EnbTexProjectClass.ProjectorUpdateWorldBox(Transform, LocalBox, ref WorldBox);
    }

    /// <summary>vt+0x10 = ProjectorClass 00965130, then vt+0x14, the world box 00965270.</summary>
    public void SetOrthoProjection(float xmin, float xmax, float ymin, float ymax, float znear, float zfar)
    {
        EnbTexProjectClass.ProjectorSetOrtho(xmin, xmax, ymin, ymax, znear, zfar, Mapper!, ref Projection, ref LocalBox);
        EnbTexProjectClass.ProjectorUpdateWorldBox(Transform, LocalBox, ref WorldBox);
    }

    /// <summary>The destructor 00981370, in its order: the material pass released, the mesh list emptied, the mapper of the projector released (00964F80).</summary>
    public void Destroy()
    {
        MaterialPass?.ReleaseRef();
        MaterialPass = null;
        while (!MeshList.IsEmpty) MeshList.PopFirst();
        Mapper?.ReleaseRef();
        Mapper = null;
    }

    /// <summary>00981490(mesh transform), in its order: the transform's orthonormal inverse (008C2BD0), times the mesh
    /// transform (008C2CD0), the projection +0x34 times that (008DECC0). With textures on (DAT_00BB9660) the size is
    /// 64.0f, or the material pass's stage-0 texture's +0x2C (the width, FILD) when it has one, and the mapper +0xC8 gets
    /// 0097F7A0(the 4x4, size).</summary>
    public void SetMeshTransform(in EnbMatrix3D meshTransform, EnbDX8Wrapper dx8)
    {
        var inverse = Transform.OrthonormalInverse();
        var meshToProjector = EnbMatrix3D.MultiplyTransform(inverse, meshTransform);
        var projection = EnbTexProjectClass.MultiplyProjection(Projection, meshToProjector);
        if (dx8.TexturesEnabled)
        {
            float size = 64.0f;
            var texture = MaterialPass!.Textures[0];
            if (texture is not null) size = (float)texture.Width;
            Mapper!.SetProjection(projection, size);
        }
    }

    /// <summary>ProjectorClass 00965250(point, out): the mapper's (+0xC8) 0097F9E0.</summary>
    public Vector3 ComputeTextureCoordinate(Vector3 point) => Mapper!.ComputeTextureCoordinate(point);

    /// <summary>00981450(mesh): 009D1040 on the mesh list (+0xE0) with the mesh's +0x10 node, once; a null mesh links a
    /// null node in retail (Add_Decal never passes one).</summary>
    public void AddMesh(EnbMeshClass mesh) => MeshList.AddHead(mesh);
}
