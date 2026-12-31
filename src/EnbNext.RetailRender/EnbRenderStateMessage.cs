namespace EnbNext.RetailRender;

/// <summary>The RSL message state (0x30, vtable 00AE8050; made by 0045B1E0 -> 0045D840, copied by 0045D900 -> 0045D8C0,
/// destroyed by 0045D890 / 0045D990): +0x2C the MESSAGE number. Its vt+0x14 (0045D9B0, thunk 00401410) hands
/// (this, message) to the host's vt+0x1D8.</summary>
public class EnbRenderStateMessage : EnbRenderStateClass
{
    /// <summary>+0x2C: the MESSAGE number.</summary>
    public int Message;

    /// <summary>0045D840(id, link, flags, message): 00457B60, then +0x2C = message.</summary>
    public EnbRenderStateMessage(IEnbRenderStateOwner? owner, int id, int linkId, uint flags, int message)
        : base(owner, id, linkId, flags) => Message = message;

    /// <summary>0045D8C0(source): 00457BE0, then +0x2C = the source's.</summary>
    protected EnbRenderStateMessage(IEnbRenderStateOwner? owner, EnbRenderStateMessage source)
        : base(owner, source) => Message = source.Message;

    /// <summary>0045B1E0(definition, id, link, flags, message): a new 0x30 state (0045D840) pushed into the
    /// definition's list (00457F60).</summary>
    public static EnbRenderStateMessage Create(IEnbRenderStateOwner definition, int id, int linkId, uint flags, int message)
    {
        var state = new EnbRenderStateMessage(definition, id, linkId, flags, message);
        state.PushInto(definition);
        return state;
    }

    /// <summary>vt+4 = 0045D900 (thunk 0040CDBA): a new 0x30 copy (00457BE0, +0x2C copied).</summary>
    public override EnbRenderStateClass Clone(IEnbRenderStateOwner owner) => new EnbRenderStateMessage(owner, this);

    /// <summary>vt+0x14 = 0045D9B0 (thunk 00401410): host vt+0x1D8(this, +0x2C).</summary>
    public override void Activate(EnbRslRenderObjClass host) => host.PostStateMessage(this, Message);
}
