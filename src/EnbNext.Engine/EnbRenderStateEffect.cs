using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The 0xE4 RenderStateEffect (vtable 00B002D0; constructor 006F0200 over the source-object effect base 006E7540)
/// effect class 11 (006EC7D0) makes: on activation it drives one state of its source's RSL render object. Fields past the
/// base: +0xD8 the render state id, +0xDC the action (0 Activate, 1 Deactivate, 2 Linger, 3 Ramp, 4 ActivateNextStateOnce;
/// the names at 00B9381C / 00B9380C / 00B93804 / 00B937FC / 00B937E0), +0xE0 the action time in ms as a float. +0x7C bit 9
/// ForceReactivate. Its slots: vt+0 006F0290 (the destructor), vt+8 006F0380, vt+0x18 006F03C0, vt+0x20 the effect
/// base's 006E68E0 (a bare RET); vt+4 006E7690, vt+0xC 006E6F10, vt+0x10 006E4880, vt+0x14 006E4860, vt+0x1C 006E7870,
/// vt+0x24 006E78A0, vt+0x28 006E7770, vt+0x2C 006E48A0 are the source-object base's.</summary>
public sealed class EnbRenderStateEffect : EnbEffectSourceObjectBase
{
    /// <summary>The ActionType names, in 006EC7D0's stack list order (009CB2E0's index).</summary>
    public static readonly byte[][] ActionNames =
        ["Activate"u8.ToArray(), "Deactivate"u8.ToArray(), "Linger"u8.ToArray(), "Ramp"u8.ToArray(), "ActivateNextStateOnce"u8.ToArray()];

    /// <summary>+0xD8: the render state id (-1: none).</summary>
    public readonly int RenderStateId;

    /// <summary>+0xDC: the action (ActionNames' index; -1 when the INI named none).</summary>
    public readonly int ActionType;

    /// <summary>+0xE0: the action time.</summary>
    public readonly float ActionTime;

    /// <summary>006F0200(client, id, start, duration, cycle, stateId, action, ms) (thiscall, RET 0x20), in its order:
    /// 006E7540 with the first five; +0xDC = action; +0xD8 = stateId; the vtable 00B002D0; +0xE0 = FILD qword of (ms, 0)
    /// stored as float: the unsigned ms rounded once.</summary>
    public EnbRenderStateEffect(IEnbGameObjectClient? client, uint id, uint startTime, uint duration, uint cycleTime,
        int renderStateId, int actionType, uint actionTimeMs)
        : base(client, id, startTime, duration, cycleTime)
    {
        ActionType = actionType;
        RenderStateId = renderStateId;
        ActionTime = (float)(double)actionTimeMs;
    }

    /// <summary>vt+8 006F0380(out) (thiscall, RET 8): the translation of the source transform (+0xA0, +0xB0, +0xC0).</summary>
    public System.Numerics.Vector3 GetPosition() => new(SourceTransform.M14, SourceTransform.M24, SourceTransform.M34);

    public override System.Numerics.Vector3 PlaceFor(System.Numerics.Vector3 p) => GetPosition();

    /// <summary>vt+0x18 006F03C0 (fastcall), in the asm order: 006E7850; a source (+0x80), +0xD8 not negative, and the
    /// source's render object (006F3BC0, referenced) not null: its vt+0xC (Class_ID) 0x10001 -&gt; by +0xDC (above 4:
    /// nothing): 0 -&gt; 00460810(id) true with +0x7C bit 9 -&gt; 00460780(id); then 004604D0(id). 1 -&gt; 00460780(id). 2
    /// -&gt; 004605A0(id, +0xE0). 3 -&gt; as 0's first step, then 004605E0(id, +0xE0). 4 -&gt; 00460850(id). The render
    /// object released.</summary>
    protected internal override void Activate()
    {
        base.Activate();
        if (Source is not { } source || RenderStateId < 0) return;
        var robj = source.RenderObject;
        if (robj is null) return;
        robj.AddRef();
        if (robj.GetClassId() == 0x10001)
        {
            var rsl = (EnbRslRenderObjClass)robj;
            int id = RenderStateId;
            switch ((uint)ActionType)
            {
                case 0:
                    if (rsl.IsStateEnabled(id) && ((Flags >> 9) & 1) != 0) rsl.DeactivateStateById(id);
                    rsl.ShowState(id);
                    break;
                case 1:
                    rsl.DeactivateStateById(id);
                    break;
                case 2:
                    rsl.FadeOutState(id, ActionTime);
                    break;
                case 3:
                    if (rsl.IsStateEnabled(id) && ((Flags >> 9) & 1) != 0) rsl.DeactivateStateById(id);
                    rsl.FadeInState(id, ActionTime);
                    break;
                case 4:
                    rsl.TriggerNextState(id);
                    break;
            }
        }
        robj.ReleaseRef();
    }

    /// <summary>Effect class 11 006EC7D0(ini, section, id, start, duration, cycle, client) (cdecl), in its order:
    /// RenderStateID (ConfigGetInteger, -1); ActionType (009CB2E0 over the five names, -1); ActionTime (009CA770,
    /// 1.0) FMUL 1000.0f (00AE73B4) then __ftol, the low word kept; ForceReactivate (009CB860, false);
    /// AllocateMemory(0xE4), 006F0200; +0x7C bit 9 = ForceReactivate. No scale or HSV.</summary>
    public static EnbRenderStateEffect CreateFromDefinition(EnbIniClass ini, ReadOnlySpan<byte> section, uint id,
        uint startTime, uint duration, uint cycleTime, IEnbGameObjectClient? client)
    {
        int stateId = ini.GetInt(section, "RenderStateID"u8, -1);
        int action = ini.GetEnum(section, "ActionType"u8, -1, ActionNames);
        uint ms = unchecked((uint)EnbX87.Ftol(ini.GetFloat(section, "ActionTime"u8, 1f) * 1000f));
        bool force = ini.GetBool(section, "ForceReactivate"u8, false);
        var effect = new EnbRenderStateEffect(client, id, startTime, duration, cycleTime, stateId, action, ms);
        effect.Flags = force ? effect.Flags | 0x200u : effect.Flags & 0xFFFFFDFFu;
        return effect;
    }
}
