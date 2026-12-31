namespace EnbNext.RetailRender;

/// <summary>Functions over a render object tree of retail's shared ro_functions file (00B724F0) that the gadgets' flash uses.
/// 00496110 (the emissive colour) is EnbEffectMaterials in the engine.</summary>
public static class EnbRenderObjFunctions
{
    /// <summary>00496620(obj) (cdecl; thunk 004068E8): none: false. A mesh (Class_ID 0): its model its own (00940300), pass
    /// 0's shader (w &amp; 0xFFFF7F3F) | 0x4020 (00497350), true; without a model false. Any other: its parts (vt+0x60, vt+0x64), true when one
    /// of them was.</summary>
    public static bool MakeFirstPassAdditive(EnbRenderObjClass? obj)
    {
        if (obj is null) return false;
        if (obj.GetClassId() == 0)
        {
            var mesh = (EnbMeshClass)obj;
            EnbRenderObjectInstanceLocal.EnsureUniqueModelData(mesh, false);
            var model = EnbRenderObjectInstanceLocal.GetModel(mesh);
            if (model is null) return false;
            var description = model.CurrentMaterial;
            description.SetShader(description.Shaders[0] & 0xFFFF7F3F | 0x4020, 0);
            model.ReleaseRef();
            return true;
        }
        int count = obj.GetNumSubObjects();
        bool any = false;
        for (int i = 0; i < count; i++)
        {
            var part = obj.GetSubObject(i);
            if (MakeFirstPassAdditive(part)) any = true;
            part?.ReleaseRef();
        }
        return any;
    }

    /// <summary>00497240(obj, on) (cdecl; thunk 00418CE1; decompile): the bit 0x10000 (from the file's attribute 0x20000000: patches where the device has them) of the model of a mesh, and of
    /// all the meshes among its parts. The model is not made its own first.</summary>
    public static void SetPatched(EnbRenderObjClass? obj, bool on)
    {
        if (obj is null) return;
        if (obj.GetClassId() == 0)
        {
            var model = ((EnbMeshClass)obj).Model!;
            if (on) model.Bits |= (EnbMeshModelBits)0x10000;
            else model.Bits &= ~(EnbMeshModelBits)0x10000;
            return;
        }
        int count = obj.GetNumSubObjects();
        for (int i = 0; i < count; i++)
        {
            var part = obj.GetSubObject(i);
            SetPatched(part, on);
            part?.ReleaseRef();
        }
    }

    /// <summary>004960C0(obj, index) (cdecl; thunk 00403FC6): the texture of the object's material info (vt+0x148), not counted; none
    /// without an object or an info. The index is not checked, so an info without textures reads through no block, as in
    /// retail.</summary>
    public static EnbTextureClass? GetTexture(EnbRenderObjClass? obj, int index)
    {
        if (obj is null) return null;
        var info = obj.GetMaterialInfo();
        if (info.IsNull) return null;
        var texture = info.Textures[index];
        info.ReleaseRef();
        return texture;
    }

    /// <summary>00496960(obj, x, y, layer) (cdecl; thunk 0040EBD8): the ray from the layer's camera through the point of the screen hits the object
    /// or a part of it (009671B0, with a result of its own on the stack). Without an object false; a layer without a scene ("!layer.Peek_Scene"
    /// 00B72548, line 0x13F) or without a camera (00B7252C, line 0x140) is reported, false.</summary>
    public static bool IsUnderScreenPoint(EnbRenderObjClass? obj, float x, float y, IEnbSceneClass? scene, EnbCameraClass? camera)
    {
        if (obj is null) return false;
        if (scene is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B72548, 0x00B724F0, 0x13F);
            return false;
        }
        if (camera is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7252C, 0x00B724F0, 0x140);
            return false;
        }
        var ray = new EnbIntersectionClass();
        return ray.IntersectScreenPointHierarchy(x, y, camera, obj) is not null;
    }

    /// <summary>AdjustWidgetAndChildrenRenderDepth 004967F0(obj, offset, like) (cdecl; thunk 0040C6F8): the static sort level of
    /// <paramref name="like"/> (this object without one), or the lowest of its parts' (32 without any), plus the offset. In 1..31: the object
    /// gets it (vt+0x16C) and the parts it too, one lower when the object keeps a level of its own; true. An empty part of
    /// <paramref name="like"/> is reported ("!sub_obj" 00B72520, line 0x126).</summary>
    public static bool AdjustSortLevel(EnbRenderObjClass? obj, int offset, EnbRenderObjClass? like)
    {
        if (obj is null) return false;
        like ??= obj;
        int level = like.GetStaticSortLevel();
        if (level == 0)
        {
            level = 0x20;
            int parts = like.GetNumSubObjects();
            for (int i = 0; i < parts; i++)
            {
                var part = like.GetSubObject(i);
                if (part is null)
                {
                    EnbRetailReport.ReportFailIfTriggered(0x00B72520, 0x00B724F0, 0x126);
                    continue;
                }
                int own = part.GetStaticSortLevel();
                if (own != 0 && own < level) level = own;
                part.ReleaseRef();
            }
        }
        level += offset;
        if (level is <= 0 or >= 0x20) return false;
        obj.SetStaticSortLevel(level);
        if (obj.GetStaticSortLevel() == level) level--;
        SetPartsSortLevel(obj, level, true);
        return true;
    }

    /// <summary>00496730(obj, level, partsLower) (cdecl; thunk 00409872; raw): the object, then its parts. With
    /// <paramref name="partsLower"/> the parts get one less when the object keeps the level and it is not 0; without it they all get the
    /// same.</summary>
    public static void SetSortLevel(EnbRenderObjClass? obj, int level, bool partsLower)
    {
        if (obj is null) return;
        obj.SetStaticSortLevel(level);
        if (partsLower && level != 0 && obj.GetStaticSortLevel() == level) level--;
        SetPartsSortLevel(obj, level, partsLower);
    }

    private static void SetPartsSortLevel(EnbRenderObjClass obj, int level, bool partsLower)
    {
        int count = obj.GetNumSubObjects();
        for (int i = 0; i < count; i++)
        {
            var part = obj.GetSubObject(i);
            if (part is null) continue;
            SetSortLevel(part, level, partsLower);
            part.ReleaseRef();
        }
    }
}
