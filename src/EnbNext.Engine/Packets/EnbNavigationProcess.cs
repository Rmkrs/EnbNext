using EnbNext.Net7.Retail;
using EnbNext.RetailRender;

namespace EnbNext.Engine.Packets;

/// <summary>Process_Packet of the target of a turret, of what objects are to the player, of the navigation data, and of the two maps: 0x19, 0x89, 0x8A, 0x8B, 0x99, 0x9A, 0x97 and
/// 0x9C.</summary>
internal static unsafe class EnbNavigationProcess
{
    /// <summary>0x19: 007363E0. A turret turns to the object; for anything else the packet says nothing. Retail looks up the object it is to aim at too, and does nothing with it.</summary>
    public static bool SetTarget(EnbPacket* packet, object to)
    {
        var self = (EnbSetTargetPacket*)packet;
        var turret = ((EnbClientBase)to).FindClientObjectByObjectId((uint)self->TargetId);
        if (self->TargetId != -1 && turret != null && turret.IsTurret()) ((EnbClientGameObjectType1C)turret).AimAt((uint)self->Field0C);
        return true;
    }

    /// <summary>0x89: 007398E0.</summary>
    public static bool Relationship(EnbPacket* packet, object to)
    {
        EnbPlayerRelationship.Update((EnbClientBase)to, (EnbRelationshipPacket*)packet);
        return true;
    }

    /// <summary>0x8A: ProcessPlayerObjectReactionUpdatePacket 007399D0.</summary>
    public static bool Reactions(EnbPacket* packet, object to)
    {
        EnbPlayerRelationship.Update((EnbClientBase)to, (EnbReactionUpdatePacket*)packet);
        return true;
    }

    /// <summary>0x8B: 00739AC0.</summary>
    public static bool Attacking(EnbPacket* packet, object to)
    {
        EnbPlayerRelationship.Update((EnbClientBase)to, (EnbAttackingUpdatePacket*)packet);
        return true;
    }

    /// <summary>0x99: NavigationPacketProcess 0073A600. The object gets navigation data when it has none.</summary>
    public static bool Navigation(EnbPacket* packet, object to)
    {
        var self = (EnbNavigationPacket*)packet;
        if (Find(to, self->GameId, 0x8CE) is not { } obj) return true;
        var data = EnbNavigationData.FindOrCreate(obj.Address, create: true);
        EnbNavigationData.ApplyPacket(data, self->Signature, self->PlayerHasVisited, self->NavType, self->IsHuge);
        return true;
    }

    /// <summary>0x9A: 0073A710.</summary>
    public static bool NavigationDelete(EnbPacket* packet, object to)
    {
        if (Find(to, ((EnbNavigationDeletePacket*)packet)->GameId, 0x8E1) is { } obj) EnbNavigationData.Delete(obj.Address);
        return true;
    }

    /// <summary>0x97: 0073AC60. The data go to the client's galaxy (+0x12A0) by the packet's type; without a galaxy that is reported.</summary>
    public static bool GalaxyMap(EnbPacket* packet, object to)
    {
        var self = (EnbGalaxyMapPacket*)packet;
        var client = (EnbClientBase)to;
        var galaxy = ((IEnbPacketSClient)client.GetSClient()!).Galaxy12A0;
        if (galaxy == null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7939C, EnbPacketProcess.File, 0x936);
            return true;
        }
        EnbByteBuffer view = default;
        view.ConstructView(self->Data, self->DataSize, 0x400, copy: false);
        EnbFrameTexts.BeginTree(); // Next's own
        EnbGalaxyMapClient.Apply(galaxy, client, self->Type, &view);
        EnbFrameTexts.EndTree(true, view.Position);
        view.Destruct();
        return true;
    }

    /// <summary>0x9C: 0073A7F0. The radar (MainView +0x80) hears which point of the way comes next.</summary>
    public static bool WarpIndex(EnbPacket* packet, object to)
    {
        if (((IEnbPacketSClient)((EnbClientBase)to).GetSClient()!).MainView1354 is not { } view) EnbRetailReport.ReportFailIfTriggered(0x00B966C0, EnbPacketProcess.File, 0x8F1);
        else if (view.Radar80 is not EnbRadarSystem radar) EnbRetailReport.ReportFailIfTriggered(0x00B7EA38, EnbPacketProcess.File, 0x8F4);
        else radar.PassWarpPoint((uint)((EnbWarpIndexPacket*)packet)->Index);
        return true;
    }

    private static EnbClientGameObject? Find(object client, int id, int line)
    {
        var obj = ((EnbClientBase)client).FindClientObjectByObjectId((uint)id);
        if (obj == null) EnbRetailReport.ReportFailIfTriggered(0x00B7EAFC, EnbPacketProcess.File, line);
        return obj;
    }
}
