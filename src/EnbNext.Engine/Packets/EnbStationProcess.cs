using EnbNext.Net7.Retail;
using EnbNext.RetailMath;

namespace EnbNext.Engine.Packets;

/// <summary>The room of a station (its view's +0x60) as the server's packets use it.</summary>
public interface IEnbServerRoom
{
    /// <summary>+0x7C: it is open.</summary>
    bool Open7C { get; }
    /// <summary>+0xAC: which room of the station it shows.</summary>
    int RoomAC { get; }
    /// <summary>AddOrUpdateStationAvatar 0063E5C0: somebody comes, or goes on: where he looks, where he is, what he does.</summary>
    void PutAvatar(uint id, float orient, System.Numerics.Vector3 position, int action);
    /// <summary>0063CF30: somebody goes to another room, -1 for out of the station.</summary>
    void MoveAvatar(uint id, int room);
    /// <summary>006425D0(name, colour): over that person stands "....." in the colour for two seconds (<see cref="EnbStationRoom"/>).</summary>
    unsafe void MarkSpeaker(byte* name, System.Numerics.Vector3 colour) { }
    /// <summary>00640150: the player's person stands on the bone "safe_spot" again, turned by lot, and the server hears it ("/starbase reset"; <see cref="EnbStationRoom.GoToSafeSpot00640150"/>).</summary>
    void GoToSafeSpot00640150() { }
    /// <summary>006437A0: that person has another look, and stands where he stood.</summary>
    unsafe void ReplaceAvatar(uint id, EnbAvatarData* looks);
}

/// <summary>The view of a station (the sclient's +0x135C) as the server's packets use it: <see cref="EnbStationView"/>.</summary>
public unsafe interface IEnbServerStation
{
    /// <summary>+0x60.</summary>
    IEnbServerRoom? Room60 { get; }
    /// <summary>+0x194.</summary>
    IEnbServerJobs? Jobs194 { get; }
    /// <summary>+0x19C.</summary>
    IEnbServerAvatarLooks? AvatarLooks19C { get; }
    /// <summary>+0x1A0.</summary>
    IEnbServerShipLooks? ShipLooks1A0 { get; }
    /// <summary>006A0FD0: what the station has in it, made of the packet for +0x1B4 (<see cref="EnbStationInfo.Create"/>); the one before is freed first, which retail forgets.</summary>
    void SetLounge(EnbLoungeNpcPacket* packet);
}

/// <summary>Who was found, in the window for a group (the chat window's +0xF8, its vt+0x90, there +0xA8): <see cref="EnbFoundPlayersWindow"/>.</summary>
public unsafe interface IEnbServerFound
{
    /// <summary>+0x7C: it is open.</summary>
    bool Open7C { get; }
    /// <summary>0059A400.</summary>
    void Show(EnbFindMemberPacket* packet);
}

/// <summary>The talk that is shown (the sclient's +0x1298).</summary>
public unsafe interface IEnbServerTalk
{
    /// <summary>vt+0x90: what the other one says, and the answers there are.</summary>
    void Show(EnbTalkTreePacket* packet);
    /// <summary>0064D230: 1 to 4 show and hide its two buttons, 5 to 7 change it, and any other number is what it does when it closes.</summary>
    void Do(int action);
}

/// <summary>Process_Packet of 0x52, 0x53, 0x54, 0x56, 0x59, 0x5B and 0x5C. As in retail a window that is not there hears nothing, without a report.</summary>
internal static unsafe class EnbStationProcess
{
    private static IEnbPacketSClient SClient(object to) => (IEnbPacketSClient)((EnbClientBase)to).GetSClient()!;

    /// <summary>0x52: 007385B0.</summary>
    public static bool Lounge(EnbPacket* packet, object to)
    {
        SClient(to).ServerStation135C?.SetLounge((EnbLoungeNpcPacket*)packet);
        return true;
    }

    /// <summary>0x53: 00739500. Only while its window is open.</summary>
    public static bool Found(EnbPacket* packet, object to)
    {
        if (SClient(to).ServerChat127C?.FoundF8 is { Open7C: true } found) found.Show((EnbFindMemberPacket*)packet);
        return true;
    }

    /// <summary>0x54: 00738670.</summary>
    public static bool Talk(EnbPacket* packet, object to)
    {
        SClient(to).ServerTalk1298?.Show((EnbTalkTreePacket*)packet);
        return true;
    }

    /// <summary>0x56: 00738730.</summary>
    public static bool TalkAction(EnbPacket* packet, object to)
    {
        SClient(to).ServerTalk1298?.Do(((EnbTalkTreeActionPacket*)packet)->Action);
        return true;
    }

    /// <summary>0x59: 007396C0, which does nothing.</summary>
    public static bool HullUpgrade(EnbPacket* packet, object to) => true;

    /// <summary>0x5B: 007387F0. Who waits for the verbs of the object hears them.</summary>
    public static bool Verbs(EnbPacket* packet, object to)
    {
        var self = (EnbVerbListPacket*)packet;
        SClient(to).Verbs1294?.OnVerbs(self->GameId, &self->Verbs);
        return true;
    }

    /// <summary>0x5C: 007388B0.</summary>
    public static bool VerbUpdate(EnbPacket* packet, object to)
    {
        var self = (EnbVerbUpdatePacket*)packet;
        SClient(to).Verbs1294?.OnChange(self->GameId, &self->Adds, &self->Drops);
        return true;
    }
}
