using EnbNext.Assets;
namespace EnbNext.RetailRender;

/// <summary>The RSL object state (0x44, vtable 00AE8138; made by 0045AB20 -> 0045AA80 -> 0045E5F0, copied by 0045EB70 ->
/// 0045E9F0, destroyed by 0045E850 / 0045EC00): +0x2C the OBJECT name, +0x30 its render object, +0x34 DURATION, +0x38
/// the time run, +0x3C the NEXT state's id, +0x40 that state (0045A7E0). Flags 0x100 (RS_PRECACHED) and 0x200 (the
/// render object is made) are the mutable ones (00458370 sets, 004583C0 clears, mask 0x300).</summary>
public class EnbRenderStateObject : EnbRenderStateClass
{
    /// <summary>The flag 00458370(9) sets once the render object is made.</summary>
    public const uint ObjectMade = 0x200;

    /// <summary>+0x2C: the OBJECT name.</summary>
    public string? ObjectName;
    /// <summary>+0x30: the render object.</summary>
    public EnbRenderObjClass? RenderObj;
    /// <summary>+0x34: DURATION.</summary>
    public float Duration;
    /// <summary>+0x38: the time run since the activation.</summary>
    public float Elapsed;
    /// <summary>+0x3C: the NEXT state's id.</summary>
    public int NextId;
    /// <summary>+0x40: the NEXT state, found on the first need.</summary>
    public EnbRenderStateClass? NextStateFound;

    /// <summary>0045E5F0(id, link, flags, name, next, duration): 00457B60; +0x2C / +0x30 / +0x38 / +0x40 = 0, +0x34 duration, +0x3C
    /// next; +0x2C a duplicate of the name. Not RS_PRECACHED: +0x30 = 0. RS_PRECACHED with a name: +0x30 = the asset manager's
    /// vt+0x14 (Create_Render_Obj) of it; when made: a 0x10001 object gets vt+0x1C4(+0x24), RS_REMOVE_PROTOTYPE removes the
    /// prototype (0091EDE0), flags |= 0x200, and the model marking 0045E550 runs over it.</summary>
    public EnbRenderStateObject(IEnbRenderStateOwner? owner, int id, int linkId, uint flags, string? name, int nextId, float duration)
        : base(owner, id, linkId, flags)
    {
        ObjectName = null;
        RenderObj = null;
        Duration = duration;
        Elapsed = 0f;
        NextId = nextId;
        NextStateFound = null;
        ObjectName = name;
        if ((Flags & RsPrecached) == 0)
        {
            RenderObj = null;
            return;
        }
        if (ObjectName is null) return;
        var assets = EnbW3DAssetManager.Instance!;
        RenderObj = assets.CreateRenderObj(ObjectName);
        if (RenderObj is null) return;
        if (RenderObj.GetClassId() == 0x10001) ((EnbRslRenderObjClass)RenderObj).SetInitString(String24);
        if ((Flags & RsRemovePrototype) != 0) assets.RemovePrototype(ObjectName);
        Flags |= ObjectMade;
        MarkModels(RenderObj);
    }

    /// <summary>0045E9F0(source): 00457BE0; +0x2C / +0x30 / +0x38 / +0x40 = 0, +0x34 / +0x3C the source's; +0x2C a
    /// duplicate. Not RS_PRECACHED, or RS_INSTANCE_DATA: +0x30 = the source's vt+0x20 with a reference (none: done
    /// without 0x200). Else the source's vt+0x20 (none: +0x30 = 0, done) cloned (vt+8), a 0x10001 clone getting
    /// vt+0x1C4(+0x24). Then flags |= 0x200.</summary>
    protected EnbRenderStateObject(IEnbRenderStateOwner? owner, EnbRenderStateObject source) : base(owner, source)
    {
        ObjectName = null;
        RenderObj = null;
        Duration = source.Duration;
        Elapsed = 0f;
        NextId = source.NextId;
        NextStateFound = null;
        ObjectName = source.ObjectName;
        if ((Flags & RsPrecached) == 0 || (Flags & RsInstanceData) != 0)
        {
            var shared = source.GetRenderObj();
            RenderObj = shared;
            if (shared is null) return;
            shared.RefCount++;
        }
        else
        {
            var prototype = source.GetRenderObj();
            if (prototype is null)
            {
                RenderObj = null;
                return;
            }
            RenderObj = prototype.Clone();
            if (RenderObj.GetClassId() == 0x10001) ((EnbRslRenderObjClass)RenderObj).SetInitString(String24);
        }
        Flags |= ObjectMade;
    }

    /// <summary>0045AB20(definition, ini, section, id): no OBJECT (00B70FA0, IniGetString "" / 0x104, length 0) makes
    /// nothing. Else the RS_ flags (0045A530); FILE (00B70F98; null when empty), handed to the asset manager's vt+8
    /// (Load_3D_Assets) with RS_PRECACHED; NEXT (00B70FC0, -1); LINK (00B70FC8, -1); INITSTR (00B710F4, 009CB1A0);
    /// DURATION (00B70FDC, 009CA770, 0.0); the state (0045AA80: 0045E5F0, pushed with 00457F60); then FILE through
    /// 00457EE0 and INITSTR through 00458540.</summary>
    public static EnbRenderStateObject? Create(EnbRenderStateListClass definition, EnbRetailIniDocument ini, string section, int id)
    {
        string name = EnbRetailIni.GetString(ini, section, "OBJECT", "", 0x104);
        if (name.Length <= 0) return null;
        uint flags = EnbRenderStateLists.ReadFlags(ini, section);
        string file = EnbRetailIni.GetString(ini, section, "FILE", "", 0x104);
        string? fileName = file.Length != 0 ? file : null;
        if ((flags & RsPrecached) != 0) EnbW3DAssetManager.Instance!.Load3DAssets(fileName!);
        int next = EnbRetailIni.GetInt(ini, section, "NEXT", -1);
        int link = EnbRetailIni.GetInt(ini, section, "LINK", -1);
        string? init = EnbRetailIni.GetAllocatedString(ini, section, "INITSTR");
        float duration = EnbRetailIni.GetFloat(ini, section, "DURATION", 0f);
        var state = new EnbRenderStateObject(definition, id, link, flags, name, next, duration);
        state.PushInto(definition);
        if (fileName is not null) state.SetString14(fileName);
        if (init is not null) state.SetString24(init);
        return state;
    }

    /// <summary>0045E550 (and its inline copies in 0045E5F0 / 0045EF80): a mesh (Class_ID 0) marks its model (0093EDB0,
    /// +0x8C) with 0x1000 in +0x18; then every sub-object (vt+0x60 count, vt+0x64 from the last down) the same through
    /// 0040719E, and its reference (vt+0x64 adds one) released, with no null test (asm 0045E584..0045E5BC).</summary>
    public static void MarkModels(EnbRenderObjClass obj)
    {
        if (obj.GetClassId() == 0 && obj is EnbMeshClass { Model: { } model }) model.Bits |= (EnbMeshModelBits)0x1000;
        for (int i = obj.GetNumSubObjects(); i != 0;)
        {
            i--;
            var sub = obj.GetSubObject(i)!;
            MarkModels(sub);
            sub.ReleaseRef();
        }
    }

    /// <summary>vt+0 = 0045E850 over 0045EC00: +0x30 released, +0x2C freed, then the base destructor.</summary>
    public override void Destroy()
    {
        if (RenderObj is not null) RenderObj.ReleaseRef();
        ObjectName = null;
        base.Destroy();
    }

    /// <summary>vt+4 = 0045EB70 (thunk 004029AA).</summary>
    public override EnbRenderStateClass Clone(IEnbRenderStateOwner owner) => new EnbRenderStateObject(owner, this);

    /// <summary>vt+0xC = 0045EF10 (thunk 0040E9C1): with 0x200 and a render object, when the owner has a definition (a
    /// clone) or the state has a file (+0x14) and a name: the render object released, +0x30 = 0, flags &amp;= ~0x200.</summary>
    public override void Stop()
    {
        if ((Flags & ObjectMade) != 0 && RenderObj is not null && (Owner!.Definition is not null || (String14 is not null && ObjectName is not null)))
        {
            RenderObj.ReleaseRef();
            RenderObj = null;
            Flags &= ~ObjectMade;
        }
    }

    /// <summary>vt+0x10 = 0045EF80 (thunk 0041379B): made already (0x200): true. A clone (the owner has a definition): +0x30 = the
    /// definition's state of this id (0045A7E0) vt+0x20, then 004583C0(8) (flags &amp;= ~0x100). Retail does not count that object
    /// (raw 0045F00C), yet 0045EDC0 and the destructor release it, so after a Stop the definition's own reference goes and its
    /// models with it; here the clone counts it. The definition's own state: +0x30 = Create_Render_Obj(+0x2C); none -> with a file
    /// (+0x14) Load_3D_Assets (vt+8) and Create_Render_Obj again; still none -> a null render object 00941330("NULL"); a 0x10001
    /// object gets vt+0x1C4(+0x24); RS_REMOVE_PROTOTYPE -> 0091EDE0; 00458370(9) (flags |= 0x200); the model marking.</summary>
    public override bool Prepare()
    {
        if ((Flags & ObjectMade) != 0) return true;
        if (Owner!.Definition is { } definition)
        {
            var state = EnbRenderStateLists.FindState(definition, Id)!;
            var shared = state.GetRenderObj();
            // With RS_INSTANCE_DATA the object stays in +0x30 and is asked for again: one count for it. Else +0x30 is the clone of the
            // question before (0x200 is never set again after a Stop): retail forgets it, here it is released.
            if (!ReferenceEquals(RenderObj, shared))
            {
                shared?.AddRef();
                RenderObj?.ReleaseRef();
            }
            RenderObj = shared;
            Flags &= ~RsPrecached;
            return true;
        }
        var assets = EnbW3DAssetManager.Instance!;
        RenderObj = assets.CreateRenderObj(ObjectName!);
        if (RenderObj is null)
        {
            if (String14 is not null)
            {
                assets.Load3DAssets(String14);
                RenderObj = assets.CreateRenderObj(ObjectName!);
            }
            RenderObj ??= new EnbNullRenderObjClass("NULL");
        }
        if (RenderObj.GetClassId() == 0x10001) ((EnbRslRenderObjClass)RenderObj).SetInitString(String24);
        if ((Flags & RsRemovePrototype) != 0) assets.RemovePrototype(ObjectName);
        Flags |= ObjectMade;
        MarkModels(RenderObj);
        return true;
    }

    /// <summary>vt+0x14 = 0045EE50 (thunk 0040223E): 00457E10; the render object (vt+0x20) shown (vt+0x184(0)) and its
    /// vt+0xA0; the host's vt+0x1CC(this, render object); 00460BC0(host); +0x38 = 0.</summary>
    public override void Activate(EnbRslRenderObjClass host)
    {
        ActivateInList();
        var obj = GetRenderObj();
        if (obj is not null)
        {
            obj.SetHidden(false);
            obj.SetAnimation();
        }
        host.SetStateObject(this, obj);
        host.InvalidateModelBounds();
        Elapsed = 0f;
    }

    /// <summary>vt+0x18 = 0045EED0 (thunk 004023B5): 00457E90; the render object (vt+0x20) hidden (vt+0x184(1)).</summary>
    public override void Deactivate(EnbRslRenderObjClass host)
    {
        DeactivateInList();
        GetRenderObj()?.SetHidden(true);
    }

    /// <summary>vt+0x20 = 0045EDC0 (thunk 00402658): vt+0x10; neither RS_PRECACHED nor RS_INSTANCE_DATA: the render object (none: 0) replaced by its
    /// clone (vt+8), the old one released, 00458370(8) (flags |= 0x100). Returns +0x30.</summary>
    public override EnbRenderObjClass? GetRenderObj()
    {
        Prepare();
        if ((Flags & RsPrecached) == 0 && (Flags & RsInstanceData) == 0)
        {
            var old = RenderObj;
            if (old is null) return null;
            RenderObj = old.Clone();
            old.ReleaseRef();
            Flags |= RsPrecached;
        }
        return RenderObj;
    }

    /// <summary>vt+0x24 = 0045EC90 (thunk 004012F8): with RS_PRECACHED and a render object, its vt+0x14C(value,
    /// recursive).</summary>
    public override void SetUserData(object? value, bool recursive)
    {
        if ((Flags & RsPrecached) != 0 && RenderObj is not null) RenderObj.SetUserData(value, recursive);
    }

    /// <summary>vt+0x30 = 0045ECD0 (thunk 00416C4D): +0x38 += time; with any of 7 (RS_DELETE / RS_DEACTIVATE / RS_STOP)
    /// and DURATION below it: the NEXT state (+0x40, found through 0045A7E0 the first time), then 004584B0(host,
    /// +0x38 - DURATION, it).</summary>
    public override void Update(EnbRslRenderObjClass host, float time)
    {
        time += Elapsed;
        Elapsed = time;
        if ((Flags & 7) != 0 && Duration < time)
        {
            float duration = Duration;
            NextStateFound ??= EnbRenderStateLists.FindState(Owner!, NextId);
            Finish(host, time - duration, NextStateFound);
        }
    }

    /// <summary>vt+0x40 = 0045F280 (thunk 0040F65A; RET 8)(scale, hsv): the asset manager's (DAT_00BFAEE0) vt+0x78
    /// 0048B220(+0x2C, scale, hsv); none: the "newrobj" assert (line 0x1A0, reported only) and a null render object
    /// 00941330("NULL") (00B6F588). The new one referenced, the old +0x30 released, +0x30 = the new one, which is
    /// released once (the creation reference).</summary>
    public override void Slot40(float scale, ReadOnlySpan<float> hsv)
    {
        var assets = (EnbGameAssetManager)EnbW3DAssetManager.Instance!;
        var made = assets.CreateRenderObj(ObjectName!, scale, hsv) ?? new EnbNullRenderObjClass("NULL");
        made.AddRef();
        RenderObj?.ReleaseRef();
        RenderObj = made;
        made.ReleaseRef();
    }
}
