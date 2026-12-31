using System.Globalization;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine.Packets;

/// <summary>Who waits for the address of the sector's server (the task of 00766AB0, which is the client of packet 0x36): it connects, shows what it joins with, and waits for the sector: <see cref="EnbGameTask"/>.</summary>
public interface IEnbRedirectClient
{
    /// <summary>SClientApplySectorServerRedirect 00766AB0(address, port), both in network order.</summary>
    void ApplyRedirect(uint address, ushort port);
}

/// <summary>Process_Packet of the sector's size, of the time, of the way to another server and of what a sector is like: 0x2A, 0x2B, 0x34, 0x36, 0x3A, 0x3C, 0x42. Retail's lines of its handoff log ("HANDOFF:INF")
/// are left out.</summary>
internal static unsafe class EnbSectorProcess
{
    private static IEnbPacketSClient SClient(object to) => (IEnbPacketSClient)((EnbClientBase)to).GetSClient()!;

    /// <summary>0x2A: 00737520.</summary>
    public static bool ZBand(EnbPacket* packet, object to)
    {
        var self = (EnbSetZBandPacket*)packet;
        var client = (EnbClientBase)to;
        client.SectorZMin = self->Min;
        client.SectorZMax = self->Max;
        return true;
    }

    /// <summary>0x2B: 00737590.</summary>
    public static bool BBox(EnbPacket* packet, object to)
    {
        var self = (EnbSetBBoxPacket*)packet;
        var client = (EnbClientBase)to;
        client.SectorXMin = self->XMin;
        client.SectorYMin = self->YMin;
        client.SectorXMax = self->XMax;
        client.SectorYMax = self->YMax;
        return true;
    }

    /// <summary>0x34: 00737960 as net7proxy.exe patches it (007379E2). The server's clock less the client's is half of the difference between the server's two times and the client's two, cut towards 0. The time on the way
    /// (00BE71D4) begins from 0 there, so it is what the server took, with the other sign; cut to a whole number, one above is reported.</summary>
    public static bool ClientTime(EnbPacket* packet, object to)
    {
        var self = (EnbSetClientTimePacket*)packet;
        var client = (EnbClientBase)to;
        long way = 0L - ((long)self->ServerSent - self->ServerReceived);
        long offset = (((long)self->ServerSent + self->ServerReceived) - ((long)self->ClientReceived + self->ClientSent)) / 2;
        client.RoundTripTime = (uint)Whole(way);
        client.ForgetServerTime();
        client.ServerTimeOffset = offset;
        if (!client.Talks10) return true;
        byte* line = stackalloc byte[0x40];
        var room = new Span<byte>(line, 0x3F);
        int correction = Whole(offset);
        "rtt = "u8.CopyTo(room);
        int at = 6;
        ((uint)Whole(way)).TryFormat(room[at..], out int length, default, CultureInfo.InvariantCulture);
        at += length;
        "  correction = "u8.CopyTo(room[at..]);
        at += 15;
        correction.TryFormat(room[at..], out length, default, CultureInfo.InvariantCulture);
        line[at + length] = 0;
        SClient(to).AddChatMessage(0x17, line, false);
        return true;
    }

    // The duration of shared/duration.h as an int.
    private static int Whole(long time)
    {
        if (time > int.MaxValue)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B73118, 0x00B95530, 0xBE);
            return int.MaxValue;
        }
        return time < int.MinValue ? int.MinValue : (int)time;
    }

    /// <summary>0x36: 00766FC0. Its client is not the sclient but the task that waits for it; any other is asserted (0x15F).</summary>
    public static bool Redirect(EnbPacket* packet, object to)
    {
        var self = (EnbClientRedirectPacket*)packet;
        if (to is IEnbRedirectClient task) task.ApplyRedirect(self->Ip, self->Port);
        else EnbRetailReport.ReportAssertionFailure(0x00B9B98C, 0x00B9B7B0, 0x15F);
        return true;
    }

    /// <summary>0x3A: 00737CB0.</summary>
    public static bool Handoff(EnbPacket* packet, object to)
    {
        var self = (EnbServerHandoffPacket*)packet;
        SClient(to).HandOff(&self->Join, self->SourceSector.Span, self->SourceSystem.Span, self->DestSector.Span, self->DestSystem.Span);
        return true;
    }

    /// <summary>0x3C: 00737E10: 0 in space, 1 on land, 2 on a gas giant; any other is asserted (0x5A2).</summary>
    public static bool ClientType(EnbPacket* packet, object to)
    {
        int type = ((EnbSetClientTypePacket*)packet)->Type;
        if (type is 0 or 1 or 2) SClient(to).SetMode(type == 2 ? 5 : type);
        else EnbRetailReport.ReportAssertionFailure(0x00B6E944, EnbPacketProcess.File, 0x5A2);
        return true;
    }

    /// <summary>0x42: 00737F00. The fields first, then the sky, the stars, the sounds and the land of the sector. (+0x1104 to +0x1114, how the ship steers itself: whoever steers it reads them.)</summary>
    public static bool ServerParameters(EnbPacket* packet, object to)
    {
        var self = (EnbServerParametersPacket*)packet;
        var client = (EnbClientBase)to;
        (client.SectorZMin, client.SectorZMax) = (self->ZBandMin, self->ZBandMax);
        (client.SectorXMin, client.SectorYMin, client.SectorXMax, client.SectorYMax) = (self->XMin, self->YMin, self->XMax, self->YMax);
        (client.FogStart, client.FogEnd) = (self->FogNear, self->FogFar);
        client.Value10F4 = (uint)self->DebrisMode;
        client.UsesOrbitalAmbient = self->LightBackdrop != 0;
        client.HasSceneFog = self->FogBackdrop != 0;
        client.Flag10FA = self->SwapBackdrop != 0;
        (client.SceneFogStart, client.SceneFogEnd) = (self->BackdropFogNear, self->BackdropFogFar);
        client.MaxTilt1104 = self->MaxTilt;
        client.AutoLevel1108 = self->AutoLevel != 0;
        (client.ImpulseRate110C, client.DecayVelocity1110, client.DecaySpin1114) = (self->ImpulseRate, self->DecayVelocity, self->DecaySpin);
        SClient(to).EnterSector(self->BackdropBaseAsset, (int)self->SectorNum);
        return true;
    }
}
