using System.Text;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The sclient and what others ask it (007405E0, 00740BB0, 0074C7B0..0074C960, 0074D570..0074D8B0, 00744B60..00745160).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbSClientTests : IDisposable
{
    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly IEnbFileFactory? _savedFiles = EnbClientGameObject.Files;
    private readonly EnbReadFiles _read = new();
    private readonly List<(uint Text, int Line)> _reports = [];
    private readonly EnbSClient _client;

    private sealed class Task : IEnbSClientTask, IEnbBackLinked
    {
        public object? Current;
        public IEnbBackLinked? Owner04 => this;
        object? IEnbBackLinked.Field4 => Current;
    }

    private readonly Task _task = new();

    public EnbSClientTests()
    {
        EnbRetailReport.DiagnosticManager = (_, _, _, line, format, argument) => _reports.Add((argument.Text == null ? argument.Address : format, line));
        EnbClientGameObject.Files = new EnbRawFileFactory(Path.Combine(Path.GetTempPath(), "enb-no-such-folder"));
        EnbLegoDefinition.Registry.Clear();
        EnbReadFiles.Legos = EnbRetailIniDocument.Parse("");
        _client = new(_task) { FrameTime = 1000, PlayerObjectId = 9 };
        _client.LocalPlayer.Initialize(9);
        _reports.Clear();
    }

    public void Dispose()
    {
        if (_client.Address != 0) _client.Destroy();
        _client.LocalPlayer.Destroy();
        EnbRetailReport.DiagnosticManager = _savedManager;
        EnbClientGameObject.Files = _savedFiles;
        EnbLegoDefinition.ReleaseIni();
        _read.Dispose();
    }

    private EnbClientGameObject Add(uint id, byte type)
    {
        var obj = EnbClientGameObject.Create(_client, type, id);
        _client.AddGameObject(obj);
        _reports.Clear();
        return obj;
    }

    private static void SetPvp(EnbClientGameObject obj)
    {
        var value = &((EnbShipAuxData*)obj.AuxDataTree)->IsInPVP;
        value->Value = 1;
        value->Property.State = 2;
    }

    [Fact]
    public void ANewClientLoads()
    {
        Assert.Equal((2, 3, 3, -1, 0), (_client.Mode, _client.NextMode, _client.Countdown, _client.EnvironmentBaseId, _client.StartId1138));
        Assert.Equal((true, false, 1), (_client.IsLoading, _client.IsConnectionLost, _client.ViewMode117C));
        Assert.Equal((1, true), ((int)_client.LandFlag, _client.OverbrightOnCreate));
        IEnbMainViewFrameClient view = _client;
        Assert.Equal((0f, 0f, 10000f, 10000f), (view.FogStart10EC, view.FogEnd10F0, view.Fog10FC, view.Fog1100));
        Assert.Equal((false, false, false, true, false), (view.Byte10F8, view.Byte10F9, view.Byte10FA, view.Byte1198, view.Byte1155));
        _client.Graphics = new(1, 2, 3, 4, 5, 6);
        Assert.Equal((1, 2, 3, 4, 5), (view.DefaultSpacePoly, view.Value115C, view.DefaultLandPoly, view.DefaultLandDetail, view.DefaultTextureReduction));
        Assert.Same(_client, _client.GetSClient());
        Assert.Same(_client, ((IEnbInterfaceClient)_client).GetSClient());
        Assert.Empty(_reports);
    }

    [Fact]
    public void TheTargetsPictureHasThePolygonsAndTheLight()
    {
        IEnbInterfaceClient window = _client;
        _client.Graphics = new(12000, 2, 3, 4, 5, 6);
        Assert.Equal((9u, 12000, false), (window.PlayerId112C, window.SpacePolygons, window.GetSectorLight(out _, out _)));
        var view = new EnbMainView { GraphicsDefault = true, GraphicsSpacePoly = 50f };
        _client.MainView1354 = view;
        Assert.Equal((12000, false), (window.SpacePolygons, window.GetSectorLight(out _, out _)));
        view.GraphicsDefault = false;
        Assert.Equal(24000, window.SpacePolygons);
        view.OrbitalManager = new EnbOrbitalManager(null, new EnbMainViewOrbitalView(view), null);
        view.OrbitalManager.SetLightColor(0, [0.5f, 0.25f, 0.125f, 0.75f]);
        view.OrbitalManager.SetLightColor(1, [9f, 9f, 9f, 9f]);
        Assert.True(window.GetSectorLight(out var colour, out float intensity));
        Assert.Equal((new System.Numerics.Vector3(0.5f, 0.25f, 0.125f), 0.75f), (colour, intensity));
        view.OrbitalManager = null;
        _client.MainView1354 = null;
    }

    [Fact]
    public void TheWindowsAndTheObjectsSeeItsFields()
    {
        IEnbInterfaceClient window = _client;
        _client.AvatarId = 0x1_0000_0002;
        window.SetCameraTurned(77, 5);
        Assert.Equal((1000u, 0x1_0000_0002, 77u, 5, true, false), (window.FrameTime10BC, window.AvatarId12E8, _client.CameraTurnedTime, _client.CameraTurned12B4,
            window.IsOutside117C, window.IsHeld1368));
        _client.CameraModes.Set(0);
        Assert.False(window.IsOutside117C);
        Assert.Throws<InvalidOperationException>(() => window.Mouse1274);
        Assert.Throws<InvalidOperationException>(() => window.Camera12A8);
        Assert.Equal((0xFFFFFFFFu, 0xFFFFFFFEu, -2), (_client.TakeOwnEffectId(), _client.TakeOwnEffectId(), _client.NextOwnId));
        IEnbMainViewFrameClient view = _client;
        _client.ServerTimeOffset = -5;
        Assert.Equal((1000u, -5L), (view.Time10BC, view.Time10C0));
        var ship = Add(9, 1);
        var name = &((EnbShipAuxData*)ship.AuxDataTree)->Name;
        Assert.True(window.FindAuxDataText(ship, "Name"u8) == null);
        name->Property.State = 1;
        Assert.True(window.FindAuxDataText(ship, "Name"u8) == name);
        Assert.Same(ship, window.GetPlayerObject());
    }

    [Fact]
    public void TheTaskSaysWhetherItIsTheCurrentOne()
    {
        Assert.False(_client.IsStateCurrent());
        _task.Current = new object();
        Assert.False(_client.IsStateCurrent());
        _task.Current = _task;
        Assert.True(_client.IsStateCurrent());
        var alone = new EnbSClient();
        Assert.False(alone.IsStateCurrent());
        alone.Destroy();
    }

    private sealed class Loading : IEnbSClientLoadingView
    {
        public void Begin(ReadOnlySpan<byte> fromSector, ReadOnlySpan<byte> fromSystem, ReadOnlySpan<byte> toSector, ReadOnlySpan<byte> toSystem) { }
        public int Drawn, Reset;
        public bool Byte68 { get; set; }
        public void BeginWithoutNames() => throw new NotSupportedException();
        public void ResetLoadedMap() => Reset++;
        public int Render(bool flag) => flag ? ++Drawn : 0;
    }

    [Fact]
    public void WhileItIsHeldBackTheLoadingMapIsDrawn()
    {
        var map = new Loading();
        _task.Current = _task;
        _client.RenderStalledView();
        _client.ResetLoadedMap();
        _client.LoadingView = map;
        _client.RenderStalledView();
        Assert.Equal((0, false), (map.Drawn, ((IEnbInterfaceClient)_client).IsHeld1368));
        map.Byte68 = true;
        _client.RenderStalledView();
        Assert.Equal((1, true), (map.Drawn, ((IEnbInterfaceClient)_client).IsHeld1368));
        _task.Current = null;
        _client.RenderStalledView();
        _client.ResetLoadedMap();
        Assert.Equal((1, 1), (map.Drawn, map.Reset));
    }

    private sealed class Cockpit : IEnbSClientCockpit
    {
        public int Reset;
        public EnbClientGameObject? ShownTarget { get; set; }
        public void ResetForStart() => Reset++;
        public bool Byte7C => false;
        public void Vt58() { }
        public int Count3C { get; set; } = 1;
        public void Vt60() { }
        public void Vt64() { }
        public void Vt5C() { }
        public void Vt88(EnbRenderObjClass? obj) { }
    }

    [Fact]
    public void AStartEndsTheLoading()
    {
        _client.PrepareMainViewForStart();
        Assert.False(_client.IsLoading);
        Assert.Equal([(0x00B98A2Cu, 0x86E)], _reports);
        _reports.Clear();
        _client.MainView1354 = new EnbMainView();
        Assert.Null(_client.GetMainViewTarget());
        _client.IsLoading = true;
        _client.PrepareMainViewForStart();
        Assert.False(_client.IsLoading);
        Assert.Equal([(0x00B98A20u, 0x870)], _reports);
        _reports.Clear();
        var cockpit = new Cockpit { ShownTarget = Add(3, 1) };
        _client.MainView1354.Interface1D0 = cockpit;
        _client.PrepareMainViewForStart();
        Assert.Equal(1, cockpit.Reset);
        Assert.Same(cockpit.ShownTarget, _client.GetMainViewTarget());
        Assert.Empty(_reports);
        _client.MainView1354 = null;
    }

    [Fact]
    public void TheGroupIsWhoHasAName()
    {
        var group = &((EnbLocalPlayerAuxData*)_client.LocalPlayer.Player)->GroupInfo;
        var last = (EnbGroupMemberAuxData*)group->Members.Begin[4];
        byte* before = last->Name.Value, some = stackalloc byte[] { (byte)'A', 0 };
        group->IsGroupLeader.Value = 1;
        last->Name.Value = some;
        Assert.Equal((false, false), (_client.IsInGroup(), _client.IsGroupLeader()));      // not valid yet
        group->Object.Property.State = 1;
        Assert.Equal((true, true), (_client.IsInGroup(), _client.IsGroupLeader()));
        last->Name.Value = null;
        Assert.False(_client.IsInGroup());
        last->Name.Value = before;
        group->IsGroupLeader.Value = 0;
        Assert.Equal((false, false), (_client.IsInGroup(), _client.IsGroupLeader()));
        var alone = new EnbSClient();
        Assert.Equal((false, false), (alone.IsInGroup(), alone.IsGroupLeader()));
        alone.Destroy();
        Assert.Empty(_reports);
    }

    [Fact]
    public void WhoAttacksAndWhoFights()
    {
        Assert.False(_client.HasPvpChangedWith(null));
        Assert.Equal([(0x00B9A3D4u, 0x11C8)], _reports);
        var player = Add(9, 1);
        Assert.False(_client.HasPvpChangedWith(null));
        Assert.Equal([(0x00B7EAFCu, 0x11C9)], _reports);
        var other = Add(10, 1);
        Assert.Equal((false, false), (_client.HasPvpChangedWith(other), _client.IsPlayerAttacked()));
        SetPvp(other);
        Assert.Equal((true, false), (_client.HasPvpChangedWith(other), _client.HasPvpChangedWith(player)));
        SetPvp(player);
        Assert.True(_client.HasPvpChangedWith(player));
        // In PvP as before: nothing has changed.
        ((EnbShipAuxData*)player.AuxDataTree)->IsInPVP.Property.State = ((EnbShipAuxData*)other.AuxDataTree)->IsInPVP.Property.State = 1;
        Assert.Equal((true, false), (other.IsInPvp(), _client.HasPvpChangedWith(other)));
        SetPvp(player);
        Assert.True(_client.HasPvpChangedWith(other));
        player.SetRelationship(new() { Reaction = EnbReaction.Adore, IsAttacking = 1 });
        Assert.True(_client.IsPlayerAttacked());
        Assert.Empty(_reports);
    }

    [Fact]
    public void AnAvatarIsFoundByItsObject()
    {
        Assert.Null(_client.FindAvatar(5));
        Assert.Null(_client.TakeAvatar(5));
        Assert.Null(_client.FindAvatarData(5));
        var avatar = new EnbClientAvatarObject(EnbClientAvatarData.CreateDefault(0, 0, 0), 0, 1, null) { F221 = 1 };
        _client.Avatars.Set(5, avatar);
        _client.Avatars.Set(6, null);
        _client.EnvironmentMap!.Destroy();
        _client.EnvironmentMap = null;      // no colours without a graphics card
        Assert.Same(avatar.AvatarData, _client.FindAvatarData(5));
        Assert.Same(avatar, _client.FindAvatar(5));
        Assert.Equal(1, avatar.RefCount);
        Assert.Same(avatar, _client.TakeAvatar(5));
        Assert.Equal(2, avatar.RefCount);
        Assert.Null(_client.FindAvatar(6));
        Assert.Null(_client.FindAvatarData(6));
        _client.Destroy();
        Assert.Equal(1, avatar.RefCount);
        avatar.ReleaseRef();
    }

    [Fact]
    public void WhoseCargoTheWindowsShow()
    {
        IEnbInterfaceClient window = _client;
        Assert.Equal((null, null, null, null), (window.GetObject1130(), window.GetObject1134(), window.GetManufacturingLab0074BF80(), window.GetCurrentTarget00744FE0()));
        var none = Add(0, 1);           // the id 0 is no lab
        Assert.Null(window.GetManufacturingLab0074BF80());
        Assert.Same(none, window.GetObject1134());
        var ship = Add(3, 1);
        var partner = Add(4, 1);
        var lab = Add(5, 1);
        Assert.Equal(0u, _client.SetShipObjectId(3));
        (_client.TradePartnerObjectId, _client.ManufacturingLabObjectId) = (4, 5);
        Assert.Same(ship, window.GetObject1130());
        Assert.Same(partner, window.GetObject1134());
        Assert.Same(lab, window.GetManufacturingLab0074BF80());
        Assert.True(window.PlayerTree12C0 == _client.LocalPlayer.Player && window.PlayerTree12C0 != null);
        Assert.NotNull(window.FindItem(uint.MaxValue));
        Assert.Null(window.FindItem(77));
    }

    [Fact]
    public void ThePlayerCanBeOutOfAction()
    {
        Assert.False(_client.IsPlayerIncapacitated());
        var value = &((EnbShipAuxData*)Add(9, 1).AuxDataTree)->IsIncapacitated;
        value->Value = 1;
        Assert.False(_client.IsPlayerIncapacitated());
        value->Property.State = 1;
        Assert.True(((IEnbInterfaceClient)_client).IsPlayerIncapacitated());
        value->Value = 0;
        Assert.False(_client.IsPlayerIncapacitated());
        Assert.Empty(_reports);
    }

    private sealed class Effect(uint id, List<string> log) : EnbEffectBase(null, id, 0, 0, 0)
    {
        protected internal override void Destruct()
        {
            log.Add("end " + Id);
            base.Destruct();
        }
    }

    [Fact]
    public void ItsEffectsGoWithIt()
    {
        List<string> log = [];
        var first = new Effect(3, log);
        _client.AddEffect(first);
        _client.AddEffect(new Effect(3, log));      // the same id twice, and one in the same bucket
        _client.AddEffect(new Effect(3 + 0x101, log));
        _client.AddEffect(new Effect(4, log));
        Assert.Same(first, _client.FindLiveEffectById(3));
        Assert.Null(_client.FindLiveEffectById(5));
        _client.DeleteEffects();
        Assert.Equal(["end 260", "end 3", "end 3", "end 4"], log.Order());
        Assert.Equal((0, 0), (_client.Effects.Count, _client.Effects.UsedBuckets));
        Assert.Null(_client.FindLiveEffectById(3));
        log.Clear();
        _client.AddEffect(new Effect(3, log));
        _client.Destroy();
        Assert.Equal(["end 3"], log);
    }

    [Fact]
    public void ANodeTakenOutLeavesItsBucketWhole()
    {
        for (int gone = 0; gone < 3; gone++)
        {
            var hash = new EnbSClientEffectHash();
            var effects = Enumerable.Range(0, 3).Select(i => new Effect(7 + (uint)i * 0x101, [])).ToArray();
            foreach (var effect in effects) hash.Link(effect);
            hash.Take(effects[gone]);
            Assert.Equal((2, 1), (hash.Count, hash.UsedBuckets));
            for (int i = 0; i < 3; i++) Assert.Same(i == gone ? null : effects[i], hash.Find(effects[i].Id));
            var first = hash.Buckets[7]!;
            Assert.Equal((1u, 2u), (first.HashFlags & 3, first.Next!.HashFlags & 3));
            Assert.Equal((null, null, 0u), (effects[gone].Next, effects[gone].Prev, effects[gone].HashFlags & 0x1B));
        }
    }

    [Fact]
    public void WithoutProjDecIniThereAreNoKindsOfDamage()
    {
        _client.LoadProjectedDecals(EnbClientGameObject.Files!, new EnbW3DAssetManager());
        Assert.Equal(0, _client.DecalManager!.Count);
        _client.LoadProjectedDecals(EnbClientGameObject.Files!, new EnbW3DAssetManager());
        _client.Destroy();
        Assert.Null(_client.DecalManager);
        Assert.Null(_client.EnvironmentMap);
        Assert.Equal(0, _client.Address);
    }

    private sealed class Talker : EnbSClient
    {
        public string Said = "";
        public override void AddChatMessage(int kind, byte* text, bool plain) => Said = kind + " " + Encoding.Latin1.GetString(System.Runtime.InteropServices.MemoryMarshal.CreateReadOnlySpanFromNullTerminated(text)) + " " + plain;
    }

    [Fact]
    public void ALineOfItsOwnGetsItsEnd()
    {
        var client = new Talker();
        client.AddChatMessage(0x13, "Lost connection.!"u8[..^1], true);
        Assert.Equal("19 Lost connection. True", client.Said);
        client.AddChatMessage(1, Encoding.Latin1.GetBytes(new string('x', 5000)), false);
        Assert.Equal("1 " + new string('x', 5000) + " False", client.Said);
        client.Destroy();
    }

    [Fact]
    public void AskingTakesNothingFromTheHeap()
    {
        Add(9, 1);
        var other = Add(10, 1);
        _client.EnvironmentMap!.Destroy();
        _client.EnvironmentMap = null;
        _client.Avatars.Set(5, new EnbClientAvatarObject(EnbClientAvatarData.CreateDefault(0, 0, 0), 0, 1, null) { F221 = 1 });
        int found = 0;
        for (int round = 0; round < 2; round++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1000; i++)
            {
                if (_client.IsInGroup() | _client.IsGroupLeader() | _client.IsPlayerAttacked() | _client.HasPvpChangedWith(other) | _client.IsStateCurrent()) found++;
                if (_client.FindAvatar(5) != null && _client.FindLiveEffectById(8) == null && _client.GetMainViewTarget() == null) found += 2;
                // the lines are in EnbChatPanelTests
            }
            if (round == 1) Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        }
        Assert.Equal(4000, found);
    }

    [Fact]
    public void EachOneGetsItsOwnField()
    {
        // Every field has a value of its own, so that none can stand for another.
        (_client.FogStart, _client.FogEnd, _client.SceneFogStart, _client.SceneFogEnd) = (1f, 2f, 3f, 4f);
        IEnbMainViewFrameClient view = _client;
        Assert.Equal((1f, 2f, 3f, 4f), (view.FogStart10EC, view.FogEnd10F0, view.Fog10FC, view.Fog1100));
        foreach (int one in new[] { 0, 1, 2, 3 })
        {
            (_client.UsesOrbitalAmbient, _client.HasSceneFog, _client.Flag10FA, _client.IsLoading) = (one == 0, one == 1, one == 2, one == 3);
            Assert.Equal((one == 0, one == 1, one == 2, one == 3), (view.Byte10F8, view.Byte10F9, view.Byte10FA, view.Byte1198));
        }
        _client.SetShipObjectId(3);
        _client.TradePartnerObjectId = 4;
        Assert.Equal(9u, _client.Id112C);
        var main = new EnbMainView();
        Assert.Null(((IEnbInterfaceClient)_client).View1350);
        _client.ActiveView1350 = main;
        Assert.Same(main, ((IEnbInterfaceClient)_client).View1350);
        _client.ActiveView1350 = null;
        Assert.Null(_client.Target128C);
    }

    private sealed class Ear : IEnbSClientCamera
    {
        public readonly List<int> Events = [];
        public void Process() { }
        public void QueueEvent(int cameraEvent) => Events.Add(cameraEvent);
        public bool RunsEngine { get; set; }
        public bool Follows => false;
        public float Heading08 { get; set; }
        public float Distance0C { get; set; }
        public float Tilt10 { get; set; }
        public bool Moved28 { get; set; }
    }

    [Fact]
    public void TheCameraIsToldAndAsked()
    {
        _client.QueueCameraEvent(3);
        Assert.False(_client.CameraRunsEngine);
        var ear = new Ear();
        _client.Camera = ear;
        Assert.Same(ear, ((IEnbInterfaceClient)_client).Camera12A8);
        _client.QueueCameraEvent(3);
        _client.QueueCameraEvent(1);
        Assert.Equal([3, 1], ear.Events);
        Assert.False(_client.CameraRunsEngine);
        ear.RunsEngine = true;
        Assert.True(_client.CameraRunsEngine);
    }

    private sealed class Cache : IEnbAudioCache
    {
        public int Flushed;
        public void Flush() => Flushed++;
        public void MuteForPresentation() { }
        public void RestoreAfterPresentation() { }
        public void ResumeBankSounds() { }
    }

    [Fact]
    public void TheSoundIsForgotten()
    {
        var cache = new Cache();
        _client.AudioCache = cache;
        ((IEnbMainViewClient)_client).FlushAudioCache();
        Assert.Equal(1, cache.Flushed);
    }

    [Fact]
    public void AClientBeforeTheDeviceTellsNoFilter()
    {
        var saved = EnbW3DAssetManager.Instance;
        try
        {
            var dx8 = new EnbDX8Wrapper(new EnbNext.RetailRender.Tests.RecordingDX8Device());
            EnbW3DAssetManager.Instance = new EnbW3DAssetManager { Dx8 = dx8 };
            int before = dx8.TextureFilterMode;
            new EnbSClient().Destroy();
            Assert.Equal(before, dx8.TextureFilterMode);
        }
        finally { EnbW3DAssetManager.Instance = saved; }
    }

    /// <summary>007262EB: rand() begins with the time at each client, and the first draw is thrown away; the generators with a number of their own go on as they were.</summary>
    [Fact]
    public void TheChanceOfTheClientBeginsWithTheTime()
    {
        var (rand, own) = (EnbCrtRand.Shared, EnbGameRandom.Bdbb84.Seed);
        try
        {
            int[] Draw(uint time)
            {
                EnbCrtRand.Shared = new EnbCrtRand();
                EnbNext.RetailMath.EnbTimerOrigin.Reset(() => time);
                new EnbSClient().Destroy();
                return [.. Enumerable.Range(0, 5).Select(static _ => EnbCrtRand.Shared.Next())];
            }

            var expected = new EnbCrtRand { State = 123456 };
            expected.Next();
            Assert.Equal(Enumerable.Range(0, 5).Select(_ => expected.Next()), Draw(123456));
            Assert.NotEqual(Draw(123456), Draw(123457));
            Assert.Equal(own, EnbGameRandom.Bdbb84.Seed);
        }
        finally
        {
            EnbNext.RetailMath.EnbTimerOrigin.Reset();
            EnbCrtRand.Shared = rand;
        }
    }

    private sealed class Machine(Dictionary<string, int>? values) : IEnbRegistryHive, IEnbRegistryKey
    {
        public readonly List<string> Asked = [];
        public IEnbRegistryKey? Create(string path) => throw new InvalidOperationException("Nothing is written there.");
        public IEnbRegistryKey? Open(string path, uint access)
        {
            Asked.Add($"{path} {access:X}");
            return values is null ? null : this;
        }
        public bool TryQueryDword(string name, out int value) => values!.TryGetValue(name, out value);
        public void Close() => Asked.Add("closed");
    }

    /// <summary>"Default graphics" is what E&amp;BConfig measured and wrote; where nothing was measured, what it finds on a fast computer. "SettingsTested" tells 10,000 that was measured from 10,000 that was only saved.</summary>
    [Fact]
    public void TheDefaultGraphicsAreThoseOfTheRegistry()
    {
        var before = EnbNextRenderSettings.Current;
        try
        {
            var start = before;
            Assert.Equal(new(30000, 2000, 28000, 7, 0, 2), start);
            EnbNextRenderSettings.Read(null);           // no Windows
            EnbNextRenderSettings.Read(new Machine(null));
            Assert.Equal(start, EnbNextRenderSettings.Current);
            var machine = new Machine(new() { ["SettingsTested"] = 1, ["PolyBudget"] = 22000, ["LandPolyBudget"] = 10000, ["LandLOD"] = 1, ["TextureReduction"] = 2, ["TextureFilter"] = 0, ["StarBudget"] = 500 });
            EnbNextRenderSettings.Read(machine);
            Assert.Equal(start with { PolyBudget = 22000, LandPolyBudget = 10000, LandLod = 1 }, EnbNextRenderSettings.Current);
            Assert.Equal([@"Software\Westwood Studios\Earth and Beyond\Render 20019", "closed"], machine.Asked);
            (Dictionary<string, int> Values, (int, int, int) Is)[] cases =
            [
                ([], (30000, 28000, 7)),        // the key alone, as Retail makes it
                (new() { ["SettingsTested"] = 0, ["PolyBudget"] = 10000, ["LandPolyBudget"] = 10000, ["LandLOD"] = 1 }, (30000, 28000, 7)),
                (new() { ["PolyBudget"] = 12000, ["LandPolyBudget"] = 10000, ["LandLOD"] = 3 }, (12000, 28000, 3)),     // somebody chose these
                (new() { ["SettingsTested"] = 1, ["PolyBudget"] = 10000 }, (10000, 28000, 7)),
            ];
            foreach (var (values, expected) in cases)
            {
                EnbNextRenderSettings.Current = start;
                EnbNextRenderSettings.Read(new Machine(values));
                Assert.Equal(expected, (EnbNextRenderSettings.Current.PolyBudget, EnbNextRenderSettings.Current.LandPolyBudget, EnbNextRenderSettings.Current.LandLod));
            }
        }
        finally { EnbNextRenderSettings.Current = before; }
    }

    [Fact]
    public void TheGraphicsAreHeldWithinRetailsBounds()
    {
        var before = EnbNextRenderSettings.Current;
        try
        {
            EnbNextRenderSettings.Current = new(1, 1, 1000000, 100, -1, 3);
            var client = new EnbSClient();
            Assert.Equal(new(8000, 500, 40000, 7, 0, 2), client.Graphics);
            client.Destroy();
        }
        finally { EnbNextRenderSettings.Current = before; }
    }
}
