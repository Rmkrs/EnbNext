using System.Numerics;
using EnbNext.Net7.Retail;

namespace EnbNext.Engine.Packets;

/// <summary>Process_Packet of the effects from an object to something else: 0x0B, 0x0C, 0x0D, 0x0E.</summary>
internal static unsafe class EnbLinkedEffectProcess
{
    // The object it comes from: with the bones when the chain has names (00843E40).
    private static void SetSource(EnbEffectObjectBase effect, int id, EnbBoneNameChain* bones)
    {
        if (bones->Names.Count != 0) effect.SetSourceObjectIdWithChain((uint)id, bones);
        else effect.SetSourceObjectId((uint)id);
    }

    // What 0x0B and 0x0E do with an effect between two objects.
    private static void Link(EnbEffectObjectBase effect, int source, EnbBoneNameChain* bones, int target, bool outsideRadius, short angle, short distance,
        Vector3 offset)
    {
        SetSource(effect, source, bones);
        effect.SetTargetObjectId((uint)target);
        effect.Flags = outsideRadius ? effect.Flags | 0x2000u : effect.Flags & ~0x2000u;
        effect.SetTargetPlace(angle, distance, offset);
    }

    /// <summary>0x0B: ProcessObjectToObjectEffectPacket 00735280.</summary>
    public static bool ObjectToObject(EnbPacket* packet, object to)
    {
        var self = (EnbObjectToObjectEffectPacket*)packet;
        var client = (EnbClientBase)to;
        var effect = EnbEffectProcess.Make(client, self->Effect, self->EffectId, EnbEffectProcess.Length(self->Duration), self->TimeStamp, self->Scale,
            self->HsvShift, self->Speedup, -1, 0x29E);
        if (effect == null) return true;
        if (effect.Slot14() is EnbEffectObjectBase linked)
            Link(linked, self->SourceId, &self->Bones, self->TargetId, self->OutsideTargetRadius, self->Field36, self->Field34, self->TargetOffset);
        else EnbEffectProcess.ReportKind(0x00B95860, self->Effect, 0x2AF);
        EnbEffectProcess.Add(client, effect);
        return true;
    }

    /// <summary>0x0E: 00735880. Its length is that of another definition, which goes in as the link; there is none of its own.</summary>
    public static bool DurationLinked(EnbPacket* packet, object to)
    {
        var self = (EnbDurationLinkedEffectPacket*)packet;
        var client = (EnbClientBase)to;
        var effect = EnbEffectProcess.Make(client, self->Effect, self->EffectId, 0, self->TimeStamp, self->Scale, self->HsvShift, self->Speedup,
            self->DurationEffect, 0x2F7);
        if (effect == null) return true;
        if (effect.Slot14() is EnbEffectObjectBase linked)
            Link(linked, self->SourceId, &self->Bones, self->TargetId, self->OutsideTargetRadius != 0, self->Field36, self->Field34, self->TargetOffset);
        else EnbEffectProcess.ReportKind(0x00B959A4, self->Effect, 0x308);
        EnbEffectProcess.Add(client, effect);
        return true;
    }

    /// <summary>0x0D: 00735B00.</summary>
    public static bool ObjectToPoint(EnbPacket* packet, object to)
    {
        var self = (EnbObjectToPointEffectPacket*)packet;
        var client = (EnbClientBase)to;
        var effect = EnbEffectProcess.Make(client, self->Effect, self->EffectId, EnbEffectProcess.Length(self->Duration), self->TimeStamp, self->Scale,
            self->HsvShift, self->Speedup, -1, 0x31E);
        if (effect == null) return true;
        if (effect.Slot14() is EnbEffectObjectBase linked)
        {
            SetSource(linked, self->SourceId, &self->Bones);
            linked.SetTargetPoint(self->TargetPoint);
        }
        else EnbEffectProcess.ReportKind(0x00B95A60, self->Effect, 0x32C);
        EnbEffectProcess.Add(client, effect);
        return true;
    }

    /// <summary>0x0C: ProcessObjectToEffectEffectPacket 00735520. The target is another effect: the point of it nearest to the source, or, when the
    /// packet says so and that effect has two ends, the middle between that and its far end. Not as in retail: when nobody has that effect it is
    /// reported, and this one goes; retail reads through the null.</summary>
    public static bool ObjectToEffect(EnbPacket* packet, object to)
    {
        var self = (EnbObjectToEffectEffectPacket*)packet;
        var client = (EnbClientBase)to;
        var effect = EnbEffectProcess.Make(client, self->Effect, self->EffectId, EnbEffectProcess.Length(self->Duration), self->TimeStamp, self->Scale,
            self->HsvShift, self->Speedup, -1, 0x2C4);
        if (effect == null) return true;
        if (effect.Slot14() is EnbEffectObjectBase linked)
        {
            SetSource(linked, self->SourceId, &self->Bones);
            linked.SetTargetObjectId(0);
            if (client.FindLiveEffectById((uint)self->TargetId) is not { } target)
            {
                EnbPacketProcess.ReportMissing();
                effect.Delete();
                return true;
            }
            var point = target.PlaceFor(new Vector3(linked.SourceX, linked.SourceY, linked.SourceZ));
            if (target.Slot14() is EnbEffectObjectBase ends && self->Field34 != 0)
            {
                point.X = point.X * 0.5f + ends.TargetX * 0.5f;     // 00AE7930
                point.Y = point.Y * 0.5f + ends.TargetY * 0.5f;
                point.Z = point.Z * 0.5f + ends.TargetZ * 0.5f;
            }
            linked.SetTargetPoint(point);
        }
        else EnbEffectProcess.ReportKind(0x00B958FC, self->Effect, 0x2E0);
        EnbEffectProcess.Add(client, effect);
        return true;
    }
}
