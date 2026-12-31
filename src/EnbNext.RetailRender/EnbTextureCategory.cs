using EnbNext.RetailMath;

namespace EnbNext.RetailRender;

/// <summary>A container's texture category (0x3C, vtable 00B12C50): one pass's textures, shader and vertex material, each
/// holding a reference (00977510 adds them, 009775E0 releases them). On the retail heap: 00978FD0 and 00978170 make it with
/// AllocateMemory, 009775C0 frees it.</summary>
public unsafe struct EnbTextureCategory
{
    /// <summary>+0x00 (its one virtual function is <see cref="Delete"/>, which its callers name), +0x04 its nodes.</summary>
    public EnbHeapMultiListObject Listed;
    /// <summary>+0x08.</summary>
    public int Pass;
    /// <summary>+0x0C / +0x10: stage 0 and 1. Counted, and managed here.</summary>
    private EnbManagedRef _texture0, _texture1;
    /// <summary>+0x14.</summary>
    public uint Shader;
    /// <summary>+0x18. Counted, and managed here.</summary>
    private EnbManagedRef _vertexMaterial;
    /// <summary>+0x1C: the category's range records (filled by 00979CD0).</summary>
    public EnbHeapMultiList RangeRecords;
    /// <summary>+0x34: not counted, never cleared; the handle is made with the category and freed with it.</summary>
    private EnbManagedPointer _container;
    /// <summary>+0x38: the head of this frame's poly tasks (0 from 00977510), newest first, by their number
    /// (<see cref="EnbPolyTaskPool.At"/>): the tasks hold a counted mesh and are managed, but their slabs never go.</summary>
    public int TaskHead;

    /// <summary>The texture of stage 0 or 1.</summary>
    public readonly EnbTextureClass? Texture(int stage) => (stage == 0 ? _texture0 : _texture1).Known<EnbTextureClass>();
    public readonly EnbVertexMaterialClass? VertexMaterial => _vertexMaterial.Known<EnbVertexMaterialClass>();
    public readonly EnbFVFContainer Container => _container.Known<EnbFVFContainer>()!;

    /// <summary>AllocateMemory(0x3C) and 00977510: the pass, shader, material and container stored, the model list empty; each texture
    /// takes a reference (+4 + 1) as it is stored, then the material.</summary>
    public static EnbTextureCategory* Create(EnbFVFContainer container, object? texture0, object? texture1, uint shader, object? vertexMaterial, int pass)
    {
        var self = (EnbTextureCategory*)EnbRetailHeap.AllocateMemory((uint)sizeof(EnbTextureCategory));
        self->Listed = default;
        self->Pass = pass;
        self->Shader = shader;
        EnbHeapMultiList.Construct(&self->RangeRecords);
        self->_container.Construct();
        self->_container.Set(container);
        self->TaskHead = 0;
        self->_texture0.Take((EnbTextureClass?)texture0);
        self->_texture1.Take((EnbTextureClass?)texture1);
        self->_vertexMaterial.Take((EnbVertexMaterialClass?)vertexMaterial);
        return self;
    }

    /// <summary>The category of a node; its list is the object's first field.</summary>
    internal static EnbTextureCategory* Of(EnbHeapMultiListNode* node) => (EnbTextureCategory*)node->Object;

    /// <summary>009D1430 on a list of categories.</summary>
    internal static EnbTextureCategory* Pop(EnbHeapMultiList* list) => (EnbTextureCategory*)EnbHeapMultiList.PopFirst(list);

    internal readonly bool HasRanges
    {
        get { fixed (EnbHeapMultiListNode* end = &RangeRecords.Sentinel) return end->Next != end; }
    }

    /// <summary>EnbTextureCategoryRemovePolygonRange 00977830(range): the range is unlinked from +0x1C (009D13A0) and its
    /// +0xC cleared. When that leaves the list empty, the category is unlinked from each of the container's pass lists
    /// (+8 + p*0x18, p &lt; +0xDC); if every one of them is then empty the container goes on 00C075D0, and the category on
    /// 00C07580 (009D1160, once each).</summary>
    public static void RemovePolygonRange(EnbTextureCategory* self, EnbRangeRecord* record, EnbMeshRenderer renderer)
    {
        EnbHeapMultiList.Remove(&self->RangeRecords, &record->Listed);
        record->Category = null;
        if (self->HasRanges) return;
        var container = self->Container;
        for (int pass = 0; pass < container.PassCount; pass++) EnbHeapMultiList.Remove(container.CategoryList(pass), &self->Listed);
        if (container.HasNoCategory()) renderer.PendingFVFContainerDeletes.AddTail(container);
        EnbHeapMultiList.AddTail(renderer.PendingTextureCategoryDeletes, &self->Listed, true);
    }

    /// <summary>EnbTextureCategoryDestroy 009775E0 (vt+0 009775C0 then frees): while the model list +0x1C has a head, that
    /// record's model (+8): every entry of the model's +0x84 popped (009D1430) and deleted (009C4880, which takes it off
    /// this list through 00977830), the model unlinked from EnbRegisteredMeshModels (009D13A0), and the model's seam
    /// storage +0x9C freed through 00959DB0 (the port does not model +0x9C, so there is none). Then the textures +0xC /
    /// +0x10 and the material +0x18 released (-1; vt+0 at 0) and cleared, the model
    /// list emptied (009D1430), and 009D0F50 unlinks the category from every list it is on.</summary>
    public static void Delete(EnbTextureCategory* self, EnbMeshRenderer renderer)
    {
        while (self->HasRanges)
        {
            var model = EnbRangeRecord.Of(self->RangeRecords.Sentinel.Next)->Model;
            model.DeleteRangeRecords(renderer);
            renderer.RegisteredModels.Remove(model);
        }
        self->_texture0.Release();
        self->_texture1.Release();
        self->_vertexMaterial.Release();
        EnbHeapMultiList.Destruct(&self->RangeRecords);
        EnbHeapMultiListObject.Destruct(&self->Listed);
        self->_container.Clear();
        EnbRetailHeap.FreeMemory(self);
    }

    /// <summary>EnbTextureCategoryEnqueueTask 009776F0: a pool task for {record, mesh} (the mesh referenced, +4 + 1) pushed at the head (LIFO); the
    /// category joins the container's frame list for its pass once (009D1040 with its once flag; that list is walked
    /// newest-first, so it is inserted at the front); the container's +0xE5 work flag is set.</summary>
    public static void EnqueueTask(EnbTextureCategory* self, EnbRangeRecord* record, EnbMeshClass mesh, EnbFVFContainer container)
    {
        var task = EnbPolyTaskPool.Take();
        task.Record = record;
        task.Mesh = mesh;
        mesh.AddRef();
        task.Next = self->TaskHead;
        self->TaskHead = task.Number;
        EnbHeapMultiList.AddHead(container.FrameList(self->Pass), &self->Listed, true);
        container.HasWork = true;
    }

    /// <summary>EnbTextureCategoryRenderTasks 0097A230: the category's textures, vertex material and shader to the
    /// wrapper, then each task from the head: the mesh's light environment (+0x94, when set) through 00926460(env, 1);
    /// the mesh's vt+0x4C twice; its identity byte (+0x78) read; then by the model bits (+0x18): 0x200 (the camera
    /// 00C07634's vt+0x4C, its axis (transform M13, M23, M33), the mesh's vt+0x4C and position (M14, M24, M34); M =
    /// BuildTransformBetweenPoints 008C29B0(position, position + axis, 0.0)), else 0x800 (camera position and mesh position
    /// the same way; M = 008C29B0(mesh position, camera position, 0.0)), else 0x400 (the identity world, the identity byte
    /// not consulted), else M = the mesh transform; with M the identity byte gives the identity world, otherwise M is
    /// the world (rows into columns). Then nothing is drawn when 00C0CBE8 and the mesh's +0xA4 byte are both set;
    /// otherwise, with the model sorted (bits 0x10) and triangleSorting (00BB9644): the sphere from the mesh's vt+0xF0,
    /// 00BFFEEC's low word = mesh +0x98 when it differs (dirty 0x20000), EnbSortingInsertTriangles 00982C50(sphere, record
    /// +0x10, +0x18 / 3, +0x1C, +0x20); else the same base vertex, then the strip 00925480(+0x10, +0x18 - 2, +0x1C, +0x20)
    /// for a strip record (+0x24) or the list 00925460(+0x10, +0x18 / 3, +0x1C, +0x20). The task goes back to the pool.
    /// The category's textures and material go to the wrapper's cache with its references (SetTexture / SetMaterial); after
    /// each task its mesh is released (vt+0 at 0) and the node returned to the pool.</summary>
    public static void RenderTasks(EnbTextureCategory* self, EnbDX8Wrapper dx8, bool triangleSorting)
    {
        try { DrawTasks(self, dx8, triangleSorting); }
        catch
        {
            DropTasks(self);
            throw;
        }
    }

    /// <summary>Not in retail: what waits here is not drawn.</summary>
    public static void DropTasks(EnbTextureCategory* self)
    {
        while (self->TaskHead != 0)
        {
            var task = EnbPolyTaskPool.At(self->TaskHead);
            self->TaskHead = task.Next;
            var mesh = task.Mesh!;
            EnbPolyTaskPool.Return(task);
            mesh.ReleaseRef();
        }
    }

    private static void DrawTasks(EnbTextureCategory* self, EnbDX8Wrapper dx8, bool triangleSorting)
    {
        dx8.SetTexture(0, self->Texture(0));
        dx8.SetTexture(1, self->Texture(1));
        dx8.SetMaterial(self->VertexMaterial);
        dx8.SetShader(self->Shader);
        for (int number = self->TaskHead; number != 0;)
        {
            var task = EnbPolyTaskPool.At(number);
            var next = task.Next;
            var mesh = task.Mesh!;
            var record = task.Record;
            var model = mesh.Model!;
            if (!mesh.LightEnvironment.IsNull) dx8.ApplyLightEnvironment(mesh.LightEnvironment, true);
            mesh.ValidateTransform();
            mesh.ValidateTransform();
            bool identity = mesh.TransformIsIdentity;
            uint bits = (uint)model.Bits;
            EnbMatrix3D world;
            if ((bits & 0x200) != 0)
            {
                var camera = EnbWW3D.CurrentCamera!;
                camera.ValidateTransform();
                var axis = new System.Numerics.Vector3(camera.Transform.M13, camera.Transform.M23, camera.Transform.M33);
                mesh.ValidateTransform();
                var position = new System.Numerics.Vector3(mesh.Transform.M14, mesh.Transform.M24, mesh.Transform.M34);
                world = EnbMatrix3D.BuildTransformBetweenPoints(position, position + axis, 0f);
            }
            else if ((bits & 0x800) != 0)
            {
                var camera = EnbWW3D.CurrentCamera!;
                camera.ValidateTransform();
                var eye = new System.Numerics.Vector3(camera.Transform.M14, camera.Transform.M24, camera.Transform.M34);
                mesh.ValidateTransform();
                var position = new System.Numerics.Vector3(mesh.Transform.M14, mesh.Transform.M24, mesh.Transform.M34);
                world = EnbMatrix3D.BuildTransformBetweenPoints(position, eye, 0f);
            }
            else if ((bits & 0x400) != 0)
            {
                identity = true;
                world = EnbMatrix3D.Identity;
            }
            else world = mesh.Transform;
            if (identity) dx8.SetWorldIdentity();
            else dx8.SetWorldTransform(ToD3D(world));
            if (!(EnbWW3D.SkipFlaggedMeshes && mesh.SkipWhenFlagged))
            {
                if ((model.Bits & EnbMeshModelBits.Sort) != 0 && triangleSorting)
                {
                    var sphere = mesh.GetBoundingSphere();
                    if (dx8.IndexBaseVertex != (ushort)mesh.BaseVertex) dx8.SetBaseVertex((ushort)mesh.BaseVertex);
                    EnbWW3D.SortingRenderer!
                        .InsertTriangles(dx8, true, sphere, record->IndexStart, record->IndexCount / 3, (ushort)record->MinVertex, record->VertexSpan);
                }
                else
                {
                    if (dx8.IndexBaseVertex != (ushort)mesh.BaseVertex) dx8.SetBaseVertex((ushort)mesh.BaseVertex);
                    if (record->Strip) dx8.DrawTriangleStrip(record->IndexStart, (ushort)(record->IndexCount - 2), record->MinVertex, record->VertexSpan);
                    else dx8.DrawTriangleList(record->IndexStart, record->IndexCount / 3, record->MinVertex, record->VertexSpan);
                }
            }
            self->TaskHead = next;        // what throws finds only those that are still to come
            mesh.ReleaseRef();
            EnbPolyTaskPool.Return(task);
            number = next;
        }
        self->TaskHead = 0;
    }

    /// <summary>The 3x4 transform as the D3D world matrix 0097A230 writes: rows 1-3 into columns, the translation in
    /// M41..M43, M44 = 1.</summary>
    internal static System.Numerics.Matrix4x4 ToD3D(in EnbMatrix3D m)
        => new(m.M11, m.M21, m.M31, 0f,
               m.M12, m.M22, m.M32, 0f,
               m.M13, m.M23, m.M33, 0f,
               m.M14, m.M24, m.M34, 1f);
}
