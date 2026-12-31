using EnbNext.Engine.Packets;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

// From one sector into the next, and what the server says of the new one.
public unsafe partial class EnbSClient
{
    /// <summary>+0x12D8: what the client shows the next sector's server to be let in; its +0x10 is <see cref="AvatarId"/>. The ticket in it goes into no text and no report.</summary>
    public EnbSectorJoinData Join12D8;

    /// <summary>+0x1144: the heights of the land the client is on; null in space.</summary>
    public EnbLandHeightField? LandHeights1144 { get; private set; }

    /// <summary>ProcessServerHandoffPacket 00737CB0: the sector goes (00745750) and the land (00513FC0), the server's time is unknown again, the client loads, and the frame ends with 4: whoever runs it
    /// goes to the next server with <see cref="Join12D8"/>. The loading map shows from where to where.</summary>
    public void HandOff(EnbSectorJoinData* join, ReadOnlySpan<byte> fromSector, ReadOnlySpan<byte> fromSystem, ReadOnlySpan<byte> toSector, ReadOnlySpan<byte> toSystem)
    {
        LeaveSector();
        MainView1354?.ReleaseLand();        // retail reads through a missing one
        LandHeights1144 = null;
        ForgetServerTime();
        IsLoading = true;
        Result = FrameResult.NextSector;
        Join12D8 = *join;
        AvatarId = (long)join->Id;
        LoadingView?.Begin(fromSector, fromSystem, toSector, toSystem);
    }

    /// <summary>The end of ServerParametersPacketProcess 00737F00: the sky (SClientSetEnvironmentBaseId 00745000), the stars and what goes round them (00513700), the sounds (00750A70), and by the mode the land
    /// (1) or the wind of a gas giant (5).</summary>
    public void EnterSector(int environment, int sector)
    {
        EnvironmentBaseId = environment;
        var view = MainView1354;
        if (view == null) EnbPacketProcess.ReportMissing();     // retail reads through the null
        else
        {
            ShowSky(view, environment);
            view.LoadOrbitalIni(EnbGameFiles.Factory, sector);
        }
        EnterSectorSounds(sector);
        if (view == null) return;
        if (Mode == 1)
        {
            view.LoadLand(EnbW3DAssetManager.Instance!.Dx8!, EnbGameFiles.Factory, sector, drawnByItsScene: true);
            LandHeights1144 = view.Land?.HeightField;
        }
        else if (Mode == 5) view.LoadGasWind(EnbGameFiles.Factory, sector);
    }

    // 00513540 and EnvironmentMapBuildReflectionTextures (+0x1338, id, +0x1320). An id below 0 is the sky of the mode. Without its model the sky stays as it is, reported; retail ends there.
    private void ShowSky(EnbMainView view, int environment)
    {
        int model = environment >= 0 ? environment : Mode switch { 1 => 0x3FC, 0 => 0x135, 5 => 0x475, _ => environment };
        var assets = EnbW3DAssetManager.Instance;
        if (EnbBaseAssetRenderObjectFactory.Basset is { } models && EnbBaseAssetRenderObjectFactory.CreateClientBaseAssetRenderObject(models, model, this, 1f, [0f, 0f, 0f]) is { } sky)
        {
            view.Interface1DC!.Vt88(sky);
            sky.ReleaseRef();
        }
        else EnbPacketProcess.ReportMissing();
        if (assets?.Dx8 is { } dx8) EnvironmentMap?.BuildReflectionTextures(dx8, assets, environment, LandFlag);
    }

    /// <summary>+0x1324: the station the client is in or goes to; 0 for none.</summary>
    public int StationId1324 { get; private set; }

    /// <summary>ConstructStarbaseView 0069AD30(+0x1384, station), then its vt+4 (and vt+8, 0065A710, which does nothing): the view of a station, ready to be shown.</summary>
    protected virtual IEnbCockpitView? MakeStation135C(int station)
    {
        var view = NewStationView(station);
        view.Initialize();
        return view;
    }

    /// <summary>In 0074B8F4: 0x240 bytes.</summary>
    protected virtual EnbStationView NewStationView(int station) => new(this, station);

    /// <summary>ConstructStarbaseActionPacket 008A2D70(+0x1138, action, station) sent: 0 in, 1 out; the windows of the station have theirs.</summary>
    public virtual void SendStationAction(int action, int station)
    {
        EnbStationActionPacket packet;
        EnbStationActionPacket.Construct(&packet);
        packet.Id = (uint)StartId1138;
        packet.Station = station;
        packet.Action = (byte)action;
        SendPacket(&packet.Base);
    }

    /// <summary>SClientOpenOrRequestStarbase 0074B680(ask, station) (RET 8; raw). <paramref name="ask"/>: the server is asked, unless the client is in one. Else, when none is shown: the ship stops, its turn ends and it levels
    /// (as 00745E40, 00745B90 and 00745C70 with 0), the music and the sounds are the station's, and its view is shown (mode 4). Not in retail: without a view for it the client stays where it is, reported.</summary>
    public void OpenStation(bool ask, int station)
    {
        if (ask)
        {
            if (StationId1324 == 0) SendStationAction(0, station);
            return;
        }
        if (CockpitView135C != null) return;
        SetThrust(0, false);
        SteerSideways(0f);
        SteerUpwards(0f);
        StationId1324 = station;
        EnterSectorSounds(station);
        CockpitView135C = MakeStation135C(station);
        if (CockpitView135C == null)
        {
            StationId1324 = 0;
            EnbPacketProcess.ReportMissing();
            return;
        }
        SetMode(4);
    }

    /// <summary>SClientCloseStarbaseViewAndSetMode 0074BA30(ask, station, mode) (RET 0xC; raw). <paramref name="ask"/>: the loading map without names, and the server is asked. Else the view goes, when it is that station's.</summary>
    public void CloseStation(bool ask, int station, int mode)
    {
        if (ask)
        {
            if (StationId1324 == 0) return;
            LoadingView?.BeginWithoutNames();
            SendStationAction(1, StationId1324);
            return;
        }
        if (CockpitView135C is not { } view || StationId1324 != station) return;
        SetMode(mode);
        ReleaseResourcesOf(view);
        Delete(view);
        CockpitView135C = null;
        StationId1324 = 0;
        // Not as in retail, which keeps the talk of a room that is gone: a word of the server to it, or somebody who talks in space, would be lost.
        ShowTalk(null);
    }

    /// <summary>0074B600 and 0074B640: the windows of the main view open, or closed when they are to be (+0x137C). (+0x1380, which of the two it was, nobody reads.)</summary>
    public void ShowMainWindows()
    {
        if (MainView1354 is not { } view) EnbPacketProcess.ReportMissing();
        else if (HidesInterface137C) view.CloseInterfaces();
        else view.OpenInterfaces();
    }

    /// <summary>+0x13B0: what the camera 13 was told to look at (packet 0x92); the other three are with the cameras. Nobody reads it, in retail neither: only the constructor (00740855) and the packet (0073A07C) name it.</summary>
    public uint UndockTargetId13B0;

    /// <summary>+0x138C: what the client goes to when the server has let it go: 1, 2 or 3; 0 for nothing (0074BB50, EnbSClient.Sends.cs; the commands of 0074ABC0, EnbSClient.Commands.cs).</summary>
    public int LogoffKind138C;

    /// <summary>00743290, from packet 0xBA: the frame ends with 3, 1 or 2 for a <see cref="LogoffKind138C"/> of 1, 2 or 3; any other is asserted (lines 0x3AC and 0x3BC).</summary>
    public void LogOff()
    {
        switch (LogoffKind138C)
        {
            case 1: Result = FrameResult.End3; break;
            case 2: Result = FrameResult.End; break;
            case 3: Result = FrameResult.End2; break;
            default: EnbRetailReport.ReportAssertionFailure(0x00B6E944, SourceFile, LogoffKind138C == 0 ? 0x3AC : 0x3BC); break;
        }
    }

    /// <summary>The camera +0x12A8 hears of a manoeuvre (without one the event is lost), and what it looks at is kept.</summary>
    public void StartCamera(int cameraEvent, EnbCameraTarget at, uint id)
    {
        QueueCameraEvent(cameraEvent);
        switch (at)
        {
            case EnbCameraTarget.Dock: DockTargetId13AC = id; break;
            case EnbCameraTarget.Undock: UndockTargetId13B0 = id; break;
            case EnbCameraTarget.Tractor: TractorTargetId13B4 = id; break;
            case EnbCameraTarget.Gate: GateTargetId13BC = id; break;
        }
    }

    /// <summary>0043ADF0 of the music +0x132C.</summary>
    public void FadeMusicOut() => Music132C?.FadeOut();
}
