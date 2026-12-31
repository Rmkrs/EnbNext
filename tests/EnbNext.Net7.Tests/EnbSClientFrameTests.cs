using System.Numerics;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.Net7.Retail;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The frame of the sclient and of an effect (00742B60, 00744260, 00744690, 006E6AD0).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbSClientFrameTests : IDisposable
{
    private const string Ini = """
        [EFFECT-1]
        EffectClass=SoundEffect
        Duration=1
        StartLinkID=2
        StartLinkDelay=0.25
        NextLinkID=3
        PassDurationToStartLink=yes
        [EFFECT-2]
        EffectClass=SoundEffect
        Duration=0.1
        [EFFECT-3]
        EffectClass=SoundEffect
        Duration=0.2
        [EFFECT-5]
        EffectClass=SoundEffect
        Duration=0.1
        NextLinkID=5
        [EFFECT-6]
        EffectClass=SoundEffect
        Duration=0.1
        StartLinkID=6
        """;

    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly IEnbFileFactory? _savedFiles = EnbClientGameObject.Files, _savedEffectFiles = EnbEffectFactory.FileFactory;
    private readonly EnbIniClass _savedEffects = EnbEffectFactory.EffectDefinitionIni;
    private readonly EnbReadFiles _read = new();
    private readonly List<(uint Text, int Line)> _reports = [];
    private readonly List<string> _log = [];
    private readonly Client _client;

    private sealed class Eye(int classId = 5) : EnbRenderObjClass
    {
        public override EnbRenderObjClass Clone() => throw new NotSupportedException();
        public override int GetClassId() => classId;
    }

    private sealed class Client(IEnbSClientTask task, List<string> log) : EnbSClient(task)
    {
        // What a station does to the ship is asked here, not its view: nothing is there of which one could be made.
        protected override IEnbCockpitView? MakeStation135C(int station) => null;

        protected override void ProcessInput() => log.Add("input " + FrameTime);
        protected override void ProcessTalk() => log.Add("talk");
        protected override void UpdateStation() => log.Add("station");
        protected override void ProcessDialogs() => log.Add("dialogs");
        protected override void ProcessFilms() => log.Add("films");
        protected override void ShowTrouble(bool on) => log.Add("lamp " + on);
        protected override void LeaveChatWindow() => log.Add("chat");
        protected override void SendViewNew() => log.Add("view is new");
        protected override void UpdateSound(EnbRenderObjClass? from) => log.Add("sound " + (from == null ? "map" : from.Transform.M14));
        public void SetCountdown(int count) => Countdown = count;
        public void LoseConnection() => IsConnectionLost = true;
    }

    private sealed class Task : IEnbSClientTask, IEnbBackLinked
    {
        public bool IsCurrent;
        public IEnbBackLinked? Owner04 => this;
        object? IEnbBackLinked.Field4 => IsCurrent ? this : null;
    }

    private sealed class Ear(List<string> log) : IEnbSClientCamera
    {
        public void Process() => log.Add("camera");
        public void QueueEvent(int cameraEvent) => log.Add("event " + cameraEvent);
        public bool RunsEngine => true;
        public bool Follows => false;
        public float Heading08 { get; set; }
        public float Distance0C { get; set; }
        public float Tilt10 { get; set; }
        public bool Moved28 { get; set; }
    }

    private sealed class View(List<string> log) : IEnbCockpitView, IEnbSClientLoadingView
    {
        public void Begin(ReadOnlySpan<byte> fromSector, ReadOnlySpan<byte> fromSystem, ReadOnlySpan<byte> toSector, ReadOnlySpan<byte> toSystem) => log.Add("begin");
        public IEnbCockpitObject174? Object174 => null;
        public void SetPresented(bool presented) { }
        public IEnbClientViewBase? GetClientViewBase() => null;
        public object? GetBoundSceneObject() => null;
        public void UpdateView() => log.Add("view");
        public int Render(bool flag)
        {
            log.Add("render " + flag);
            Drawn = EnbWW3D.SortingRenderer?.BatchDevicePresent;
            if (Fails) throw new InvalidOperationException("no picture");
            return 0;
        }

        public bool? Drawn;
        public bool Fails;
        public bool Byte68 { get; set; }
        public void BeginWithoutNames() { }
        public void ResetLoadedMap() { }
    }

    private sealed class Sound(List<string> log) : IEnbAudioCache
    {
        public void Flush() { }
        public void MuteForPresentation() => log.Add("mute");
        public void RestoreAfterPresentation() => log.Add("restore");
        public void ResumeBankSounds() => log.Add("resume");
    }

    private readonly Task _task = new();

    public EnbSClientFrameTests()
    {
        EnbRetailReport.DiagnosticManager = (_, _, _, line, format, argument) => _reports.Add((argument.Text == null ? argument.Address : format, line));
        EnbClientGameObject.Files = new EnbRawFileFactory(Path.Combine(Path.GetTempPath(), "enb-no-such-folder"));
        EnbLegoDefinition.Registry.Clear();
        EnbReadFiles.Legos = EnbRetailIniDocument.Parse("");
        EnbEffectFactory.EffectDefinitionIni = default;
        EnbEffectFactory.FileFactory = new EnbIniTestDocs.TextFiles(Ini.Replace("\r", ""));
        _client = new(_task, _log) { FrameTime = 1000, PlayerObjectId = 9, AudioCache = new Sound(_log) };
        _client.Connection1124 = EnbPacketCacheConnection.Create(EnbConnection.CreateNothing());
        _reports.Clear();
    }

    public void Dispose()
    {
        EnbConnection.Delete(&_client.Connection1124->Base.Base);
        _client.Destroy();
        _client.LocalPlayer.Destroy();
        EnbRetailReport.DiagnosticManager = _savedManager;
        EnbClientGameObject.Files = _savedFiles;
        EnbLegoDefinition.ReleaseIni();
        _read.Dispose();
        EnbEffectFactory.EffectDefinitionIni = _savedEffects;
        EnbEffectFactory.FileFactory = _savedEffectFiles;
    }

    private string[] TakeLog()
    {
        string[] log = [.. _log];
        _log.Clear();
        return log;
    }

    private sealed class Effect(EnbSClient client, uint id, uint start, uint duration, List<string> log) : EnbEffectBase(client, id, start, duration, 0)
    {
        protected internal override void Activate() => log.Add("start " + Id);
        protected internal override void Update() => log.Add("frame " + Id);
        protected internal override void Deactivate() => log.Add("end " + Id);
        protected internal override void Destruct()
        {
            log.Add("gone " + Id);
            base.Destruct();
        }
    }

    [Fact]
    public void AnEffectLivesItsTime()
    {
        var eye = new Eye();
        var effect = new Effect(_client, 1, 1000, 500, _log);
        Assert.True(effect.RunFrame());
        Assert.Equal([(0x00B92E20u, 0x9A)], _reports);
        effect.SetCamera(eye);
        _client.FrameTime = 999;
        Assert.True(effect.RunFrame());
        Assert.Empty(TakeLog());
        _client.FrameTime = 1010;
        Assert.True(effect.RunFrame());
        Assert.Equal(["start 1", "frame 1"], TakeLog());
        Assert.Equal((1010u, 1u), (effect.StartTime, effect.Flags & 3));
        _client.FrameTime = 1509;
        Assert.True(effect.RunFrame());
        Assert.Equal(["frame 1"], TakeLog());
        _client.FrameTime = 1510;
        Assert.False(effect.RunFrame());
        Assert.Equal(["end 1"], TakeLog());
        Assert.Equal(2u, effect.Flags & 3);
        Assert.False(effect.RunFrame());
        EnbEffectBase.End(effect);
        Assert.Equal(["gone 1"], TakeLog());
        Assert.Equal(1, eye.RefCount);
        // One without an end.
        effect = new Effect(_client, 2, 0, 0xFFFFFFFF, _log);
        effect.SetCamera(eye);
        effect.RunFrame();
        _client.FrameTime = 0x40000000;
        Assert.True(effect.RunFrame());
        TakeLog();
        EnbEffectBase.End(effect);
        Assert.Equal(["end 2", "gone 2"], TakeLog());
    }

    private EnbEffectBase Make(int definition, EnbRefCountClass eye)
    {
        var effect = EnbEffectFactory.CreateEffectFromDefinition(definition, 1, 0, _client.FrameTime, _client, 1f, [0f, 0f, 0f], 1f, -1, false)!;
        effect.SetCamera(eye);
        return effect;
    }

    [Fact]
    public void WhatHangsOnAnEffectFollowsIt()
    {
        var eye = new Eye();
        var effect = Make(1, eye);
        Assert.True(effect.RunFrame());
        var with = effect.StartChild!;
        Assert.Equal((1250u, 750u, 0u), (with.StartTime, with.Duration, with.Flags & 3));
        Assert.Same(eye, with.Camera);
        Assert.Null(effect.NextSibling);
        _client.FrameTime = 1250;
        Assert.True(effect.RunFrame());
        Assert.Equal(1u, with.Flags & 3);
        _client.FrameTime = 2000;
        Assert.True(effect.RunFrame());
        Assert.Null(effect.StartChild);
        var next = effect.NextSibling!;
        Assert.Equal((2000u, 200u, 1u), (next.StartTime, next.Duration, next.Flags & 3));
        _client.FrameTime = 2199;
        Assert.True(effect.RunFrame());
        _client.FrameTime = 2200;
        Assert.False(effect.RunFrame());
        Assert.Null(effect.NextSibling);
        EnbEffectBase.End(effect);
        Assert.Equal(1, eye.RefCount);
    }

    [Fact]
    public void ARingOfEffectsNeitherGrowsNorEndsTheClient()
    {
        var eye = new Eye();
        var effect = Make(5, eye);
        for (int i = 0; i < 500; i++)
        {
            Assert.True(effect.RunFrame());
            _client.FrameTime += 100;
        }
        Assert.InRange(eye.RefCount, 2, 4);
        EnbEffectBase.End(effect);
        Assert.Equal(1, eye.RefCount);
        Assert.Empty(_reports);
        effect = Make(6, eye);
        Assert.True(effect.RunFrame());
        Assert.Equal(1 + 65, eye.RefCount);
        Assert.Equal([(0x00B6E944u, 0)], _reports);
        _client.FrameTime += 100;
        Assert.False(effect.RunFrame());
        EnbEffectBase.End(effect);
        Assert.Equal(1, eye.RefCount);
    }

    [Fact]
    public void TheClientRunsItsObjects()
    {
        using var jets = EnbTestJets.Make();
        var shown = new[] { new Eye(), new Eye() };
        for (int i = 0; i < 2; i++)
        {
            var obj = EnbClientGameObject.Create(_client, 0, 20 + (uint)i);
            _client.AddGameObject(obj);
            obj.SetRenderObj(shown[i], 0, 1f);
            var away = EnbMatrix3D.Identity;
            away.M14 = 5f;
            shown[i].SetTransform(away);
        }
        _client.ProcessObjects();
        // Each is where its object is.
        Assert.All(shown, static eye => Assert.Equal(0f, eye.Transform.M14));
    }

    [Fact]
    public void TheClientRunsItsEffects()
    {
        var eye = new Eye();
        foreach (var (id, duration) in new[] { (3u, 100u), (3u + 0x101, 200u), (4u, 100u) })
        {
            var effect = new Effect(_client, id, 1000, duration, _log);
            _client.AddEffect(effect);
            effect.SetCamera(eye);
        }
        _client.ProcessEffects();
        Assert.Equal(6, TakeLog().Length);
        _client.FrameTime = 1100;
        _client.ProcessEffects();
        Assert.Equal(["end 3", "end 4", "frame 260", "gone 3", "gone 4"], TakeLog().Order());
        Assert.Equal(1, _client.Effects.Count);
        Assert.NotNull(_client.FindLiveEffectById(260));
        _client.FrameTime = 1200;
        _client.ProcessEffects();
        Assert.Equal((0, 1), (_client.Effects.Count, eye.RefCount));
    }

    [Fact]
    public void TheFrameHasItsOrder()
    {
        _client.LocalPlayer.Initialize(9);
        var player = &((EnbLocalPlayerAuxData*)_client.LocalPlayer.Player)->MusicID;
        _client.LocalPlayer.Player->Property.State = player->Property.State = 2;
        var view = new View(_log);
        _client.ActiveView1350 = view;
        _client.Camera = new Ear(_log);
        Assert.Equal(EnbSClient.FrameResult.GoOn, _client.RunFrame(2000, true));
        Assert.Equal(["lamp False", "input 2000", "talk", "films"], TakeLog());      // it loads
        Assert.Equal(2, (int)player->Property.State);
        _client.IsLoading = false;
        _client.RunFrame(2100, false);
        Assert.Equal(["lamp False", "talk", "camera", "view", "station", "dialogs", "films"], TakeLog());
        Assert.Equal((1, 2100u), ((int)player->Property.State, _client.FrameTime));
        _client.LoadingView = view;
        view.Byte68 = true;
        _client.CockpitView135C = view;
        _client.RunFrame(2200, true);
        Assert.Equal(["lamp False", "talk", "view", "station", "dialogs", "films"], TakeLog());
    }

    [Fact]
    public void ThePictureOfANewModeIsSilent()
    {
        var view = new View(_log);
        var ear = new Eye { Transform = EnbMatrix3D.Identity with { M14 = 7 } };
        _client.UpdatePicture();
        Assert.Empty(TakeLog());        // it loads
        _client.LoseConnection();
        _client.UpdatePicture();
        Assert.Equal(["mute", "restore"], TakeLog());
        _client.IsLoading = false;
        _client.ShowView(view);
        _client.SetCountdown(2);
        _client.Listener = ear;
        _client.UpdatePicture();
        Assert.Equal(["view is new", "mute", "render False", "restore", "sound 7"], TakeLog());
        _client.UpdatePicture();
        Assert.Equal(["mute", "render False", "restore", "resume", "sound 7"], TakeLog());
        _client.UpdatePicture();
        Assert.Equal(["render True", "sound 7"], TakeLog());
        _client.Listener = null;
        _client.LoadingView = view;
        _client.UpdatePicture();
        Assert.Equal(["render True"], TakeLog());
        view.Byte68 = true;
        _task.IsCurrent = true;
        _client.UpdatePicture();
        Assert.Equal(["chat", "render True", "sound map"], TakeLog());
    }

    [Fact]
    public void ASilentPictureIsNotDrawn()
    {
        var saved = EnbWW3D.SortingRenderer;
        var sorting = EnbWW3D.SortingRenderer = new EnbSortingRenderer();
        try
        {
            var view = new View(_log);
            _client.IsLoading = false;
            _client.ActiveView1350 = view;
            _client.SetCountdown(1);
            view.Fails = true;
            Assert.Throws<InvalidOperationException>(_client.UpdatePicture);
            Assert.Equal((false, true), (view.Drawn, sorting.BatchDevicePresent));
            Assert.Equal(["mute", "render False", "restore"], TakeLog());
            view.Fails = false;
            _client.UpdatePicture();
            Assert.Equal((false, true), (view.Drawn, sorting.BatchDevicePresent));
            _client.UpdatePicture();
            Assert.Equal((true, true), (view.Drawn, sorting.BatchDevicePresent));
        }
        finally { EnbWW3D.SortingRenderer = saved; }
    }

    [Fact]
    public void AnEarLooksAlongItsX()
    {
        var at = new EnbMatrix3D { M11 = 1, M12 = 2, M13 = 3, M14 = 4, M21 = 5, M22 = 6, M23 = 7, M24 = 8, M31 = 9, M32 = 10, M33 = 11, M34 = 12 };
        Assert.Equal(at, EnbSClient.ListenerOf(new Eye { Transform = at }));
        // A camera looks along its -z and has x to the right.
        var ear = EnbSClient.ListenerOf(new Eye(8) { Transform = at });
        foreach (var (row, x, y, z, w) in new[] { (new Vector4(ear.M11, ear.M12, ear.M13, ear.M14), 1f, 2f, 3f, 4f), (new(ear.M21, ear.M22, ear.M23, ear.M24), 5f, 6f, 7f, 8f),
            (new(ear.M31, ear.M32, ear.M33, ear.M34), 9f, 10f, 11f, 12f) })
        {
            Assert.Equal(-z, row.X, 1e-5f);
            Assert.Equal(-x, row.Y, 1e-5f);
            Assert.Equal(y, row.Z, 1e-5f);
            Assert.Equal(w, row.W);
        }
    }

    [Fact]
    public void OnlyTheOwnShipIsSteered()
    {
        _client.SteerSideways(1);           // no ship
        var ship = EnbClientGameObject.Create(_client, 1, 9);
        _client.AddGameObject(ship);
        _client.SetThrust(1, false);        // a ship that has no place yet
        EnbPositionState.Delete(ship.PositionState);
        EnbAdvancedPositionalData data = default;
        ship.PositionState = EnbLocalPlayerPositionState.New(1000, &data);
        var tree = (EnbShipAuxData*)ship.AuxDataTree;
        foreach (var (value, amount) in new[] { ((nint)(&tree->MaxTurnRate), 2f), ((nint)(&tree->MaxTiltRate), 4f), ((nint)(&tree->MaxSpeed), 50f), ((nint)(&tree->Acceleration), 30f) })
        {
            ((EnbAuxDataValue<float>*)value)->Value = amount;
            ((EnbAuxDataValue<float>*)value)->Property.State = 1;
        }
        var state = (EnbLocalPlayerPositionState*)ship.PositionState;
        (float Yaw, float Pitch, float Speed, uint Sequence) Now()
        {
            var key = (EnbShipKey*)((EnbKeyframedSpatialState*)state->Newest)->Current;
            return (MathF.Round(key->YawRate, 4), MathF.Round(key->PitchRate, 4), MathF.Round(key->SpeedTarget, 4), state->Sequence);
        }
        uint first = state->Sequence;
        _client.SteerSideways(0.5f);
        Assert.Equal((-0.1f, 0f, 0f, first + 1), Now());
        _client.SteerUpwards(-0.25f);
        Assert.Equal((-0.1f, 0.1f, 0f, first + 2), Now());
        _client.SteerSideways(0.00005f);
        Assert.Equal((0f, 0.1f, 0f, first + 3), Now());
        _client.Steer(-0.5f, 0.25f);
        Assert.Equal((0.1f, -0.1f, 0f, first + 5), Now());     // two controls
        _client.SteerUpwards(float.NaN);
        Assert.Equal((0.1f, first + 6), (Now().Yaw, Now().Sequence));
        Assert.NotEqual(-0.1f, Now().Pitch);
        Assert.False(float.IsNaN(Now().Pitch));
        _client.SetThrust(1, false);
        Assert.Equal(5f, Now().Speed);
        _client.SetThrust(1, true);
        Assert.Equal(1000f, Now().Speed);
        _client.SetThrust(0, false);
        Assert.Equal(0f, Now().Speed);
        ((IEnbInterfaceClient)_client).SetThrust(1);           // the player's own buttons: no faster than the ship can
        Assert.Equal(5f, Now().Speed);
        _client.SetThrust(0, false);
        first += 2;
        _client.StopSteering();
        Assert.Equal((0f, first + 11), (Now().Yaw, Now().Sequence));
        _client.SteerSideways(0.5f);
        _client.SteerSideways(float.NaN);
        Assert.Equal((0f, first + 13), (Now().Yaw, Now().Sequence));
        // The same state under another kind: it is not steered.
        static int AnotherKind(EnbPositionState* s) => 5;
        var real = ship.PositionState->Vt;
        var another = *real;
        another.Kind = &AnotherKind;
        ship.PositionState->Vt = &another;
        _client.SetThrust(1, true);
        _client.StopSteering();
        ship.PositionState->Vt = real;
        Assert.Equal((0f, first + 13), (Now().Speed, Now().Sequence));

        // On its way into a station it stops, ends its turn and levels.
        _client.SetThrust(1, false);
        _client.Steer(0.5f, 0.5f);
        Assert.Equal((5f, first + 16), (Now().Speed, Now().Sequence));
        var assets = EnbW3DAssetManager.Instance;
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager { FileFactory = new EnbIniTestDocs.TextFiles("") };
        try { _client.OpenStation(false, 5); }
        finally { EnbW3DAssetManager.Instance = assets; }
        Assert.Equal((0f, 0f, first + 19), (Now().Yaw, Now().Speed, Now().Sequence));
    }

    [Fact]
    public void AFrameTakesNothingFromTheHeap()
    {
        _client.IsLoading = false;
        _client.Effects.Register(new EnbEffectBase(_client, 1, 0, 0xFFFFFFFF, 0), null, new Eye());
        for (int round = 0; round < 2; round++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (uint i = 0; i < 500; i++) _client.ProcessObjects();
            if (round == 1) Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        }
        Assert.Equal(1, _client.Effects.Count);
    }
}
