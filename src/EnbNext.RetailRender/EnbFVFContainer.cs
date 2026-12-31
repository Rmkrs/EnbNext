using EnbNext.RetailMath;

namespace EnbNext.RetailRender;

/// <summary>The FVF container both mesh containers build on (00977CF0; the rigid 0xF8 at 00B12C78 and the skin 0xF0 at
/// 00B12C94): the pass category lists, the frame lists, the shared index buffer and the counts. vt+0 delete, vt+4 render,
/// vt+8 add a model, vt+0x10 fit check.</summary>
public abstract unsafe class EnbFVFContainer : IEnbMultiListObject
{
    /// <summary>MultiListObjectClass +4: the head of this object's multi-list node chain.</summary>
    public EnbMultiListNode? MultiListHead { get; set; }

    /// <summary>+0x08 + p*0x18: the texture categories of each pass.</summary>
    public EnbHeapMultiList* CategoryList(int pass) => _lists.At(pass);
    private readonly EnbStillLists _lists = new(8);
    /// <summary>+0x68 + p*0x18: the categories with tasks this frame.</summary>
    public EnbHeapMultiList* FrameList(int pass) => _lists.At(4 + pass);

    /// <summary>The loop 009789F0 and the skin container's render share: the categories of a pass leave the frame list from its head (009D1430) and
    /// render their tasks.</summary>
    protected void RenderCategories(int pass, EnbDX8Wrapper dx8, bool triangleSorting)
    {
        EnbTextureCategory* category;
        while ((category = EnbTextureCategory.Pop(FrameList(pass))) != null) EnbTextureCategory.RenderTasks(category, dx8, triangleSorting);
    }

    /// <summary>Every pass list is empty.</summary>
    internal bool HasNoCategory()
    {
        for (int pass = 0; pass < PassCount; pass++)
            if (CategoryList(pass)->Sentinel.Next != &CategoryList(pass)->Sentinel) return false;
        return true;
    }
    /// <summary>+0xD4.</summary>
    public int UsedIndices;
    /// <summary>+0xD8.</summary>
    public uint Fvf;
    /// <summary>+0xDC.</summary>
    public int PassCount;
    /// <summary>+0xE4: the sorting container.</summary>
    public bool Sorting;
    /// <summary>+0xE5.</summary>
    public bool HasWork;
    /// <summary>+0xC8: the first material-pass task (00977940 appends).</summary>
    public EnbMaterialTask? MaterialPassHead;
    /// <summary>+0xCC: the last material-pass task.</summary>
    public EnbMaterialTask? MaterialPassTail;

    /// <summary>EnbFVFContainerEnqueueMaterialPass 00977940(pass, mesh): a task from the pool
    /// (<see cref="EnbMaterialTaskPool.Allocate"/>) = {pass, mesh, no next}, the pass's and the mesh's references + 1;
    /// appended to +0xC8 / +0xCC (an empty list: both = it; else the tail's +8 and +0xCC); +0xE5 = 1.</summary>
    public void EnqueueMaterialPass(EnbMaterialPassClass pass, EnbMeshClass mesh)
    {
        AppendTask(pass, mesh, ref MaterialPassHead, ref MaterialPassTail);
        HasWork = true;
    }

    /// <summary>The task append 00977940, 00977B00 and 00979620 each inline: a pool task {pass, mesh, no next}, both
    /// references + 1, appended to the given head / tail (an empty list: both = it; else the tail's +8 and the tail).</summary>
    protected static void AppendTask(EnbMaterialPassClass pass, EnbMeshClass mesh, ref EnbMaterialTask? head, ref EnbMaterialTask? tail)
    {
        var task = EnbMaterialTaskPool.Allocate();
        task.Pass = pass;
        task.Mesh = mesh;
        task.Next = null;
        pass.AddRef();
        mesh.AddRef();
        if (head is not null)
        {
            tail!.Next = task;
            tail = task;
        }
        else
        {
            head = task;
            tail = task;
        }
    }

    /// <summary>The task walk 009789F0, 009797A0 and 00977C20 share: from head, each task's mesh draws its pass
    /// (0093F620(mesh, pass, the index buffer +0xD0)); the next read; the pass, then the mesh released (vt+0 at 0); the
    /// task back to the pool.</summary>
    protected void RenderMaterialPassTasks(ref EnbMaterialTask? head, EnbDX8Wrapper dx8, bool triangleSorting)
    {
        while (head is { } task)
        {
            task.Mesh!.RenderMaterialPass(task.Pass!, SharedIndexBuffer, dx8, triangleSorting);
            head = task.Next;
            Free(task);
        }
    }

    private static void Free(EnbMaterialTask task)
    {
        task.Pass!.ReleaseRef();
        task.Mesh!.ReleaseRef();
        EnbMaterialTaskPool.Free(task);
    }

    /// <summary>Not in retail: nothing waits here any more, and nothing of it was drawn. After something has thrown; what is left half done would be drawn wrong in the next picture.</summary>
    public virtual void Empty()
    {
        HasWork = false;
        for (int pass = 0; pass < 4; pass++)
        {
            EnbTextureCategory* category;
            while ((category = EnbTextureCategory.Pop(FrameList(pass))) != null) EnbTextureCategory.DropTasks(category);
        }

        Drop(ref MaterialPassHead);
        MaterialPassTail = null;
    }

    protected static void Drop(ref EnbMaterialTask? head)
    {
        while (head is { } task)
        {
            head = task.Next;
            Free(task);
        }
    }
    /// <summary>+0xD0 as retail holds it: the IndexBufferClass the categories' ranges are written into (00979180 makes
    /// it on the container's first model; never resized).</summary>
    public EnbIndexBufferClass? SharedIndexBuffer;

    /// <summary>00977CF0: four empty category lists and frame lists, no index buffer, no indices used, four passes.</summary>
    protected EnbFVFContainer(uint fvf, bool sorting)
    {
        UsedIndices = 0;
        Fvf = fvf;
        PassCount = 4;
        Sorting = sorting;
        HasWork = false;
    }

    /// <summary>vt+4: the container's draw for this frame.</summary>
    public abstract void Render(EnbDX8Wrapper dx8, bool triangleSorting);
    /// <summary>vt+8: a model added.</summary>
    public abstract void AddModel(EnbMeshModelClass model, EnbDX8Wrapper dx8, bool deviceCapsDF, uint dat00BB965C);
    /// <summary>vt+0x0C(value): called by Flush 0097AF40's 0097B220 walk with 1; both overrides are an empty RET 4 (rigid
    /// 009789E0, skin 00979790).</summary>
    public virtual void Vt0C(int value) { }
    /// <summary>vt+0x10: whether a model fits.</summary>
    public abstract bool CheckModelFits(EnbMeshModelClass model);
    /// <summary>vt+0(1): the delete.</summary>
    public abstract void Destroy(EnbMeshRenderer renderer);
    /// <summary>vt+0x14(pass, mesh): the pass Mesh Render 0093F390 queues when the render info's override flags hold
    /// bit 4 (rigid 00977B00: the delayed list; skin 00979620: the same list as 00977940).</summary>
    public abstract void EnqueueDelayedPass(EnbMaterialPassClass pass, EnbMeshClass mesh);
    /// <summary>vt+0x18: the delayed passes drawn (rigid 00977C20; skin 00979740, an empty RET).</summary>
    public abstract void RenderDelayedPasses(EnbDX8Wrapper dx8, bool triangleSorting);

    /// <summary>EnbFVFContainerGenerateCategories 00979180. On the first model the shared index buffer is made with
    /// max(12000, passes × polygons × 3) indices (sorting 00951490, else 009512C0 with usage 4 when the caps byte +0xDF is
    /// set and 00BB965C &gt;= 2). Then per pass, every polygon's {texture 0, texture 1, vertex material, shader} goes
    /// through the pass's 64-entry set (<see cref="EnbTextureCombinationSet"/>, on the stack); a combination new to it calls
    /// InsertTextureCategory once. Seam polygons (+0x9C) are not modelled.</summary>
    public void GenerateCategories(EnbMeshModelClass model, int vertexBase, EnbDX8Wrapper dx8, bool deviceCapsDF, uint dat00BB965C)
    {
        var material = model.CurrentMaterial;
        _nPatch = NPatchFlag(model, dx8, deviceCapsDF, dat00BB965C);
        if (SharedIndexBuffer is null)
        {
            ushort size = unchecked((ushort)Math.Max(12000, material.PassCount * model.PolygonCount * 3));
            SharedIndexBuffer = Sorting ? EnbIndexBufferClass.CreateSorting(size)
                : EnbIndexBufferClass.CreateDevice(dx8, size, deviceCapsDF && dat00BB965C >= 2 ? 4u : 0u);
        }
        EnbTextureCombinationSet seen = default;
        for (int pass = 0; pass < material.PassCount; pass++)
        {
            seen.Count = 0;
            for (int polygon = 0; polygon < model.PolygonCount; polygon++)
            {
                object? texture0 = material.GetTexture(polygon, pass, 0), texture1 = material.GetTexture(polygon, pass, 1);
                object? vertexMaterial = VertexMaterialOf(model, polygon, pass);
                uint shader = ShaderOf(model, polygon, pass);
                if (!seen.Add(texture0, texture1, vertexMaterial, shader)) continue;
                InsertTextureCategory(model, texture0, texture1, vertexMaterial, shader, pass, vertexBase);
            }
        }
    }

    /// <summary>EnbFVFContainerInsertTextureCategory 00978FD0: the pass's category with the same two textures, vertex
    /// material (by checksum) and shader takes the model's ranges; otherwise a new category (00977510) takes them and goes
    /// into the pass's list after the first category with the same texture 0 (009D1270), else at the tail (009D1160).
    /// UsedIndices advances by what was written.</summary>
    public EnbTextureCategory* InsertTextureCategory(EnbMeshModelClass model, object? texture0, object? texture1, object? vertexMaterial,
        uint shader, int pass, int vertexBase)
    {
        var list = CategoryList(pass);
        for (var node = list->Sentinel.Next; node != &list->Sentinel; node = node->Next)
        {
            var category = EnbTextureCategory.Of(node);
            if (!ReferenceEquals(category->Texture(0), texture0) || !ReferenceEquals(category->Texture(1), texture1)
                || Checksum(category->VertexMaterial) != Checksum(vertexMaterial) || category->Shader != shader) continue;
            UsedIndices += AddModelRanges(category, model, vertexBase, pass);
            return category;
        }

        var made = EnbTextureCategory.Create(this, texture0, texture1, shader, vertexMaterial, pass);
        UsedIndices += AddModelRanges(made, model, vertexBase, pass);
        AddCategory(list, made);
        return made;
    }

    // The tail of 00978FD0, inline in 00978170: behind the first category with the same texture 0 (009D1270), else at the
    // tail (009D1160).
    private static void AddCategory(EnbHeapMultiList* list, EnbTextureCategory* made)
    {
        var texture = made->Texture(0);
        for (var node = list->Sentinel.Next; node != &list->Sentinel; node = node->Next)
            if (ReferenceEquals(EnbTextureCategory.Of(node)->Texture(0), texture))
            {
                EnbHeapMultiList.AddAfter(list, &made->Listed, node->Object, true);
                return;
            }
        EnbHeapMultiList.AddTail(list, &made->Listed, true);
    }

    /// <summary>EnbTextureCategoryAddModelRanges 00979CD0: the model's polygons of the category's combination, written as
    /// three indices each, (ushort)(polygon index + vertexBase) (the container vertex base the model was added at), at
    /// UsedIndices (lock 00951210 / unlock 00951280), as one range record
    /// (009C4820, added to the category's list at the tail, 009D1160) with the lowest and highest of those written values
    /// giving its min vertex and span. Returns the indices written (0, and nothing is recorded, when no polygon matches).</summary>
    public int AddModelRanges(EnbTextureCategory* category, EnbMeshModelClass model, int vertexBase, int pass)
    {
        var material = model.CurrentMaterial;
        // the handles are read once, not for each polygon
        EnbTextureClass? texture0 = category->Texture(0), texture1 = category->Texture(1);
        int checksum = Checksum(category->VertexMaterial);
        uint shader = category->Shader;
        int matching = 0;
        for (int polygon = 0; polygon < model.PolygonCount; polygon++)
            if (Matches(texture0, texture1, checksum, shader, model, material, polygon, pass)) matching++;
        if (matching == 0) return 0;
        int count = matching * 3;
        var record = EnbRangeRecord.Create(count, model, category, vertexBase, UsedIndices, false);
        EnbHeapMultiList.AddTail(&category->RangeRecords, &record->Listed, true);
        var indices = SharedIndexBuffer!.Lock(UsedIndices, count);
        Span<ushort> source = model.PolygonIndices;
        int written = 0, lowest = 0xFFFF, highest = 0;
        for (int polygon = 0; polygon < model.PolygonCount; polygon++)
        {
            if (!Matches(texture0, texture1, checksum, shader, model, material, polygon, pass)) continue;
            for (int corner = 0; corner < 3; corner++)
            {
                ushort index = unchecked((ushort)(source[polygon * 3 + corner] + vertexBase));
                indices[written++] = index;
                if (index < lowest) lowest = index;
                if (index > highest) highest = index;
            }
        }
        SharedIndexBuffer.Unlock();
        record->MinVertex = lowest;
        record->VertexSpan = highest - lowest + 1;
        return count;
    }

    private bool Matches(EnbTextureClass? texture0, EnbTextureClass? texture1, int checksum, uint shader,
        EnbMeshModelClass model, EnbMaterialDescription material, int polygon, int pass)
        => ReferenceEquals(material.GetTexture(polygon, pass, 0), texture0)
            && ReferenceEquals(material.GetTexture(polygon, pass, 1), texture1)
            && Checksum(VertexMaterialOf(model, polygon, pass)) == checksum
            && ShaderOf(model, polygon, pass) == shader;

    // 00947060 is read with the polygon's first vertex index (the per-polygon vertex material array is per vertex).
    private static object? VertexMaterialOf(EnbMeshModelClass model, int polygon, int pass)
        => model.CurrentMaterial.PolygonVertexMaterials[pass].IsNull ? model.CurrentMaterial.VertexMaterials[pass]
            : model.CurrentMaterial.GetVertexMaterial(model.PolygonIndices![polygon * 3], pass);

    // The add-model argument's byte F (00978B70): the N-patch flag of the model being added.
    private bool _nPatch;

    // 00978B70's byte F: the caps byte +0xDF on, 00959940 (EnbMeshModelClass.HasNormals: Bits & 0xE000 clear, else
    // 00948620) and model Bits 0x10000 (W3D attribute 0x20000000).
    private static bool NPatchFlag(EnbMeshModelClass model, EnbDX8Wrapper dx8, bool deviceCapsDF, uint dat00BB965C)
    {
        if (!deviceCapsDF || ((uint)model.Bits & 0x10000) == 0) return false;
        return EnbMeshModelClass.HasNormals(model, dx8, dat00BB965C);
    }

    // The pass's or the polygon's shader (00813880 / 009794A0 / 00946FD0), | 0x20000 when the model's N-patch flag is set.
    private uint ShaderOf(EnbMeshModelClass model, int polygon, int pass)
        => model.CurrentMaterial.GetShader(polygon, pass) | (_nPatch ? 0x20000u : 0u);

    // A vertex material is compared by its checksum +0x68; as 009794C0 / 00978FD0 do, a dirty one (+0x6C) first gets
    // 0092ED00's result stored in +0x68 and its dirty byte cleared. None counts as 0.
    internal static int Checksum(object? vertexMaterial)
    {
        if (vertexMaterial is null) return 0;
        var material = (EnbVertexMaterialClass)vertexMaterial;
        if (material.Dirty)
        {
            material.Checksum = material.ComputeChecksum();
            material.Dirty = false;
        }
        return (int)material.Checksum;
    }

    /// <summary>EnbFVFContainerReplaceModelTexture 00978170(model list, old, new, pass, stage). Nothing when old and new are the
    /// same. Else the pass's categories (+8 + pass*0x18) are walked from the head: one whose stage texture (+0xC + stage*4) is
    /// the old one marks the run found, and each range of the model's list +0x84 (walked from its head) that is on that category
    /// gets a target: 00977FA0's match, else a new category (00977510) with the two textures, the stage one replaced, the shader
    /// (009784D0: +0x14), the vertex material (+0x18) and the pass, linked after the first category of the pass whose texture 0
    /// is its texture 0 (009D1270), else at the tail (009D1160); the (category, target, record) move is put at the head of a
    /// local list (009D1040). The walk follows each node's next as it is after the step, and stops at the first category without
    /// the old texture once the run is found. Then each move from the local list's head: the range unlinked from its category as
    /// 00977830 does (the category unlinked from the container's pass lists when no range stays on it, the container queued for
    /// deletion when every pass list is then empty (009784B0), the category queued), then put at the head of the target's ranges
    /// (009D1040) with the target as its category; the move leaves the local list (009D13A0) and is deleted (vt+0(1)).</summary>
    public void ReplaceModelTexture(EnbMeshModelClass model, object? oldTexture, object? newTexture, int pass, int stage, EnbMeshRenderer renderer)
    {
        if (ReferenceEquals(oldTexture, newTexture)) return;
        var list = CategoryList(pass);
        EnbHeapMultiList moves; // on retail's stack too
        EnbHeapMultiList.Construct(&moves);
        StageMoves(list, &moves, model, oldTexture, newTexture, pass, stage);
        for (var node = moves.Sentinel.Next; node != &moves.Sentinel;)
        {
            var move = (EnbTextureMove*)node->Object;
            EnbTextureCategory.RemovePolygonRange(move->From, move->Range, renderer);
            EnbHeapMultiList.AddHead(&move->To->RangeRecords, &move->Range->Listed, true);
            move->Range->Category = move->To;
            node = node->Next;
            EnbHeapMultiList.Remove(&moves, &move->Listed);
            EnbHeapMultiListObject.Destruct(&move->Listed);
            EnbRetailHeap.FreeMemory(move);
        }
    }

    /// <summary>The 0x14-byte object 00978170 makes (AllocateMemory) for each range it moves: vtable 00B12C70, +4 the node chain,
    /// +8 the category it leaves, +0xC the one it goes to, +0x10 the range.</summary>
    private struct EnbTextureMove
    {
        public EnbHeapMultiListObject Listed;
        public EnbTextureCategory* From;
        public EnbTextureCategory* To;
        public EnbRangeRecord* Range;
    }

    // The first loop of 00978170.
    private void StageMoves(EnbHeapMultiList* list, EnbHeapMultiList* moves, EnbMeshModelClass model,
        object? oldTexture, object? newTexture, int pass, int stage)
    {
        bool found = false;
        for (var node = list->Sentinel.Next; node != &list->Sentinel; node = node->Next)
        {
            var category = EnbTextureCategory.Of(node);
            if (ReferenceEquals(category->Texture(stage), oldTexture))
            {
                found = true;
                if (!model.HasRangeRecords) continue;
                EnbHeapMultiListNode* end = &model.RangeRecords->Sentinel;
                for (var at = end->Next; at != end; at = at->Next)
                {
                    var range = EnbRangeRecord.Of(at);
                    if (range->Category != category) continue;
                    var target = FindReplacementCategory(newTexture, pass, stage, category);
                    if (target == null)
                    {
                        target = EnbTextureCategory.Create(this, stage == 0 ? newTexture : category->Texture(0),
                            stage == 1 ? newTexture : category->Texture(1), category->Shader, category->VertexMaterial, pass);
                        AddCategory(list, target);
                    }

                    var move = (EnbTextureMove*)EnbRetailHeap.AllocateMemory((uint)sizeof(EnbTextureMove));
                    *move = new EnbTextureMove { From = category, To = target, Range = range };
                    EnbHeapMultiList.AddHead(moves, &move->Listed, true);
                }
            }
            else if (found) break;
        }
    }

    /// <summary>00977FA0(new, pass, stage, category): the first category of the pass (from the head) whose stage texture
    /// is the new one, whose other stage texture is the category's, whose vertex material checksum (a dirty one
    /// recomputed first, this one's before the category's; none counts as 0) and shader (+0x14) equal the category's;
    /// else null.</summary>
    private EnbTextureCategory* FindReplacementCategory(object? newTexture, int pass, int stage, EnbTextureCategory* category)
    {
        var list = CategoryList(pass);
        for (var node = list->Sentinel.Next; node != &list->Sentinel; node = node->Next)
        {
            var candidate = EnbTextureCategory.Of(node);
            if (!ReferenceEquals(candidate->Texture(stage), newTexture)) continue;
            if (!ReferenceEquals(candidate->Texture(1 - stage), category->Texture(1 - stage))) continue;
            if (Checksum(candidate->VertexMaterial) == Checksum(category->VertexMaterial) && candidate->Shader == category->Shader)
                return candidate;
        }
        return null;
    }

    /// <summary>EnbFVFContainerDestroy 00977EC0: the shared IB (+0xD0) released and cleared; for each pass p &lt; +0xDC every
    /// category popped from +8 + p*0x18 (009D1430) and deleted (009775C0); the four frame lists (+0xB0 down to +0x68),
    /// then the four category lists (+0x50 down to +8), emptied (009D1430) and finished (009D0FE0); then 009D0F50 unlinks
    /// the container from every list it is on.</summary>
    protected void DestroyFvfContainer(EnbMeshRenderer renderer)
    {
        SharedIndexBuffer?.ReleaseRef();
        SharedIndexBuffer = null;
        for (int pass = 0; pass < PassCount; pass++)
        {
            EnbTextureCategory* category;
            while ((category = EnbTextureCategory.Pop(CategoryList(pass))) != null) EnbTextureCategory.Delete(category, renderer);
        }
        for (int pass = 3; pass >= 0; pass--) EnbHeapMultiList.Destruct(FrameList(pass));
        for (int pass = 3; pass >= 0; pass--) EnbHeapMultiList.Destruct(CategoryList(pass));
        EnbMultiListObject.UnlinkAll(this);
    }

}
