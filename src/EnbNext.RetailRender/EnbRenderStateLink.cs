namespace EnbNext.RetailRender;

/// <summary>The RSL link state (0x2C, vtable 00AE7ED4; made by 0045B300 -> 0045A090, copied by 0045A130, destroyed by
/// 0045A0D0 / 0045A1B0): it forwards to the state its LINK names (+0x1C / +0x20).</summary>
public sealed class EnbRenderStateLink : EnbRenderStateClass
{
    /// <summary>0045A090(id, link, flags): 00457B60.</summary>
    public EnbRenderStateLink(IEnbRenderStateOwner? owner, int id, int linkId, uint flags) : base(owner, id, linkId, flags) { }

    private EnbRenderStateLink(IEnbRenderStateOwner? owner, EnbRenderStateLink source) : base(owner, source) { }

    /// <summary>0045B300(definition, id, link, flags): a new 0x2C state (0045A090) pushed into the definition's list
    /// (00457F60).</summary>
    public static EnbRenderStateLink Create(IEnbRenderStateOwner definition, int id, int linkId, uint flags)
    {
        var state = new EnbRenderStateLink(definition, id, linkId, flags);
        state.PushInto(definition);
        return state;
    }

    /// <summary>vt+4 = 0045A130 (thunk 004039B3): a new 0x2C copy (00457BE0).</summary>
    public override EnbRenderStateClass Clone(IEnbRenderStateOwner owner) => new EnbRenderStateLink(owner, this);

    /// <summary>vt+8 = 0045A1D0 (thunk 00408553): a different link: while this state is on (0x10) and the linked one
    /// is too, the linked one's vt+0x18(host); +0x1C = link, +0x20 = 0, 00458010; then with a linked state: this off
    /// and it on -> its vt+0x18(host); this on and it off -> its vt+0x14(host).</summary>
    public override void SetLink(EnbRslRenderObjClass host, int linkId)
    {
        if (LinkId == linkId) return;
        if ((Flags & RsEnabled) != 0 && Linked is not null && (Linked.Flags & RsEnabled) != 0)
            Linked.Deactivate(host);
        LinkId = linkId;
        Linked = null;
        ResolveLink();
        var linked = Linked;
        if (linked is null) return;
        if ((Flags & RsEnabled) == 0)
        {
            if ((linked.Flags & RsEnabled) != 0) linked.Deactivate(host);
        }
        else if ((linked.Flags & RsEnabled) == 0)
        {
            linked.Activate(host);
        }
    }

    /// <summary>vt+0x14 = 0045A290 (thunk 0040320B): 00457E10.</summary>
    public override void Activate(EnbRslRenderObjClass host) => ActivateInList();

    /// <summary>vt+0x20 = 0045A270 (thunk 0040EA25): the linked state's vt+0x20 (a tail jump), 0 without one.</summary>
    public override EnbRenderObjClass? GetRenderObj() => Linked?.GetRenderObj();
}
