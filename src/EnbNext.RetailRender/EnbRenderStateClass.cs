using EnbNext.Assets;
namespace EnbNext.RetailRender;

/// <summary>The 0xC list node the RSL states derive from (vtable 00AE7D54): +4 the next node, +8 the previous one. The
/// owner's active list (+8..+0x20) is a chain of these between its two sentinel nodes (+0xC head, +0x18 tail).</summary>
public class EnbRenderStateNode
{
    /// <summary>+4: the next node.</summary>
    public EnbRenderStateNode? Next;
    /// <summary>+8: the previous node.</summary>
    public EnbRenderStateNode? Prev;

    /// <summary>The unlink retail inlines (004582E0, 00457E10, 00457E90, 00457D20): only when both links are set,
    /// next.+8 = prev, prev.+4 = next (Prev.Next = Next, Next.Prev = Prev), then both links 0.</summary>
    public void Unlink()
    {
        if (Next is not null && Prev is not null)
        {
            Prev.Next = Next;
            Next.Prev = Prev;
            Prev = null;
            Next = null;
        }
    }
}

/// <summary>What an RSL state's +0x10 points at: the RSL definition (0045BE40) for the states the factory makes, the
/// RSL render object for the clones 0045A750 makes. Both lay out +4 the singly linked state list (through state +0xC),
/// +8..+0x20 the active list (header +8, sentinels +0xC / +0x18) and +0x28 the definition the clones come from.</summary>
public interface IEnbRenderStateOwner
{
    /// <summary>+4: the head of the state list (linked through state +0xC; 00457F60 pushes at the head).</summary>
    EnbRenderStateClass? StateHead { get; set; }
    /// <summary>+0x18: the active list's tail sentinel; its +8 (the owner's +0x20) is the last active node.</summary>
    EnbRenderStateNode ActiveTail { get; }
    /// <summary>+0x28: the definition whose states 0045A750 clones (0 in a definition itself).</summary>
    EnbRenderStateListClass? Definition { get; }
}

/// <summary>The RSL state base (vtable 00AE7CF4, constructor 00457B60, copy constructor 00457BE0, destructor 00457D20 /
/// 00457BB0). +4 / +8 the active-list links (the node), +0xC the next state of the owner's list, +0x10 the owner, +0x14
/// a string (00457EE0), +0x18 the id, +0x1C the linked state's id (LINK), +0x20 the linked state (00458010), +0x24 a
/// string (00458540), +0x28 the RS_ flags (0045A530, plus 0x80 finished, 0x8000 the definition's sound).</summary>
public abstract class EnbRenderStateClass : EnbRenderStateNode
{
    /// <summary>RS_DELETE.</summary>
    public const uint RsDelete = 0x1;
    /// <summary>RS_ACTIVATE_NEXT.</summary>
    public const uint RsActivateNext = 0x8;
    /// <summary>RS_ENABLED; also the "active" bit 00457E10 sets and 004582E0 clears.</summary>
    public const uint RsEnabled = 0x10;
    /// <summary>RS_ACTIVATE_NEXT_ONCE (cleared by 004584B0).</summary>
    public const uint RsActivateNextOnce = 0x20;
    /// <summary>The bit 004584B0 sets when any of 0x6C is set.</summary>
    public const uint Finished = 0x80;
    /// <summary>RS_PRECACHED.</summary>
    public const uint RsPrecached = 0x100;
    /// <summary>RS_INSTANCE_DATA.</summary>
    public const uint RsInstanceData = 0x400;
    /// <summary>RS_REMOVE_PROTOTYPE.</summary>
    public const uint RsRemovePrototype = 0x800;
    /// <summary>RS_STATIONARY.</summary>
    public const uint RsStationary = 0x4000;
    /// <summary>The sound state's constructor bit (0045F390): the definition's sound never makes a sound (0045FB40).</summary>
    public const uint DefinitionSound = 0x8000;
    /// <summary>RS_STARTS_ENABLED.</summary>
    public const uint RsStartsEnabled = 0x10000;
    /// <summary>RS_DONT_STOP_SOUND.</summary>
    public const uint RsDontStopSound = 0x20000;
    /// <summary>RS_DONT_LOOP_SOUND.</summary>
    public const uint RsDontLoopSound = 0x40000;
    /// <summary>The flags 00457BE0 keeps in a copy.</summary>
    public const uint CopyMask = 0x6051F;

    /// <summary>+0xC: the next state of the owner's list.</summary>
    public EnbRenderStateClass? NextState;
    /// <summary>+0x10: the owner (the definition, or the RSL render object of a clone).</summary>
    public IEnbRenderStateOwner? Owner;
    /// <summary>+0x14: the string 00457EE0 sets (not copied by 00457BE0).</summary>
    public string? String14;
    /// <summary>+0x18: the state id (the section's ID, by default its STATE index).</summary>
    public int Id;
    /// <summary>+0x1C: the id of the linked state (LINK, -1 none).</summary>
    public int LinkId;
    /// <summary>+0x20: the linked state 00458010 found.</summary>
    public EnbRenderStateClass? Linked;
    /// <summary>+0x24: the string 00458540 sets (duplicated by 00457BE0).</summary>
    public string? String24;
    /// <summary>+0x28: the RS_ flags.</summary>
    public uint Flags;

    /// <summary>00457B60(id, link, flags): +4 / +8 / +0xC / +0x14 / +0x20 / +0x24 = 0, +0x10 owner, +0x18 id, +0x1C
    /// link, +0x28 flags.</summary>
    protected EnbRenderStateClass(IEnbRenderStateOwner? owner, int id, int linkId, uint flags)
    {
        Owner = owner;
        Next = null;
        Prev = null;
        NextState = null;
        String14 = null;
        Id = id;
        Linked = null;
        String24 = null;
        LinkId = linkId;
        Flags = flags;
    }

    /// <summary>00457BE0(source): the links, +0xC and +0x14 zero, +0x10 owner, +0x18 / +0x1C from the source, +0x20
    /// = 0, +0x28 = source flags &amp; 0x6051F, +0x24 a duplicate of the source's.</summary>
    protected EnbRenderStateClass(IEnbRenderStateOwner? owner, EnbRenderStateClass source)
    {
        Next = null;
        Prev = null;
        NextState = null;
        Owner = owner;
        String14 = null;
        Id = source.Id;
        LinkId = source.LinkId;
        Linked = null;
        String24 = null;
        Flags = source.Flags & CopyMask;
        String24 = source.String24;
    }

    /// <summary>vt+0 with 1 (00457BB0 over the destructor 00457D20): flags &amp;= ~0x10, unlinked from the active list,
    /// the next state destroyed through its vt+0 (so the whole chain after it goes), the strings +0x14 / +0x24 freed,
    /// then (as the node, vtable 00AE7D54) unlinked again.</summary>
    public virtual void Destroy()
    {
        Flags &= ~RsEnabled;
        Unlink();
        NextState?.Destroy();
        String14 = null;
        String24 = null;
        Unlink();
    }

    /// <summary>vt+4 (pure in the base, 009CCD10): a copy owned by the owner.</summary>
    public abstract EnbRenderStateClass Clone(IEnbRenderStateOwner owner);

    /// <summary>vt+8 = 00458590 (thunk 00412A67, RET 8): nothing in the base; the link state sets its link.</summary>
    public virtual void SetLink(EnbRslRenderObjClass host, int linkId) { }

    /// <summary>vt+0xC = 004585B0 (thunk 00401B9A): nothing in the base.</summary>
    public virtual void Stop() { }

    /// <summary>vt+0x10 = 004585D0 (thunk 00405FAB): true (MOV AL, 1). 0045A750 calls it before cloning.</summary>
    public virtual bool Prepare() => true;

    /// <summary>vt+0x14 (pure in the base, 009CCD10): the state starts on the host.</summary>
    public abstract void Activate(EnbRslRenderObjClass host);

    /// <summary>vt+0x18 = 004582E0 (thunk 00403C74, RET 4): <see cref="DeactivateInList"/>.</summary>
    public virtual void Deactivate(EnbRslRenderObjClass host) => DeactivateInList();

    /// <summary>vt+0x1C = 00458330 (thunk 004060F5, RET 4): nothing in the base; the bone state runs its activation body
    /// on the host.</summary>
    public virtual void Slot1C(EnbRslRenderObjClass host) { }

    /// <summary>vt+0x20 = 004585F0 (thunk 00412BCA): the state's render object; 0 in the base (XOR EAX, EAX).</summary>
    public virtual EnbRenderObjClass? GetRenderObj() => null;

    /// <summary>vt+0x24 = 004582C0 (thunk 004119B4, RET 8): nothing in the base; the object state hands (value,
    /// recursive) to its render object's Set_User_Data.</summary>
    public virtual void SetUserData(object? value, bool recursive) { }

    /// <summary>vt+0x28 = 00458610 (thunk 00402A5E, RET 8): nothing in the base; the effect pass pushes its pass.</summary>
    public virtual void PushRenderPass(object? first, ref EnbRenderInfoClass rinfo) { }

    /// <summary>vt+0x2C = 00458630 (thunk 00404C9B, RET 8): nothing in the base; the effect pass pops its pass.</summary>
    public virtual void PopRenderPass(object? first, ref EnbRenderInfoClass rinfo) { }

    /// <summary>vt+0x30 = 00458350 (thunk 004105F0, RET 8): nothing in the base; the per-frame update of the sound and
    /// anim states.</summary>
    public virtual void Update(EnbRslRenderObjClass host, float time) { }

    /// <summary>vt+0x34 = 00458650 (thunk 00408D1E, RET 4): nothing in the base; 004584B0 starts the next state with
    /// the time left.</summary>
    public virtual void Start(float time) { }

    /// <summary>vt+0x38 = 00458670 (thunk 0041298B): nothing in the base; the anim state adds its combo data to the
    /// host's animation combo (00462180).</summary>
    public virtual void AddAnimation(EnbRslRenderObjClass host) { }

    /// <summary>vt+0x3C = 00458690 (thunk 00416CE3): nothing in the base; the anim state's 0045A010.</summary>
    public virtual void TriggerNext() { }

    /// <summary>vt+0x40 = 004586B0 (thunk 00408EAE, RET 8): nothing in the base (two arguments).</summary>
    public virtual void Slot40(float scale, ReadOnlySpan<float> hsv) { }

    /// <summary>vt+0x44 = 004586D0 (thunk 00418D9A): nothing in the base; the anim state's fade out 00459A30.</summary>
    public virtual void FadeOut(float time) { }

    /// <summary>vt+0x48 = 004586F0 (thunk 0040FFFB): nothing in the base; the anim state's fade in 00459AA0.</summary>
    public virtual void FadeIn(float time) { }

    /// <summary>00457E10 (thunk 0040320B): flags |= 0x10; the owner's last active node (owner +0x20, read first);
    /// unlinked; then linked after that node (Prev = it, Next = its next, its next's Prev = this, its Next = this).</summary>
    public void ActivateInList()
    {
        Flags |= RsEnabled;
        EnbRenderStateNode last = Owner!.ActiveTail.Prev!;
        Unlink();
        Prev = last;
        Next = last.Next;
        if (last.Next is not null) last.Next.Prev = this;
        last.Next = this;
    }

    /// <summary>004582E0 / 00457E90: flags &amp;= ~0x10, unlinked from the active list.</summary>
    public void DeactivateInList()
    {
        Flags &= ~RsEnabled;
        Unlink();
    }

    /// <summary>00457F60: the chain after this state first (recursively), then this state pushed at the head of the
    /// owner's list (+0xC = owner +4, owner +4 = this).</summary>
    public void PushInto(IEnbRenderStateOwner owner)
    {
        NextState?.PushInto(owner);
        NextState = owner.StateHead;
        owner.StateHead = this;
    }

    /// <summary>00457EE0(text): the old +0x14 freed, +0x14 a copy of the text.</summary>
    public void SetString14(string text) => String14 = text;

    /// <summary>00458540(text): the old +0x24 freed; +0x24 a duplicate of the text, or 0 for none.</summary>
    public void SetString24(string? text) => String24 = text;

    /// <summary>00458010: with a link (+0x1C not -1), +0x20 = 0045A750(link).</summary>
    public void ResolveLink()
    {
        if (LinkId != -1) Linked = EnbRenderStateLists.FindState(Owner!, LinkId);
    }

    /// <summary>004584B0(host, time, next): any of 0x6C -> flags |= 0x80; any of 0x2A (low byte) -> the host's 00460710
    /// (this, 0x32); 0x01 -> host +0x8C |= 1; any of 0x28 -> flags &amp;= ~0x20 and, with a next state, its vt+0x34(time)
    /// then the host's 00460440(next, 0x32).</summary>
    public void Finish(EnbRslRenderObjClass host, float time, EnbRenderStateClass? next)
    {
        if ((Flags & 0x6C) != 0) Flags |= Finished;
        if ((Flags & 0x2A) != 0) host.DeactivateState(this, 0x32);
        if ((Flags & RsDelete) != 0) host.SceneFlags |= 1;
        if ((Flags & 0x28) != 0)
        {
            Flags &= ~RsActivateNextOnce;
            if (next is not null)
            {
                next.Start(time);
                host.ActivateState(next, 0x32);
            }
        }
    }
}

/// <summary>The RSL list functions over an owner.</summary>
public static class EnbRenderStateLists
{
    /// <summary>0045A720(id) (thiscall, RET 4): the owner's own list (+4 through +0xC) only, the first state whose id
    /// (+0x18) is id; none -&gt; null (no -1 test: a state of id -1 is found).</summary>
    public static EnbRenderStateClass? FindOwnState(IEnbRenderStateOwner owner, int id)
    {
        for (var state = owner.StateHead; state is not null; state = state.NextState)
            if (state.Id == id) return state;
        return null;
    }

    /// <summary>0045A750(id): -1 finds nothing; the owner's list (+4 through +0xC) first; else, with a definition (+0x28), its
    /// state of that id: vt+0x10, a clone for the owner (vt+4), pushed into the owner's list (00457F60).</summary>
    public static EnbRenderStateClass? FindState(IEnbRenderStateOwner owner, int id)
    {
        if (id == -1) return null;
        for (var state = owner.StateHead; state is not null; state = state.NextState)
            if (state.Id == id) return state;
        if (owner.Definition is { } definition)
        {
            for (var state = definition.StateHead; state is not null; state = state.NextState)
            {
                if (state.Id != id) continue;
                state.Prepare();
                var clone = state.Clone(owner);
                clone.PushInto(owner);
                return clone;
            }
        }
        return null;
    }

    /// <summary>0045A530(ini, section): the RS_ flags through 009CB860 (default false): RS_DELETE 1, RS_DEACTIVATE 2,
    /// RS_STOP 4, RS_ACTIVATE_NEXT 8, RS_ENABLED 0x10, RS_REMOVE_PROTOTYPE 0x800, RS_PRECACHED 0x100, RS_INSTANCE_DATA
    /// 0x400, RS_ACTIVATE_NEXT_ONCE 0x20, RS_STOP_ONCE 0x40, RS_STATIONARY 0x4000, RS_STARTS_ENABLED 0x10000,
    /// RS_DONT_STOP_SOUND 0x20000, RS_DONT_LOOP_SOUND 0x40000.</summary>
    public static uint ReadFlags(EnbRetailIniDocument ini, string section)
    {
        uint flags = EnbRetailIni.GetBool(ini, section, "RS_DELETE", false) ? 1u : 0u;
        if (EnbRetailIni.GetBool(ini, section, "RS_DEACTIVATE", false)) flags |= 2;
        if (EnbRetailIni.GetBool(ini, section, "RS_STOP", false)) flags |= 4;
        if (EnbRetailIni.GetBool(ini, section, "RS_ACTIVATE_NEXT", false)) flags |= 8;
        if (EnbRetailIni.GetBool(ini, section, "RS_ENABLED", false)) flags |= 0x10;
        if (EnbRetailIni.GetBool(ini, section, "RS_REMOVE_PROTOTYPE", false)) flags |= 0x800;
        if (EnbRetailIni.GetBool(ini, section, "RS_PRECACHED", false)) flags |= 0x100;
        if (EnbRetailIni.GetBool(ini, section, "RS_INSTANCE_DATA", false)) flags |= 0x400;
        if (EnbRetailIni.GetBool(ini, section, "RS_ACTIVATE_NEXT_ONCE", false)) flags |= 0x20;
        if (EnbRetailIni.GetBool(ini, section, "RS_STOP_ONCE", false)) flags |= 0x40;
        if (EnbRetailIni.GetBool(ini, section, "RS_STATIONARY", false)) flags |= 0x4000;
        if (EnbRetailIni.GetBool(ini, section, "RS_STARTS_ENABLED", false)) flags |= 0x10000;
        if (EnbRetailIni.GetBool(ini, section, "RS_DONT_STOP_SOUND", false)) flags |= 0x20000;
        if (EnbRetailIni.GetBool(ini, section, "RS_DONT_LOOP_SOUND", false)) flags |= 0x40000;
        return flags;
    }
}
