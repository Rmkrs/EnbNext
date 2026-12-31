using System.Text;
using EnbNext.Engine;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;
using GutterWorld = EnbNext.Net7.Tests.EnbGutterDataTests.World;

namespace EnbNext.Net7.Tests;

/// <summary>The target that the server names goes to the chat, the radar and the scanner (00512400), and the radar in a frame of the client (00512A00).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbMainViewTargetTests
{
    private sealed class Cockpit(EnbScannerWindow? scanner) : IEnbSClientCockpit
    {
        public EnbScannerWindow? ScannerD4 => scanner;
        public EnbClientGameObject? ShownTarget => scanner?.Target88;
        public void ResetForStart() { }
        public bool Byte7C => false;
        public void Vt58() { }
        public int Count3C { get; set; } = 1;
        public void Vt60() { }
        public void Vt64() { }
        public void Vt5C() { }
        public void Vt88(EnbRenderObjClass? obj) { }
    }

    private sealed class Chat : IEnbChatPanel
    {
        public readonly List<string> Said = [];
        public uint Target118 { get; set; }
        public float? LowerEdge138 => null;
        public void SetTarget(uint id, bool isPlayer) => Said.Add($"{id} {isPlayer}");
        public void RebuildDestinations() { }
        public void NextDestination(bool back) { }
        public bool SelectLastChannel() => false;
        public bool SelectChannel(int channel) => false;
        public void SelectPlayer(byte* name) { }
        public void OpenReplyMenu(bool on) { }
    }

    /// <summary>The parts of the view as they are, and a look at the moment they have their step.</summary>
    private sealed class Looks(IEnbClientViewUi own, Action look) : IEnbClientViewUi
    {
        public object? CreateAndAttachObject34(EnbUiView view, IEnbMainViewUiView view1C, EnbCameraClass? camera20) => own.CreateAndAttachObject34(view, view1C, camera20);
        public void ReleaseObjects(EnbUiView view, object? object34) => own.ReleaseObjects(view, object34);
        public void UpdateUiSystems(EnbUiView view, object? object34)
        {
            look();
            own.UpdateUiSystems(view, object34);
        }
        public void UpdateInterfaceShake(EnbMainView view) => own.UpdateInterfaceShake(view);
    }

    private sealed class Stage : IDisposable
    {
        public readonly GutterWorld World;
        public readonly EnbMainView View;
        public readonly EnbScannerWindow Scanner;
        public readonly Chat Chat = new();
        public readonly EnbTargeting Targeting;
        private readonly EnbOptionsManager _options;

        public Stage(Rig rig)
        {
            World = new GutterWorld(rig);
            _options = EnbOptionsManager.Load(9, default, rig.Files);
            View = new EnbMainView { Client = World.Client };
            View.InitializeRenderResources(EnbW3DAssetManager.Instance!.Dx8!, false, 0, _options);
            World.Client.MainView1354 = View;
            World.Client.ChatPanel = Chat;
            Targeting = World.Client.Targeting12A4 = new EnbTargeting(World.Client);
            var layer = new EnbRenderLayer();
            layer.SetScene(View.GetScene());
            layer.SetCamera(View.GetUiCamera());
            Scanner = new EnbScannerWindow(View, in layer);
            layer.Release();
            Scanner.Load();
            Scanner.Open();
            View.Interface138 = new EnbTestInterface { Count3C = 1 };
            View.Interface1DC = new EnbTestInterface { Count3C = 1 };
            View.Interface1D0 = new Cockpit(Scanner);
            Name(0, "", "", 0);
            rig.Said.Clear();
        }

        /// <summary>One with a look, which the display of the target wants.</summary>
        public void Add(uint id, byte type)
        {
            using (EnbTestJets.Make()) World.Add(id, type).SetRenderObj(EnbW3DAssetManager.Instance!.CreateRenderObj("vb_scan")!, 0, 1f);
            World.Rig.Said.Clear();
        }

        public EnbRadarSystem Radar => (EnbRadarSystem)View.Radar80!;
        private EnbShipAuxData* Tree => (EnbShipAuxData*)World.Player.AuxDataTree;

        /// <summary>What the server says of the target.</summary>
        public void Name(uint id, string danger, string sound, int level, uint state = 2)
        {
            Tree->TargetGameID.Value = (int)id;
            Tree->TargetGameID.Property.State = state;
            Set(&Tree->TargetThreat, danger, 1);
            Set(&Tree->TargetThreatSound, sound, 1);
            Tree->TargetThreatLevel.Value = level;
            Tree->TargetThreatLevel.Property.State = 1;
        }

        public void Forget()
        {
            Tree->TargetThreat.Property.State = Tree->TargetThreatSound.Property.State = Tree->TargetThreatLevel.Property.State = 0;
        }

        private static void Set(EnbAuxDataString* to, string text, uint state)
        {
            EnbRuntimeHeap.Free(to->Value);
            fixed (byte* bytes = Encoding.Latin1.GetBytes(text + "\0")) to->Value = EnbRuntimeHeap.StrDup(bytes);
            to->Property.State = state;
        }

        public (uint Radar, uint Scanner) Targets => (Radar.Target?.ObjectId ?? 0, Scanner.Target88?.ObjectId ?? 0);

        public string? Danger => Scanner.Danger1A8 is { } text && !text.IsHidden() ? Rig.TextOf(text).TrimEnd() : null;

        public string[] Told()
        {
            string[] said = [.. Chat.Said];
            Chat.Said.Clear();
            return said;
        }

        public void Dispose()
        {
            View.Interface1D0 = null;
            Scanner.Close();
            Scanner.SetView(null, false);
            Scanner.Release();
            World.Client.ChatPanel = null;
            View.ReleaseRenderResources();
            World.Client.MainView1354 = null;
            View.Destroy();
            _options.Destroy();
            World.Dispose();
        }
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void The_target_goes_to_all_three() => Rig.With(rig =>
    {
        using var stage = new Stage(rig);
        stage.Add(3, 0);
        stage.Add(4, 1);
        stage.Add(5, 1);
        stage.Name(3, "Very hard", "", -1);
        stage.Targeting.IsPending10 = true;
        var (own, seen) = (stage.View.ClientViewUi, (0u, 0u));
        stage.View.ClientViewUi = new Looks(own, () => seen = stage.Targets);
        stage.View.UpdateView();
        stage.View.ClientViewUi = own;
        Assert.Equal((3u, 3u), seen); // first of all, so the windows have it in the same frame
        Assert.Equal((3u, 3u), stage.Targets);
        Assert.Equal("Very hard", stage.Danger);
        Assert.Equal(["0 False"], stage.Told());
        Assert.False(stage.Targeting.IsPending10);
        // The same one: only the waiting ends, and only with an update.
        stage.Name(3, "Easy", "", 0, 1);
        stage.Targeting.IsPending10 = true;
        stage.View.UpdateView();
        Assert.True(stage.Targeting.IsPending10);
        stage.Name(3, "Easy", "", 0);
        stage.View.UpdateView();
        Assert.False(stage.Targeting.IsPending10);
        Assert.Equal("Very hard", stage.Danger);
        Assert.Empty(stage.Told());
        // A player: who is spoken to, unless it is so already.
        stage.Name(4, "Hard", "", 2, 1);
        stage.View.UpdateView();
        Assert.Equal((4u, 4u), stage.Targets);
        Assert.Equal("Combat Level 2", stage.Danger);
        Assert.Equal(["4 True"], stage.Told());
        stage.Chat.Target118 = 5;
        stage.Name(5, "", "", 0);
        stage.View.UpdateView();
        Assert.Equal((5u, 5u), stage.Targets);
        Assert.Empty(stage.Told());
        // One that is not in the sector: none, and it is asked for in each frame until it is there.
        stage.Name(99, "Hard", "", 1);
        stage.View.UpdateView();
        Assert.Equal((0u, 0u), stage.Targets);
        Assert.Equal(["0 False"], stage.Told());
        stage.View.UpdateView();
        Assert.Equal(["0 False"], stage.Told());
        stage.Add(99, 0);
        stage.View.UpdateView();
        Assert.Equal((99u, 99u), stage.Targets);
        stage.Told();
        stage.Name(0, "", "", 0);
        stage.View.UpdateView();
        Assert.Equal((0u, 0u), stage.Targets);
        Assert.Equal(["0 False"], stage.Told());
        Assert.Empty(rig.Said);
        EnbAllocations.None(50, stage.View.RefreshTarget);
        uint before = 0;
        for (int i = 0; i < 12; i++)
        {
            stage.Name(3, "Very hard", "threat_1.wav", -1);
            stage.View.UpdateView();
            stage.Name(0, "Nobody at all", "", -1);
            stage.View.UpdateView();
            uint used = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
            if (i < 2) before = used;
            else Assert.Equal(before, used);
        }
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void What_is_missing_is_said() => Rig.With(rig =>
    {
        using var stage = new Stage(rig);
        stage.Add(3, 0);
        // A number that is not valid is no target.
        stage.Name(3, "", "", 0, 0);
        stage.View.RefreshTarget();
        Assert.Equal((0u, 0u), stage.Targets);
        stage.Name(3, "Hard", "", 1, 1);
        stage.Forget();
        stage.View.RefreshTarget();
        Assert.Equal([$"{0x5A4}", $"{0x5A5}", $"{0x5A6}"], rig.Said);
        Assert.Equal((3u, 3u), stage.Targets);
        Assert.True(string.IsNullOrEmpty(stage.Danger));
        rig.Said.Clear();
        stage.World.Client.Targeting12A4 = null;
        stage.Name(3, "", "", 0);
        stage.View.RefreshTarget();
        Assert.Equal([$"{0x594}"], rig.Said);
        rig.Said.Clear();
        // Without the chat, the radar or the scanner.
        stage.World.Client.ChatPanel = null;
        stage.Name(0, "", "", 0, 1);
        stage.View.RefreshTarget();
        Assert.Equal((0u, 0u), stage.Targets);
        stage.View.Interface1D0 = new Cockpit(null);
        stage.Name(3, "", "", 0, 1);
        stage.View.RefreshTarget();
        Assert.Equal((0u, 0u), stage.Targets);
        stage.World.Client.PlayerObjectId = 77;
        stage.View.RefreshTarget();
        stage.World.Client.PlayerObjectId = 9;
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_frame_of_the_client_goes_through_the_radar() => Rig.With(rig =>
    {
        using var stage = new Stage(rig);
        var client = stage.World.Client;
        client.Mouse = new EnbInterfaceMouse(client);
        EnbInputHandlers.Mouse = new EnbInterfaceTextTestSetup.Pointer(0.5f, 0.5f);
        EnbMainView.CreateBootCamera(stage.View);
        stage.Add(3, 0);
        client.Connection1124 = EnbPacketCacheConnection.Create(EnbConnection.CreateNothing());
        stage.Name(3, "", "", 0, 1);
        client.IsLoading = false;
        client.RunFrame(1000, false);
        Assert.Equal(0, client.RadarCount1354); // no view is shown
        var other = new EnbMainView { Client = client };
        client.ActiveView1350 = other;
        client.RunFrame(1008, false);
        Assert.Equal(0, client.RadarCount1354); // another one
        client.ActiveView1350 = null;
        other.Destroy();
        client.ActiveView1350 = stage.View;
        client.RunFrame(1016, false);
        Assert.Equal((3u, 3u), stage.Targets);
        Assert.Equal(1, client.RadarCount1354);
        Assert.NotNull(EnbGutterData.FindOrCreate(client.FindClientObjectByObjectId(3)!, false)?.IconRenderObject?.PeekScene());
        // The star map, while its window shows it.
        client.Galaxy12A0 = EnbRetailHeap.AllocateMemory<EnbGalaxyMapClient>();
        EnbGalaxyMapClient.Construct(client.Galaxy12A0, false);
        var map = new EnbStarMapWindow(client);
        map.Load();
        map.SetView(stage.View, false);
        var windows = new EnbStarMapInterfaceTests.Windows(client, map);
        client.Player1284 = windows;
        client.RunFrame(1024, false);
        Assert.Null(EnbStarMapObjectPresentation.FindOrCreate(stage.World.Player, false)?.IconScene());
        map.Open();
        client.RunFrame(1032, false);
        Assert.Same(map.StarMapA0.Scene08, EnbStarMapObjectPresentation.FindOrCreate(stage.World.Player, false)!.IconScene());
        client.Player1284 = null;
        windows.Release();
        map.SetView(null, false);
        map.Release();
        EnbGalaxyMapClient.Destruct(client.Galaxy12A0);
        EnbRetailHeap.FreeMemory(client.Galaxy12A0);
        client.Galaxy12A0 = null;
        client.ActiveView1350 = null;
        EnbConnection.Delete((EnbConnection*)client.Connection1124);
        client.Connection1124 = null;
        ((EnbInterfaceMouse)client.Mouse).Destroy();
        client.Mouse = null;
    });
}
