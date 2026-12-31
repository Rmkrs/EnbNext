using System.Runtime.CompilerServices;
using System.Text;
using EnbNext.Engine;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The sector's size, the time, the way to another server, what a sector is like, stations, cameras, and the way out.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbSessionPacketTests : EnbEffectPacketTestBase
{
    private List<string> Heard => Client.Heard;

    private static void Run(EnbClientBase client, short opcode, EnbPacketTestFrame body)
    {
        var packet = body.Make(opcode);
        Assert.True(packet->Vt->ProcessPacket(packet, client));
        EnbPacket.Delete(packet);
    }

    [Fact]
    public void TheSizeOfTheSectorIsKept()
    {
        Run(0x2A, new EnbPacketTestFrame().Float(-1, 2));
        Assert.Equal((-1f, 2f), (Client.SectorZMin, Client.SectorZMax));
        Run(0x2B, new EnbPacketTestFrame().Float(-3, -4, 5, 6));
        Assert.Equal((-3f, -4f, 5f, 6f, -1f), (Client.SectorXMin, Client.SectorYMin, Client.SectorXMax, Client.SectorYMax, Client.SectorZMin));
        Assert.Empty(Lines);
    }

    // The packet with these four times: the client's own arrival is no field of the frame.
    private void Time(uint clientSent, uint serverReceived, uint serverSent, uint clientReceived)
    {
        var packet = new EnbPacketTestFrame().Int((int)clientSent, (int)serverReceived, (int)serverSent).Make(0x34);
        ((EnbSetClientTimePacket*)packet)->ClientReceived = clientReceived;
        Assert.True(packet->Vt->ProcessPacket(packet, Client));
        EnbPacket.Delete(packet);
    }

    [Theory]
    [InlineData(1000u, 5000u, 5010u, 1100u, 3955L, -10)]
    [InlineData(5000u, 1000u, 1001u, 5100u, -4049L, -1)]                    // (2001 - 10100) / 2 cut towards 0
    [InlineData(0u, 4000000000u, 4000000000u, 0u, 4000000000L, 0)]         // without a sign
    [InlineData(4000000000u, 0u, 0u, 4000000000u, -4000000000L, 0)]
    [InlineData(0u, 0u, 4000000000u, 0u, 2000000000L, int.MinValue)]
    public void TheTimeOfTheServerIsTheMiddleOfBothWays(uint clientSent, uint serverReceived, uint serverSent, uint clientReceived, long offset, int way)
    {
        (Client.DriftSum, Client.DriftCount) = (5f, 7);
        Time(clientSent, serverReceived, serverSent, clientReceived);
        Assert.Equal((offset, way, 0f, 0), (Client.ServerTimeOffset, (int)Client.RoundTripTime, Client.DriftSum, Client.DriftCount));
        Assert.Empty(Lines);
        Assert.Empty(Client.Chat);
    }

    [Fact]
    public void ATimeOnTheWayAboveTheGreatestIsReported()
    {
        Time(0, 4000000000, 0, 0);
        Assert.Equal((2000000000L, int.MaxValue), (Client.ServerTimeOffset, (int)Client.RoundTripTime));
        Assert.Equal([0xBE], Lines);
    }

    [Fact]
    public void AClientThatTellsMoreSaysWhatTheTimeWas()
    {
        Client.Talks10 = true;
        Time(5000, 1000, 1001, 5100);
        Assert.Equal([(0x17, "rtt = 4294967295  correction = -4049", false)], Client.Chat);
    }

    private sealed class Waiting : EnbClientBase, IEnbRedirectClient
    {
        public (uint, ushort) To;
        public void ApplyRedirect(uint address, ushort port) => To = (address, port);
    }

    [Fact]
    public void ARedirectGoesToTheTaskThatWaitsForIt()
    {
        var task = new Waiting();
        var body = new EnbPacketTestFrame().Int(9, 0x0100007F).Short(0x0DDF);
        Run(task, 0x36, body);
        task.Destroy();
        Assert.Equal((0x0100007Fu, (ushort)0x0DDF), task.To);
        Assert.Empty(Lines);
        Run(0x36, body);
        Assert.Equal([0x15F], Lines);
    }

    [Theory]
    [InlineData(0, "mode 0")]
    [InlineData(1, "mode 1")]
    [InlineData(2, "mode 5")]
    [InlineData(3, null)]
    [InlineData(-1, null)]
    public void TheKindOfTheSectorIsTheMode(int type, string? heard)
    {
        Run(0x3C, new EnbPacketTestFrame().Int(type));
        Assert.Equal(heard == null ? [] : [heard], Heard);
        Assert.Equal(heard == null ? [0x5A2] : [], Lines);
    }

    internal static EnbPacketTestFrame Handoff(int sector = 77)
    {
        var body = new EnbPacketTestFrame().Net(1, 2, 3).Net(0x11, 0x22).Net(sector).Net(4, 5, 6, 7, 8).Byte(new byte[0x14]);
        return body.Shared("Luna").Shared("Sol").Shared("Jupiter").Shared("Sol");
    }

    [Fact]
    public void AHandoffSaysWhereFromAndWhereTo()
    {
        Run(0x3A, Handoff());
        Assert.Equal(["handoff 77 Luna|Sol|Jupiter|Sol"], Heard);
    }

    private static EnbPacketTestFrame Parameters(int environment = -2, int sector = 1234) => new EnbPacketTestFrame().Float(1, 2, 3, 4, 5, 6, 7, 8).Int(9).Byte(1, 0, 1).Float(10, 11, 12).Byte(0).Float(13, 14, 15).Short((short)environment).Int(sector);

    [Fact]
    public void WhatASectorIsLikeIsKeptAndTheSectorEntered()
    {
        Assert.Equal((BitConverter.Int32BitsToSingle(0x3F9C61AA), true, 0f, 1f, 1f), (Client.MaxTilt1104, Client.AutoLevel1108, Client.ImpulseRate110C, Client.DecayVelocity1110, Client.DecaySpin1114));
        Run(0x42, Parameters());
        Assert.Equal((1f, 2f, 3f, 4f, 5f, 6f), (Client.SectorZMin, Client.SectorZMax, Client.SectorXMin, Client.SectorYMin, Client.SectorXMax, Client.SectorYMax));
        Assert.Equal((7f, 8f, 9u, true, false, true), (Client.FogStart, Client.FogEnd, Client.Value10F4, Client.UsesOrbitalAmbient, Client.HasSceneFog, Client.Flag10FA));
        Assert.Equal((10f, 11f, 12f, false, 13f, 14f, 15f), (Client.SceneFogStart, Client.SceneFogEnd, Client.MaxTilt1104, Client.AutoLevel1108, Client.ImpulseRate110C, Client.DecayVelocity1110, Client.DecaySpin1114));
        Assert.Equal(["enter -2 1234"], Heard);
    }

    // The sclient itself, with what it asks of others written down.
    private sealed class Whole(List<string> log) : EnbSClient
    {
        public override void QueueCameraEvent(int cameraEvent) => log.Add("camera " + cameraEvent);
        public void Give(FrameResult result) => Result = result;
        public void Await(int mode) => Mode = mode;
        public IEnbCockpitView? View;
        protected override IEnbCockpitView? MakeStation135C(int station) => View;
        public override void SendStationAction(int action, int station) => log.Add($"ask {action} {station}");
    }

    private sealed class Map(List<string> log) : IEnbSClientLoadingView
    {
        public bool Byte68 => false;
        public int Render(bool clear) => 0;
        public void ResetLoadedMap() { }
        public void BeginWithoutNames() => Begin(default, default, default, default);
        public void Begin(ReadOnlySpan<byte> fromSector, ReadOnlySpan<byte> fromSystem, ReadOnlySpan<byte> toSector, ReadOnlySpan<byte> toSystem)
            => log.Add($"map {Encoding.ASCII.GetString(fromSector)}|{Encoding.ASCII.GetString(fromSystem)}|{Encoding.ASCII.GetString(toSector)}|{Encoding.ASCII.GetString(toSystem)}");
    }

    private static T Blank<T>() where T : class => (T)RuntimeHelpers.GetUninitializedObject(typeof(T));

    [Fact]
    public void TheClientLeavesTheSectorAndLoadsTheNext()
    {
        List<string> log = [];
        var client = new Whole(log) { LoadingView = new Map(log), IsLoading = false, ServerTimeOffset = 99, DriftSum = 1f, DriftCount = 3 };
        try
        {
            client.AddGameObject(EnbClientGameObject.Create(client, 0, 5));
            Run(client, 0x3A, Handoff());
            Assert.Equal(["camera 1", "map Luna|Sol|Jupiter|Sol"], log);
            Assert.Equal((0, true, EnbSClient.FrameResult.NextSector, 0L, 0f, 0), (client.GameObjects.Count, client.IsLoading, client.Result, client.ServerTimeOffset, client.DriftSum, client.DriftCount));
            Assert.Equal((1u, 2u, 3u, 77u, 4u, 8u, true), (client.Join12D8.Field04, client.Join12D8.Field08, client.Join12D8.Field0C, client.Join12D8.Sector, client.Join12D8.Fields1C[0], client.Join12D8.Fields1C[4], client.Join12D8.NoTicket));
            Assert.Equal((client.Join12D8.Id, true), ((ulong)client.AvatarId, client.AvatarId != 0));
        }
        finally { client.Destroy(); }
    }

    [Fact]
    public void WithoutAMainViewASectorIsEnteredWithoutItsPicture()
    {
        var assets = EnbW3DAssetManager.Instance;
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager { FileFactory = new EnbIniTestDocs.TextFiles("") };
        var client = new Whole([]);
        try
        {
            Lines.Clear();
            client.EnterSector(12, 1234);
            Assert.Equal((12, 1), (client.EnvironmentBaseId, Lines.Count));
        }
        finally
        {
            client.Destroy();
            EnbW3DAssetManager.Instance = assets;
        }
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(2, false)]
    [InlineData(-1, false)]
    public void TheWindowsOfTheMainViewComeWithTheirMode(int mode, bool shown)
    {
        Run(0x4C, new EnbPacketTestFrame().Int(8, mode));
        Assert.Equal(shown ? ["windows"] : [], Heard);
    }

    [Theory]
    [InlineData(0, 0, "in False 55")]
    [InlineData(1, 0, "out False 55 0")]
    [InlineData(1, 1, "out False 55 1")]
    [InlineData(1, 2, "out False 55 5")]
    [InlineData(1, 3, "out False 55 0", 0x604)]
    [InlineData(1, 255, "out False 55 0", 0x604)]
    [InlineData(2, 0, null)]
    [InlineData(255, 0, null)]
    public void AStationIsEnteredAndLeft(int action, int exit, string? heard, params int[] reported)
    {
        Run(0x4F, new EnbPacketTestFrame().Int(55).Byte((byte)action, (byte)exit));
        Assert.Equal(heard == null ? [] : [heard], Heard);
        Assert.Equal(reported, Lines);
    }

    [Fact]
    public void ATowGoesToTheFirstStation()
    {
        Run(0x50, new EnbPacketTestFrame().Int(61, 62, 63, 1, 2, 3));
        Assert.Equal(["in False 61"], Heard);
    }

    private sealed class WarpSound(List<string> log) : IEnbGameObjectEffectSlot
    {
        public void Attach(EnbRenderObjClass? renderObject, int index) { }
        public bool IsActive() => true;
        public void Activate(int value) { }
        public void SetEnding(int value) { }
        public void Deactivate() => log.Add("ends");
        public void ReleaseRef() { }
    }

    [Theory]
    [InlineData(0, "camera 12 Dock 500")]
    [InlineData(1, "camera 13 Undock 500")]
    [InlineData(2, "camera 0 None 0")]
    [InlineData(3, "camera 15 Tractor 500")]
    [InlineData(4, "camera 6 Gate 500")]
    [InlineData(5, "camera 10 Dock 500", "music out")]
    [InlineData(6, "camera 23 None 0")]
    [InlineData(7, "camera 16 Tractor 0")]
    [InlineData(8, "camera 25 None 0")]
    [InlineData(9)]
    [InlineData(-1)]
    public void ACameraBeginsItsManoeuvre(int message, params string[] heard)
    {
        var ship = Add(5);
        List<string> warp = [];
        ship.EffectSlots[0] = new WarpSound(warp);
        Client.ShipObjectId = 5;
        List<string> sounds = [];
        var before = EnbRslSoundSystem.LoadAudioResource;
        EnbRslSoundSystem.LoadAudioResource = (name, bus) =>
        {
            sounds.Add(Encoding.ASCII.GetString(name[..name.IndexOf((byte)0)]) + " " + bus);
            return null;
        };
        try { Run(0x92, new EnbPacketTestFrame().Net(message, 500)); }
        finally { EnbRslSoundSystem.LoadAudioResource = before; }
        Assert.Equal(heard, Heard);
        Assert.Equal(message == 5 ? ["Docking_Init 2"] : [], sounds);
        Assert.Equal((message is 4 or 5, message is 4 or 5 ? 1 : 0), (ship.HidesWarp, warp.Count));
        ship.EffectSlots[0] = null;
        Assert.Empty(Lines);
        Client.ShipObjectId = 6;                // no ship: reported, and the rest goes on
        Heard.Clear();
        Run(0x92, new EnbPacketTestFrame().Net(message, 500));
        Assert.Equal(heard, Heard);
        Assert.Equal(message is 4 or 5 ? 1 : 0, Lines.Count);
    }

    [Fact]
    public void WhatACameraLooksAtIsKeptInItsPlace()
    {
        List<string> log = [];
        var client = new Whole(log);
        try
        {
            client.StartCamera(12, EnbCameraTarget.Dock, 1);
            client.StartCamera(13, EnbCameraTarget.Undock, 2);
            client.StartCamera(15, EnbCameraTarget.Tractor, 3);
            client.StartCamera(6, EnbCameraTarget.Gate, 4);
            client.StartCamera(0, EnbCameraTarget.None, 5);
            Assert.Equal((1u, 2u, 3u, 4u), (client.DockTargetId13AC, client.UndockTargetId13B0, client.TractorTargetId13B4, client.GateTargetId13BC));
            Assert.Equal(["camera 12", "camera 13", "camera 15", "camera 6", "camera 0"], log);
            client.FadeMusicOut();              // no music yet
        }
        finally { client.Destroy(); }
    }

    private sealed class Station(List<string> log) : EnbClientView, IEnbCockpitView
    {
        public IEnbCockpitObject174? Object174 => null;
        public bool Byte18C { get; set; }
        public override void ReleaseClientViewRenderResources() => log.Add("released");
        public override void Destroy() => log.Add("deleted");
    }

    [Fact]
    public void TheClientGoesIntoAStationAndOutOfIt()
    {
        List<string> log = [];
        var assets = EnbW3DAssetManager.Instance;
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager { FileFactory = new EnbIniTestDocs.TextFiles("") };
        var client = new Whole(log) { LoadingView = new Map(log) };
        try
        {
            Lines.Clear();
            client.CloseStation(false, 0, 1);   // in none
            Assert.Equal((2, 1), (client.Mode, log.Count + 1));
            client.OpenStation(false, 55);      // there is no view for it
            Assert.Equal((0, 2, true), (client.StationId1324, client.Mode, client.CockpitView135C == null));
            Assert.Single(Lines);
            client.View = new Station(log);
            client.OpenStation(true, 55);
            Assert.Equal(["ask 0 55"], log);
            client.OpenStation(false, 55);
            Assert.Equal((55, 4, true, true), (client.StationId1324, client.Mode, client.CockpitView135C == client.View, client.IsInAvatarPresentation));
            Assert.Equal(55, client.SectorSounds1330!.Sector);
            client.OpenStation(false, 56);      // one is shown
            client.OpenStation(true, 56);       // in one: the server is not asked
            client.CloseStation(false, 56, 1);  // another one's
            Assert.Equal((55, 4), (client.StationId1324, client.Mode));
            client.CloseStation(true, 0, 0);
            Assert.Equal(["ask 0 55", "map |||", "ask 1 55"], log);
            Assert.Equal((55, 4), (client.StationId1324, client.Mode));
            client.CloseStation(false, 55, 5);
            Assert.Equal((0, 5, true), (client.StationId1324, client.Mode, client.CockpitView135C == null));
            client.CloseStation(true, 0, 0);    // in none: nothing
            Assert.Equal(["released", "deleted"], log[3..]);
        }
        finally
        {
            client.Destroy();
            EnbW3DAssetManager.Instance = assets;
        }
    }

    private sealed class Window(string name, List<string> log) : IEnbMainViewInterface
    {
        public bool Byte7C => true;
        public int Count3C { get; set; } = 1;
        public void Vt60() { }
        public void Vt64() { }
        public void Vt58() => log.Add("open " + name);
        public void Vt5C() => log.Add("close " + name);
        public void Vt88(EnbRenderObjClass? obj) { }
        public void Vt8C(EnbRenderObjClass? obj) { }
    }

    [Fact]
    public void TheWindowsOpenUnlessTheyShallStartClosed()
    {
        List<string> log = [];
        var client = new Whole(log);
        try
        {
            Lines.Clear();
            client.ShowMainWindows();
            Assert.Single(Lines);
            var view = client.MainView1354 = Blank<EnbMainView>();
            (view.Interface1D0, view.Interface1D4, view.Interface1D8, view.Interface1E4) = (new Window("a", log), new Window("b", log), new Window("c", log), new Window("d", log));
            client.ShowMainWindows();
            Assert.Equal(["open a", "open b", "open c"], log);
            log.Clear();
            client.HidesInterface137C = true;
            client.ShowMainWindows();
            Assert.Equal(["close a", "close b", "close c", "close d"], log);
        }
        finally
        {
            client.MainView1354 = null;
            client.Destroy();
        }
    }

    [Theory]
    [InlineData(1, EnbSClient.FrameResult.End3)]
    [InlineData(2, EnbSClient.FrameResult.End)]
    [InlineData(3, EnbSClient.FrameResult.End2)]
    [InlineData(0, EnbSClient.FrameResult.GoOn, 0x3AC)]
    [InlineData(4, EnbSClient.FrameResult.GoOn, 0x3BC)]
    [InlineData(-1, EnbSClient.FrameResult.GoOn, 0x3BC)]
    public void TheServerLetsTheClientGo(int kind, EnbSClient.FrameResult result, params int[] reported)
    {
        var client = new Whole([]) { LogoffKind138C = kind };
        try
        {
            Lines.Clear();
            Run(client, 0xBA, new EnbPacketTestFrame());
            Assert.Equal(result, client.Result);
            Assert.Equal(reported, Lines);
        }
        finally { client.Destroy(); }
        Run(0xBA, new EnbPacketTestFrame());
        Assert.Equal(["log off"], Heard);
    }
}
