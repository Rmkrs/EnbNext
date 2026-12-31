using EnbNext.RetailMath;
namespace EnbNext.RetailRender;

/// <summary>The mesh renderer owner at 00C07630: one object, made once by its client with the DX8 wrapper (retail's static
/// is a field of that client here). +0x1C is the visible-decal list (0097B0E0 pushes, Flush 0097AF40 walks).</summary>
public sealed unsafe class EnbMeshRenderer(EnbDX8Wrapper dx8)
{
    /// <summary>The DX8 wrapper the containers' buffers are made on.</summary>
    public EnbDX8Wrapper Dx8 { get; } = dx8;
    /// <summary>+0x08 (SimpleDynVecClass 00B12C2C): the rigid FVF groups, each a list (vtable 00B12C4C) of containers sharing
    /// one FVF.</summary>
    public readonly EnbSimpleDynVecClass<EnbMultiListClass<EnbRigidContainer>> FvfGroups = new();
    /// <summary>+0x18: the skin containers' list (vtable 00B12C4C), appended by 009D1160.</summary>
    public EnbMultiListClass<EnbSkinContainer> SkinContainers = new();
    /// <summary>EnbRegisteredMeshModels 00C07618: the registered models, added by 009D1160; 009D0FF0 finds one.</summary>
    public readonly EnbMultiListClass<EnbMeshModelClass> RegisteredModels = new();
    /// <summary>EnbTriangleSortingEnabled 00BB9644.</summary>
    public bool TriangleSorting;
    /// <summary>The device caps byte 00C006A0 +0xDF.</summary>
    public bool DeviceCapsDF;
    /// <summary>+0x1C: the head of the visible-decal list, linked through each decal mesh's +0x10.</summary>
    public EnbDecalMeshClass? VisibleDecals;

    /// <summary>0097B0E0(decal mesh) on 00C07630: decal +0x10 = +0x1C, +0x1C = decal (a push at the head).</summary>
    public void AddDecalToRenderList(EnbDecalMeshClass decals)
    {
        decals.NextVisible = VisibleDecals;
        VisibleDecals = decals;
    }

    /// <summary>DAT_00BB9645: the decal switch the rigid decal render 009B6DB0 reads; 1 in the data, no writer.</summary>
    public bool DecalsEnabled = true;


    /// <summary>EnbPendingTextureCategoryDeletes 00C07580: filled with 009D1160 (unique) by 00977830.</summary>
    public EnbHeapMultiList* PendingTextureCategoryDeletes => _pendingCategories.At(0);
    private readonly EnbStillLists _pendingCategories = new(1);
    /// <summary>EnbPendingFVFContainerDeletes 00C075D0: filled with 009D1160 (unique) by 00978170.</summary>
    public EnbMultiListClass<EnbFVFContainer> PendingFVFContainerDeletes = new();

    /// <summary>EnbMeshRendererDrainPendingDeletes 0097AB50: 00C07580 popped until empty, then 00C075D0 (009D1430 each),
    /// each object's vt+0(1): a texture category 009775C0 (EnbTextureCategoryDestroy 009775E0), a rigid container
    /// 00978950 (its VB, then EnbFVFContainerDestroy 00977EC0). A destroy can queue more
    /// (00977830, reached when range entries are deleted), which the same loops then take.</summary>
    public void DrainPendingDeletes()
    {
        EnbTextureCategory* category;
        while ((category = EnbTextureCategory.Pop(PendingTextureCategoryDeletes)) != null) EnbTextureCategory.Delete(category, this);
        while (PendingFVFContainerDeletes.PopFirst() is { } container) container.Destroy(this);
    }

    /// <summary>EnbMeshRendererInvalidate 0097B2D0, on 00C07630: the registered models (00C07618) popped (009D1430)
    /// while the first node's object is there; each FVF group's containers (+0x0C, count +0x14) popped and destroyed
    /// (vt+0 with 1) in list order, then the group list destroyed; the skin containers (+0x18) popped and destroyed,
    /// the list destroyed and +0x18 a new empty list (0x18, vtable 00B12C4C); the count +0x14 = 0 and, when the
    /// capacity / 4 is above 0, the vector's vt+4(0).</summary>
    public void Invalidate()
    {
        while (RegisteredModels.First is not null) RegisteredModels.PopFirst();
        for (int i = 0; i < FvfGroups.Count; i++)
        {
            var group = FvfGroups[i];
            while (group.PopFirst() is { } container) container.Destroy(this);
            group.Destruct();
        }
        while (SkinContainers.PopFirst() is { } skin) skin.Destroy(this);
        SkinContainers.Destruct();
        SkinContainers = new EnbMultiListClass<EnbSkinContainer>();
        FvfGroups.Reset(true);
    }

    /// <summary>0097AB00, the end of the device: Invalidate, then the two lists of what waits to be deleted.</summary>
    public void Shutdown()
    {
        Invalidate();
        DrainPendingDeletes();
    }

    /// <summary>DAT_00C07650 (+0x20): bss; its only reference in the image is Flush 0097AF40's read (refs, the static
    /// initializer 009770B0 writes +0x04..+0x1C only), so it stays 0.</summary>
    public int Dat00C07650;

    /// <summary>EnbMeshRendererFlush 0097AF40: when +0x20 equals the frames ended (00BFAE58), 0097B220 on each FVF
    /// group and then the skin list: every container's vt+0x0C(1) in list order. Every container of every FVF group
    /// (00940120 + the list walk), in list order, renders its work (vt+4), then every skin container (+0x18); render state
    /// 0x2F (z-bias) = 8 (0047F300), every decal mesh on +0x1C from the head through +0x10 renders (vt+0x08), +0x1C = 0,
    /// and 0x2F = 0; then every container of every FVF group draws its delayed passes (vt+0x18; the skin list is not
    /// walked); last 00924E20(0, 0) (stream 0 unbound) and 00924EC0(0, 0) (index buffer unbound). First
    /// (0097AF62..0097AF7B) it returns at once when +0x04 (00C07634, the camera WW3DRenderScene 00917C80 stores) is 0; the
    /// profiler scope around it (00C40488, 009EA930 / 009EAA50) is not ported.</summary>
    public void Flush()
    {
        if (EnbWW3D.CurrentCamera is null) return;
        if (Dat00C07650 == EnbWW3D.FrameCount)
        {
            for (int i = 0; i < FvfGroups.Count; i++)
                foreach (var container in FvfGroups[i])
                    container.Vt0C(1);
            foreach (var skin in SkinContainers) skin.Vt0C(1);
        }
        for (int i = 0; i < FvfGroups.Count; i++)
            foreach (var container in FvfGroups[i])
                try { container.Render(Dx8, TriangleSorting); }
                catch (Exception fault) { if (!LeavesOut(container, fault)) throw; }
        foreach (var skin in SkinContainers)
            try { skin.Render(Dx8, TriangleSorting); }
            catch (Exception fault) { if (!LeavesOut(skin, fault)) throw; }
        Dx8.SetRenderState(0x2F, 8);
        for (var decals = VisibleDecals; decals is not null; decals = decals.NextVisible)
            try { decals.Render(this); }
            catch (Exception fault) { if (!LeavesOut(decals, fault)) throw; }
        VisibleDecals = null;
        Dx8.SetRenderState(0x2F, 0);
        for (int i = 0; i < FvfGroups.Count; i++)
            foreach (var container in FvfGroups[i])
                try { container.RenderDelayedPasses(Dx8, TriangleSorting); }
                catch (Exception fault) { if (!LeavesOut(container, fault)) throw; }
        Dx8.SetVertexBuffer((EnbVertexBufferClass?)null, 0);
        Dx8.SetIndexBuffer((EnbIndexBufferClass?)null, 0);
    }

    /// <summary>Not in retail: asked when a container (or the decals of a mesh) throws in <see cref="Flush"/>, which draws the meshes of all objects together; true: the others are drawn without it. Without one the fault goes on.</summary>
    public Func<object, Exception, bool>? TakesFault;

    // It is emptied in any case. The next one sets its own buffers, materials and shader, as behind one that went well.
    private bool LeavesOut(object what, Exception fault)
    {
        (what as EnbFVFContainer)?.Empty();
        if (TakesFault?.Invoke(what, fault) == true) return true;
        Empty();
        return false;
    }

    /// <summary>Not in retail: nothing of this picture waits any more, for something threw out of it.</summary>
    public void Empty()
    {
        for (int i = 0; i < FvfGroups.Count; i++)
            foreach (var container in FvfGroups[i]) container.Empty();
        foreach (var skin in SkinContainers) skin.Empty();
        VisibleDecals = null;
        Dx8.SetRenderState(0x2F, 0);
        Dx8.SetVertexBuffer((EnbVertexBufferClass?)null, 0);
        Dx8.SetIndexBuffer((EnbIndexBufferClass?)null, 0);
    }

    /// <summary>EnbMeshRendererRegisterModel 0097AC10. The sort flag is Bits 0x10 with triangle sorting on and sort level
    /// (+0x1C) 0. A skinned model (Bits 0x400 and its vertex-influence array +0x40) goes to the first skin container (+0x18)
    /// with that sort flag (+0xE4) whose fit check (vt+0x10, 00979AC0) accepts it, else to a new one (0xF0) appended
    /// (009D1160), through its vt+8 (00979BC0); it is not listed as registered. A 0x400 model without the array takes the
    /// rigid path. A rigid model registered already is left; otherwise its FVF is
    /// computed (00978820) and it goes to the first group that is empty or whose first container has that FVF, else to a
    /// new group appended at the end. It is listed as registered when it has range records.</summary>
    public void RegisterModel(EnbMeshModelClass model)
    {
        if ((model.Bits & EnbMeshModelBits.Skin) != 0 && !model.VertexInfluences.IsNull)
        {
            bool sorting = (model.Bits & EnbMeshModelBits.Sort) != 0 && TriangleSorting && model.SortLevel == 0;
            foreach (var skin in SkinContainers)
                if (skin.Sorting == sorting && skin.CheckModelFits(model))
                {
                    skin.AddModel(model, Dx8, DeviceCapsDF, Dx8.PatchSegments);
                    return;
                }
            var made = new EnbSkinContainer(sorting);
            SkinContainers.AddTail(made);
            made.AddModel(model, Dx8, DeviceCapsDF, Dx8.PatchSegments);
            return;
        }
        if (RegisteredModels.Contains(model)) return;
        uint fvf = EnbMeshModelClass.ComputeFvf(model, TriangleSorting, Dx8, Dx8.PatchSegments);
        EnbMultiListClass<EnbRigidContainer>? group = null;
        for (int i = 0; i < FvfGroups.Count; i++)
        {
            var candidate = FvfGroups[i];
            if (candidate.First is not { } first || first.Fvf == fvf) { group = candidate; break; }
        }
        if (group is null)
        {
            group = new EnbMultiListClass<EnbRigidContainer>();
            FvfGroups.Add(group);
        }
        AddRigidModelToContainer(group, fvf, model);
        if (model.HasRangeRecords) RegisteredModels.AddTail(model);
    }

    /// <summary>EnbMeshRendererAddRigidModelToContainer 0097AE50. The model sorts when it has Bits 0x10, triangle sorting
    /// is on and its sort level (+0x1C) is 0. The first container of the group with that sort flag whose fit check
    /// (vt+0x10, 00978AF0) accepts the model takes it (vt+8, 00978B70); otherwise a new container (00977CF0) is appended
    /// to the group (009D1160) and takes it.</summary>
    public void AddRigidModelToContainer(EnbMultiListClass<EnbRigidContainer> group, uint fvf, EnbMeshModelClass model)
    {
        bool sorting = (model.Bits & EnbMeshModelBits.Sort) != 0 && TriangleSorting && model.SortLevel == 0;
        foreach (var container in group)
            if (container.Sorting == sorting && container.CheckModelFits(model))
            {
                container.AddModel(model, Dx8, DeviceCapsDF, Dx8.PatchSegments);
                return;
            }
        var made = new EnbRigidContainer(fvf, sorting);
        group.AddTail(made);
        made.AddModel(model, Dx8, DeviceCapsDF, Dx8.PatchSegments);
    }
}
