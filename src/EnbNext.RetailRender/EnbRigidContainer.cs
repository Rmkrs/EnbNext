namespace EnbNext.RetailRender;

/// <summary>The rigid FVF container (0xF8, vtable 00B12C78: vt+0 00978950, vt+4 Render 009789F0, vt+8 Add_Model 00978B70,
/// vt+0x10 fit check 00978AF0, vt+0x18 the delayed passes 00977C20 (slot 00B12C90)) over the FVF container 00977CF0.</summary>
public sealed class EnbRigidContainer : EnbFVFContainer
{
    /// <summary>+0xEC.</summary>
    public int UsedVertices;
    /// <summary>+0xE8 as retail holds it: the VertexBufferClass every model's vertices are written into (00978B70 makes it
    /// on the container's first model; never resized).</summary>
    public EnbVertexBufferClass? SharedVertexBuffer;

    /// <summary>00977CF0 with the FVF and sort flag; no vertex buffer, none used.</summary>
    public EnbRigidContainer(uint fvf, bool sorting) : base(fvf, sorting)
    {
        UsedVertices = 0;
    }

    /// <summary>EnbRigidContainerRender 009789F0: only with work (+0xE5, then cleared): the shared vertex buffer (+0xDC)
    /// and index buffer (+0xD0) to the wrapper; for each pass (+0xE8) the categories leave the frame list (+0x68 + p*0x18)
    /// from its head (009D1430; 009D1040 put the newest first) and render their tasks; then the material-pass tasks
    /// (+0xC8, <see cref="EnbFVFContainer.RenderMaterialPassTasks"/>) and +0xCC = +0xC8 = 0.</summary>
    public override void Render(EnbDX8Wrapper dx8, bool triangleSorting)
    {
        if (!HasWork) return;
        HasWork = false;
        dx8.SetVertexBuffer(SharedVertexBuffer!, 0);
        dx8.SetIndexBuffer(SharedIndexBuffer!, 0);
        for (int pass = 0; pass < PassCount; pass++)
        {
            RenderCategories(pass, dx8, triangleSorting);
        }
        RenderMaterialPassTasks(ref MaterialPassHead, dx8, triangleSorting);
        MaterialPassTail = null;
        MaterialPassHead = null;
    }

    /// <summary>vt+0x14 = EnbRigidContainerEnqueueDelayedPass 00977B00: the 00977940 task appended to +0xF0 / +0xF4
    /// instead; +0xE6 = 1.</summary>
    public override void EnqueueDelayedPass(EnbMaterialPassClass pass, EnbMeshClass mesh)
    {
        AppendTask(pass, mesh, ref DelayedPassHead, ref DelayedPassTail);
        HasDelayedWork = true;
    }

    /// <summary>+0xE6: delayed passes waiting.</summary>
    public bool HasDelayedWork;
    /// <summary>+0xF0: the first delayed material-pass task.</summary>
    public EnbMaterialTask? DelayedPassHead;
    /// <summary>+0xF4: the last delayed task.</summary>
    public EnbMaterialTask? DelayedPassTail;

    /// <summary>vt+0x18 = EnbRigidContainerRenderDelayedPasses 00977C20: only with +0xE6 (then cleared): the
    /// shared vertex buffer (+0xE8, 00924E20(vb, 0)) and the index buffer (+0xD0, 00924EC0(ib, 0)) to the wrapper; the
    /// tasks from +0xF0 drawn and freed as 009789F0 does; +0xF4 = +0xF0 = 0.</summary>
    public override void RenderDelayedPasses(EnbDX8Wrapper dx8, bool triangleSorting)
    {
        if (!HasDelayedWork) return;
        HasDelayedWork = false;
        dx8.SetVertexBuffer(SharedVertexBuffer, 0);
        dx8.SetIndexBuffer(SharedIndexBuffer, 0);
        RenderMaterialPassTasks(ref DelayedPassHead, dx8, triangleSorting);
        DelayedPassTail = null;
        DelayedPassHead = null;
    }

    public override void Empty()
    {
        base.Empty();
        HasDelayedWork = false;
        Drop(ref DelayedPassHead);
        DelayedPassTail = null;
    }

    /// <summary>The rigid container's vt+0 = 00978950(1), the delete: the shared VB (+0xE8) released (-1; vt+0 at 0) and cleared, then EnbFVFContainerDestroy 00977EC0. (The
    /// base container's vt+0 00977EA0 and the skin container's 00979750 run the same 00977EC0.)</summary>
    public override void Destroy(EnbMeshRenderer renderer)
    {
        SharedVertexBuffer?.ReleaseRef();
        SharedVertexBuffer = null;
        DestroyFvfContainer(renderer);
    }

    /// <summary>00978AF0: without a vertex buffer every model fits; otherwise the model's vertices must fit in what the VB
    /// has left and its passes × polygons × 3 indices in what the IB has left (unsigned compares).</summary>
    public override bool CheckModelFits(EnbMeshModelClass model)
    {
        if (SharedVertexBuffer is null) return true;
        if ((uint)model.VertexCount > (uint)(SharedVertexBuffer.VertexCount - UsedVertices)) return false;
        uint indices = (uint)(model.CurrentMaterial.PassCount * model.PolygonCount * 3);
        return indices <= (uint)((SharedIndexBuffer?.IndexCount ?? 0) - UsedIndices);
    }

    /// <summary>EnbRigidContainerAddModel 00978B70 (vt+8). On the first model the vertex buffer is made with max(4000,
    /// vertices) vertices (sorting 0094F190, else static 0094F330 with usage 4 under caps +0xDF and 00BB965C &gt;= 2). The
    /// model's vertices are written at UsedVertices through the write lock 0094F0D0, at the VB layout's offsets: the
    /// position; the normal when the FVF has NORMAL and the model has normals (0092C680); DIFFUSE and SPECULAR from the
    /// current material's dword colour arrays (0048FE60) or 0xFFFFFFFF without one; each TEXn set from its UV array (2 floats).
    /// Then the categories (00979180) at this vertex base, UsedVertices advances and the lock is released (0094F150).
    /// Seam polygons are not ported.</summary>
    public override void AddModel(EnbMeshModelClass model, EnbDX8Wrapper dx8, bool deviceCapsDF, uint dat00BB965C)
    {
        int vertices = model.VertexCount;
        if (SharedVertexBuffer is null)
        {
            ushort count = unchecked((ushort)Math.Max(4000, vertices));
            SharedVertexBuffer = Sorting ? EnbVertexBufferClass.CreateSorting(count)
                : EnbVertexBufferClass.CreateStatic(dx8, Fvf, count, deviceCapsDF && dat00BB965C >= 2 ? 4u : 0u);
        }
        var layout = SharedVertexBuffer.Layout;
        var bytes = SharedVertexBuffer.LockWrite(UsedVertices, vertices);
        var material = model.CurrentMaterial;
        var positions = model.Positions; var normals = model.GetNormals();
        // 0048FE60(n, 0): the material's +0x4C + n * 4 array's dword block (+8), null without one.
        var diffuse = material.DiffuseColors; var specular = material.SpecularColors;
        int sets = TexCoordSetCount(Fvf);
        for (int vertex = 0; vertex < vertices; vertex++)
        {
            var at = bytes.Slice(vertex * layout.Stride);
            if (!positions.IsNull) WriteVector(at.Slice(layout.PositionOffset), positions[vertex]);
            if ((Fvf & 0x10) != 0 && !normals.IsNull) WriteVector(at.Slice(layout.NormalOffset), normals[vertex]);
            if ((Fvf & 0x40) != 0) System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(at.Slice(layout.DiffuseOffset), diffuse.IsNull ? 0xFFFFFFFF : diffuse[vertex]);
            if ((Fvf & 0x80) != 0) System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(at.Slice(layout.SpecularOffset), specular.IsNull ? 0xFFFFFFFF : specular[vertex]);
            for (int set = 0; set < sets; set++)
                if (!material.UVArrays[set].IsNull)
                {
                    var uv = material.UVArrays[set];
                    var slot = at.Slice(layout.TexCoordOffsets[set]);
                    System.Buffers.Binary.BinaryPrimitives.WriteSingleLittleEndian(slot, uv[vertex].X);
                    System.Buffers.Binary.BinaryPrimitives.WriteSingleLittleEndian(slot.Slice(4), uv[vertex].Y);
                }
        }
        GenerateCategories(model, UsedVertices, dx8, deviceCapsDF, dat00BB965C);
        UsedVertices += vertices;
        SharedVertexBuffer.UnlockWrite();
    }

    // 00978B70 reads the set count from the FVF's TEXn field as written: 0x100 -> 1 ... 0x800 -> 8.
    private static int TexCoordSetCount(uint fvf)
    {
        int sets = (fvf & 0x100) == 0x100 ? 1 : 0;
        if ((fvf & 0x200) == 0x200) sets = 2;
        if ((fvf & 0x300) == 0x300) sets = 3;
        if ((fvf & 0x400) == 0x400) sets = 4;
        if ((fvf & 0x500) == 0x500) sets = 5;
        if ((fvf & 0x600) == 0x600) sets = 6;
        if ((fvf & 0x700) == 0x700) sets = 7;
        if ((fvf & 0x800) == 0x800) sets = 8;
        return sets;
    }

    private static void WriteVector(Span<byte> at, System.Numerics.Vector3 value)
    {
        System.Buffers.Binary.BinaryPrimitives.WriteSingleLittleEndian(at, value.X);
        System.Buffers.Binary.BinaryPrimitives.WriteSingleLittleEndian(at.Slice(4), value.Y);
        System.Buffers.Binary.BinaryPrimitives.WriteSingleLittleEndian(at.Slice(8), value.Z);
    }
}
