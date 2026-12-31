using System.Numerics;
using EnbNext.Net7.Retail;
using EnbNext.RetailRender;

namespace EnbNext.Engine.Packets;

/// <summary>Process_Packet of the effects on one object or at a point and of the render states: 0x09, 0x0A, 0x0F, 0x2F, 0x30, 0x31, 0x32. The
/// effects themselves are managed objects, made once for a packet; the packets make nothing else. The profiler's scopes (00C40488) are not
/// ported.</summary>
internal static unsafe class EnbEffectProcess
{
    private const uint Category = 0x00B92FBC, NoText = 0x00BDA908;      // "A/V Effects", ""

    /// <summary>The start of the six effect packets: the time in the client's clock, then 006E9490. An effect that cannot be made is reported.</summary>
    internal static EnbEffectBase? Make(EnbClientBase client, short definition, int id, uint duration, uint timeStamp, float scale, Vector3 hsvShift,
        float speedup, int link, int line)
    {
        uint start = client.ToClientTime(timeStamp);
        ReadOnlySpan<float> shift = [hsvShift.X, hsvShift.Y, hsvShift.Z];
        var effect = EnbEffectFactory.CreateEffectFromDefinition(definition, (uint)id, duration, start, client, scale, shift, speedup, link, false);
        if (effect == null) EnbRetailReport.ReportFailIfTriggered(0x00B8B748, EnbPacketProcess.File, line);
        return effect;
    }

    /// <summary>A length below 0 has no end.</summary>
    internal static uint Length(short duration) => duration < 0 ? uint.MaxValue : (uint)duration;

    /// <summary>The definition's class does not fit the packet: logged and asserted, and the effect goes into the scene all the same.</summary>
    internal static void ReportKind(uint text, short definition, int line)
    {
        EnbRetailReport.LogErrorMessage(Category, NoText, EnbPacketProcess.File, line, text, (uint)(int)definition);
        EnbRetailReport.ReportAssertionFailure(0x00B6E944, EnbPacketProcess.File, line + 1);
    }

    /// <summary>The client's vt+0x48 with the main view's scene (+0x1354 vt+0x64) and camera (vt+0x7C).</summary>
    internal static void Add(EnbClientBase client, EnbEffectBase effect) => ((IEnbPacketSClient)client.GetSClient()!).AddEffect(effect);

    /// <summary>0x09: ProcessObjectEffectPacket 00734DF0.</summary>
    public static bool ObjectEffect(EnbPacket* packet, object to)
    {
        var self = (EnbObjectEffectPacket*)packet;
        var client = (EnbClientBase)to;
        var effect = Make(client, self->Effect, self->EffectId, Length(self->Duration), self->TimeStamp, self->Scale, self->HsvShift, 1f, -1, 0x267);
        if (effect == null) return true;
        if (effect.Slot10() is { } onSource) onSource.SetSourceObjectId((uint)self->GameId);
        else ReportKind(0x00B95750, self->Effect, 0x26D);
        Add(client, effect);
        return true;
    }

    /// <summary>0x0A: ProcessPointEffectPacket 00735000. The effect stands at the point, not turned.</summary>
    public static bool PointEffect(EnbPacket* packet, object to)
    {
        var self = (EnbPointEffectPacket*)packet;
        var client = (EnbClientBase)to;
        var effect = Make(client, self->Effect, self->EffectId, Length(self->Duration), self->TimeStamp, self->Scale, self->HsvShift, 1f, -1, 0x283);
        if (effect == null) return true;
        if (effect.Slot10() is { } onSource)
        {
            var place = EnbMatrix3D.Identity;
            place.M14 = self->Location.X;
            place.M24 = self->Location.Y;
            place.M34 = self->Location.Z;
            onSource.SetSourceTransform(in place);
        }
        else ReportKind(0x00B957D8, self->Effect, 0x289);
        Add(client, effect);
        return true;
    }

    /// <summary>0x0F: ProcessRemoveEffectPacket 00735D50.</summary>
    public static bool RemoveEffect(EnbPacket* packet, object to)
        => EnbSClientEffectHash.ProcessRemoveEffectPacket((EnbClientBase)to, (uint)((EnbRemoveEffectPacket*)packet)->EffectId);

    // The four packets of the render states: the object and, when it is one with states (class 0x10001), its render object.
    private static EnbRslRenderObjClass? WithStates(object to, int id)
    {
        var obj = ((EnbClientBase)to).FindClientObjectByObjectId((uint)id);
        if (obj == null) return null;
        if (obj.RenderObject is not { } shown)
        {
            EnbPacketProcess.ReportMissing();       // retail reads through the null
            return null;
        }
        return shown.GetClassId() == 0x10001 ? shown as EnbRslRenderObjClass : null;
    }

    /// <summary>0x2F: 00737610.</summary>
    public static bool InitRenderState(EnbPacket* packet, object to)
    {
        var self = (EnbInitRenderStatePacket*)packet;
        WithStates(to, self->GameId)?.SetStateLink((int)self->RenderStateId, (int)self->LinkId);
        return true;
    }

    /// <summary>0x30: 007376F0.</summary>
    public static bool ActivateRenderState(EnbPacket* packet, object to)
    {
        var self = (EnbRenderStatePacket*)packet;
        WithStates(to, self->GameId)?.ShowState((int)self->RenderStateId);
        return true;
    }

    /// <summary>0x31: 007377C0.</summary>
    public static bool ActivateNextRenderStateOnce(EnbPacket* packet, object to)
    {
        var self = (EnbRenderStatePacket*)packet;
        WithStates(to, self->GameId)?.TriggerNextState((int)self->RenderStateId);
        return true;
    }

    /// <summary>0x32: 00737890.</summary>
    public static bool DeactivateRenderState(EnbPacket* packet, object to)
    {
        var self = (EnbRenderStatePacket*)packet;
        WithStates(to, self->GameId)?.DeactivateStateById((int)self->RenderStateId);
        return true;
    }
}
