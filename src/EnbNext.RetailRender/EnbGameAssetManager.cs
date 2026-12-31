using EnbNext.RetailMath;

namespace EnbNext.RetailRender;

/// <summary>The game's asset manager, ENBAssetManager (vtable 00AEA5C8, constructor 0048B070: 0091C2C0 then the vtable):
/// retail's DAT_00BFAEE0 holds one. Against the base vtable 00B10A84 it replaces vt+0 (0048B0A0, the destructor: the
/// vtable written back, the base destructor 0091C530, FreeMemory with the flag; nothing to do in .NET), vt+0x10
/// Free_Assets (0048F2C0), vt+0x14 Create_Render_Obj (0048B0F0), vt+0x38 (0048F1A0) and vt+0x78 (0048B220); vt+0x10 and
/// vt+0x38 are ported in the base type, as the one asset manager the wall had before. The profiler scopes (DAT_00C40488)
/// are not ported.</summary>
public class EnbGameAssetManager : EnbW3DAssetManager
{
    /// <summary>0048B070: the base constructor 0091C2C0, then the vtable 00AEA5C8.</summary>
    public EnbGameAssetManager() { }

    private static readonly byte[] PlanetNamePrefix = "plt"u8.ToArray(); // 00B71EEC

    /// <summary>vt+0x14 Create_Render_Obj 0048B0F0 (thunk 00418B6A): the base's 0091D4B0; a made object gets Post_Process
    /// 0048E9D0, then its name (vt+0x10) is read and, when the caps byte DAT_00C006A0 +0xDC (hardware T&amp;L) is 0 and
    /// the name starts with "plt" (_strnicmp 00A3EE70(name, "plt", 3) == 0: the C-locale path folds 'A'..'Z' to lower
    /// case on both sides), 0048E620 takes the planet textures out.</summary>
    public override EnbRenderObjClass? CreateRenderObj(ReadOnlySpan<char> name)
    {
        var obj = base.CreateRenderObj(name);
        if (obj is null) return null;
        PostProcessAndStrip(obj, "0048B0F0");
        return obj;
    }

    // The tail 0048B0F0 and both paths of 0048B220 share: Post_Process 0048E9D0, the name (vt+0x10), and 0048E620 when the
    // caps byte +0xDC is 0 and the name starts with the 3 bytes at 00B71EEC.
    private void PostProcessAndStrip(EnbRenderObjClass obj, string function)
    {
        PostProcess(obj);
        string? objName = obj.GetName();
        var caps = Dx8!.Caps!;
        if (!caps.HardwareTnL && Strnicmp(objName, PlanetNamePrefix) == 0) RemovePlanetTextureObjects(obj);
    }

    /// <summary>vt+0x78 = 0048B220 (thunk 004101D1; slot 00AEA640 of the vtable 00AEA5C8)(name, scale, hsv): scaling when
    /// |scale - 1.0f (00AEA588)| (the difference stored as a float, its sign bit cleared) is above 0.01f (00AEA58C);
    /// shifting when |hsv[0] - 00BE34C0| is above 1.0f (00AEA590), else |hsv[1] - 00BE34C4| above 0.01f (00AEA594), else
    /// |hsv[2] - 00BE34C8| above 0.01f (00AEA598) (00BE34C0..C8 is zeroed by 0048AEA0; FCOMP with TEST AH, 0x41: an
    /// unordered difference is not above). Neither: the base Create_Render_Obj 0091D4B0(name). Else the name copied to a
    /// 0x100-byte buffer and lowered (00A27F25), the key sprintf "#%s!%gH%gS%gV%g" (00B71F40) with the scale and the three
    /// shifts as doubles; 0091D4B0(key) found: Post_Process 0048E9D0, then 0048E620 when the caps byte +0xDC is 0 and its
    /// name starts with "plt" (00B71EEC); returned. Not found: 0091D4B0(name), null gives null; Class_ID 0 -> 0048BCF0,
    /// 0x19 -> 0048BE60 on each sub-object (vt+0x60 / vt+0x64, released); scaling -> vt+0x164; shifting -> the colour shift
    /// of its Class_ID (EnbAssetVariants.ShiftByClass); the post-process as above; a 0x10 prototype (vtable 00AEA5A0) on
    /// the key (duplicated) and the object (reference + 1), the creation reference dropped, 0091ECA0 adds the prototype,
    /// and its Create (vt+0xC) is returned. The profiler scope "ENBAssetManager::Post_Process" (00B71EF0, behind 00C40488)
    /// is not ported.</summary>
    public EnbRenderObjClass? CreateRenderObj(ReadOnlySpan<char> name, float scale, ReadOnlySpan<float> hsv)
    {
        bool scaling = Math.Abs(scale - 1f) > 0.01f;
        bool shifting = Math.Abs(hsv[0] - ShiftOrigin[0]) > 1f || Math.Abs(hsv[1] - ShiftOrigin[1]) > 0.01f
            || Math.Abs(hsv[2] - ShiftOrigin[2]) > 0.01f;
        if (!scaling && !shifting) return base.CreateRenderObj(name);
        Span<char> suffix = stackalloc char[0xA0];
        suffix[0] = '!';
        int n = 1 + EnbCrtFloatFormat.FormatG(scale, suffix[1..]);
        n += WriteShift(suffix[n..], hsv);
        Span<char> frame = stackalloc char[KeyFrameSize];
        var key = FrameKey(frame, name, suffix[..n]);
        var cached = base.CreateRenderObj(key);
        if (cached is not null)
        {
            PostProcessAndStrip(cached, "0048B220");
            return cached;
        }
        var made = base.CreateRenderObj(name);
        if (made is null) return null;
        int classId = made.GetClassId();
        if (classId == 0) MakeUniqueMesh((EnbMeshClass)made, scaling, shifting);
        else if (classId == 0x19)
        {
            int count = made.GetNumSubObjects();
            for (int i = 0; i < count; i++)
            {
                var sub = made.GetSubObject(i);
                MakeUnique(sub!, scaling, shifting);
                sub?.ReleaseRef();
            }
        }
        if (scaling) made.Scale(scale);
        if (shifting) EnbAssetVariants.ShiftByClass(this, made, made.GetClassId(), hsv);
        PostProcessAndStrip(made, "0048B220");
        var prototype = new EnbVariantPrototype(key.ToString(), made);
        made.ReleaseRef();
        AddPrototype(prototype);
        return MakeObject(prototype);
    }

    /// <summary>00BE34C0..00BE34C8: the shift the thresholds of 0048B220 measure from, zeroed by its initializer 0048AEA0.</summary>
    private static readonly float[] ShiftOrigin = [0f, 0f, 0f];

    /// <summary>0048BCF0(mesh, scaling, shifting): RenderObjectEnsureUniqueModelData 00940300(mesh, 0); the model
    /// (0093EDB0, referenced); shifting: each vertex material of the material info (vt+0x148, released after) marked
    /// instance-local (0092EB20), then the model's colour arrays 0 and 1 made unique (00959890 -> 009473F0); scaling:
    /// CloneRenderModelVectorArrays 009596E0 on the model; the model released.</summary>
    public static void MakeUniqueMesh(EnbMeshClass mesh, bool scaling, bool shifting)
    {
        EnbRenderObjectInstanceLocal.EnsureUniqueModelData(mesh, false);
        var model = EnbRenderObjectInstanceLocal.GetModel(mesh);
        if (shifting)
        {
            var info = mesh.GetMaterialInfo()!;
            for (int i = 0; i < info.VertexMaterials.Count; i++)
                EnbRenderObjectInstanceLocal.MarkMaterialInstanceLocal(info.VertexMaterials[i]);
            info.ReleaseRef();
            model!.CurrentMaterial.MakeColourArrayUnique(0);
            model.CurrentMaterial.MakeColourArrayUnique(1);
        }
        if (scaling) EnbRenderObjectInstanceLocal.CloneVectorArrays(model!);
        model?.ReleaseRef();
    }

    /// <summary>0048BE60(obj, scaling, shifting): Class_ID 0 -> 0048BCF0; 0x19 -> itself on each sub-object (vt+0x60 /
    /// vt+0x64, released); any other nothing.</summary>
    public static void MakeUnique(EnbRenderObjClass obj, bool scaling, bool shifting)
    {
        int classId = obj.GetClassId();
        if (classId == 0) MakeUniqueMesh((EnbMeshClass)obj, scaling, shifting);
        else if (classId == 0x19)
        {
            int count = obj.GetNumSubObjects();
            for (int i = 0; i < count; i++)
            {
                var sub = obj.GetSubObject(i);
                MakeUnique(sub!, scaling, shifting);
                sub?.ReleaseRef();
            }
        }
    }

    /// <summary>Post_Process 0048E9D0: Class_ID (vt+0xC) 0 (a mesh): with more than 30 polygons (vt+0x20) and a model
    /// (+0x8C) that has no AABTree (+0x70) and no skin bit (+0x18 &amp; 0x400), Generate_Culling_Tree 00940D50
    /// (0092C910 on the model); then, not translucent (vt+0x198) and a collision type (vt+0x1A0) without 6: vt+0x1A4(0x10).
    /// Any other class: each sub-object (vt+0x60 / vt+0x64, referenced) post-processed and released.</summary>
    public static void PostProcess(EnbRenderObjClass obj)
    {
        if (obj.GetClassId() == 0)
        {
            if (obj.GetNumPolys() > 0x1E)
            {
                var model = ((EnbMeshClass)obj).Model!;
                if (model.AABTree is null && (model.Bits & EnbMeshModelBits.Skin) == 0) model.BuildAABTree();
            }
            if (!obj.IsTranslucent() && (obj.GetCollisionType() & 6) == 0) obj.SetCollisionType(0x10);
            return;
        }
        int count = obj.GetNumSubObjects();
        for (int i = 0; i < count; i++)
        {
            var sub = obj.GetSubObject(i);
            PostProcess(sub!);
            sub?.ReleaseRef();
        }
    }

    /// <summary>0048E620(obj): a Class_ID other than 0: each sub-object (vt+0x64, referenced) that this returns true for is kept
    /// in a vector (0048F3E0, no reference) and every sub-object released; then each kept one is removed (vt+0x6C);
    /// false. A mesh: its model (0093EDB0, referenced); for each pass of the current description (+0x7C, count +0x00)
    /// and stage 0..1, a texture (+0x74 + pass * 8 + stage * 4) whose name (+0x38, null as "") copied and lowered
    /// (_strlwr 00A27F25) starts with "plt_at" (6), "plt3505", "plt9601" or "plt9703" (7) ends the walk with true; the
    /// model released.</summary>
    public static bool RemovePlanetTextureObjects(EnbRenderObjClass obj)
    {
        if (obj.GetClassId() != 0)
        {
            int count = obj.GetNumSubObjects();
            var kept = new EnbStdVector<EnbRenderObjClass?>();
            for (int i = 0; i < count; i++)
            {
                var sub = obj.GetSubObject(i);
                if (RemovePlanetTextureObjects(sub!)) kept.PushBack(sub);
                sub?.ReleaseRef();
            }
            foreach (var sub in kept.AsSpan()) obj.RemoveSubObject(sub!);
            return false;
        }
        var model = ((EnbMeshClass)obj).Model!;
        model.AddRef();
        bool found = false;
        var description = model.CurrentMaterial;
        for (int pass = 0; pass < description.PassCount && !found; pass++)
        {
            for (int stage = 0; stage < 2; stage++)
            {
                var texture = description.Textures[pass * 2 + stage];
                if (texture is null) continue;
                var lowered = new EnbStringClass();
                lowered.ConstructManaged(texture.Name);
                lowered.ToLower();
                var text = lowered.Text;
                found = text.StartsWith("plt_at"u8) || text.StartsWith("plt3505"u8) || text.StartsWith("plt9601"u8)
                    || text.StartsWith("plt9703"u8);
                lowered.Free();
                if (found) break;
            }
        }
        model.ReleaseRef();
        return found;
    }

    /// <summary>The 0x10 prototype 0048B220 makes (vtable 00AEA5A0): +4 the chain, +8 the object (referenced), +0xC the
    /// key (duplicated).</summary>
    public sealed class EnbVariantPrototype : EnbPrototypeClass
    {
        private string? _key;
        private EnbRenderObjClass? _obj;

        public EnbVariantPrototype(string key, EnbRenderObjClass obj)
        {
            _key = key;
            _obj = obj;
            obj.AddRef();
        }

        /// <summary>vt+0x04 = 0048B010 (thunk 00405547): +0xC.</summary>
        public override string? GetName() => _key;
        /// <summary>vt+0x08 = 0048B030 (thunk 00417828): the object's Class_ID (vt+0xC).</summary>
        public override int GetClassId() => _obj!.GetClassId();
        /// <summary>vt+0x0C = 0048B050: the object's Clone (vt+8).</summary>
        public override EnbRenderObjClass Create() => _obj!.Clone();
        /// <summary>vt+0 = 0048AF50 (thunk 00411C70) -> 0048AF80: the key freed, the object released.</summary>
        public override void Destroy()
        {
            _key = null;
            _obj?.ReleaseRef();
        }
    }

    /// <summary>_strnicmp 00A3EE70(text, prefix, prefix length) in the C locale (DAT_00C411F0 0; 00A3EE93..): per byte,
    /// both 0-checked before the fold (a 0 in either ends the loop), 'A'..'Z' (0x41..0x5A) + 0x20 on each side, the first
    /// unequal pair gives -1 / 1 (unsigned); the count reached or a 0 compares the last pair. The name's end is its
    /// 0.</summary>
    public static int Strnicmp(string? text, ReadOnlySpan<byte> prefix)
    {
        int ah = 0, al = 0;
        for (int k = 0; k < prefix.Length; k++)
        {
            ah = k < text!.Length ? (byte)text[k] : 0;
            al = prefix[k];
            if (ah == 0 || al == 0) break;
            if (ah is >= 0x41 and <= 0x5A) ah += 0x20;
            if (al is >= 0x41 and <= 0x5A) al += 0x20;
            if (ah != al) break;
        }
        return ah == al ? 0 : ah < al ? -1 : 1;
    }
}
