using System.Numerics;
using System.Runtime.InteropServices;
using EnbNext.Net7.Retail;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The frame, making and releasing, and the sound.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbSClientFaultTests : IDisposable
{
    private readonly EnbSClientSequenceTests _globals = new();
    private readonly EnbInputState? _state = EnbInputHandlers.State;
    private readonly IEnbFileFactory? _effectFiles = EnbEffectFactory.FileFactory;
    private readonly EnbIniClass _effects = EnbEffectFactory.EffectDefinitionIni;

    public EnbSClientFaultTests() => EnbInputHandlers.State = new EnbInputState();

    public void Dispose()
    {
        EnbInputHandlers.State = _state;
        EnbEffectFactory.EffectDefinitionIni = _effects;
        EnbEffectFactory.FileFactory = _effectFiles;
        _globals.Dispose();
    }

    private sealed class Client : EnbSClient
    {
        public void Say(FrameResult result) => Result = result;
        public void Pictures(int count) => Countdown = count;
        public void Hear(EnbRenderObjClass? from) => UpdateSound(from);
    }

    private static void With(Action<Client> body) => EnbSClientSequenceTests.WithClientFiles(() =>
    {
        var client = new Client { FrameTime = 1000, PlayerObjectId = 9, Options = EnbSClientSequenceTests.OwnOptions() };
        client.MakeParts();
        client.Connection1124 = EnbPacketCacheConnection.Create(EnbConnection.CreateNothing());
        try { body(client); }
        finally
        {
            var connection = client.Connection1124; // until the end: the windows say goodbye
            EnbSClientSequenceTests.EndClient(client);
            if (connection != null) EnbConnection.Delete(&connection->Base.Base);
        }
    });

    // ---- the connection ----

    private static int s_waiting;
    private static bool Lost(EnbConnection* self) => true;
    private static bool Statistics(EnbConnection* self, float* sent, float* received, void* c, void* d, void* e, void* f, void* g)
    {
        *(int*)g = s_waiting;
        return true;
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void AConnectionThatIsLostOrSlow() => With(client =>
    {
        var chat = (EnbChatPanel)client.ChatPanel!;
        var vt = (EnbPacketCacheConnectionVt*)NativeMemory.AllocZeroed((nuint)sizeof(EnbPacketCacheConnectionVt));
        try
        {
            var connection = &client.Connection1124->Base.Base;
            *vt = *(EnbPacketCacheConnectionVt*)connection->Vt;
            vt->Base.GetStatistics = &Statistics;
            connection->Vt = &vt->Base;
            s_waiting = 15;
            client.RunFrame(1016, true);
            Assert.False(chat.IsTrouble25C);
            s_waiting = 16;
            client.RunFrame(1032, true);
            Assert.True(chat.IsTrouble25C);

            // What the last frame said is not said again.
            client.Say(EnbSClient.FrameResult.NextSector);
            Assert.Equal(EnbSClient.FrameResult.GoOn, client.RunFrame(1048, true));

            vt->Base.IsLost = &Lost;
            Assert.True(client.IsLoading);
            Assert.Equal((EnbSClient.FrameResult.End, false), (client.RunFrame(1064, true), client.IsConnectionLost));
            client.IsLoading = false;
            client.SetMode(0);
            Assert.Equal((EnbSClient.FrameResult.GoOn, true), (client.RunFrame(1080, true), client.IsConnectionLost));
            Assert.True(client.Connection1124->Base.Base.Vt != &vt->Base);
            Assert.True(((EnbQuestionWindow)client.MainView1354!.Object34!).Open7C);
        }
        finally { NativeMemory.Free(vt); }
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AFrameWithInputHasTheTimeOfTheTextures() => With(client =>
    {
        var dx8 = EnbWW3D.MeshRenderer!.Dx8;
        client.RunFrame(4321, false);
        Assert.NotEqual(4321u, dx8.TextureClock);
        client.RunFrame(4337, true);
        Assert.Equal(4337u, dx8.TextureClock);
    });

    // ---- the main view in a frame ----

    private sealed class Seen(List<string> log) : IEnbMainViewInterface
    {
        public bool Byte7C => false;
        public void Vt58() { }
        public void Vt5C() { }
        public void Vt60() { }
        public void Vt64() { }
        public int Count3C { get; set; } = 1;
        public void SelectView(uint index) => log.Add("view " + index);
        public void Apply0053E030(float value) => log.Add("value " + value);
        public void Vt88(EnbRenderObjClass? obj) { }
        public void Vt8C(EnbRenderObjClass? obj) => log.Add("sky " + (obj == null ? "none" : "some"));
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void AFrameSaysWhatTheMainViewShows() => With(client =>
    {
        var view = client.MainView1354!;
        List<string> log = [];
        var (behind, sky) = (view.Interface138, view.Interface1DC);
        (view.Interface138, view.Interface1DC) = (new Seen(log), new Seen(log));
        client.Value10F4 = 3;
        view.Byte130 = false;
        view.GetWorldScene()!.SetFogEnable(true);
        var moves = client.Camera;
        client.Camera = null;
        client.ProcessObjects();
        Assert.Equal(["view 3", "value 1", "sky none"], log);
        Assert.Equal((true, false), (view.Byte130, ((EnbSimpleSceneClass)view.GetWorldScene()!).FogEnabled));
        client.Camera = moves;
        (view.Interface138, view.Interface1DC) = (behind, sky);

        // One that has nothing to follow goes, and what it shows with it; the other stays.
        var ship = EnbClientGameObject.Create(client, 0, 20);
        client.AddGameObject(ship);
        ship.SetRenderObj(new EnbNullRenderObjClass("SHIP"), 0, 1f);
        EnbInfluenceObject Make() => new(client, -1, new EnbNullRenderObjClass("NONE"), EnbBaseAssetRenderObjectFactory.Basset!, EnbGameFiles.Factory, EnbRetailReport.ReportAssertionFailure);
        var (goes, stays) = (Make(), Make());
        stays.Tracked = ship;
        client.InfluenceObjects.Register(goes.Node);
        client.InfluenceObjects.Register(stays.Node);
        client.ProcessObjects();
        Assert.Equal(stays, Assert.Single(client.InfluenceObjects.List).Owner);
        Assert.Equal(1, client.InfluenceObjects.CountC8C);
        Assert.Null(goes.NebulaObject);
        Assert.NotNull(stays.NebulaObject);
    });

    // ---- the picture ----

    private sealed class Shown : IEnbPresentedView
    {
        public bool? Device;
        public void SetPresented(bool presented) { }
        public IEnbClientViewBase? GetClientViewBase() => null;
        public object? GetBoundSceneObject() => null;
        public void UpdateView() { }
        public int Render(bool flag)
        {
            Device = EnbWW3D.MeshRenderer!.Dx8.DevicePresent;
            return 0;
        }
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void ASilentPictureHasNoDeviceAndBringsInTheTextures() => With(client =>
    {
        var dx8 = EnbWW3D.MeshRenderer!.Dx8;
        client.IsLoading = false;
        var view = new Shown();
        client.ShowView(view);
        client.Pictures(1);
        Assert.True(dx8.DevicePresent);
        var task = Wait();
        client.UpdatePicture();
        Assert.Equal((false, true, true), (view.Device, dx8.DevicePresent, EnbTextureLoader.ToDevice.IsEmpty && EnbTextureLoader.ToLoader.IsEmpty));
        task.ReleaseRef();
        client.UpdatePicture();
        Assert.Equal(true, view.Device);
        client.ShowView(client.MainView1354);

        // A texture asked for beside the thread of the device waits for that thread (009493F0).
        static EnbTextureClass Wait()
        {
            var texture = EnbW3DAssetManager.Instance!.GetTexture("enb-not-there.tga", 1, 0, true)!;
            var beside = new Thread(() => EnbTextureLoader.RequestBackground(texture));
            beside.Start();
            beside.Join();
            Assert.False(EnbTextureLoader.ToDevice.IsEmpty);
            return texture;
        }
    });

    // ---- effects ----

    private const string Effects = """
        [EFFECT-0]
        EffectClass=SoundEffect
        Duration=0.1
        [EFFECT-1]
        EffectClass=SoundEffect
        Duration=0.2
        SFX=hum
        TriggerSFXRadius=10
        TriggerSFXMinElapsedTime=5
        TriggerSFXMaxElapsedTime=5
        [EFFECT-2]
        EffectClass=SoundEffect
        Duration=0.2
        SFX=hum
        [EFFECT-3]
        EffectClass=SoundEffect
        Duration=0.2
        NextLinkID=0
        StartLinkID=0
        [EFFECT-4]
        EffectClass=SoundEffect
        Duration=1
        StartLinkID=6
        StartLinkDelay=0.25
        PassDurationToStartLink=yes
        OffsetDurationPassedToStartLink=yes
        [EFFECT-5]
        EffectClass=SoundEffect
        Duration=0.2
        StartLinkID=6
        StartLinkDelay=0.25
        PassDurationToStartLink=yes
        [EFFECT-6]
        EffectClass=SoundEffect
        Duration=0.1
        """;

    private static EnbEffectBase Make(EnbSClient client, int definition, EnbRefCountClass eye)
    {
        EnbEffectFactory.EffectDefinitionIni = default;
        EnbEffectFactory.FileFactory = new EnbIniTestDocs.TextFiles(Effects.Replace("\r", ""));
        var effect = EnbEffectFactory.CreateEffectFromDefinition(definition, 1, 0, client.FrameTime, client, 1f, [0f, 0f, 0f], 1f, -1, false)!;
        effect.SetCamera(eye);
        return effect;
    }

    private sealed class Placed(EnbSClient client, uint duration) : EnbEffectBase(client, 7, 1000, duration, 0)
    {
        public Vector3 At;
        public override Vector3 PlaceFor(Vector3 p) => At;
    }

    private static Vector3 PlaceOf(EnbEffectBase effect)
    {
        var placed = (EnbSoundSceneObj*)effect.Sound->Base.Vt->AsSound3D(&effect.Sound->Base);
        Assert.True(placed != null);
        Vector3 at;
        placed->Vt->GetPosition(placed, &at);
        return at;
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void TheSoundOfAnEffect() => With(client =>
    {
        var eye = new EnbCameraClass();
        client.FrameTime = 1000;
        // One that comes again and again waits for the camera to be near: at 10 it still is.
        var effect = Make(client, 1, eye);
        eye.SetPosition(new Vector3(0f, 0f, 10.001f));
        Assert.True(effect.RunFrame());
        Assert.True(effect.Sound == null);
        eye.SetPosition(new Vector3(0f, 0f, 10f));
        Assert.True(effect.RunFrame());
        Assert.True(effect.Sound != null);
        client.FrameTime = 1200;
        Assert.False(effect.RunFrame());
        Assert.True(effect.Sound == null);      // it ends with the effect
        EnbEffectBase.End(effect);

        client.FrameTime = 1000;
        effect = Make(client, 2, eye);
        Assert.True(effect.RunFrame());
        Assert.True(effect.Sound != null);
        EnbEffectBase.End(effect);

        // It goes with the effect.
        var moving = new Placed(client, 1000) { At = new Vector3(1f, 2f, 3f) };
        moving.SetCamera(eye);
        moving.Sfx.Assign("hum\0"u8);
        moving.RunFrame();
        Assert.Equal(new Vector3(1f, 2f, 3f), PlaceOf(moving));
        moving.At = new Vector3(4f, 5f, 6f);
        moving.RunFrame();
        Assert.Equal(new Vector3(4f, 5f, 6f), PlaceOf(moving));
        EnbEffectBase.End(moving);
        Assert.Equal(1, eye.RefCount);
        eye.ReleaseRef();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void WhatHangsOnAnEffectHasItsNumberAndItsTime() => With(client =>
    {
        var eye = new EnbCameraClass();
        client.FrameTime = 1000;
        // 0 is an effect too.
        var effect = Make(client, 3, eye);
        effect.RunFrame();
        Assert.NotNull(effect.StartChild);
        client.FrameTime = 1200;
        effect.RunFrame();
        Assert.NotNull(effect.NextSibling);
        EnbEffectBase.End(effect);

        // The whole time, though it starts later; and without that wish never less than none: then it has its own.
        foreach (var (definition, duration) in new[] { (4, 1000u), (5, 100u) })
        {
            client.FrameTime = 1000;
            effect = Make(client, definition, eye);
            effect.RunFrame();
            Assert.Equal((definition, duration), (definition, effect.StartChild!.Duration));
            EnbEffectBase.End(effect);
        }

        // One behind it that is over, but not what hangs on that one, stays; and what hangs on an effect keeps it.
        client.FrameTime = 1000;
        var first = new Placed(client, 100);
        var second = new Placed(client, 50);
        var last = new Placed(client, 500);
        foreach (var each in new[] { first, second, last }) each.SetCamera(eye);
        first.RunFrame();
        second.RunFrame();
        second.StartChild = last;
        client.FrameTime = 1100;
        Assert.True(second.RunFrame());
        Assert.Equal(2u, second.Flags & 3);
        first.NextSibling = second;
        Assert.True(first.RunFrame());
        Assert.Same(second, first.NextSibling);
        client.FrameTime = 1700;
        Assert.False(first.RunFrame());
        EnbEffectBase.End(first);
        Assert.Equal(1, eye.RefCount);
        eye.ReleaseRef();
    });

    // ---- made and let go ----

    [InstalledRetailFact(windowsOnly: true)]
    public void WhatTheClientMadeIsLetGoWhole() => With(client =>
    {
        client.IsLoading = false;
        client.SetMode(0);
        Assert.Equal(9u, client.LocalPlayer.PlayerVar->ObjectId);
        client.Galaxy12A0->ShowsAll98 = true;
        client.EnterSectorSounds(5);
        client.Hear(new EnbCameraClass { Transform = EnbMatrix3D.Identity });
        var (keys, sector) = (client.Keys1270!, client.SectorSounds1330!);
        Assert.NotEqual(0, sector.Layers.Length);
        Assert.NotEqual(0, keys.Buckets);
        client.Hear(null);      // the loading map
        Assert.Equal((0, null), (sector.Layers.Length, client.SectorSounds1330));
        client.EnterSectorSounds(5);
        sector = client.SectorSounds1330!;
        client.Pictures(0);
        var (before, shown) = (EnbWW3D.FrameCount, EnbWW3D.MeshRenderer!.Dx8.PresentedFrames);
        client.ReleaseParts();
        Assert.Equal((2, 2, 0, 0), ((int)(EnbWW3D.FrameCount - before), (int)(EnbWW3D.MeshRenderer.Dx8.PresentedFrames - shown), keys.Buckets, sector.Layers.Length));
        Assert.True(client.Options!.GetBoolean("Galaxymap_Show_All"u8));

        // Made again it begins as the first time.
        client.MakeParts();
        Assert.Equal(3, client.Countdown);
        var menu = ((EnbInitializationView)client.View1358!).Menu4C!;
        HashSet<Vector3> places = [];       // each of the five buttons is a part of its own
        for (var node = menu.Mesh84.Chain20.Head4; node is not null; node = node.Next0)
        {
            ((EnbUiButtonGadget)node.Value4!).GetBox(out var box);
            places.Add(box.Center);
        }

        Assert.Equal(5, places.Count);

        // What it does by itself it does again and again.
        menu.Open();
        Assert.Equal(1, ((EnbBridgeMeshAnimationItem)((EnbBridgeMeshMemberNode)menu.Mesh84.List30.Head.Next!).Item0C!).Cycle24);
        menu.Close();
    });
}
