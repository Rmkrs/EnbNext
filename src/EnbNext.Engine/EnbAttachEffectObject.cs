using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The 0xF4 AttachEffect (vtable 00AFFE88; constructor 006E4750 over the source-object effect base 006E7540;
/// source "Client\eff_a..." at 00B92D94) effect class 10 (006EC570) makes: it puts a copy of its model on bones of its
/// source object's render object. Fields past the base: +0xD8 the std::vector of the copies it attached (allocator byte
/// +0xD8, begin +0xDC, end +0xE0, capacity +0xE4; 004740E0 inserts with a reference added), +0xE8 the model (a
/// reference added by the constructor), +0xEC the bone-name filter (DuplicateCString 009D05B0 of the constructor's last
/// argument) and +0xF0 its length (0 without one). +0x7C bit 9 HideAsOtherObjects, bit 10 ResetMappers. Its slots (/
/// b): vt+0 006E4940 (006E4A30 then FreeMemory with bit 0), vt+8 006E4BA0, vt+0x18 006E4BE0, vt+0x20 006E4CC0; vt+4
/// 006E7690, vt+0xC 006E6F10, vt+0x10 006E4880, vt+0x14 006E4860, vt+0x1C 006E7870, vt+0x24 006E78A0, vt+0x28 006E7770,
/// vt+0x2C 006E48A0 are the source-object base's.</summary>
public sealed class EnbAttachEffectObject : EnbEffectSourceObjectBase
{
    /// <summary>+0xD8: the copies attached, each holding a reference (retail's MSVC 6 vector, 004740E0's growth rule:
    /// count + max(count, n), n without storage). The allocator byte at +0xD8 006E4750 writes (the low byte of its
    /// cycle-time argument) is never read and is not kept.</summary>
    public readonly EnbStdVector<EnbRenderObjClass> Attached = new();

    /// <summary>+0xE8.</summary>
    public EnbRenderObjClass? Model { get; private set; }

    /// <summary>+0xEC: null when the constructor got none (the factory always passes its buffer, so "" there).</summary>
    public string? BoneFilter { get; private set; }

    /// <summary>The destructor 006E4A30 (fastcall; vt+0 006E4940 over it), in its order: the vtable 00AFFE88; +0xEC
    /// freed and 0 when set; +0xE8 released (+4 - 1, vt+0 at 0) and 0; each copy of the +0xDC..+0xE4 vector released and
    /// 0 in order, the storage freed, the three words 0; the source-object part (the +0xC4 chain, the +0x84 listener);
    /// 006E6930. +0xF0 keeps its value.</summary>
    protected internal override void Destruct()
    {
        BoneFilter = null;
        Model?.ReleaseRef();
        Model = null;
        var copies = Attached.AsWritableSpan();
        for (int i = 0; i < copies.Length; i++)
        {
            if (copies[i] is { } copy)
            {
                copy.ReleaseRef();
                copies[i] = null!;
            }
        }
        Attached.Tidy();
        DestructSourcePart();
        DestructBase();
    }

    /// <summary>+0xF0.</summary>
    public readonly int BoneFilterLength;

    /// <summary>006E4750(client, id, start, duration, cycle, &amp;robj, prefix) (thiscall, RET 0x1C), in its order:
    /// 006E7540 with the first five; the vector empty; +0xE8 = robj, its +4 + 1 when not null; +0xEC / +0xF0 = 0; the
    /// vtable 00AFFE88; +0xEC = DuplicateCString(prefix) (null for null), +0xF0 = its strlen (0 for null).</summary>
    public EnbAttachEffectObject(IEnbGameObjectClient? client, uint id, uint startTime, uint duration, uint cycleTime,
        EnbRenderObjClass? model, string? boneFilter)
        : base(client, id, startTime, duration, cycleTime)
    {
        Model = model;
        model?.AddRef();
        BoneFilter = boneFilter;
        BoneFilterLength = boneFilter?.Length ?? 0;
    }

    /// <summary>vt+8 006E4BA0(out) (thiscall, RET 8): the translation of the source transform (+0xA0, +0xB0, +0xC0).</summary>
    public System.Numerics.Vector3 GetPosition() => new(SourceTransform.M14, SourceTransform.M24, SourceTransform.M34);

    public override System.Numerics.Vector3 PlaceFor(System.Numerics.Vector3 p) => GetPosition();

    /// <summary>vt+0x18 006E4BE0 (fastcall; thunk 00418A52): 006E7850 (the source transform); +0x7C bit 10 (ResetMappers)
    /// -&gt; RefreshRenderObjectMaterialsRecursive 00939750(+0xE8, 0); with a source (+0x80): its render object (006F3BC0,
    /// a reference added, StorePointerResult 00412797), when there is one 006E4D00(this, &amp;it), then released.</summary>
    protected internal override void Activate()
    {
        base.Activate();
        if (((Flags >> 10) & 1) != 0)
            EnbRenderObjectInstanceLocal.RefreshMaterialsRecursive(Model!, false);
        if (Source is { } source)
        {
            var robj = source.RenderObject;
            robj?.AddRef();
            if (robj is not null)
                AttachToRenderObj(robj);
            robj?.ReleaseRef();
        }
    }

    /// <summary>vt+0x20 006E4CC0 (fastcall): each copy in [+0xDC, +0xE0) gets its vt+0x38 (Remove), the end re-read after
    /// each call.</summary>
    protected internal override void Deactivate()
    {
        for (int i = 0; i != Attached.Count; i++)
            Attached[i].RemoveFromScene();
    }

    /// <summary>006E4D00(this, &amp;robj) (thiscall). No robj: ReportFailIfTriggered("robj" 00B7200C, 00B92D94, 0x40),
    /// nothing. For each bone i below robj vt+0xA8 (Get_Num_Bones): with a filter (+0xEC), a bone whose name (vt+0xAC)
    /// differs from it over +0xF0 characters (00A3EE70, _strnicmp) is skipped. Otherwise new = the model's (+0xE8) vt+8
    /// (Clone); with +0x7C bit 9 and robj vt+0x74(i) (objects on the bone) above 0: first = vt+0x78(0, i), referenced;
    /// none -&gt; ReportFailIfTriggered("sub_obj" 00B72520, 00B92D94, 0x4D), new released and the whole call returns;
    /// first hidden (vt+0x180) -&gt; new vt+0x184(1) (Set_Hidden); first released. Then robj vt+0x84(new, i)
    /// (Add_Sub_Object_To_Bone), new inserted at +0xE0 (004740E0(+0xD8, end, 1, &amp;new): a reference added) and
    /// released. After the bones: n = robj vt+0x60 (taken now, so it counts the copies just added); each sub-object
    /// vt+0x64(j) (referenced) is walked the same way and released.</summary>
    public void AttachToRenderObj(EnbRenderObjClass? robj)
    {
        if (robj is null)
        {
            EnbClientGameObject.ReportFailIfTriggered?.Invoke(0x00B7200C, 0x00B92D94, 0x40);
            return;
        }
        int bones = robj.GetNumBones();
        for (int i = 0; i < bones; i++)
        {
            if (BoneFilter is not null && StrNICmp(BoneFilter, robj.GetBoneName(i)!, BoneFilterLength) != 0)
                continue;
            var copy = Model!.Clone();
            if ((Flags & 0x200) != 0 && robj.GetNumSubObjectsOnBone(i) > 0)
            {
                var first = robj.GetSubObjectOnBone(0, i);
                if (first is null)
                {
                    EnbClientGameObject.ReportFailIfTriggered?.Invoke(0x00B72520, 0x00B92D94, 0x4D);
                    copy.ReleaseRef();
                    return;
                }
                if (first.IsHidden()) copy.SetHidden(true);
                first.ReleaseRef();
            }
            robj.AddSubObjectToBone(copy, i);
            copy.AddRef();
            Attached.PushBack(copy);
            copy.ReleaseRef();
        }
        int count = robj.GetNumSubObjects();
        for (int j = 0; j < count; j++)
        {
            var sub = robj.GetSubObject(j);
            AttachToRenderObj(sub);
            sub?.ReleaseRef();
        }
    }

    /// <summary>Effect class 10 006EC570(ini, section, id, start, duration, cycle, client, scale, hsv) (cdecl), in its
    /// order: BaseAssetID (ConfigGetInteger, -1) -&gt; CreateClientBaseAssetRenderObject 006F5140(id, client, scale,
    /// hsv); none -&gt; ReportFailIfTriggered("!robj" 00B7200C, 00B92F90, 0x668) and null. Else BoneNamePrefix
    /// (00B937A8, IniGetString 009CAEA0, default "" 00BDA908, a 0xFE buffer), HideAsOtherObjects (00B93790) and
    /// ResetMappers (00B93418), each 009CB860 with false; ResetMappers -&gt; RenderObjectMakeResourcesInstanceLocal
    /// 00496AE0(robj, 0). AllocateMemory(0xF4), 006E4750(client, id, start, duration, cycle, &amp;robj, buffer); +0x7C
    /// bit 9 = HideAsOtherObjects, then bit 10 = ResetMappers; the creation reference of robj released.</summary>
    public static EnbAttachEffectObject? CreateFromDefinition(EnbIniClass ini, ReadOnlySpan<byte> section, uint id,
        uint startTime, uint duration, uint cycleTime, IEnbGameObjectClient? client, float scale, ReadOnlySpan<float> hsv)
    {
        int baseId = ini.GetInt(section, "BaseAssetID"u8, -1);
        var robj = EnbBaseAssetRenderObjectFactory.CreateClientBaseAssetRenderObject(baseId, client as IEnbBaseAssetClient, scale, hsv);
        if (robj is null)
        {
            EnbClientGameObject.ReportFailIfTriggered?.Invoke(0x00B7200C, 0x00B92F90, 0x668);
            return null;
        }
        Span<byte> prefix = stackalloc byte[0xFE];
        ini.GetString(section, "BoneNamePrefix"u8, ""u8, prefix);
        bool hide = ini.GetBool(section, "HideAsOtherObjects"u8, false);
        bool resetMappers = ini.GetBool(section, "ResetMappers"u8, false);
        if (resetMappers)
            EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(robj, false);
        var effect = new EnbAttachEffectObject(client, id, startTime, duration, cycleTime, robj,
            System.Text.Encoding.Latin1.GetString(prefix[..EnbIniClass.StrLen(prefix)]));
        effect.Flags = hide ? effect.Flags | 0x200u : effect.Flags & 0xFFFFFDFFu;
        effect.Flags = resetMappers ? effect.Flags | 0x400u : effect.Flags & 0xFFFFFBFFu;
        robj.ReleaseRef();
        return effect;
    }

    /// <summary>00A3EE70 (_strnicmp, the C-locale path: A..Z fold to a..z): 0 for a count of 0; else the first
    /// difference over at most count characters, stopping after a terminator.</summary>
    internal static int StrNICmp(string a, string b, int count)
    {
        if (count == 0) return 0;
        for (int k = 0; k < count; k++)
        {
            int ca = k < a.Length ? Fold(a[k]) : 0;
            int cb = k < b.Length ? Fold(b[k]) : 0;
            if (ca != cb) return ca - cb;
            if (ca == 0) return 0;
        }
        return 0;
    }

    private static int Fold(char c) => c >= 'A' && c <= 'Z' ? c + 0x20 : c;
}
