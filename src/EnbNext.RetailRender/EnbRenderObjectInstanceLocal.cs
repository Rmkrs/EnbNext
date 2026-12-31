namespace EnbNext.RetailRender;

/// <summary>RenderObjectMakeResourcesInstanceLocal 00496AE0 (thunk 0040C545) and the model flag walk 00940FE0, with the mesh
/// and material steps they call: RenderObjectEnsureUniqueModelData 00940300, MarkRenderMaterialInstanceLocal 0092EB20,
/// the model getter 0093EDB0 and CloneRenderModelVectorArrays 009596E0.</summary>
public static class EnbRenderObjectInstanceLocal
{
    /// <summary>DAT_00BBAEF8: the next vertex-material instance id (1 in the image).</summary>
    public static uint NextMaterialInstanceId = 1;

    /// <summary>00496AE0(obj, cloneArrays): null -> nothing. Class_ID (vt+0xC) 0 (mesh): 00940300(obj, false); the material
    /// info (vt+0x148, referenced) and for each of its vertex materials (+0xC array, +0x18 count) 0092EB20; the info
    /// released; with cloneArrays the model (0093EDB0, referenced) gets 009596E0 and is released. Any other class: for
    /// i &lt; vt+0x60 the sub-object vt+0x64(i) (referenced) recursively with the same flag, then released.</summary>
    public static void MakeResourcesInstanceLocal(EnbRenderObjClass? obj, bool cloneArrays)
    {
        if (obj is null) return;
        if (obj.GetClassId() == 0)
        {
            var mesh = (EnbMeshClass)obj;
            EnsureUniqueModelData(mesh, false);
            var info = GetMaterialInfo(mesh);
            int count = info.VertexMaterials.Count;
            for (int i = 0; i < count; i++) MarkMaterialInstanceLocal(info.VertexMaterials[i]);
            info.ReleaseRef();
            if (cloneArrays)
            {
                var model = GetModel(mesh);
                CloneVectorArrays(model!);
                model?.ReleaseRef();
            }
            return;
        }
        int n = obj.GetNumSubObjects();
        for (int i = 0; i < n; i++)
        {
            var sub = obj.GetSubObject(i);
            MakeResourcesInstanceLocal(sub, cloneArrays);
            sub?.ReleaseRef();
        }
    }

    /// <summary>RefreshRenderObjectMaterialsRecursive 00939750(obj, makeLocal) (cdecl). Class_ID (vt+0xC) 0: the material info
    /// (vt+0x148 0093ED80, referenced); null -> nothing. The vertex materials (+0xC array, +0x18 count) are searched in order, each
    /// over its eight mappers (+0x20..+0x3C); at the first set mapper whose vt+0x10 (Is_Time_Variant) is true: with makeLocal,
    /// 00940300(obj, 0) and 0092EB20 on each vertex material of the same info (the count read again); then every set mapper of
    /// every vertex material gets vt+0x18 (Reset; it reads the sync time DAT_00BFAE3C itself, which the port passes as the
    /// wrapper's TextureClock); the info is released and the call returns. No time-variant mapper: retail returns with the info
    /// still referenced (raw 009397B7 -> 00939876); nothing points at it once the model is gone, so it is released here. Any other
    /// class: for i below vt+0x60 the sub-object vt+0x64(i); a set one is walked with the same flag and released.</summary>
    public static void RefreshMaterialsRecursive(EnbRenderObjClass obj, bool makeLocal)
    {
        if (obj.GetClassId() == 0)
        {
            var mesh = (EnbMeshClass)obj;
            var info = mesh.GetMaterialInfo();
            if (info.IsNull) return;
            int count = info.VertexMaterials.Count;
            for (int i = 0; i < count; i++)
            {
                var mappers = info.VertexMaterials[i].Mappers;
                for (int j = 0; j < 8; j++)
                {
                    if (mappers[j] is not { } mapper || !mapper.IsTimeVariant()) continue;
                    if (makeLocal)
                    {
                        EnsureUniqueModelData(mesh, false);
                        int n = info.VertexMaterials.Count;
                        for (int k = 0; k < n; k++) MarkMaterialInstanceLocal(info.VertexMaterials[k]);
                    }
                    int total = info.VertexMaterials.Count;
                    for (int k = 0; k < total; k++)
                    {
                        var stage = info.VertexMaterials[k].Mappers;
                        for (int s = 0; s < 8; s++) stage[s]?.Reset(EnbTextureMapperClass.ConstructionTime());
                    }
                    info.ReleaseRef();
                    return;
                }
            }
            info.ReleaseRef();
            return;
        }
        int subs = obj.GetNumSubObjects();
        for (int i = 0; i < subs; i++)
        {
            var sub = obj.GetSubObject(i);
            if (sub is null) continue;
            RefreshMaterialsRecursive(sub, makeLocal);
            sub.ReleaseRef();
        }
    }

    /// <summary>00940FE0(obj, bits, set): Class_ID (vt+0xC) 0: the model (+0x8C) referenced, its +0x18 word |= bits when
    /// set else &amp;= ~bits, released. Any other class: each sub-object (vt+0x60 / vt+0x64, referenced) recursively, then
    /// released.</summary>
    public static void SetModelBits(EnbRenderObjClass obj, uint bits, bool set)
    {
        if (obj.GetClassId() == 0)
        {
            var model = ((EnbMeshClass)obj).Model!;
            model.AddRef();
            if (set) model.Bits |= (EnbMeshModelBits)bits; else model.Bits &= ~(EnbMeshModelBits)bits;
            model.ReleaseRef();
            return;
        }
        int n = obj.GetNumSubObjects();
        for (int i = 0; i < n; i++)
        {
            var sub = obj.GetSubObject(i);
            if (sub is null) continue;
            SetModelBits(sub, bits, set);
            sub.ReleaseRef();
        }
    }

    /// <summary>RenderObjectEnsureUniqueModelData 00940300(mesh, force): when the model's (+0x8C) reference count is not 1 or
    /// force: a new 0xA4 model copied from it (ConstructRenderModelFromCopy 00958440) is referenced, the old model released
    /// (vt+0 at 0), the copy stored and released again (its count 1).</summary>
    public static void EnsureUniqueModelData(EnbMeshClass mesh, bool force)
    {
        if (mesh.Model!.RefCount == 1 && !force) return;
        var copy = EnbMeshModelClass.ConstructFromCopy(mesh.Model);
        copy.AddRef();
        mesh.Model?.ReleaseRef();
        mesh.Model = copy;
        copy.ReleaseRef();
    }

    /// <summary>The mesh's vt+0x148 (Get_Material_Info): the model's material info (+0x80), referenced.</summary>
    public static EnbMaterialInfoClass GetMaterialInfo(EnbMeshClass mesh)
    {
        var info = mesh.Model!.MaterialInfo;
        info.AddRef();
        return info;
    }

    /// <summary>0093EDB0: the model (+0x8C), referenced when not null.</summary>
    public static EnbMeshModelClass? GetModel(EnbMeshClass mesh)
    {
        mesh.Model?.AddRef();
        return mesh.Model;
    }

    /// <summary>MarkRenderMaterialInstanceLocal 0092EB20: byte +0x6C = 1; +0x64 = DAT_00BBAEF8, which is incremented.</summary>
    public static void MarkMaterialInstanceLocal(EnbVertexMaterialClass material)
    {
        material.Dirty = true;
        material.Reserved64 = NextMaterialInstanceId++;
    }

    /// <summary>CloneRenderModelVectorArrays 009596E0: the position array (+0x30) and then the normal array (+0x34) each
    /// replaced by a new 0x10 array object (vtable 00AEA230) holding a copy of its count (+0xC) 12-byte entries.</summary>
    public static void CloneVectorArrays(EnbMeshModelClass model)
    {
        MakeOwn(ref model.Positions);
        MakeOwn(ref model.Normals);
    }

    private static void MakeOwn(ref EnbShareBuffer<System.Numerics.Vector3> slot)
    {
        var copy = slot.Copy();
        slot.ReleaseRef();
        slot = copy;
    }
}
