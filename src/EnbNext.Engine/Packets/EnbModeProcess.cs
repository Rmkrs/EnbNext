using EnbNext.Net7.Retail;
using EnbNext.RetailRender;

namespace EnbNext.Engine.Packets;

/// <summary>Process_Packet of the windows, the stations, the cameras of a manoeuvre and the way out: 0x4C, 0x4F, 0x50, 0x92, 0xBA.</summary>
internal static unsafe class EnbModeProcess
{
    private static IEnbPacketSClient SClient(object to) => (IEnbPacketSClient)((EnbClientBase)to).GetSClient()!;

    /// <summary>0x4C: 00738100. Mode 0 (0074B600) and 1 (0074B640) do the same to the windows of the main view; any other nothing.</summary>
    public static bool ModeChange(EnbPacket* packet, object to)
    {
        if (((EnbModeChangePacket*)packet)->Mode is 0 or 1) SClient(to).ShowMainWindows();
        return true;
    }

    /// <summary>0x4F: 007381C0. Action 0 into a station, 1 out of it: into space (0), onto land (1), to a gas giant (2); another way out is asserted (0x604) and is into space. Another action does nothing.</summary>
    public static bool StarbaseSet(EnbPacket* packet, object to)
    {
        var self = (EnbStarbaseSetPacket*)packet;
        if (self->Action == 0) SClient(to).OpenStation(false, self->StarbaseId);
        else if (self->Action == 1)
        {
            if (self->ExitMode > 2) EnbRetailReport.ReportAssertionFailure(0x00B962F4, EnbPacketProcess.File, 0x604);
            SClient(to).CloseStation(false, self->StarbaseId, self->ExitMode switch { 1 => 1, 2 => 5, _ => 0 });
        }
        return true;
    }

    /// <summary>0x50: 00738330. Into the first of the three stations, whatever it costs.</summary>
    public static bool StarbaseTow(EnbPacket* packet, object to)
    {
        SClient(to).OpenStation(false, ((EnbStarbaseTowPacket*)packet)->StarbaseIds[0]);
        return true;
    }

    /// <summary>0x92: 00739FF0. The camera hears which manoeuvre begins, and at what it looks. For the gate (4) and for the dock (5) the ship's warp is over and shows nothing; retail reads through a missing ship. With the
    /// dock a sound comes and the music fades out.</summary>
    public static bool CameraControl(EnbPacket* packet, object to)
    {
        var self = (EnbCameraControlPacket*)packet;
        var client = (EnbClientBase)to;
        var sclient = SClient(to);
        switch (self->Message)
        {
            case 0: sclient.StartCamera(0xC, EnbCameraTarget.Dock, self->GameId); break;
            case 1: sclient.StartCamera(0xD, EnbCameraTarget.Undock, self->GameId); break;
            case 2: sclient.StartCamera(0, EnbCameraTarget.None, 0); break;
            case 3: sclient.StartCamera(0xF, EnbCameraTarget.Tractor, self->GameId); break;
            case 4:
                sclient.StartCamera(6, EnbCameraTarget.Gate, self->GameId);
                EndWarp(client);
                break;
            case 5:
                sclient.StartCamera(0xA, EnbCameraTarget.Dock, self->GameId);
                EndWarp(client);
                EnbRslSoundSystem.LoadAudioResource("Docking_Init\0"u8, 2);
                sclient.FadeMusicOut();
                break;
            case 6: sclient.StartCamera(0x17, EnbCameraTarget.None, 0); break;
            case 7: sclient.StartCamera(0x10, EnbCameraTarget.Tractor, 0); break;
            case 8: sclient.StartCamera(0x19, EnbCameraTarget.None, 0); break;
        }
        return true;
    }

    // 006FC950(1) and 006FC880 on vt+0x30, the player's ship.
    private static void EndWarp(EnbClientBase client)
    {
        if (client.GetShipObject() is not { } ship)
        {
            EnbPacketProcess.ReportMissing();
            return;
        }
        ship.HidesWarp = true;
        ship.EndWarp();
    }

    /// <summary>0xBA: 007333B0.</summary>
    public static bool Logoff(EnbPacket* packet, object to)
    {
        SClient(to).LogOff();
        return true;
    }
}

/// <summary>Which field of the sclient keeps what the camera looks at (packet 0x92): +0x13AC, +0x13B0, +0x13B4, +0x13BC.</summary>
public enum EnbCameraTarget { None, Dock, Undock, Tractor, Gate }
