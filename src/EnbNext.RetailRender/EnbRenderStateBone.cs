using EnbNext.Assets;
namespace EnbNext.RetailRender;

/// <summary>The RSL bone state (0x4C, vtable 00AE7D58; made by 0045BC30 -> 0045BAB0 -> 00458710, copied by 00458970,
/// destroyed by 004587E0 / 00458A60): the object state (0045E5F0) with +0x44 the BONE name and +0x48 the MESSAGE. It
/// shares the object state's slots but vt+0, vt+4, vt+0x14, vt+0x18 and vt+0x1C.</summary>
public sealed class EnbRenderStateBone : EnbRenderStateObject
{
    /// <summary>+0x44: the BONE name (0 when none or empty).</summary>
    public string? BoneName;
    /// <summary>+0x48: the MESSAGE.</summary>
    public int Message;

    /// <summary>00458710(id, link, flags, name, next, duration, bone, message): 0045E5F0; +0x48 = message; +0x44 a
    /// duplicate of the bone name when it is set and not empty, else 0.</summary>
    public EnbRenderStateBone(IEnbRenderStateOwner? owner, int id, int linkId, uint flags, string? name, int nextId, float duration, string? bone, int message)
        : base(owner, id, linkId, flags, name, nextId, duration)
    {
        Message = message;
        BoneName = bone is { Length: > 0 } ? bone : null;
    }

    /// <summary>00458970's copy: 0045E9F0; +0x44 a duplicate of the source's when set and not empty, else 0; +0x48 the
    /// source's.</summary>
    private EnbRenderStateBone(IEnbRenderStateOwner? owner, EnbRenderStateBone source) : base(owner, source)
    {
        BoneName = source.BoneName is { Length: > 0 } ? source.BoneName : null;
        Message = source.Message;
    }

    /// <summary>0045BC30(definition, ini, section, id): BONE (00B70FB8, IniGetString), LINK (-1), the RS_ flags, OBJECT,
    /// MESSAGE (0), NEXT (-1), DURATION (0.0), INITSTR (009CB1A0), FILE; with an OBJECT: FILE, handed to the asset
    /// manager's vt+8 with RS_ACTIVATE_NEXT (8); without one, no name and no file. 0045BAB0 (0x4C, 00458710, pushed with
    /// 00457F60), then 00457EE0 with the file and 00458540 with INITSTR.</summary>
    public static EnbRenderStateBone CreateBone(EnbRenderStateListClass definition, EnbRetailIniDocument ini, string section, int id)
    {
        string bone = EnbRetailIni.GetString(ini, section, "BONE", "", 0x104);
        int link = EnbRetailIni.GetInt(ini, section, "LINK", -1);
        uint flags = EnbRenderStateLists.ReadFlags(ini, section);
        string obj = EnbRetailIni.GetString(ini, section, "OBJECT", "", 0x104);
        int message = EnbRetailIni.GetInt(ini, section, "MESSAGE", 0);
        int next = EnbRetailIni.GetInt(ini, section, "NEXT", -1);
        float duration = EnbRetailIni.GetFloat(ini, section, "DURATION", 0f);
        string? init = EnbRetailIni.GetAllocatedString(ini, section, "INITSTR");
        string? file = null, name = null;
        if (obj.Length >= 1)
        {
            file = EnbRetailIni.GetString(ini, section, "FILE", "", 0x104);
            if ((flags & RsActivateNext) != 0) EnbW3DAssetManager.Instance!.Load3DAssets(file);
            name = obj;
        }
        var state = new EnbRenderStateBone(definition, id, link, flags, name, next, duration, bone.Length < 1 ? null : bone, message);
        state.PushInto(definition);
        state.String14 = file;
        if (init is not null) state.SetString24(init);
        return state;
    }

    /// <summary>vt+0 = 004587E0 over 00458A60: +0x44 freed, then the object state's destructor.</summary>
    public override void Destroy()
    {
        BoneName = null;
        base.Destroy();
    }

    /// <summary>vt+4 = 00458970 (thunk 00413A2A).</summary>
    public override EnbRenderStateClass Clone(IEnbRenderStateOwner owner) => new EnbRenderStateBone(owner, this);

    /// <summary>vt+0x14 = 00458B20 (thunk 00406023): 00457E10; the render object (vt+0x20) shown (vt+0x184(0)); the
    /// host's vt+0x1D0(this, bone, object, message).</summary>
    public override void Activate(EnbRslRenderObjClass host)
    {
        ActivateInList();
        var obj = GetRenderObj();
        obj?.SetHidden(false);
        host.AttachStateToBone(this, BoneName, obj, Message);
    }

    /// <summary>vt+0x18 = 00458B70 (thunk 0040FA56): 00457E90; with a render object (vt+0x20): hidden (vt+0x184(1))
    /// and the host's 00461D60(object, bone).</summary>
    public override void Deactivate(EnbRslRenderObjClass host)
    {
        DeactivateInList();
        var obj = GetRenderObj();
        if (obj is null) return;
        obj.SetHidden(true);
        host.DetachFromBone(obj, BoneName);
    }

    /// <summary>vt+0x1C = 00458BC0 (thunk 00417B6B): the body of vt+0x14.</summary>
    public override void Slot1C(EnbRslRenderObjClass host)
    {
        ActivateInList();
        var obj = GetRenderObj();
        obj?.SetHidden(false);
        host.AttachStateToBone(this, BoneName, obj, Message);
    }
}
