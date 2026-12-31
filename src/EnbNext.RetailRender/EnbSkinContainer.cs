using System.Buffers.Binary;
using System.Numerics;

namespace EnbNext.RetailRender;

/// <summary>The skin container (0xF0, vtable 00B12C94: vt+0 00979750, vt+4 Render 009797A0, vt+8 Add_Model 00979BC0, vt+0x10
/// fit check 00979AC0) over the FVF container 00977CF0 with FVF 0x112. It keeps no vertex buffer: each frame its visible
/// meshes are deformed and written into a dynamic 0x252 buffer. +0xE8 the visible vertex total, +0xEC the first visible
/// mesh (linked through mesh +0x9C).</summary>
public sealed class EnbSkinContainer : EnbFVFContainer
{
    /// <summary>+0xE8: the vertices of the meshes on the visible list.</summary>
    public int VertexTotal;
    /// <summary>+0xEC: the first visible mesh (no reference held).</summary>
    public EnbMeshClass? VisibleHead;

    /// <summary>DAT_00C07600 (+4 data, +8 capacity): the deformed positions, grown by 0047E770 and never shrunk.</summary>
    public static EnbHeapSimpleVec<Vector3> PositionScratch;
    /// <summary>DAT_00C075E8 (+4 data, +8 capacity): the deformed normals, grown by 0047E770 and never shrunk.</summary>
    public static EnbHeapSimpleVec<Vector3> NormalScratch;

    /// <summary>The construction in 0097AC10: 00977CF0(0x112, sorting), +0xE8 = 0, +0xEC = null, vtable 00B12C94.</summary>
    public EnbSkinContainer(bool sorting) : base(0x112, sorting)
    {
        VertexTotal = 0;
        VisibleHead = null;
    }

    /// <summary>EnbSkinContainerCheckModelFits 00979AC0 (vt+0x10): without an index buffer (+0xD0) every model fits;
    /// otherwise its passes (+0x7C's first dword) × polygons (+0x24; the seam polygons +0x9C are not modelled) × 3 must
    /// be at most the index buffer's count (+0xC, u16) less the indices used (+0xD4), signed.</summary>
    public override bool CheckModelFits(EnbMeshModelClass model)
    {
        if (SharedIndexBuffer is null) return true;
        return model.CurrentMaterial.PassCount * model.PolygonCount * 3 <= (ushort)SharedIndexBuffer.IndexCount - UsedIndices;
    }

    /// <summary>EnbSkinContainerAddModel 00979BC0 (vt+8): the N-patch byte as 00978B70's (caps +0xDF, 00959940, Bits
    /// 0x10000); the model's indices (+0x2C) copied into a temporary polygons × 6 bytes (the seam polygons +0x9C would follow;
    /// they are not modelled) and the categories made by 00979180 at vertex base 0; the copy freed. No vertices are
    /// stored.</summary>
    public override void AddModel(EnbMeshModelClass model, EnbDX8Wrapper dx8, bool deviceCapsDF, uint dat00BB965C)
        => GenerateCategories(model, 0, dx8, deviceCapsDF, dat00BB965C);

    /// <summary>EnbSkinContainerAddVisibleMesh 00979B10: mesh +0x9C = +0xEC, +0xEC = the mesh, +0xE8 += its model's vertex
    /// count (+0x8C, +0x28). No reference is taken.</summary>
    public void AddVisibleMesh(EnbMeshClass mesh)
    {
        // Not in retail: a picture that something threw out of leaves its meshes here, and one that comes a second time would close the list to a ring.
        if (IsVisible(mesh)) return;
        if (VisibleHead is null) _visibleTail = mesh;
        mesh.NextVisibleSkin = VisibleHead;
        VisibleHead = mesh;
        VertexTotal += mesh.Model!.VertexCount;
    }

    // Not in retail: the last one of the list, whose next is null as if it were on none.
    private EnbMeshClass? _visibleTail;
    private bool IsVisible(EnbMeshClass mesh) => mesh.NextVisibleSkin is not null || ReferenceEquals(mesh, _visibleTail);

    private void LeaveVisible()
    {
        while (VisibleHead is { } mesh) (VisibleHead, mesh.NextVisibleSkin) = (mesh.NextVisibleSkin, null);
        _visibleTail = null;
        VertexTotal = 0;
    }

    public override void Empty()
    {
        base.Empty();
        LeaveVisible();
    }

    /// <summary>EnbSkinContainerRender 009797A0 (vt+4), only with work (+0xE5, then cleared): stream 0 cleared (00924E20(0,
    /// 0)); a dynamic access of type 2 + (+0xE4 != 0), FVF 0x252, +0xE8 vertices (00950710), locked (00950BB0). For each
    /// visible mesh from +0xEC through +0x9C: n = its model's vertex count; 00993230(mesh vt+0x20, n); the two scratch
    /// arrays grown to n when smaller; uv0 / uv1 = the current material's (+0x7C) stage 0 / 1 arrays (0051A4F0, not made),
    /// the colours its +0x4C (0048FE60, not made); 0093EF80 deforms into the scratch arrays; n 0x2C-byte vertices written at
    /// the running base: position, normal, diffuse (0 without colours), uv0 and uv1 (0, 0 without); mesh +0x98 = the base,
    /// the base + n. Unlocked (00950C70); the access bound (00924F60) and the index buffer +0xD0 (00924EC0(ib, 0)); for each
    /// pass below +0xDC the frame list +0x68 + p*0x18 popped (009D1430) and each category's tasks rendered (0097A230).
    /// Then the material-pass tasks (+0xC8, <see cref="EnbFVFContainer.RenderMaterialPassTasks"/>).
    /// +0xCC, +0xC8, +0xEC and +0xE8 = 0; the access retired (00950750).</summary>
    public override void Render(EnbDX8Wrapper dx8, bool triangleSorting)
    {
        if (!HasWork) return;
        HasWork = false;
        dx8.SetVertexBuffer((EnbVertexBufferClass?)null, 0);
        var access = new EnbDynamicVBAccess(dx8, (Sorting ? 1 : 0) + 2, 0x252, unchecked((ushort)VertexTotal));
        try { Draw(dx8, triangleSorting, ref access); }
        catch
        {
            access.Unlock();        // unlocking twice does nothing
            access.Retire();
            throw;
        }

        MaterialPassTail = null;
        MaterialPassHead = null;
        LeaveVisible();
        access.Retire();
    }

    private void Draw(EnbDX8Wrapper dx8, bool triangleSorting, ref EnbDynamicVBAccess access)
    {
        int vertexBase = 0;
        var bytes = access.Lock();
        for (var mesh = VisibleHead; mesh is not null; mesh = mesh.NextVisibleSkin)
        {
            var model = mesh.Model!;
            int n = model.VertexCount;
            dx8.RecordSkinStatistics(mesh.GetNumPolys(), n);
            if (PositionScratch.Size < n) PositionScratch.Resize(n);
            if (NormalScratch.Size < n) NormalScratch.Resize(n);
            var positions = PositionScratch.Span;
            var normals = NormalScratch.Span;
            var material = model.CurrentMaterial;
            var uv0 = material.UVArrays[0];
            var uv1 = material.UVArrays[1];
            var colours = material.DiffuseColors;
            mesh.DeformUsingParentHierarchy(positions, normals);
            for (int i = 0; i < n; i++)
            {
                var at = bytes.Slice((vertexBase + i) * EnbDynamicVBAccess.StagingStride, EnbDynamicVBAccess.StagingStride);
                WriteVector(at, positions[i]);
                WriteVector(at.Slice(12), normals[i]);
                BinaryPrimitives.WriteUInt32LittleEndian(at.Slice(24), colours.IsNull ? 0u : colours[i]);
                Vector2 first = uv0.IsNull ? Vector2.Zero : uv0[i];
                Vector2 second = uv1.IsNull ? Vector2.Zero : uv1[i];
                BinaryPrimitives.WriteSingleLittleEndian(at.Slice(28), first.X);
                BinaryPrimitives.WriteSingleLittleEndian(at.Slice(32), first.Y);
                BinaryPrimitives.WriteSingleLittleEndian(at.Slice(36), second.X);
                BinaryPrimitives.WriteSingleLittleEndian(at.Slice(40), second.Y);
            }
            mesh.BaseVertex = vertexBase;
            vertexBase += n;
        }
        access.Unlock();
        dx8.SetDynamicVertexBuffer(access);
        dx8.SetIndexBuffer(SharedIndexBuffer, 0);
        for (int pass = 0; pass < PassCount; pass++)
        {
            RenderCategories(pass, dx8, triangleSorting);
        }
        RenderMaterialPassTasks(ref MaterialPassHead, dx8, triangleSorting);
    }

    /// <summary>vt+0x14 = 00979620: the 00977940 append on +0xC8 / +0xCC with +0xE5 = 1.</summary>
    public override void EnqueueDelayedPass(EnbMaterialPassClass pass, EnbMeshClass mesh)
    {
        AppendTask(pass, mesh, ref MaterialPassHead, ref MaterialPassTail);
        HasWork = true;
    }

    /// <summary>vt+0x18 = 00979740: RET (the skin container has no delayed list).</summary>
    public override void RenderDelayedPasses(EnbDX8Wrapper dx8, bool triangleSorting) { }

    /// <summary>vt+0 00979750(1): EnbFVFContainerDestroy 00977EC0.</summary>
    public override void Destroy(EnbMeshRenderer renderer)
    {
        LeaveVisible();
        DestroyFvfContainer(renderer);
    }

    private static void WriteVector(Span<byte> at, Vector3 value)
    {
        BinaryPrimitives.WriteSingleLittleEndian(at, value.X);
        BinaryPrimitives.WriteSingleLittleEndian(at.Slice(4), value.Y);
        BinaryPrimitives.WriteSingleLittleEndian(at.Slice(8), value.Z);
    }
}

