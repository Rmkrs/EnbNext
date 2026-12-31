using EnbNext.Net7.Retail;
using EnbNext.RetailRender;

namespace EnbNext.Engine.Packets;

/// <summary>The station's screen for a new look of the ship (its view's +0x1A0) as the server's packets use it.</summary>
public unsafe interface IEnbServerShipLooks
{
    /// <summary>0061F250(ship +0x0C, prices +0x16C, +0x1A4, +0x1A8, +0x1AC, +0x1B0 of the packet).</summary>
    void Start(EnbRecustomizeShipStartPacket* packet);
}

/// <summary>The station's screen for a new look of one's own (its view's +0x19C) as the server's packets use it.</summary>
public unsafe interface IEnbServerAvatarLooks
{
    /// <summary>00551C40(prices +0x0C of the packet).</summary>
    void Start(EnbAvatarCustomizeData* prices);
}

/// <summary>Process_Packet of 0x81, 0x83, 0x85 and 0x90. What is not there is reported with retail's line; a view of the station, a room or a cockpit that is not there as well, where retail reads through the
/// null.</summary>
internal static unsafe class EnbCustomizeProcess
{
    private const uint NoShipUi = 0x00B98028, NoAvatarUi = 0x00B98034;
    private const int CameraWreck = 0x19;

    private static IEnbPacketSClient SClient(object to) => (IEnbPacketSClient)((EnbClientBase)to).GetSClient()!;

    /// <summary>0x81: 0073F4B0.</summary>
    public static bool ShipStart(EnbPacket* packet, object to)
    {
        if (SClient(to).ServerStation135C is not { } station) EnbPacketProcess.ReportMissing();
        else if (station.ShipLooks1A0 is { } looks) looks.Start((EnbRecustomizeShipStartPacket*)packet);
        else EnbRetailReport.ReportFailIfTriggered(NoShipUi, EnbPacketProcess.File, 0xD61);
        return true;
    }

    /// <summary>0x83: 0073F570.</summary>
    public static bool AvatarStart(EnbPacket* packet, object to)
    {
        if (SClient(to).ServerStation135C is not { } station) EnbPacketProcess.ReportMissing();
        else if (station.AvatarLooks19C is { } looks) looks.Start(&((EnbRecustomizeAvatarStartPacket*)packet)->Customize);
        else EnbRetailReport.ReportFailIfTriggered(NoAvatarUi, EnbPacketProcess.File, 0xD6E);
        return true;
    }

    /// <summary>0x85: 0073F5F0. Somebody in the room has another look.</summary>
    public static bool AvatarUpdate(EnbPacket* packet, object to)
    {
        var self = (EnbRecustomizeAvatarUpdatePacket*)packet;
        if (SClient(to).ServerStation135C?.Room60 is { } room) room.ReplaceAvatar(self->Field118, &self->Avatar);
        else EnbPacketProcess.ReportMissing();
        return true;
    }

    /// <summary>0x90: 00739BB0. One's ship is a wreck: the camera goes round it (event 25), and the cockpit shows who can help.</summary>
    public static bool Incapacitated(EnbPacket* packet, object to)
    {
        var sclient = SClient(to);
        sclient.StartCamera(CameraWreck, EnbCameraTarget.None, 0);
        if (sclient.ServerCockpit1D0 is { } cockpit) cockpit.ShowIncapacitated((EnbIncapacitanceDetailsPacket*)packet);
        else EnbPacketProcess.ReportMissing();
        return true;
    }
}
