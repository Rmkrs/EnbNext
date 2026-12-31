using System.Numerics;

namespace EnbNext.Engine;

/// <summary>The 0xD8 SoundEffect (vtable 00B000F0) effect class 8 (006EB850) makes: the source-object effect base of
/// 006E7540 built inline over 006E6710, with TrackSource (+0x7C bit 7) set. Its own slots: vt+0 006E93A0 (006E93D0, then
/// FreeMemory with bit 0), vt+8 006E9360; vt+4 006E7690, vt+0xC 006E6F10, vt+0x10 006E4880, vt+0x14 006E4860, vt+0x18
/// 006E7850, vt+0x1C 006E7870, vt+0x20 006E68E0, vt+0x24 006E78A0, vt+0x28 006E7770, vt+0x2C 006E48A0 are the
/// source-object base's. The sound it carries is the effect base's SFX (006E9490's tail) and its +0x38 sound
/// object.</summary>
public sealed class EnbSoundEffect : EnbEffectSourceObjectBase
{
    /// <summary>The constructor part of 006EB850: 006E6710(client, id, start, duration, cycle), the 006E7540 fields
    /// inline (+0x80 = 0, +0x88 / +0x8C = 0, +0x84 = 00AF0DDC, +0x90 = 0, +0x94..+0xC0 the identity, the chain at +0xC4
    /// by EffectBoneNameChainCtor), the vtable 00B000F0, +0x7C |= 0x80.</summary>
    public EnbSoundEffect(IEnbGameObjectClient? client, uint id, uint startTime, uint duration, uint cycleTime)
        : base(client, id, startTime, duration, cycleTime)
    {
        Flags |= 0x80;
    }

    /// <summary>vt+8 006E9360(out) (thiscall, RET 4): the translation of the source transform (+0xA0, +0xB0, +0xC0).</summary>
    public Vector3 GetPosition() => new(SourceTransform.M14, SourceTransform.M24, SourceTransform.M34);

    public override System.Numerics.Vector3 PlaceFor(System.Numerics.Vector3 p) => GetPosition();

    /// <summary>Effect class 8 006EB850(ini, section, id, start, duration, cycle, client) (cdecl): no INI reads, no
    /// scale or HSV; AllocateMemory(0xD8), null -&gt; null; else the constructor above.</summary>
    public static EnbSoundEffect CreateFromDefinition(uint id, uint startTime, uint duration, uint cycleTime,
        IEnbGameObjectClient? client)
        => new(client, id, startTime, duration, cycleTime);
}
